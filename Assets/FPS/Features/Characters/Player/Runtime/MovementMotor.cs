using UnityEngine;
using System.Collections.Generic;
using Unity.Netcode;

namespace FPS
{
    /// <summary>Moves the character one tick from a command. Owner and server run the same steps, so their results can be compared.</summary>
    public sealed class MovementMotor
    {
        private const float GRAVITY = -9.81f;
        // Seconds from standing to full sprint, and back. Walking takes half of it.
        private const float AccelerationSeconds = 0.1f;
        internal float planarSpeed;
        internal Vector3 planarVelocity;
        internal float verticalVelocity;
        internal bool isGrounded;
        internal LayerMask groundMask = Physics.DefaultRaycastLayers;
        internal Vector3 externalVelocity;
        internal bool aimHeld;
        internal bool serverSprinting;

        private readonly PlayerMovement player;

        public MovementMotor(PlayerMovement player) => this.player = player;

        public WeaponStabilityContext StabilityContext => new WeaponStabilityContext {
            normalizedSpeed = Mathf.Clamp01(planarSpeed / Mathf.Max(0.001f, player.speed)),
            grounded = isGrounded, sprinting = IsSprinting, aimed = aimHeld };

        public bool IsSprinting => (player.IsServer ? serverSprinting : player.OwnerInput.sprintHeld && player.OwnerInput.cachedMove.sqrMagnitude > 0.01f)
            && (player.infectionController == null || player.infectionController.CanSprint);

        internal PlayerInputPayload SimulateTick(PlayerInputPayload input, float dt)
        {
            if (player.infectionController != null && !player.infectionController.CanSprint)
                input.sprint = false;

            if (player.IsServer) serverSprinting = input.sprint && input.move.sqrMagnitude > .01f;
            aimHeld = input.aim;
            if (player.controller == null)
                player.controller = player.GetComponent<CharacterController>();

            if (player.controller == null || !player.controller.enabled)
                return input;

            isGrounded = CheckGrounded();

            if (isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;

            bool jumping = input.jumpPressed && isGrounded;
            if (jumping)
                verticalVelocity = Mathf.Sqrt(player.jumpHeight * -2f * GRAVITY);

            verticalVelocity += GRAVITY * player.gravityScale * dt;

            Quaternion yawRot = Quaternion.Euler(0f, input.yaw, 0f);
            Vector3 move = yawRot * new Vector3(input.move.x, 0f, input.move.y);

            float currentSpeed = input.sprint
                ? player.speed
                : player.speed / player.walkMultiplier;
            if (player.playerHealth != null)
                currentSpeed *= player.playerHealth.TesterMoveSpeedMultiplier;
            if (player.infectionController != null)
                currentSpeed *= player.infectionController.MovementSpeedMultiplier;

            planarVelocity = Vector3.MoveTowards(planarVelocity, move * currentSpeed,
                Mathf.Max(player.speed, currentSpeed) / AccelerationSeconds * dt);
            planarSpeed = planarVelocity.magnitude;

            Vector3 totalMove = planarVelocity;
            totalMove.y = verticalVelocity;
            totalMove += externalVelocity;

            CollisionFlags collisions = player.controller.Move(totalMove * dt);
            isGrounded = !jumping && (collisions & CollisionFlags.Below) != 0;

            if (externalVelocity.sqrMagnitude > 0.0001f)
            {
                externalVelocity = Vector3.Lerp(externalVelocity, Vector3.zero, player.knockbackDecayRate * dt);
                if (externalVelocity.sqrMagnitude < 0.0001f)
                    externalVelocity = Vector3.zero;
            }
            // Fire history must retain the command after simulation applies movement restrictions.
            return input;
        }

        private bool CheckGrounded()
        {
            if (player.controller != null && player.controller.isGrounded)
            {
                return true;
            }

            if (player.groundCheck == null)
            {
                return false;
            }

            return Physics.CheckSphere(player.groundCheck.position, 0.4f, groundMask, QueryTriggerInteraction.Ignore);
        }

        internal PlayerStatePayload CaptureState(int tick)
        {
            return new PlayerStatePayload
            {
                tick = tick,
                transferSerial = player.transferSerial,
                lastProcessedCommand = player.Commands.lastProcessedCommandSequence,
                position = player.transform.position,
                planarVelocity = new Vector2(planarVelocity.x, planarVelocity.z),
                verticalVelocity = verticalVelocity,
                grounded = isGrounded,
                aiming = aimHeld,
                yaw = player.transform.eulerAngles.y
            };
        }

        internal void ApplyAuthoritativeState(PlayerStatePayload state)
        {
            if (player.controller != null)
                player.controller.enabled = false;

            player.transform.position = state.position;
            player.transform.rotation = Quaternion.Euler(0f, state.yaw, 0f);

            if (player.controller != null)
                player.controller.enabled = true;

            verticalVelocity = state.verticalVelocity;
            planarVelocity = new Vector3(state.planarVelocity.x, 0f, state.planarVelocity.y);
            planarSpeed = state.PlanarSpeed;
            isGrounded = state.grounded;
            aimHeld = state.aiming;
        }

        internal void Halt()
        {
            planarVelocity = Vector3.zero;
            planarSpeed = 0f;
            aimHeld = false;
        }

        internal void Reset()
        {
            Halt();
            verticalVelocity = 0f;
            externalVelocity = Vector3.zero;
            isGrounded = false;
            serverSprinting = false;
        }
    }

