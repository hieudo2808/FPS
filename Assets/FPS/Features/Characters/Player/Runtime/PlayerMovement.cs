using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// The movement component of a player: serialized settings, network messages, the tick loop and the API other
    /// systems use. The steps themselves live in the classes behind the properties below.
    /// On the owner a tick goes OwnerInput, Motor, Prediction; on the server Commands, Motor, AimHistory;
    /// other clients only play back snapshots through Remote.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerMovement : NetworkBehaviour
    {
        [Header("References")]
        [SerializeField] internal CharacterController controller;
        [SerializeField] internal Animator characterAnimation;
        [SerializeField] internal MouseMovement mouseMovement;
        [SerializeField] internal Transform visualRoot;
        [SerializeField] internal Transform groundCheck;
        [SerializeField] internal LayerMask groundMask = Physics.DefaultRaycastLayers;

        [Header("Movement")]
        [SerializeField] internal float speed = 5f;
        [SerializeField] internal float walkMultiplier = 2f;
        [SerializeField] internal float jumpHeight = 0.5f;
        [SerializeField] internal float gravityScale = 1f;

        [Header("Prediction / Reconciliation")]
        [SerializeField] internal float reconciliationThreshold = 0.18f;
        // Thời gian smooth visual correction offset sau reconcile (giấu giật)
        [SerializeField] internal float ownerCorrectionSmoothTime = 0.1f;
        // Cap tối đa của correction offset để tránh camera bay quá xa
        [SerializeField] internal float maxVisualCorrectionOffset = 0.75f;

        [Header("Remote Interpolation")]
        // Số snapshot phải có trước khi bắt đầu interpolate remote player
        [SerializeField] internal int remoteStartBufferSnapshots = 4;
        // Khoảng cách để teleport thay vì lerp (lag spike, respawn)
        [SerializeField] internal float remoteTeleportDistance = 3f;

        [Header("Knockback")]
        [SerializeField] internal float knockbackDecayRate = 8f;

        public const int SimulationHz = NetworkGameplayPolicy.SimulationHz;
        internal const float TICK_DT = 1f / SimulationHz;
        internal const int BUFFER_SIZE = 2048;
        internal const int STATE_SEND_EVERY_N_TICKS = NetworkGameplayPolicy.StateSendEveryNTicks;
        private const float MaxServerKnockbackMagnitude = 20f;

        // State the classes below share.
        internal NetworkTimer networkTimer;
        internal uint transferSerial;
        internal PlayerHealth playerHealth;
        internal WeaponManager weaponManager;
        internal PlayerInfectionController infectionController;
        internal PlayerVisibilityController playerVisibility;
        internal float ownerHardSnapDistance = NetworkGameplayPolicy.OwnerHardSnapDistance;

        private MovementInput ownerInput;
        private MovementMotor motor;
        private OwnerPrediction prediction;
        private ServerCommandQueue commands;
        private ServerAimHistory aimHistory;
        private RemoteMovement remote;
        private MovementVisual visual;
        private MovementAnimation locomotion;
        private ActionTickClock actionClock;

        public MovementInput OwnerInput => ownerInput ??= new MovementInput(this);
        public MovementMotor Motor => motor ??= new MovementMotor(this);
        public OwnerPrediction Prediction => prediction ??= new OwnerPrediction(this);
        public ServerCommandQueue Commands => commands ??= new ServerCommandQueue(this);
        public ServerAimHistory AimHistory => aimHistory ??= new ServerAimHistory(this);
        public RemoteMovement Remote => remote ??= new RemoteMovement(this);
        public MovementVisual Visual => visual ??= new MovementVisual(this);
        public MovementAnimation Locomotion => locomotion ??= new MovementAnimation(this);
        public ActionTickClock ActionClock => actionClock ??= new ActionTickClock(this);

        public Animator CharacterAnimation => characterAnimation;
        public float PlanarSpeed => Motor.planarSpeed;
        public float MaxMoveSpeed => speed;
        public bool IsGrounded => Motor.isGrounded;
        public bool IsSprinting => Motor.IsSprinting;
        public Vector3 ExternalVelocity => Motor.externalVelocity;
        public WeaponStabilityContext StabilityContext => Motor.StabilityContext;
        internal Vector3 PresentationPosition => Visual.PresentationPosition;
        internal Quaternion PresentationRotation => Visual.PresentationRotation;

        private void Awake()
        {
            Motor.groundMask = groundMask;
            Visual.CacheVisualRootPose();
        }

        public override void OnNetworkSpawn()
        {
            Visual.CacheVisualRootPose();
            Commands.serverReplicationStopped = false;
            Visual.hasTickedOnce = false;
            ActionClock.roundTrip = default;
            ActionClock.nextRoundTripProbe = 0;
            networkTimer = new NetworkTimer(TICK_DT)
            {
                CurrentTick = NetworkManager != null && NetworkManager.IsListening
                    ? NetworkManager.ServerTime.Tick
                    : 0
            };
            Commands.lastServerSampleTick = networkTimer.CurrentTick;
            Motor.groundMask = groundMask;
            playerHealth = GetComponent<PlayerHealth>();
            weaponManager = GetComponent<WeaponManager>();
            infectionController = GetComponent<PlayerInfectionController>();
            playerVisibility = GetComponent<PlayerVisibilityController>();
            if (NetworkGameManager.Instance != null)
            {
                NetworkHardeningConfig settings = NetworkGameManager.Instance.Settings;
                ownerCorrectionSmoothTime = settings.OwnerCorrectionSmoothSeconds;
                ownerHardSnapDistance = settings.OwnerHardSnapDistance;
                Commands.maxRepeatedInputTicks = Mathf.Max(1,
                    Mathf.CeilToInt(settings.InputSilenceSeconds * SimulationHz));
            }

            if (IsOwner)
            {
                Prediction.inputBuffer = new PlayerInputPayload[BUFFER_SIZE];
                Prediction.stateBuffer = new PlayerStatePayload[BUFFER_SIZE];

                Visual.previousTickPosition = transform.position;
                Visual.currentTickPosition = transform.position;
            }

            if (IsServer)
                AimHistory.serverAimHistory = new ServerAimHistory.ServerAimSample[BUFFER_SIZE];

            if (IsServer && !IsOwner)
            {
                Commands.pendingInputs = new Dictionary<int, PlayerInputPayload>();
            }

            if (!IsOwner && !IsServer)
            {
                Remote.remoteSnapshots.Reset();
                if (controller != null)
                    controller.enabled = false;
            }
        }

        private void Update()
        {
            if (networkTimer == null)
                return;
            if (IsOwner && !IsServer && IsSpawned)
                ActionClock.SampleRoundTrip();

            if (playerHealth != null && !playerHealth.IsInputReady)
            {
                OwnerInput.Clear();
                Motor.Halt();
                Locomotion.UpdateAnimation();
                return;
            }

            bool alive = playerHealth == null || playerHealth.LifeState == PlayerLifeState.Alive;
            // Downed players still look and aim their sidearm, so their input keeps flowing (movement zeroed below).
            bool downedAiming = playerHealth != null && playerHealth.IsDownedConscious;
            if (!alive && !downedAiming)
            {
                // A body ignores input but keeps ticking, so gravity still brings it to the floor.
                OwnerInput.HoldStill();
                Motor.Halt();
            }
            else if (IsOwner)
            {
                OwnerInput.CaptureFrameInput();
                if (downedAiming)
                    OwnerInput.Clear();
            }

            if (IsOwner && !IsServer && NetworkManager != null && NetworkManager.IsListening)
                Prediction.AlignOwnerClock(NetworkManager.ServerTime.Tick);
            networkTimer.Accumulate(Time.deltaTime);

            while (networkTimer.CanTick())
            {
                networkTimer.ConsumeTick();

                if (IsOwner || IsServer)
                {
                    Visual.previousTickPosition = transform.position;
                    Visual.previousTickRotation = transform.rotation;
                    if (IsOwner) Prediction.ClientOwnerTick();
                    else Commands.ServerTick();
                    Visual.currentTickPosition = transform.position;
                    Visual.hasTickedOnce = true;
                }

                networkTimer.CurrentTick++;
            }

            if (!IsOwner && !IsServer)
                Remote.InterpolateRemote();

            Locomotion.UpdateAnimation();
        }

        private void LateUpdate()
        {
            // Keep the authoritative controller and aim history at the simulation pose.
            if (IsServer && !IsOwner && Visual.hasTickedOnce)
                Visual.ApplyVisualPose(Visual.PresentationPosition, Visual.PresentationRotation, Vector3.zero);
            else
                Visual.SmoothOwnerVisual();
        }

        [ServerRpc(Delivery = RpcDelivery.Unreliable)]
        internal void SendInputServerRpc(PlayerCommandPacket packet, ServerRpcParams rpcParams = default)
        {
            Commands.Receive(packet, rpcParams.Receive.SenderClientId);
        }

        [ClientRpc(Delivery = RpcDelivery.Unreliable)]
        internal void SendStateClientRpc(PlayerStatePayload state)
        {
            if (state.transferSerial != transferSerial)
            {
                // Late observers did not receive earlier scene transfers.
                if (IsOwner || IsServer || !NetworkSequence.IsNewer(state.transferSerial, transferSerial)) return;
                transferSerial = state.transferSerial;
                Remote.remoteSnapshots.Reset();
            }
            if (IsOwner && !IsServer)
            {
                Prediction.Reconcile(state);
                return;
            }

            if (!IsOwner && !IsServer)
            {
                Remote.remoteSnapshots.TryAdd(state);
            }
        }

        // Empty on purpose: the acknowledgement is the measurement.
        [ServerRpc]
        internal void ProbeRoundTripServerRpc() { }

        internal void SetTransferSerial(uint serial) => transferSerial = serial;

        internal void StopServerReplicationForDisconnect() => Commands.StopServerReplicationForDisconnect();

        public void TeleportForRespawn(Vector3 position, Quaternion rotation)
        {
            Commands.Reset();
            Prediction.Reset();
            OwnerInput.Clear();
            networkTimer?.Reset();
            AimHistory.Clear();
            bool controllerWasEnabled = controller != null && controller.enabled;
            if (controller != null)
                controller.enabled = false;

            transform.SetPositionAndRotation(position, rotation);

            if (controller != null)
                controller.enabled = controllerWasEnabled;

            Motor.Reset();
            Visual.Reset(position);
            Remote.remoteSnapshots.Reset();

            Visual.ApplyVisualPose(position, rotation, Vector3.zero);
        }

        public bool TryBuildServerAim(int inputTick, uint inputSequence, out Vector3 origin, out Vector3 direction,
            out bool aim, out WeaponStabilityContext stabilityContext)
            => AimHistory.TryBuildServerAim(inputTick, inputSequence, out origin, out direction, out aim, out stabilityContext);

        public bool TryGetLatestFireReference(out uint inputSequence, out int inputTick)
            => Prediction.TryGetLatestFireReference(out inputSequence, out inputTick);

        public bool TryGetConfirmedFireReference(out uint inputSequence, out int inputTick)
            => Prediction.TryGetConfirmedFireReference(out inputSequence, out inputTick);

        public bool TryGetPredictedFireAim(uint sequence, out Vector3 direction, out bool aimed,
            out WeaponStabilityContext context)
            => Prediction.TryGetPredictedFireAim(sequence, out direction, out aimed, out context);

        public int EstimateActionTick(int sampleTick) => ActionClock.EstimateActionTick(sampleTick);

        public bool TryApplyServerKnockback(Vector3 force)
        {
            bool networked = NetworkManager != null && NetworkManager.IsListening;
            if (networked && !IsServer)
                return false;

            if (!IsFinite(force))
                return false;

            Vector3 clampedForce = Vector3.ClampMagnitude(force, MaxServerKnockbackMagnitude);
            Motor.externalVelocity += clampedForce;

            if (networked && OwnerClientId != NetworkManager.ServerClientId)
                ApplyKnockbackClientRpc(clampedForce, CreateOwnerClientRpcParams());

            return true;
        }

        [ClientRpc]
        private void ApplyKnockbackClientRpc(Vector3 force, ClientRpcParams rpcParams = default)
        {
            if (!IsServer)
                Motor.externalVelocity += force;
        }

        private ClientRpcParams CreateOwnerClientRpcParams()
        {
            return new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new[] { OwnerClientId }
                }
            };
        }

        internal static int PositiveModulo(int value)
        {
            int remainder = value % BUFFER_SIZE;
            return remainder < 0 ? remainder + BUFFER_SIZE : remainder;
        }

        private static bool IsFinite(Vector3 value)
        {
            return float.IsFinite(value.x)
                && float.IsFinite(value.y)
                && float.IsFinite(value.z);
        }
    }

    /// <summary>Measures the round trip and estimates the server tick at which this player acted.</summary>
    public sealed class ActionTickClock
    {
        private const double RoundTripProbeSeconds = 0.5;
        internal RoundTripFilter roundTrip;
        internal double nextRoundTripProbe;

        private readonly PlayerMovement player;

        public ActionTickClock(PlayerMovement player) => this.player = player;

        // NGO buffers ServerTime behind the server and predicts LocalTime ahead.
        // Estimate the action time separately from the input history lookup key.
        public int EstimateActionTick(int sampleTick)
        {
            if (player.NetworkManager == null || !player.NetworkManager.IsListening) return sampleTick;
            // The host's capped movement clock can lag during insertion. Keep sampleTick
            // for the aim lookup only. Host actions happen on the server's current tick.
            if (player.IsServer) return player.NetworkManager.ServerTime.Tick;
            int behind = player.NetworkManager.ServerTime.Tick;
            var config = player.NetworkManager.NetworkConfig;
            ulong rtt = SampleRoundTrip();
            var clock = player.NetworkManager.NetworkTimeSystem;
            int rate = (int)config.TickRate;
            int confirmed = player.TryGetComponent(out WeaponFireHandler handler) ? handler.RecentServerTick(rate) : 0;
            return WeaponFireClock.EstimateRemoteTick(behind, player.NetworkManager.LocalTime.Tick, rtt, rate,
                clock.ServerBufferSec, clock.LocalBufferSec, confirmed);
        }

        // The transport times reliable packets only and movement is unreliable, so nothing refreshes the reading
        // while the opening blocks input. Probe until control is given; from then on every shot is a reading.
        internal ulong SampleRoundTrip()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (player.playerHealth != null && !player.playerHealth.IsInputReady && now >= nextRoundTripProbe)
            {
                nextRoundTripProbe = now + RoundTripProbeSeconds;
                player.ProbeRoundTripServerRpc();
            }
            return roundTrip.Add(player.NetworkManager.NetworkConfig.NetworkTransport?.GetCurrentRtt(
                Unity.Netcode.NetworkManager.ServerClientId) ?? 0);
        }
    }

    /// <summary>Shows another player on a client by interpolating between server snapshots.</summary>
    public sealed class RemoteMovement
    {
        internal readonly RemoteSnapshotBuffer remoteSnapshots = new();

        private readonly PlayerMovement player;

        public RemoteMovement(PlayerMovement player) => this.player = player;

        internal void InterpolateRemote()
        {
            if (!remoteSnapshots.TrySample(Time.deltaTime, player.remoteStartBufferSnapshots, player.remoteTeleportDistance,
                    out var a, out var b, out float t))
                return;

            player.transform.position = Vector3.Lerp(a.position, b.position, t);
            player.transform.rotation = Quaternion.Slerp(
                Quaternion.Euler(0f, a.yaw, 0f),
                Quaternion.Euler(0f, b.yaw, 0f),
                t
            );

            player.Motor.verticalVelocity = Mathf.Lerp(a.verticalVelocity, b.verticalVelocity, t);
            player.Motor.planarSpeed = Mathf.Lerp(a.PlanarSpeed, b.PlanarSpeed, t);
            player.Motor.isGrounded = b.grounded;
            player.Motor.aimHeld = b.aiming;
        }
    }
}
