using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace FPS
{
    /// <summary>Clock-sampled visuals only. Campaign/player authority is unchanged.</summary>
    // Hide gameplay renderers after SurvivalPresentation has applied its LateUpdate visibility.
    [DefaultExecutionOrder(31000)]
    [DisallowMultipleComponent]
    public sealed class HelicopterInsertionRappel : MonoBehaviour
    {
        private const float RopeRetractStart = 17.8f, RopeRetractEnd = 19.8f;
        private const float SquadPushInSeconds = .8f;
        private const float CabinExitDuration = .65f;
        private const float CabinRevealTime = CabinExitDuration * .66f;
        private const float LandingSettleDuration = .45f;
        private const float DismountSeconds = 1.35f;
        private const float LandingRopeClearance = .77f;
        private const float ArrivalRopeClearance = .90f;
        private const float RopeGripSurfaceOffset = .05f;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        [Header("Aircraft and flight markers")]
        public GameObject visuals;
        public Transform hover;
        [SerializeField] private Transform aircraftPlacement;
        public GameObject doorModel;
        [SerializeField] private AnimationTrack cabinDoorTrack;
        [Header("Insertion audio")]
        [SerializeField] private SoundEvent rotorLoop, doorOpenSound, doorCloseSound;
        [Header("Two ropes and character templates (never a fixed party)")]
        public Transform[] ropeAnchors = new Transform[2];
        public Transform[] ropes = new Transform[2];
        [Min(.1f)] public float descentSeconds = 1.8f;
        public HelicopterRappellerPose[] rappellers = new HelicopterRappellerPose[4];
        public PlayerCharacterId[] rappellerCharacters = { PlayerCharacterId.Brimstone, PlayerCharacterId.Clove, PlayerCharacterId.Gekko, PlayerCharacterId.Sage };
        public Transform[] arrivals = new Transform[4];
        public Camera shotCamera;
        [SerializeField] private PlayableDirector shotDirector;
        [SerializeField] private CinemachineBrain shotBrain;
        [SerializeField] private CinemachineCamera approachShot, cabinShot, rappelShot, departureShot;
#if UNITY_EDITOR
        private int previewFrame;
#endif
        [Tooltip("Local cabin floor positions, paired with the two sill anchors.")]
        public Vector3[] cabinStarts = { new Vector3(-.8f,.83f,-3.75f), new Vector3(-.8f,.83f,-2.95f) };

        private readonly InsertionAudio audio = new();
        private readonly Dictionary<Renderer, bool> hiddenPlayers = new();
        private bool initialized, presenting;
        private float nextVisibilityScan;
        private readonly List<CampaignInsertionParticipant> participants = new();
        private readonly List<HelicopterRappellerPose> actors = new();
        private readonly Dictionary<Camera, bool> hiddenPlayerCameras = new();
        private Vector3[] localRopeAnchors;
        private Renderer[] floorLeads;
        private HelicopterInsertionRope[] ropeMeshes;
        private HelicopterInsertionRope.Curve[] ropeCurves;
        private Vector3 placementOrigin;
        private TimelineClip doorOpening, doorClosing;

        public float Duration => (float)shotDirector.playableAsset.duration;
        private readonly List<(Renderer renderer, int slot)> interiorSlots = new();
        private MaterialPropertyBlock interiorBlock;
        private Color interiorShade = new(.035f, .04f, .045f, 1f);
        private bool interiorDark;
        private static readonly string[] InteriorMaterials = { "Interior", "Cabin" };
        public IReadOnlyList<HelicopterRappellerPose> Actors => actors;
        /// <summary>The sampled rope line of a lane at a world height, for review tools and tests.</summary>
        public Vector3 RopePointAtHeight(int lane, float height) => ropeCurves[lane].AtHeight(height);
        public CampaignInsertionParticipant Participant(int slot) => participants[slot];

        private void Awake() { Initialize(); StopPresentation(); }
        private void Initialize()
        {
            if (initialized) return;
            placementOrigin = aircraftPlacement.position;
            foreach (var clip in cabinDoorTrack.GetClips())
            {
                if (doorOpening == null || clip.start < doorOpening.start)
                    (doorOpening, doorClosing) = (clip, doorOpening);
                else
                    doorClosing = clip;
            }
            if (doorModel != null && doorModel.transform.Find("InsertionCabinScreen") is { } screen
                && screen.GetComponentInChildren<Renderer>(true) is { sharedMaterial: { } screenMaterial })
                interiorShade = screenMaterial.color;
            // The cabin and cockpit interiors show through the windows during the approach.
            if (visuals != null)
                foreach (var renderer in visuals.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = renderer.sharedMaterials;
                    for (int slot = 0; slot < materials.Length; slot++)
                        if (materials[slot] != null && Array.IndexOf(InteriorMaterials, materials[slot].name) >= 0)
                            interiorSlots.Add((renderer, slot));
                }
            localRopeAnchors = new Vector3[ropeAnchors.Length];
            floorLeads = new Renderer[ropeAnchors.Length];
            ropeMeshes = new HelicopterInsertionRope[ropes.Length];
            ropeCurves = new HelicopterInsertionRope.Curve[ropeAnchors.Length];
            for (int i = 0; i < ropeAnchors.Length; i++)
                if (ropeAnchors[i] != null)
                {
                    localRopeAnchors[i] = transform.InverseTransformPoint(ropeAnchors[i].position);
                    if (i < ropes.Length && ropes[i] != null
                        && ropes[i].GetComponentInChildren<Renderer>(true) is { } ropeRenderer)
                    {
                        var ropeMaterial = ropeRenderer.sharedMaterial;
                        foreach (var renderer in ropeAnchors[i].GetComponentsInChildren<Renderer>(true))
                            if (renderer.sharedMaterial == ropeMaterial) floorLeads[i] = renderer;
                    }
                }
            initialized = true;
        }
        private void OnDisable() => StopPresentation();
        private void OnDestroy()
        {
            ClearCast();
            ReleaseRopeMeshes();
        }
        private void LateUpdate()
        {
            var campaign = CampaignMissionController.Instance;
            bool active = campaign != null && campaign.IsSpawned && campaign.InsertionReady && NetworkMatchStateManager.IsGameplayActive &&
                campaign.State.chapter == CampaignChapter.Factory && campaign.State.phase == CampaignPhase.Insertion;
            if (!active) { if (presenting) StopPresentation(); return; }
            bool changed = participants.Count != campaign.InsertionPartySize;
            for (int i = 0; !changed && i < participants.Count; i++)
                changed = !participants[i].Equals(campaign.InsertionParticipant(i));
            if (changed)
            {
                var roster = new CampaignInsertionParticipant[campaign.InsertionPartySize];
                for (int i = 0; i < roster.Length; i++) roster[i] = campaign.InsertionParticipant(i);
                SetParticipants(roster);
            }
            if (Time.unscaledTime >= nextVisibilityScan)
            {
                nextVisibilityScan = Time.unscaledTime + .25f;
                foreach (var player in campaign.Players)
                {
                    foreach (var r in player.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!hiddenPlayers.ContainsKey(r)) hiddenPlayers.Add(r, r.forceRenderingOff);
                    }
                    // The cinematic camera already renders the world; player cameras would render it again underneath.
                    if (shotCamera == null) continue;
                    foreach (var camera in player.GetComponentsInChildren<Camera>(true))
                    {
                        if (!hiddenPlayerCameras.ContainsKey(camera)) hiddenPlayerCameras.Add(camera, camera.enabled);
                        camera.enabled = false;
                    }
                }
            }
            // Gameplay presenters can restore their renderers or cameras between visibility scans.
            foreach (var renderer in hiddenPlayers.Keys)
                if (renderer != null) renderer.forceRenderingOff = true;
            foreach (var camera in hiddenPlayerCameras.Keys)
                if (camera != null) camera.enabled = false;
            float seconds = (float)(campaign.Now - campaign.PhaseStarted);
            float focusStart = CampaignHUD.Instance?.InsertionSquadFocusSeconds ?? float.PositiveInfinity;
            Evaluate(seconds, focusStart, live: true);
            if (shotCamera != null && shotCamera.isActiveAndEnabled)
                NetworkGameManager.Instance?.NotifyInsertionPresented();
        }

        /// <summary>Consumes the replicated roster; editor preview uses the same path with explicit sample participants.</summary>
        public void SetParticipants(IReadOnlyList<CampaignInsertionParticipant> roster)
        {
            bool rebuild = roster.Count != participants.Count;
            for (int i = 0; !rebuild && i < roster.Count; i++)
                rebuild = roster[i].playerId != participants[i].playerId || roster[i].character != participants[i].character;
            if (rebuild) ClearCast();
            participants.Clear();
            for (int i = 0; i < roster.Count; i++)
            {
                var entry = roster[i];
                participants.Add(entry);
                if (!rebuild) continue;
                int template = Array.IndexOf(rappellerCharacters, entry.character);
                if (template < 0 || template >= rappellers.Length || rappellers[template] == null)
                    throw new InvalidOperationException("Missing insertion visual for " + entry.character);
                var actor = Instantiate(rappellers[template], rappellers[template].transform.parent);
                actor.name = "Insertion_Player_" + entry.playerId + "_" + entry.character;
                actor.gameObject.hideFlags = HideFlags.DontSave;
                actor.gameObject.SetActive(false);
                actors.Add(actor);
            }
            foreach (var template in rappellers) if (template != null) template.gameObject.SetActive(false);
        }

        private void ClearCast()
        {
            foreach (var actor in actors)
                if (actor != null)
                {
                    actor.gameObject.SetActive(false);
                    if (Application.isPlaying) Destroy(actor.gameObject);
                    else DestroyImmediate(actor.gameObject);
                }
            actors.Clear(); participants.Clear();
        }

        /// <summary>Deterministic sampling also used by the editor review; no NetworkObject is moved.</summary>
        public void Evaluate(float seconds, float squadFocusStart = float.PositiveInfinity) =>
            Evaluate(seconds, squadFocusStart, live: false);

        private void Evaluate(float seconds, float squadFocusStart, bool live)
        {
            Initialize();
            presenting = true;
            float durationSeconds = Duration;
            float t = Mathf.Clamp(seconds, 0, durationSeconds);
            // A client can reach the scheduled cut before the new phase is replicated.
            bool visible = live || t < durationSeconds;
            Vector3 center = Vector3.zero;
            foreach (var arrival in arrivals) center += arrival.position / arrivals.Length;
            int lanes = Mathf.Min(2, participants.Count);
            float duration = Mathf.Max(.1f, descentSeconds);
            Vector3 towardRope = Vector3.ProjectOnPlane(hover.rotation * Vector3.right, Vector3.up).normalized;
            Vector3 flightOffset = AircraftOffset(center, lanes, towardRope);
            aircraftPlacement.position = placementOrigin + flightOffset;
            visuals.SetActive(visible);
            SampleTimeline(t);
            SetInteriorDark(visible && t < (float)doorClosing.end);
            for (int lane = 0; lane < ropes.Length; lane++)
            {
                if (ropes[lane] == null || ropeAnchors[lane] == null) continue;
                bool occupied = false;
                float load = 0f;
                for (int slot = lane; slot < participants.Count; slot += 2)
                {
                    if (!participants[slot].connected) continue;
                    occupied = true;
                    float elapsed = t - DescentStart(slot);
                    float takingWeight = Smooth((elapsed - .3f) / .35f);
                    float releasingWeight = Smooth((elapsed - CabinExitDuration - duration) / LandingSettleDuration);
                    load = Mathf.Max(load, takingWeight * (1f - releasingWeight));
                }
                bool exposed = visible && occupied && t >= 7f && t < durationSeconds;
                ropes[lane].gameObject.SetActive(exposed && t < RopeRetractEnd);
                ropeAnchors[lane].gameObject.SetActive(exposed);
                if (floorLeads[lane] != null) floorLeads[lane].enabled = t < RopeRetractEnd;
                if (!exposed || t >= RopeRetractEnd) continue;
                Vector3 top = ropeAnchors[lane].position;
                // The rope hangs straight down; operators walk from under it to their markers.
                Vector3 bottom = new Vector3(top.x, participants[lane].arrival.y - .11f, top.z);
                // Reel in before the cabin door closes at 20 seconds; keep the bend on the sill.
                float amount = Smooth((t-7f)/1.1f) * (1-Smooth((t-RopeRetractStart)/(RopeRetractEnd-RopeRetractStart)));
                Vector3 end = Vector3.Lerp(top, bottom, amount);
                ropes[lane].SetPositionAndRotation(top, Quaternion.FromToRotation(Vector3.down,bottom-top));
                ropes[lane].localScale = new Vector3(1, Mathf.Max(.001f, Vector3.Distance(top, end)), 1);
                float swayTime = t + lane * .6f;
                ropeCurves[lane] = new HelicopterInsertionRope.Curve(top, end, hover.rotation, swayTime, amount, load);
                ropeMeshes[lane] ??= new HelicopterInsertionRope(ropes[lane]);
                ropeMeshes[lane].Apply(ropeCurves[lane]);
            }
            for (int i=0;i<actors.Count;i++)
            {
                var actor = actors[i];
                var participant = participants[i];
                if (!participant.connected) { actor.gameObject.SetActive(false); continue; }
                int lane = i%2;
                float elapsed = t - DescentStart(i);
                actor.gameObject.SetActive(visible && elapsed >= CabinRevealTime && t < durationSeconds);
                if (elapsed < 0) continue;
                Vector3 top = ropeAnchors[lane].position;
                // Arrival transforms include the player capsule's 15 cm spawn lift.
                // Cosmetic feet should rest on the actual courtyard surface.
                Vector3 groundArrival = participant.arrival - Vector3.up * .15f;
                // Both the landing and the walk to the marker stay on the cabin's outboard side.
                Vector3 hang = top - Vector3.up * 1.95f - towardRope * HelicopterRappellerPose.RopeClearance;
                Vector3 landing = new Vector3(top.x, groundArrival.y, top.z) - towardRope * LandingRopeClearance;
                float touchdown = CabinExitDuration + duration;
                float descentProgress = Mathf.Clamp01((elapsed-CabinExitDuration)/duration);
                float exitProgress = Smooth(elapsed / CabinExitDuration);
                float dismount = Mathf.Clamp01((elapsed - touchdown - LandingSettleDuration) / DismountSeconds);
                if (elapsed < CabinExitDuration)
                    actor.transform.position = Vector3.Lerp(transform.TransformPoint(cabinStarts[lane]), hang, exitProgress);
                else if (elapsed < touchdown)
                    actor.transform.position = Vector3.Lerp(hang, landing, Smooth(descentProgress));
                else actor.transform.position = Vector3.Lerp(landing, groundArrival, Smooth(dismount));
                float landed = Smooth((elapsed-touchdown)/LandingSettleDuration);
                float hanging = 1f - landed;
                float descentSpeed = 4f * descentProgress * (1f - descentProgress);
                float leanWeight = exitProgress * hanging;
                float pitch = (-7f - 9f * descentSpeed + 2f * Mathf.Sin(t * 5.1f + lane)) * leanWeight;
                float roll = ((lane == 0 ? -4f : 4f) + 4f * Mathf.Sin(t * 4.3f + lane)) * leanWeight;
                var facing = Quaternion.Slerp(hover.rotation * Quaternion.Euler(0, 90, 0), participant.rotation, landed);
                actor.transform.rotation = facing * Quaternion.Euler(pitch, 0f, roll);
                actor.Pose(hanging, elapsed, touchdown, dismount);
                // Release before the feet plant, so rope sway cannot drag the grounded cast sideways.
                float gripWeight = exitProgress * (1f - Smooth((descentProgress - .85f) / .15f));
                if (gripWeight > 0f && lane < ropes.Length && ropes[lane] != null && actor.pelvis != null)
                {
                    // Keep the rope in front of the chest through lean and sway, then put both hands on it.
                    Vector3 forward = Vector3.ProjectOnPlane(actor.transform.forward, Vector3.up).normalized;
                    Vector3 chest = actor.pelvis.position + Vector3.up * HelicopterRappellerPose.RopeLowerGrip
                        + forward * HelicopterRappellerPose.RopeClearance;
                    Vector3 ropeAtChest = ropeCurves[lane].AtHeight(chest.y);
                    actor.transform.position += Vector3.ProjectOnPlane(ropeAtChest - chest, Vector3.up) * gripWeight;
                    // The cabin exit blend starts inside the door. Keep the torso on the grip side of the cable.
                    float separation = Vector3.Dot(ropeAtChest - actor.pelvis.position, towardRope);
                    actor.transform.position -= towardRope * Mathf.Max(0f, HelicopterRappellerPose.RopeClearance - separation);
                    float pelvisHeight = actor.pelvis.position.y;
                    Vector3 gripSurface = -towardRope * RopeGripSurfaceOffset;
                    actor.GripRope(ropeCurves[lane].AtHeight(pelvisHeight + HelicopterRappellerPose.RopeUpperGrip) + gripSurface,
                        ropeCurves[lane].AtHeight(pelvisHeight + HelicopterRappellerPose.RopeLowerGrip) + gripSurface, gripWeight);
                }
            }
            EvaluateShots(t, center, flightOffset, duration, squadFocusStart, visible);
            if (live)
                audio.Sample(t, (float)doorOpening.start, (float)doorClosing.start, shotCamera, transform,
                    doorModel, rotorLoop, doorOpenSound, doorCloseSound);
        }

        private Vector3 AircraftOffset(Vector3 center, int lanes, Vector3 towardRope)
        {
            if (lanes == 0) return Vector3.zero;

            Vector3 drop = Vector3.zero;
            float nearestRope = float.PositiveInfinity;
            for (int lane = 0; lane < lanes; lane++)
            {
                Vector3 anchor = hover.position + hover.rotation * localRopeAnchors[lane];
                drop += anchor / lanes;
                nearestRope = Mathf.Min(nearestRope, Vector3.Dot(anchor, towardRope));
            }
            Vector3 offset = Vector3.ProjectOnPlane(center - drop, Vector3.up);
            nearestRope += Vector3.Dot(offset, towardRope);

            // Include every reserved slot so a disconnect cannot move the aircraft or its ropes mid-shot.
            float lastMarker = float.NegativeInfinity;
            foreach (var participant in participants)
                lastMarker = Mathf.Max(lastMarker, Vector3.Dot(participant.arrival, towardRope));
            return offset + towardRope * Mathf.Max(0f, lastMarker + ArrivalRopeClearance - nearestRope);
        }

        private void EvaluateShots(float time, Vector3 center, Vector3 flightOffset, float descentDuration, float squadFocusStart, bool visible)
        {
            if (shotDirector == null || shotBrain == null || shotCamera == null) return;
            shotBrain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;

            SetShotOrigins(approachShot, transform.position, transform.position);
            SetShotOrigins(cabinShot, hover.position + flightOffset, ropeAnchors[0].position);

            float upperRopeFraming = 0f;
            if (participants.Count > 2)
            {
                float lastDescent = DescentStart(participants.Count - 1) + CabinExitDuration;
                upperRopeFraming = Smooth((time - DescentStart(2) + CabinExitDuration) / CabinExitDuration)
                    * (1f - Smooth((time - lastDescent) / descentDuration));
            }
            bool bothRopes = participants.Count == 4;
            float targetHeight = 4f * (1f - Smooth((time - 10.4f) / 6f))
                + (bothRopes ? 1.6f : 1.2f) * upperRopeFraming;
            Vector3 wideOrigin = center + (bothRopes ? new Vector3(-.7f, 0f, -1f) * upperRopeFraming : Vector3.zero);
            SetShotOrigins(rappelShot, wideOrigin, center + Vector3.up * targetHeight);

            // The radio cue can precede the first rider's touchdown.
            float focusStart = Mathf.Max(squadFocusStart, DescentStart(0) + CabinExitDuration + descentDuration);
            float pushIn = Smooth((time - focusStart) / SquadPushInSeconds);
            float pullBack = Smooth((time - RopeRetractStart) / (RopeRetractEnd - RopeRetractStart));
            float focusWeight = Mathf.Lerp(.25f, .12f, upperRopeFraming) * pushIn * (1f - pullBack);
            rappelShot.transform.parent.position += (rappelShot.LookAt.position - rappelShot.transform.position) * focusWeight;

            SetShotOrigins(departureShot, center,
                Vector3.Lerp(center, transform.position, Smooth((time - 21.2f) / 2f)));

#if UNITY_EDITOR
            if (!Application.isPlaying) shotBrain.ManualUpdate(++previewFrame, -1f);
            else
#endif
                shotBrain.ManualUpdate();
            shotCamera.enabled = visible;
        }

        private static void SetShotOrigins(CinemachineCamera shot, Vector3 cameraOrigin, Vector3 aimOrigin)
        {
            shot.transform.parent.position = cameraOrigin;
            shot.LookAt.parent.position = aimOrigin;
        }

        private void SampleTimeline(float time)
        {
            if (!shotDirector.playableGraph.IsValid()) shotDirector.Play();
            // Keep the last clip selected when a peer reaches the end before receiving Exploring.
            shotDirector.time = Math.Min(time, shotDirector.duration - .0001d);
            shotDirector.Evaluate();
        }

        private static float DescentStart(int slot) => 8.2f + (slot % 2) * .7f + (slot / 2) * 4.6f;
        private static float Smooth(float t) => Mathf.SmoothStep(0,1,Mathf.Clamp01(t));
        public void StopPresentation()
        {
            audio.Stop();
            if (shotDirector != null) shotDirector.Stop();
#if UNITY_EDITOR
            if (!Application.isPlaying && shotBrain != null) shotBrain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
#endif
            if (visuals != null) visuals.SetActive(false);
            if (shotCamera != null) shotCamera.enabled=false;
            SetInteriorDark(false);
            foreach(var actor in rappellers) if(actor!=null) actor.gameObject.SetActive(false);
            ClearCast();
            ReleaseRopeMeshes();
            foreach(var rope in ropes) if(rope!=null) rope.gameObject.SetActive(false);
            if(floorLeads!=null)foreach(var lead in floorLeads)if(lead!=null)lead.enabled=true;
            foreach(var anchor in ropeAnchors) if(anchor!=null) anchor.gameObject.SetActive(false);
            foreach(var pair in hiddenPlayers) if(pair.Key!=null) pair.Key.forceRenderingOff=pair.Value;
            hiddenPlayers.Clear();
            foreach (var pair in hiddenPlayerCameras) if (pair.Key != null) pair.Key.enabled = pair.Value;
            hiddenPlayerCameras.Clear();
            presenting=false;
        }

        private void SetInteriorDark(bool dark)
        {
            if (dark == interiorDark) return;
            interiorDark = dark;
            interiorBlock ??= new MaterialPropertyBlock();
            foreach (var (renderer, slot) in interiorSlots)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(interiorBlock, slot);
                if (dark) interiorBlock.SetColor(ColorId, interiorShade);
                else interiorBlock.Clear();
                renderer.SetPropertyBlock(interiorBlock, slot);
            }
        }

        private void ReleaseRopeMeshes()
        {
            if (ropeMeshes == null) return;
            foreach (var ropeMesh in ropeMeshes) ropeMesh?.Release();
            Array.Clear(ropeMeshes, 0, ropeMeshes.Length);
        }
    }
}
