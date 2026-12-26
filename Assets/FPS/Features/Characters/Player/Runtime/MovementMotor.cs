using UnityEngine;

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
        internal LayerMask groundMask;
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

            int maskToUse = groundMask.value != 0 ? groundMask.value : LayerMask.GetMask("Ground");
            if (maskToUse == 0)
            {
                maskToUse = 1 << LayerMask.NameToLayer("Default");
            }

            return Physics.CheckSphere(player.groundCheck.position, 0.4f, maskToUse, QueryTriggerInteraction.Ignore);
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
}
