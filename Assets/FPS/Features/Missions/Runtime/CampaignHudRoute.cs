using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FPS
{
    /// <summary>Finds the walking route to a target on the NavMesh, and the spot on the floor where it should end.</summary>
    public sealed class CampaignHudRoute
    {
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private const float CornerHeight = .6f;

        private NavMeshPath guidancePath;

        internal bool TryGuidancePath(Vector3 feet, Vector3 to, Component target, out Vector3[] corners)
        {
            corners = Array.Empty<Vector3>();
            guidancePath ??= new NavMeshPath();
            if (!TrySampleFeet(feet, out var start) && !TryNearbyStart(feet, out start)
                || !TryGuidanceEnd(to, target, out var end)
                || !NavMesh.CalculatePath(start.position, end, NavMesh.AllAreas, guidancePath)
                || guidancePath.status == NavMeshPathStatus.PathInvalid
                || guidancePath.status == NavMeshPathStatus.PathPartial && !PartialPathLeadsThere(guidancePath.corners, end)) return false;
            corners = guidancePath.corners;
            return corners.Length != 0;
        }

        private const float PartialGoalReach = 2.5f, PartialDoorReach = 2f;

        // A route may stop short of its end: beside a target that stands on its own patch of NavMesh (a crate top, a shelf),
        // or at a closed door the squad opens by hand. Both still lead the player to the right place. A progression gate does not count.
        private bool PartialPathLeadsThere(Vector3[] corners, Vector3 end)
        {
            if (corners.Length == 0) return false;
            Vector3 last = corners[corners.Length - 1];
            if (Mathf.Abs(last.y - end.y) <= CornerHeight && new Vector2(last.x - end.x, last.z - end.z).magnitude <= PartialGoalReach) return true;
            foreach (var door in Campaign != null ? Campaign.doors ?? Array.Empty<CampaignDoor>() : Array.Empty<CampaignDoor>())
                if (door != null && door.rule == CampaignDoorRule.Manual && door.navigationBlocker != null && door.navigationBlocker.isActiveAndEnabled
                    && Vector3.Distance(door.navigationBlocker.transform.TransformPoint(door.navigationBlocker.center), last) <= PartialDoorReach + door.navigationBlocker.size.magnitude * .5f)
                    return true;
            return false;
        }

        private const float NearbyStartReach = 4.5f, StepOffHeight = 2f;

        // A lift car or a prop top carries no NavMesh; the route then starts where the player steps off it.
        private static bool TryNearbyStart(Vector3 feet, out NavMeshHit start)
            => NavMesh.SamplePosition(feet, out start, NearbyStartReach, NavMesh.AllAreas) && start.position.y - feet.y <= CornerHeight && feet.y - start.position.y <= StepOffHeight;

        private static readonly float[] StandRings = { 1f, 1.6f, 2.2f };

        private const int StandSpokes = 12;

        /// <summary>Where the route ends: on the floor of an area, or a standing spot on the same storey that sees the interaction point.</summary>
        internal static bool TryGuidanceEnd(Vector3 to, Component target, out Vector3 end)
        {
            end = default;
            if (target is Collider area)
            {
                // An area is reached on the floor its box stands on, wherever the box starts relative to that floor.
                // A lift car or a cage may carry no NavMesh of its own; the route then ends at its threshold.
                var bounds = area.bounds;
                Vector3 floorCentre = new(bounds.center.x, bounds.min.y + .1f, bounds.center.z);
                float threshold = Mathf.Max(bounds.extents.x, bounds.extents.z) + 2f;
                if ((!NavMesh.SamplePosition(floorCentre, out var floor, 1.5f, NavMesh.AllAreas) || !OnAreaFloor(floor.position, bounds, .5f))
                    && (!NavMesh.SamplePosition(floorCentre, out floor, threshold, NavMesh.AllAreas) || !OnAreaFloor(floor.position, bounds, 2f)))
                    return false;
                end = floor.position;
                return true;
            }
            if (NavMesh.SamplePosition(to, out var near, 2f, NavMesh.AllAreas) && SeesFrom(near.position, to, target))
            {
                end = near.position;
                return true;
            }
            // The nearest NavMesh point can lie behind the wall the point is mounted on; try standing spots around it,
            // probed at floor height (an eye-level point can sit higher above the floor than the sample reaches).
            Vector3 ground = to + Vector3.down * 1.2f;
            foreach (float radius in StandRings)
                for (int spoke = 0; spoke < StandSpokes; spoke++)
                {
                    Vector3 probe = ground + Quaternion.Euler(0f, spoke * 360f / StandSpokes, 0f) * Vector3.forward * radius;
                    if (!NavMesh.SamplePosition(probe, out var stand, 1f, NavMesh.AllAreas) || !SeesFrom(stand.position, to, target)) continue;
                    end = stand.position;
                    return true;
                }
            return false;
        }

        private static bool OnAreaFloor(Vector3 point, Bounds bounds, float margin)
            => Mathf.Abs(point.x - bounds.center.x) <= bounds.extents.x + margin && Mathf.Abs(point.z - bounds.center.z) <= bounds.extents.z + margin
                && point.y >= bounds.min.y - 1f && point.y <= bounds.min.y + 1.5f;

        // An interaction point may be above the floor. The stand point must not move up to a different storey.
        // A body set into a wall is seen by its nearest face, as the server's reach rule allows.
        private static bool SeesFrom(Vector3 floor, Vector3 to, Component target)
        {
            if (floor.y > to.y + .3f || to.y - floor.y > 2f) return false;
            Vector3 eye = floor + Vector3.up * 1.55f;
            return TargetVisible(eye, to, target)
                || target is CampaignInteractable { interactionBody: not null } item && TargetVisible(eye, item.interactionBody.ClosestPointOnBounds(eye), target);
        }

        private static bool TargetVisible(Vector3 from, Vector3 to, Component target)
        {
            if (!Physics.Linecast(from, to, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            return target is CampaignInteractable item ? item.OwnsCollider(hit.collider)
                : target is NetworkObject && hit.collider.transform.IsChildOf(target.transform);
        }

        internal static bool TrySampleFeet(Vector3 feet, out NavMeshHit start)
            => NavMesh.SamplePosition(feet, out start, .8f, NavMesh.AllAreas) && Mathf.Abs(start.position.y - feet.y) <= CornerHeight;

        internal static Vector3 PlayerFeet(PlayerHealth owner)
        {
            var controller = owner.GetComponent<CharacterController>();
            if (controller == null || !controller.enabled) return owner.transform.position;
            var bounds = controller.bounds;
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        internal static int AdvanceCorner(Vector3[] corners, int index, Vector3 feet, Vector3 navPosition)
        {
            while (index < corners.Length - 1 && NearCorner(feet, corners[index])
                && !NavMesh.Raycast(navPosition, corners[index + 1], out _, NavMesh.AllAreas)) index++;
            return index;
        }

        internal static bool NearCorner(Vector3 feet, Vector3 corner)
        {
            Vector3 delta = corner - feet;
            return Mathf.Abs(delta.y) <= CornerHeight && delta.x * delta.x + delta.z * delta.z <= 1f;
        }

        internal static float RouteLength(Vector3 from, Vector3[] corners, int first)
        {
            float length = 0;
            for (int i = first; i < corners.Length; i++)
            {
                length += Vector3.Distance(from, corners[i]);
                from = corners[i];
            }
            return length;
        }
    }
}
