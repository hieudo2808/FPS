using UnityEngine;

namespace FPS
{
    public static class NetworkHardeningRuntime
    {
        private static NetworkHardeningConfig current;
        public static NetworkHardeningConfig Current => current != null ? current : (current = ScriptableObject.CreateInstance<NetworkHardeningConfig>());

        public static void Apply(NetworkHardeningConfig config) => current = config;
        public static void Reset() => current = null;
    }

    [CreateAssetMenu(fileName = "NetworkHardeningConfig", menuName = "FPS/Networking/Hardening Config")]
    public sealed class NetworkHardeningConfig : ScriptableObject
    {
        [Header("Session")]
        [SerializeField, Min(1f)] private float operationTimeoutSeconds = 20f;
        [SerializeField, Min(1f)] private float sceneLoadTimeoutSeconds = 45f;
        [SerializeField, Min(1f)] private float reconnectGraceSeconds = 60f;
        [SerializeField, Min(0f)] private float reconnectTransportGraceSeconds = 5f;
        [SerializeField, Min(1)] private int maxPlayers = 4;

        [Header("Input and hit validation")]
        [SerializeField, Range(0.02f, 0.5f)] private float inputSilenceSeconds = 0.1f;
        [SerializeField, Min(0)] private int maxFutureInputTicks = 2;
        [SerializeField, Min(1)] private int maxPastInputTicks = 60;
        [SerializeField, Range(0.05f, 0.5f)] private float maxRewindSeconds = 0.25f;
        [SerializeField, Range(0f, 0.2f)] private float rewindJitterMarginSeconds = 0.03f;

        [Header("Replication thresholds")]
        [SerializeField, Range(0.02f, 0.3f)] private float ownerCorrectionSmoothSeconds = 0.1f;
        [SerializeField, Min(0.5f)] private float ownerHardSnapDistance = 2f;
        [SerializeField, Range(0.001f, 0.5f)] private float enemyPositionThreshold = 0.05f;
        [SerializeField, Range(0.01f, 10f)] private float enemyRotationThresholdDegrees = 1f;

        [Header("Abuse limits")]
        [SerializeField, Min(1)] private int pickupRequestsPerSecond = 10;
        [SerializeField, Min(1)] private int reconnectAttemptsPerWindow = 3;
        [SerializeField, Min(1f)] private float reconnectAttemptWindowSeconds = 10f;

        public float OperationTimeoutSeconds => Mathf.Max(1f, operationTimeoutSeconds);
        public float SceneLoadTimeoutSeconds => Mathf.Max(1f, sceneLoadTimeoutSeconds);
        public float ReconnectGraceSeconds => Mathf.Max(1f, reconnectGraceSeconds);
        public float ReconnectTransportGraceSeconds => Mathf.Max(0f, reconnectTransportGraceSeconds);
        public float ReconnectReservationSeconds => ReconnectGraceSeconds + ReconnectTransportGraceSeconds;
        public int MaxPlayers => Mathf.Max(1, maxPlayers);
        public float InputSilenceSeconds => Mathf.Clamp(inputSilenceSeconds, 0.02f, 0.5f);
        public int MaxFutureInputTicks => Mathf.Max(0, maxFutureInputTicks);
        public int MaxPastInputTicks => Mathf.Max(1, maxPastInputTicks);
        public float MaxRewindSeconds => Mathf.Clamp(maxRewindSeconds, 0.05f, 0.5f);
        public float RewindJitterMarginSeconds => Mathf.Clamp(rewindJitterMarginSeconds, 0f, 0.2f);
        public float OwnerCorrectionSmoothSeconds => Mathf.Clamp(ownerCorrectionSmoothSeconds, 0.02f, 0.3f);
        public float OwnerHardSnapDistance => Mathf.Max(0.5f, ownerHardSnapDistance);
        public float EnemyPositionThreshold => Mathf.Clamp(enemyPositionThreshold, 0.001f, 0.5f);
        public float EnemyRotationThresholdDegrees => Mathf.Clamp(enemyRotationThresholdDegrees, 0.01f, 10f);
        public int PickupRequestsPerSecond => Mathf.Max(1, pickupRequestsPerSecond);
        public int ReconnectAttemptsPerWindow => Mathf.Max(1, reconnectAttemptsPerWindow);
        public float ReconnectAttemptWindowSeconds => Mathf.Max(1f, reconnectAttemptWindowSeconds);
    }
}
