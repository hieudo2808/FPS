using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>Checks and buffers the commands a client sends, and plays one of them per server tick.</summary>
    public sealed class ServerCommandQueue
    {
        private const int SERVER_INPUT_BUFFER_TICKS = 3;
        internal Dictionary<int, PlayerInputPayload> pendingInputs;
        private readonly List<int> staleInputTicks = new();
        internal int nextServerTick;
        internal int lastServerSampleTick;
        internal PlayerInputPayload lastInput;
        internal bool hasLastInput;
        private bool hasStartedServerTicking;
        private int repeatedInputTicks;
        internal uint lastProcessedCommandSequence;
        private bool hasProcessedCommandSequence;
        internal int maxRepeatedInputTicks = NetworkGameplayPolicy.MaxRepeatedInputTicks;
        internal bool serverReplicationStopped;

        private readonly PlayerMovement player;

        public ServerCommandQueue(PlayerMovement player) => this.player = player;

        internal void Receive(PlayerCommandPacket packet, ulong senderClientId)
        {
            if (senderClientId != player.OwnerClientId || packet.transferSerial != player.transferSerial
                || serverReplicationStopped || packet.commandCount == 0 || packet.commandCount > 3)
                return;

            if (pendingInputs == null)
                pendingInputs = new Dictionary<int, PlayerInputPayload>();

            int count = Mathf.Clamp(packet.commandCount, 0, 3);
            for (int i = count - 1; i >= 0; i--)
            {
                PlayerInputPayload input = packet.GetCommand(i);
                // Validate age against the network clock, not the cursor of a starving queue.
                if (!TrySanitizeInput(input, player.NetworkManager.ServerTime.Tick, out PlayerInputPayload sanitized)
                    || (hasProcessedCommandSequence && !NetworkSequence.IsNewer(input.sequence, lastProcessedCommandSequence)))
                    continue;

                if (pendingInputs.Count >= 256 && !pendingInputs.ContainsKey(sanitized.tick))
                {
                    continue;
                }

                if (pendingInputs.TryGetValue(sanitized.tick, out PlayerInputPayload queued)
                    && !NetworkSequence.IsNewer(sanitized.sequence, queued.sequence))
                {
                    continue;
                }

                pendingInputs[sanitized.tick] = sanitized;
            }

            CleanupOldInputs();
        }

        internal void ServerTick()
        {
            if (serverReplicationStopped || pendingInputs == null)
                return;

            if (!hasStartedServerTicking && pendingInputs.Count > 0)
                CleanupOldInputs();
            if (hasStartedServerTicking && repeatedInputTicks > maxRepeatedInputTicks && pendingInputs.Count > 0)
            {
                // Consume at most one command per server step even after a long outage.
                CleanupOldInputs();
                if (pendingInputs.Count >= SERVER_INPUT_BUFFER_TICKS)
                    nextServerTick = GetMinPendingTick();
            }
            if (!hasStartedServerTicking)
            {
                // FIX 2: Chờ đủ buffer trước khi bắt đầu simulate
                // Tránh server chạy sớm quá, repeat lastInput liên tục khi input chưa kịp đến
                if (pendingInputs.Count < SERVER_INPUT_BUFFER_TICKS)
                    return;

                nextServerTick = GetMinPendingTick();
                hasStartedServerTicking = true;
            }

            PlayerInputPayload input;

            bool hasReceivedInput = pendingInputs.TryGetValue(nextServerTick, out var receivedInput);
            if (hasReceivedInput)
                pendingInputs.Remove(nextServerTick);

            bool sequenceAccepted = hasReceivedInput
                && (!hasProcessedCommandSequence
                    || NetworkSequence.IsNewer(receivedInput.sequence, lastProcessedCommandSequence));

            if (sequenceAccepted)
            {
                input = receivedInput;
                lastInput = input;
                hasLastInput = true;
                repeatedInputTicks = 0;
                lastProcessedCommandSequence = input.sequence;
                hasProcessedCommandSequence = true;
            }
            else
            {
                // Input trễ — repeat last (không jump)
                if (!hasLastInput)
                    return;

                input = lastInput;
                input.tick = nextServerTick;
                input.jumpPressed = false;
                repeatedInputTicks++;
                if (NetworkGameplayPolicy.ShouldNeutralizeInput(repeatedInputTicks, maxRepeatedInputTicks))
                {
                    input.move = Vector2.zero;
                    input.sprint = false;
                    input.aim = false;
                }
            }

            var health = player.GetComponent<PlayerHealth>();
            if ((health != null && !health.CanUseCombat) || CampaignMissionController.Instance?.BlocksInput == true)
            {
                input.move = Vector2.zero;
                input.sprint = false;
                input.jumpPressed = false;
                // A downed player cannot move but still turns to aim the sidearm.
                bool canLook = health != null && health.IsDownedConscious && CampaignMissionController.Instance?.BlocksInput != true;
                if (!canLook)
                {
                    input.yaw = player.transform.eulerAngles.y;
                    input.aim = false;
                }
            }
            player.transform.rotation = Quaternion.Euler(0f, input.yaw, 0f);
            player.Motor.SimulateTick(input, PlayerMovement.TICK_DT);
            player.AimHistory.RecordServerAim(input, nextServerTick);

            // Snapshot time cannot move backwards when the input cursor is re-anchored.
            if (++lastServerSampleTick % PlayerMovement.STATE_SEND_EVERY_N_TICKS == 0)
                player.SendStateClientRpc(player.Motor.CaptureState(lastServerSampleTick));

            nextServerTick++;
        }

        public static bool TrySanitizeInput(PlayerInputPayload input, int nextExpectedTick, out PlayerInputPayload sanitized)
        {
            sanitized = input;

            if (!IsFinite(input.move.x) || !IsFinite(input.move.y) || !IsFinite(input.yaw) || !IsFinite(input.pitch))
                return false;

            NetworkHardeningConfig settings = NetworkHardeningRuntime.Current;
            if (input.tick < nextExpectedTick - settings.MaxPastInputTicks)
                return false;

            if (input.tick > nextExpectedTick + settings.MaxFutureInputTicks)
                return false;

            sanitized.move = Vector2.ClampMagnitude(input.move, 1f);
            sanitized.yaw = Mathf.Repeat(input.yaw, 360f);
            sanitized.pitch = Mathf.Clamp(input.pitch, -90f, 90f);
            return true;
        }

        internal static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private int GetMinPendingTick()
        {
            int minTick = int.MaxValue;
            foreach (var key in pendingInputs.Keys)
                if (key < minTick) minTick = key;
            return minTick;
        }

        private void CleanupOldInputs()
        {
            staleInputTicks.Clear();
            int oldest = player.NetworkManager.ServerTime.Tick - NetworkHardeningRuntime.Current.MaxPastInputTicks;
            foreach (var pair in pendingInputs)
                if (pair.Key < oldest || (hasProcessedCommandSequence &&
                    !NetworkSequence.IsNewer(pair.Value.sequence, lastProcessedCommandSequence)))
                    staleInputTicks.Add(pair.Key);

            foreach (var key in staleInputTicks)
                pendingInputs.Remove(key);
        }

        internal void StopServerReplicationForDisconnect()
        {
            serverReplicationStopped = true;
            pendingInputs?.Clear();
        }

        internal void Reset()
        {
            pendingInputs?.Clear();
            hasStartedServerTicking = hasLastInput = hasProcessedCommandSequence = false;
            lastInput = default;
            repeatedInputTicks = nextServerTick = 0;
            lastProcessedCommandSequence = 0;
        }
    }

    /// <summary>Remembers on the server where each command aimed from, so a shot is checked against the aim it was fired with.</summary>
    public sealed class ServerAimHistory
    {
        internal struct ServerAimSample
        {
            public bool valid;
            public int tick;
            public uint inputSequence;
            public Vector3 origin;
            public float yaw;
            public float pitch;
            public bool aim;
            public WeaponStabilityContext stabilityContext;
        }

        internal ServerAimSample[] serverAimHistory;

        private readonly PlayerMovement player;

        public ServerAimHistory(PlayerMovement player) => this.player = player;

        internal void RecordServerAim(PlayerInputPayload input, int tick)
        {
            if (serverAimHistory == null)
                return;

            Vector3 bodyOrigin = player.transform.position + Vector3.up * 0.5f;
            Camera bodyCamera = player.GetComponent<MouseMovement>()?.BodyCam;
            Vector3 desiredOrigin = bodyCamera != null
                ? bodyCamera.transform.position
                : player.transform.position + Vector3.up * 1.6f;
            Vector3 offset = desiredOrigin - bodyOrigin;
            if (Physics.Raycast(bodyOrigin, offset.normalized, out RaycastHit obstruction, offset.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && obstruction.collider.GetComponentInParent<NetworkObject>() != player.NetworkObject)
            {
                desiredOrigin = obstruction.point - offset.normalized * 0.02f;
            }

            serverAimHistory[PlayerMovement.PositiveModulo(tick)] = new ServerAimSample
            {
                valid = true,
                tick = tick,
                inputSequence = input.sequence,
                origin = desiredOrigin,
                yaw = input.yaw,
                pitch = input.pitch,
                aim = input.aim,
                stabilityContext = new WeaponStabilityContext {
                    normalizedSpeed = Mathf.Clamp01(player.Motor.planarSpeed / Mathf.Max(0.001f, player.speed)),
                    grounded = player.Motor.isGrounded, sprinting = player.Motor.serverSprinting, aimed = input.aim }
            };
        }

        public bool TryBuildServerAim(int inputTick, uint inputSequence, out Vector3 origin,
            out Vector3 direction, out bool aim, out WeaponStabilityContext stabilityContext)
        {
            stabilityContext = player.Motor.StabilityContext;
            origin = default;
            direction = default;
            aim = false;
            if (!player.IsServer)
                return false;

            // 1. Try exact match in serverAimHistory
            if (serverAimHistory != null)
            {
                int index = PlayerMovement.PositiveModulo(inputTick);
                ServerAimSample sample = serverAimHistory[index];
                if (sample.valid && sample.tick == inputTick && sample.inputSequence == inputSequence)
                {
                    origin = sample.origin;
                    direction = Quaternion.Euler(sample.pitch, sample.yaw, 0f) * Vector3.forward;
                    aim = sample.aim;
                    stabilityContext = sample.stabilityContext;
                    return direction.sqrMagnitude > 0.999f;
                }

                // 2. Fallback: Search for closest valid sample in history
                int newestTick = player.networkTimer != null ? player.networkTimer.CurrentTick : player.Commands.nextServerTick;
                int oldestTick = Mathf.Max(0, newestTick - PlayerMovement.BUFFER_SIZE + 1);
                for (int t = newestTick; t >= oldestTick; t--)
                {
                    ServerAimSample s = serverAimHistory[PlayerMovement.PositiveModulo(t)];
                    if (s.valid && (s.inputSequence == inputSequence || Mathf.Abs(s.tick - inputTick) <= 10))
                    {
                        origin = s.origin;
                        direction = Quaternion.Euler(s.pitch, s.yaw, 0f) * Vector3.forward;
                        aim = s.aim;
                        stabilityContext = s.stabilityContext;
                        return direction.sqrMagnitude > 0.999f;
                    }
                }
            }

            // 3. Ultimate Fallback: Use current server transform position and eye height
            Camera bodyCamera = player.GetComponent<MouseMovement>()?.BodyCam;
            origin = bodyCamera != null
                ? bodyCamera.transform.position
                : player.transform.position + Vector3.up * 1.6f;
            if (player.Commands.hasLastInput)
            {
                direction = Quaternion.Euler(player.Commands.lastInput.pitch, player.Commands.lastInput.yaw, 0f) * Vector3.forward;
                aim = player.Commands.lastInput.aim;
                stabilityContext.aimed = aim;
            }
            else
            {
                direction = bodyCamera != null ? bodyCamera.transform.forward : player.transform.forward;
            }
            return direction.sqrMagnitude > 0.999f;
        }

        internal void Clear()
        {
            if (serverAimHistory != null) System.Array.Clear(serverAimHistory, 0, serverAimHistory.Length);
        }
    }
}
