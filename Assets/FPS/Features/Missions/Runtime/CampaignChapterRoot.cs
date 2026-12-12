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
        public CampaignDoor entryDoor;
        public CampaignDoor exitDoor;
        public DirectorSpawnAnchor[] anchors;
        public Transform[] recoveryPoints;
        [Tooltip("Floors outside this root that still count as this chapter's floor, such as a connecting road it owns until the interlock commits.")]
        public Transform[] sharedFloors = System.Array.Empty<Transform>();
        public CampaignInteractable[] objectives;
        public float spawnMinimumDistance = 12;
        public float spawnMaximumDistance = 95;
        public bool Contains(BoxCollider volume, Vector3 point)
        {
            if (volume == null) return false;
            Vector3 local = volume.transform.InverseTransformPoint(point) - volume.center;
            Vector3 half = volume.size * .5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }
    }
}
