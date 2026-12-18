using UnityEngine;

namespace FPS
{
    [DisallowMultipleComponent]
    public sealed class CampaignChapterRoot : MonoBehaviour
    {
        public CampaignChapter chapter;
        public Transform environment;
        public Transform[] arrivals;
        public BoxCollider preparationArea;
        public BoxCollider boardingArea;
        public LineRenderer preparationOutline, boardingOutline;
        public CampaignDoor entryDoor;
        public CampaignDoor exitDoor;
        public DirectorSpawnAnchor[] anchors;
        public Transform[] recoveryPoints;
        [Tooltip("Floors outside this root that still count as this chapter's floor, such as a connecting road it owns until the interlock commits.")]
        public Transform[] sharedFloors = System.Array.Empty<Transform>();
        public CampaignInteractable[] objectives;
        public float spawnMinimumDistance = 12;
        public float spawnMaximumDistance = 95;
        // A foot on the threshold does not mean that a player's back has cleared the door.
        // Boarding markers are floor volumes, so only shrink their horizontal footprint.
        public bool FullyBoarded(PlayerHealth player)
        {
            if (player == null || !Contains(boardingArea, player.transform.position)) return false;
            var body = player.GetComponent<CharacterController>();
            if (body == null) return false;
            var frame = boardingArea.transform;
            Vector3 local = frame.InverseTransformPoint(body.transform.TransformPoint(body.center)) - boardingArea.center;
            Vector3 half = boardingArea.size * .5f;
            Vector3 scale = body.transform.lossyScale;
            float radius = body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            return (half.x - Mathf.Abs(local.x)) * Mathf.Abs(frame.lossyScale.x) >= radius
                && (half.z - Mathf.Abs(local.z)) * Mathf.Abs(frame.lossyScale.z) >= radius;
        }

        public bool Contains(BoxCollider volume, Vector3 point)
        {
            if (volume == null) return false;
            Vector3 local = volume.transform.InverseTransformPoint(point) - volume.center;
            Vector3 half = volume.size * .5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }
    }
}
