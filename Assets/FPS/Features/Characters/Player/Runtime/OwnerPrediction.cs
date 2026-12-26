using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    /// <summary>Runs the owner's commands at once, sends them to the server, and replays them when the server disagrees.</summary>
    public sealed class OwnerPrediction
    {
        internal PlayerInputPayload[] inputBuffer;
        internal PlayerStatePayload[] stateBuffer;
        private PlayerInputPayload previousSentInput1;
        private PlayerInputPayload previousSentInput2;
        private byte sentInputHistoryCount;
        private int lastSnapshotTick = -1;
        private long tickOffset;
        private bool ownerClockInitialized;
        private bool hasConfirmedFireReference;
        private uint confirmedFireInputSequence;
        private int confirmedFireTick;

        private readonly PlayerMovement player;

        public OwnerPrediction(PlayerMovement player) => this.player = player;

        internal void ClientOwnerTick()
        {
            int tick = player.networkTimer.CurrentTick;
            int index = tick % PlayerMovement.BUFFER_SIZE;

            var input = player.OwnerInput.BuildInputForTick(tick);

            player.transform.rotation = Quaternion.Euler(0f, input.yaw, 0f);
            input = player.Motor.SimulateTick(input, PlayerMovement.TICK_DT);
            inputBuffer[index] = input;

            if (player.IsServer)
            {
                player.AimHistory.RecordServerAim(input, tick);
                confirmedFireInputSequence = input.sequence;
                confirmedFireTick = tick;
                hasConfirmedFireReference = true;
            }

            stateBuffer[index] = player.Motor.CaptureState(tick);

            if (player.IsServer)
            {
                // Host — đã simulate authoritative, gửi state luôn
                if (tick % PlayerMovement.STATE_SEND_EVERY_N_TICKS == 0)
                    player.SendStateClientRpc(player.Motor.CaptureState(tick));
            }
            else
            {
                input.tick = (int)(input.tick + tickOffset);
                var packet = new PlayerCommandPacket
                {
                    transferSerial = player.transferSerial,
                    commandCount = (byte)Mathf.Min(3, sentInputHistoryCount + 1),
                    latest = input,
                    previous1 = previousSentInput1,
                    previous2 = previousSentInput2
                };
                if (player.IsSpawned && player.NetworkManager != null && player.NetworkManager.IsListening)
                {
                    player.SendInputServerRpc(packet);
                }
                previousSentInput2 = previousSentInput1;
                previousSentInput1 = input;
                sentInputHistoryCount = (byte)Mathf.Min(2, sentInputHistoryCount + 1);
            }
        }

        // Keep prediction indexes monotonic. Only the timestamp on the wire follows NGO.
        internal void AlignOwnerClock(int tick)
        {
            long error = tick - (player.networkTimer.CurrentTick + tickOffset);
            if (!ownerClockInitialized || error > 8 || error < -8)
            {
                tickOffset = (long)tick - player.networkTimer.CurrentTick;
                ownerClockInitialized = true;
            }
        }

        internal void Reconcile(PlayerStatePayload serverState)
        {
            if (serverState.tick <= lastSnapshotTick) return;
            lastSnapshotTick = serverState.tick;
            CaptureConfirmedFireReference(serverState.lastProcessedCommand);
            if (!hasConfirmedFireReference || confirmedFireInputSequence != serverState.lastProcessedCommand)
                return;
            int index = confirmedFireTick % PlayerMovement.BUFFER_SIZE;
            var predicted = stateBuffer[index];

            // Bỏ qua nếu tick không khớp (state cũ hơn buffer)
            if (predicted.tick != confirmedFireTick)
                return;

            float error = Vector3.Distance(predicted.position, serverState.position);

            if (error < player.reconciliationThreshold)
                return;

            // Lưu vị trí visual trước khi snap để tạo correction offset
            Vector3 visualBefore = player.visualRoot != null
                ? player.visualRoot.position
                : player.transform.position;

            player.Motor.ApplyAuthoritativeState(serverState);
            ReplayFrom(confirmedFireTick + 1);

            // Cập nhật tick positions sau replay
            player.Visual.previousTickPosition = player.transform.position;
            player.Visual.currentTickPosition = player.transform.position;

            player.Visual.AddCorrection(visualBefore, error);
        }

        private void ReplayFrom(int startTick)
        {
            for (int tick = startTick; tick < player.networkTimer.CurrentTick; tick++)
            {
                int index = tick % PlayerMovement.BUFFER_SIZE;
                var input = inputBuffer[index];

                // Bỏ qua nếu buffer slot không đúng tick
                if (input.tick != tick)
                    continue;

                player.transform.rotation = Quaternion.Euler(0f, input.yaw, 0f);
                input = player.Motor.SimulateTick(input, PlayerMovement.TICK_DT);
                inputBuffer[index] = input;

                stateBuffer[index] = player.Motor.CaptureState(tick);
            }
        }

        private void CaptureConfirmedFireReference(uint acknowledgedSequence)
        {
            if (inputBuffer == null || player.networkTimer == null)
                return;

            int newestTick = player.networkTimer.CurrentTick - 1;
            int oldestTick = Mathf.Max(0, newestTick - PlayerMovement.BUFFER_SIZE + 1);
            for (int tick = newestTick; tick >= oldestTick; tick--)
            {
                PlayerInputPayload input = inputBuffer[PlayerMovement.PositiveModulo(tick)];
                if (input.tick != tick || input.sequence != acknowledgedSequence)
                    continue;

                confirmedFireInputSequence = acknowledgedSequence;
                confirmedFireTick = tick;
                hasConfirmedFireReference = true;
                return;
            }
        }

        public bool TryGetLatestFireReference(out uint inputSequence, out int inputTick)
        {
            if (player.IsOwner && !player.IsServer)
            {
                // Use the sequence and network timestamp of the same emitted command.
                inputSequence = previousSentInput1.sequence;
                inputTick = previousSentInput1.tick;
                return sentInputHistoryCount != 0;
            }
            return TryGetConfirmedFireReference(out inputSequence, out inputTick);
        }

        public bool TryGetConfirmedFireReference(out uint inputSequence, out int inputTick)
        {
            inputSequence = confirmedFireInputSequence;
            inputTick = confirmedFireTick;
            return hasConfirmedFireReference;
        }

        public bool TryGetPredictedFireAim(uint sequence, out Vector3 direction,
            out bool aimed, out WeaponStabilityContext context)
        {
            direction = default;
            aimed = false;
            context = player.Motor.StabilityContext;
            if (!player.Visual.hasTickedOnce || inputBuffer == null || player.networkTimer == null) return false;
            int index = PlayerMovement.PositiveModulo(player.networkTimer.CurrentTick - 1);
            var input = inputBuffer[index];
            if (input.sequence != sequence) return false;
            var state = stateBuffer[index];
            direction = Quaternion.Euler(input.pitch, input.yaw, 0f) * Vector3.forward;
            aimed = input.aim;
            context = new WeaponStabilityContext {
                normalizedSpeed = Mathf.Clamp01(state.PlanarSpeed / Mathf.Max(0.001f, player.speed)),
                grounded = state.grounded, sprinting = input.sprint && input.move.sqrMagnitude > 0.01f,
                aimed = aimed };
            return true;
        }

        internal void Reset()
        {
            previousSentInput1 = previousSentInput2 = default;
            sentInputHistoryCount = 0;
            lastSnapshotTick = -1;
            hasConfirmedFireReference = ownerClockInitialized = false;
            if (inputBuffer != null) System.Array.Clear(inputBuffer, 0, inputBuffer.Length);
            if (stateBuffer != null) System.Array.Clear(stateBuffer, 0, stateBuffer.Length);
        }
    }

    public sealed class RemoteSnapshotBuffer
    {
        private const int Capacity = 32;
        private const float TickDuration = 1f / NetworkGameplayPolicy.SimulationHz;

        private readonly List<PlayerStatePayload> snapshots = new(Capacity);
        private float elapsed;
        private bool started;

        public bool TryAdd(PlayerStatePayload snapshot)
        {
            if (snapshots.Count > 0 && snapshot.tick <= snapshots[snapshots.Count - 1].tick)
                return false;

            if (snapshots.Count == Capacity)
                snapshots.RemoveAt(0);

            snapshots.Add(snapshot);
            return true;
        }

        public void Reset()
        {
            snapshots.Clear();
            elapsed = 0f;
            started = false;
        }

        // A matching pair represents a single pose to apply.
        public bool TrySample(float deltaTime, int startBufferSnapshots, float teleportDistance,
            out PlayerStatePayload from, out PlayerStatePayload to, out float t)
        {
            from = to = default;
            t = 0f;

            if (!started)
            {
                if (snapshots.Count < 2 || snapshots.Count < startBufferSnapshots)
                    return false;

                started = true;
            }

            elapsed += deltaTime;
            while (snapshots.Count >= 2)
            {
                from = snapshots[0];
                to = snapshots[1];

                if (Vector3.Distance(from.position, to.position) > teleportDistance)
                {
                    // Start buffering from the destination, retaining newer snapshots.
                    snapshots.RemoveAt(0);
                    elapsed = 0f;
                    started = false;
                    from = to;
                    return true;
                }

                float duration = (to.tick - (long)from.tick) * TickDuration;
                if (elapsed <= duration)
                {
                    t = elapsed / duration;
                    return true;
                }

                elapsed -= duration;
                snapshots.RemoveAt(0);
            }

            // Hold the last pose without carrying stalled time into the next segment.
            elapsed = 0f;
            from = to = snapshots[0];
            return true;
        }
    }

    public class NetworkTimer
    {
        private readonly float tickDelta;
        private float accumulator;

        public int CurrentTick { get; set; }

        public float Alpha => Mathf.Clamp01(accumulator / tickDelta);

        public NetworkTimer(float tickDelta)
        {
            this.tickDelta = tickDelta;
        }

        private const int MAX_TICKS_PER_FRAME = 8;
        private int ticksThisFrame;

        public void Accumulate(float dt)
        {
            accumulator += dt;
            ticksThisFrame = 0;
            if (accumulator > tickDelta * MAX_TICKS_PER_FRAME)
            {
                accumulator = tickDelta * MAX_TICKS_PER_FRAME;
            }
        }

        public bool CanTick()
        {
            return accumulator >= tickDelta && ticksThisFrame < MAX_TICKS_PER_FRAME;
        }

        public void ConsumeTick()
        {
            accumulator -= tickDelta;
            ticksThisFrame++;
        }

        public void Reset()
        {
            accumulator = 0f;
        }
    }
}