    /// <summary>What the owning player holds this frame, turned into one numbered command per simulation tick.</summary>
    public sealed class MovementInput
    {
        internal Vector2 cachedMove;
        private bool jumpQueued;
        internal bool sprintHeld;
        private float cachedYaw;
        private float cachedPitch;
        private uint localCommandSequence;

        private readonly PlayerMovement player;

        public MovementInput(PlayerMovement player) => this.player = player;

        internal void CaptureFrameInput()
        {
            if (InputManager.GameplayInputBlocked)
            {
                cachedMove = Vector2.zero;
                sprintHeld = false;
                player.Motor.aimHeld = false;
                jumpQueued = false;
                cachedYaw = player.mouseMovement != null
                    ? player.mouseMovement.YRotation
                    : player.transform.eulerAngles.y;
                return;
            }

            InputManager inputManager = InputManager.Instance;
            cachedMove = inputManager != null ? inputManager.GetMove() : Vector2.zero;
            cachedMove = Vector2.ClampMagnitude(cachedMove, 1f);

            sprintHeld = inputManager != null
                && inputManager.GetSprintInput()
                && (player.infectionController == null || player.infectionController.CanSprint);
            Weapon activeWeapon = player.weaponManager != null
                ? player.weaponManager.CurrentWeapon?.GetComponent<Weapon>()
                : null;
            player.Motor.aimHeld = activeWeapon != null && activeWeapon.IsAimRequested;

            cachedYaw = player.mouseMovement != null
                ? player.mouseMovement.YRotation
                : player.transform.eulerAngles.y;
            cachedPitch = player.mouseMovement != null ? player.mouseMovement.XRotation : 0f;

            if (inputManager != null && inputManager.GetJumpInputDown())
            {
                jumpQueued = true;
            }
        }

        internal PlayerInputPayload BuildInputForTick(int tick)
        {
            var input = new PlayerInputPayload
            {
                sequence = unchecked(++localCommandSequence),
                tick = tick,
                move = cachedMove,
                jumpPressed = jumpQueued,
                sprint = sprintHeld,
                aim = player.Motor.aimHeld,
                yaw = cachedYaw,
                pitch = cachedPitch
            };

            jumpQueued = false;
            return input;
        }

        internal void Clear()
        {
            cachedMove = Vector2.zero;
            sprintHeld = false;
            jumpQueued = false;
        }

        internal void HoldStill()
        {
            Clear();
            cachedYaw = player.transform.eulerAngles.y;
        }
    }

    /// <summary>Feeds speed, ground contact and aiming to the character animator.</summary>
    public sealed class MovementAnimation
    {
        // Animator damping never quite reaches zero. A denormalized residual
        // speed makes the Generic 1D additive locomotion blend tree select its
        // empty zero clip with an invalid effective length, which can prevent
        // the upper-body layers from evaluating.
        private const float AnimationStopSpeedThreshold = 0.01f;

        private readonly PlayerMovement player;

        public MovementAnimation(PlayerMovement player) => this.player = player;

        internal void UpdateAnimation()
        {
            UpdateAnimation(Time.deltaTime);
        }

        // Keeping delta time explicit makes the animation handoff deterministic
        // in EditMode tests while preserving the normal runtime call above.
        internal void UpdateAnimation(float deltaTime)
        {
            if (player.characterAnimation == null)
                return;

            player.characterAnimation.SetBool("Grounded", player.Motor.isGrounded);
            player.characterAnimation.SetBool("FreeFall", !player.Motor.isGrounded && player.Motor.verticalVelocity < -2f);
            float animationSpeed = player.Motor.planarSpeed <= AnimationStopSpeedThreshold
                ? 0f
                : player.Motor.planarSpeed;
            if (animationSpeed == 0f)
                player.characterAnimation.SetFloat("Speed", 0f);
            else
                player.characterAnimation.SetFloat(
                    "Speed",
                    animationSpeed,
                    0.1f,
                    Mathf.Max(0f, deltaTime));
            if (player.playerVisibility == null)
                player.playerVisibility = player.GetComponent<PlayerVisibilityController>();
            if (player.playerVisibility != null)
                player.playerVisibility.SetThirdPersonAiming(player.Motor.aimHeld);
            else
                AnimatorParameters.SetBool(player.characterAnimation, "Aiming", player.Motor.aimHeld);
        }
    }

