using System.Collections.Generic;
using System;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>Host side: checks each fire request and holds those that arrive before the weapon is ready.</summary>
    public sealed class FireRequestQueue
    {
        private struct DeferredShot
        {
            public FireCommand command;
            public ulong sender;
            public Weapon weapon;
            public Vector3 origin, direction;
            public bool aimed;
            public WeaponStabilityContext context;
            public double rewind;
            public FireRejectReason rejected;
            public int tick;
        }

        private readonly WeaponFireHandler handler;
        private readonly Queue<DeferredShot> waiting = new();
        private ushort lastWaitingSequence;
        private double lastWaitingDue;
        private readonly FireRequestBudget budget = new();

        public FireRequestQueue(WeaponFireHandler handler) => this.handler = handler;

        internal bool TryProcessRuntimeFire(FireCommand command, ulong senderClientId)
        {
            if (senderClientId != handler.OwnerClientId)
            {
                handler.Publisher.PublishFireResult(FireRejectReason.NotOwner, command.sequence, handler.GetServerTick());
                return false;
            }

            Weapon weapon = handler.Slots.GetCurrentWeaponAndEnsureServerState();
            int currentSlot = handler.weaponManager != null ? handler.weaponManager.CurrentWeaponIndex : 0;
            if (weapon == null || weapon.Data == null || command.weaponSlot != currentSlot)
            {
                handler.Publisher.PublishFireResult(FireRejectReason.WrongWeapon, command.sequence, handler.GetServerTick());
                return false;
            }

            // Reliable requests are ordered. Never acknowledge a later request ahead of a held one.
            double raw = LagCompensationManager.GetServerTime();
            double receivedAt = LagCompensationManager.ReceiveTime(raw,
                NetworkUpdateLoop.UpdateStage == NetworkUpdateStage.EarlyUpdate && !handler.IsOwner,
                Time.unscaledDeltaTime);
            double now = handler.GetServerTime() + (receivedAt - raw);
            if (waiting.Count > 0)
            {
                if (!NetworkSequence.IsNewer(command.sequence, lastWaitingSequence)) return false;
                ResolveWaiting(now);
            }

            // Sequences belong to a weapon slot, even when combat is interrupted.
            if (!handler.CanUseCombat())
            {
                Reject(FireRejectReason.Incapacitated, command, handler.GetServerTick());
                return false;
            }

            WeaponServerState state = handler.Slots.GetCurrentServerState(true);
            if (state == null || !state.CanAcceptFireSequence(command.sequence))
            {
                Reject(FireRejectReason.DuplicateSequence, command, handler.GetServerTick());
                return false;
            }

            if (state.IsEquipping(now))
            {
                Reject(FireRejectReason.Equipping, command, handler.GetServerTick());
                return false;
            }

            if (!budget.TryConsume(weapon.Data, receivedAt))
            {
                Reject(FireRejectReason.RequestLimit, command, handler.GetServerTick());
                return false;
            }

            if (!NetworkMatchStateManager.IsGameplayActive)
            {
                Reject(FireRejectReason.MatchBlocked, command, handler.GetServerTick());
                return false;
            }

            PlayerMovement movement = handler.GetComponent<PlayerMovement>();
            if (movement == null || !movement.TryBuildServerAim(
                    command.inputTick,
                    command.inputSequence,
                    out Vector3 origin,
                    out Vector3 direction,
                    out bool aimed, out WeaponStabilityContext stabilityContext))
            {
                Reject(FireRejectReason.InvalidAim, command, handler.GetServerTick());
                return false;
            }

            double rttSeconds = 0.0;
            if (handler.NetworkManager != null && handler.NetworkManager.IsListening && handler.NetworkManager.NetworkConfig.NetworkTransport != null)
                rttSeconds = handler.NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(senderClientId) / 1000.0;

            int tickRate = handler.NetworkManager != null && handler.NetworkManager.NetworkConfig.TickRate > 0
                ? (int)handler.NetworkManager.NetworkConfig.TickRate : NetworkGameplayPolicy.SimulationHz;
            int tick = (int)Math.Floor(receivedAt * tickRate);
            if (!LagCompensationManager.TryResolveRewindTime(receivedAt, tick, command.estimatedServerTick,
                    tickRate, rttSeconds, out double rewindTime) || command.estimatedServerTick <= 0)
            {
                var reason = command.estimatedServerTick > tick ? FireRejectReason.FutureTick : FireRejectReason.StaleTick;
                Reject(reason, command, tick);
                return false;
            }

            var shot = new DeferredShot
            {
                command = command, sender = senderClientId, weapon = weapon, origin = origin, direction = direction,
                aimed = aimed, context = stabilityContext, rewind = rewindTime
            };
            double due = waiting.Count > 0 ? lastWaitingDue + weapon.Data.FireInterval : state.NextAllowedFireTime;
            if (!handler.IsOwner && state.MagazineAmmo > 0 && !state.IsReloading(now) && WeaponFireClock.CanWait(now, due))
            {
                Hold(shot);
                lastWaitingDue = due;
                DirectorTrace.Receiver?.Invoke($"wait,{tick},{senderClientId},{command.sequence},{(due-now)*1000:F3}");
                return false;
            }
            if (waiting.Count > 0)
            {
                Reject(FireRejectReason.CooldownOrAmmo, command, tick);
                return false;
            }
            return CompleteShot(shot, now, tick);
        }

        private void Hold(DeferredShot shot)
        {
            waiting.Enqueue(shot);
            lastWaitingSequence = shot.command.sequence;
        }

        // A result also resolves every earlier shot, so it must wait behind the held ones.
        private void Reject(FireRejectReason reason, FireCommand command, int tick)
        {
            if (waiting.Count > 0) Hold(new DeferredShot { command = command, rejected = reason, tick = tick });
            else handler.Publisher.PublishFireResult(reason, command.sequence, tick);
        }

        internal void Tick()
        {
            if (waiting.Count > 0) ResolveWaiting(handler.GetServerTime());
        }

        internal void Clear() => waiting.Clear();

        internal void CancelWaitingForSlot(int slot)
        {
            if (waiting.Count > 0 && waiting.Peek().command.weaponSlot == slot) CancelWaiting();
        }

        internal void CancelWaiting()
        {
            if (waiting.Count == 0) return;
            int slot = waiting.Peek().command.weaponSlot;
            waiting.Clear();
            handler.Slots.GetServerState(slot, false)?.RecordFireResult(lastWaitingSequence);
            handler.Publisher.PublishOwnerState(FireRejectReason.Superseded, lastWaitingSequence, handler.GetServerTick());
            DirectorTrace.Receiver?.Invoke($"result,{handler.GetServerTick()},{handler.OwnerClientId},{lastWaitingSequence},Superseded");
        }

        private void ResolveWaiting(double now)
        {
            while (waiting.Count > 0)
            {
                var shot = waiting.Peek();
                if (shot.rejected != FireRejectReason.None)
                {
                    waiting.Dequeue();
                    handler.Publisher.PublishFireResult(shot.rejected, shot.command.sequence, shot.tick);
                    continue;
                }
                if (shot.sender != handler.OwnerClientId || shot.weapon == null || shot.weapon != handler.Slots.GetCurrentWeapon()
                    || !handler.CanUseCombat() || !NetworkMatchStateManager.IsGameplayActive)
                {
                    CancelWaiting();
                    return;
                }
                if (now < (handler.Slots.GetCurrentServerState(false)?.NextAllowedFireTime ?? 0d)) return;
                waiting.Dequeue();
                CompleteShot(shot, now, handler.GetServerTick());
            }
        }

        private bool CompleteShot(DeferredShot shot, double now, int tick)
        {
            var state = handler.Slots.GetCurrentServerState(false);
            // Holding a shot must not let it look back further than the window.
            double rewind = Math.Max(shot.rewind,
                LagCompensationManager.GetServerTime() - NetworkHardeningRuntime.Current.MaxRewindSeconds);
            bool accepted = handler.Shots.TryProcessFireServer(shot.origin, shot.direction, now, rewind,
                shot.command.sequence, shot.sender, shot.aimed, shot.context, shot.command.continuousAuto);
            var result = accepted ? FireRejectReason.None : state?.MagazineAmmo == 0 ? FireRejectReason.EmptyMagazine
                : state?.IsReloading(now) == true ? FireRejectReason.Reloading : FireRejectReason.CooldownOrAmmo;
            handler.Publisher.PublishFireResult(result, shot.command.sequence, tick);
            return accepted;
        }
    }

    public struct FireCommand : INetworkSerializable
    {
        public ushort sequence;
        public int inputTick;
        public int estimatedServerTick;
        public uint inputSequence;
        public byte weaponSlot;
        public bool continuousAuto;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref sequence);
            serializer.SerializeValue(ref inputTick);
            serializer.SerializeValue(ref estimatedServerTick);
            serializer.SerializeValue(ref inputSequence);
            serializer.SerializeValue(ref weaponSlot);
            serializer.SerializeValue(ref continuousAuto);
        }
    }

    /// <summary>Limits how many fire requests a client may send in one second.</summary>
    public sealed class FireRequestBudget
    {
        private readonly double[] recentFireRequests = new double[64];
        private int fireRequestHead;
        private int fireRequestCount;

        public bool TryConsume(WeaponData weaponData, double now)
        {
            while (fireRequestCount > 0
                && now - recentFireRequests[fireRequestHead] >= 1.0)
            {
                fireRequestHead = (fireRequestHead + 1) % recentFireRequests.Length;
                fireRequestCount--;
            }

            float interval = weaponData != null ? weaponData.FireInterval : 0.001f;
            int burstAllowance = weaponData != null ? 6 : 4;
            int allowedPerSecond = Mathf.Clamp(Mathf.CeilToInt(1.5f / interval) + burstAllowance,
                15, recentFireRequests.Length);
            if (fireRequestCount >= allowedPerSecond)
                return false;

            int tail = (fireRequestHead + fireRequestCount) % recentFireRequests.Length;
            recentFireRequests[tail] = now;
            fireRequestCount++;
            return true;
        }
    }
}
