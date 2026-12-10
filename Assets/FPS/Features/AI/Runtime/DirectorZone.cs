using UnityEngine;

namespace FPS
{
    public enum DirectorZoneKind : byte
    {
        Playable,
        Safe,
        Cutscene,
        NoSpawn
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class DirectorZone : MonoBehaviour
    {
        [SerializeField] private DirectorZoneKind zoneKind = DirectorZoneKind.Playable;
        [SerializeField] private string zoneId = "Zone";
        [SerializeField] private BoxCollider cachedBounds;

        public DirectorZoneKind ZoneKind => zoneKind;
        public string ZoneId => zoneId;
        public bool AllowsSpawning => zoneKind == DirectorZoneKind.Playable;

        public bool Contains(Vector3 worldPosition)
        {
            if (cachedBounds == null) return false;
            Vector3 local = transform.InverseTransformPoint(worldPosition) - cachedBounds.center;
            Vector3 half = cachedBounds.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x
                && Mathf.Abs(local.y) <= half.y
                && Mathf.Abs(local.z) <= half.z;
        }
    }
}