    /// <summary>Draws the body between two ticks and hides small corrections. The simulated position is never touched.</summary>
    public sealed class MovementVisual
    {
        internal Vector3 previousTickPosition;
        internal Vector3 currentTickPosition;
        internal Quaternion previousTickRotation;
        private Vector3 visualRootAuthoredLocalPosition;
        private Quaternion visualRootAuthoredLocalRotation = Quaternion.identity;
        private bool hasCachedVisualRootPose;
        // Offset để smooth visual sau reconcile thay vì snap cứng
        private Vector3 ownerVisualCorrectionOffset;
        internal bool hasTickedOnce;
        internal Vector3 PresentationPosition => player.IsServer && !player.IsOwner && hasTickedOnce
            ? Vector3.Lerp(previousTickPosition, currentTickPosition, player.networkTimer.Alpha) : player.transform.position;
        internal Quaternion PresentationRotation => player.IsServer && !player.IsOwner && hasTickedOnce
            ? Quaternion.Slerp(previousTickRotation, player.transform.rotation, player.networkTimer.Alpha) : player.transform.rotation;

        private readonly PlayerMovement player;

        public MovementVisual(PlayerMovement player) => this.player = player;

        internal void SmoothOwnerVisual()
        {
            if (!player.IsOwner || player.visualRoot == null || !hasTickedOnce)
                return;

            float alpha = Mathf.Clamp01(player.networkTimer.Alpha);

            // Lerp VisualRoot giữa 2 tick positions — PlayerRoot không bị đụng tới
            Vector3 smoothPosition = Vector3.Lerp(
                previousTickPosition,
                currentTickPosition,
                alpha
            );

            // Smooth correction offset về 0 sau reconcile
            // Người chơi thấy correction mượt dần thay vì giật cứng
            if (player.ownerCorrectionSmoothTime > 0f)
            {
                float decay = 1f - Mathf.Exp(-Time.deltaTime / player.ownerCorrectionSmoothTime);
                ownerVisualCorrectionOffset = Vector3.Lerp(
                    ownerVisualCorrectionOffset,
                    Vector3.zero,
                    decay
                );
            }
            else
            {
                ownerVisualCorrectionOffset = Vector3.zero;
            }

            ApplyVisualPose(smoothPosition, player.transform.rotation, ownerVisualCorrectionOffset);
        }

        internal void CacheVisualRootPose()
        {
            if (player.visualRoot == null || hasCachedVisualRootPose)
                return;

            visualRootAuthoredLocalPosition = player.visualRoot.localPosition;
            visualRootAuthoredLocalRotation = player.visualRoot.localRotation;
            hasCachedVisualRootPose = true;
        }

        internal void ApplyVisualPose(
            Vector3 baseWorldPosition,
            Quaternion rootRotation,
            Vector3 correctionOffset)
        {
            if (player.visualRoot == null)
                return;

            CacheVisualRootPose();
            player.visualRoot.SetPositionAndRotation(
                baseWorldPosition
                    + correctionOffset
                    + rootRotation * visualRootAuthoredLocalPosition,
                rootRotation * visualRootAuthoredLocalRotation);
        }

        // Hide a correction by keeping the body where it was drawn, then easing the gap away in SmoothOwnerVisual.
        internal void AddCorrection(Vector3 visualBefore, float error)
        {
            // FIX 4: Thay vì snap visual cứng, tạo offset rồi smooth về 0
            // Người chơi thấy correction mượt thay vì giật mạnh
            if (player.visualRoot != null && error <= player.ownerHardSnapDistance)
            {
                ownerVisualCorrectionOffset += visualBefore - player.transform.position;

                // Cap offset để camera không bay quá xa
                if (ownerVisualCorrectionOffset.magnitude > player.maxVisualCorrectionOffset)
                    ownerVisualCorrectionOffset = ownerVisualCorrectionOffset.normalized * player.maxVisualCorrectionOffset;
            }
            else if (error > player.ownerHardSnapDistance)
            {
                ownerVisualCorrectionOffset = Vector3.zero;
            }
        }

        internal void Reset(Vector3 position)
        {
            hasTickedOnce = false;
            previousTickPosition = position;
            currentTickPosition = position;
            ownerVisualCorrectionOffset = Vector3.zero;
        }
    }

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
