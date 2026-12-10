using UnityEngine;

namespace FPS
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class OutOfBoundsRecoveryVolume : MonoBehaviour
    {
        [SerializeField] private WorldRecoveryService recoveryService;

        private void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        private void OnTriggerEnter(Collider other) => recoveryService?.TryRecover(other);
    }
}
