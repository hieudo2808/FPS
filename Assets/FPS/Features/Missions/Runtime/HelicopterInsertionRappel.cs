using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    /// <summary>Clock-sampled visuals only. Campaign/player authority is unchanged.</summary>
    // Hide gameplay renderers after SurvivalPresentation has applied its LateUpdate visibility.
    [DefaultExecutionOrder(31000)]
    [DisallowMultipleComponent]
    public sealed class HelicopterInsertionRappel : MonoBehaviour
    {
        public const float AuthoredDuration = 28f;
        private const float ApproachSeconds = 5.5f;
        private const float RopeDropStart = 7f;
        private const float FirstExit = 8.2f;
        private const float CabinExitSeconds = .65f;
        private const float ReleaseSeconds = .22f;
        private const float DismountSeconds = 1.35f;
        private const float ReelSeconds = 2f;
        private const float DepartureShotSeconds = 2.25f;
        private const float DepartureMarkerTravelSeconds = 4.5f;
        private const float SpawnLift = .15f;

        private readonly struct RappelSchedule
        {
            public readonly float descent;
            public readonly float reelStart;
            public float DepartureStart => reelStart + ReelSeconds;
            public float CameraHandoff => DepartureStart + DepartureShotSeconds;
            public float Touchdown => CabinExitSeconds + descent;

            public RappelSchedule(int count, float descentSeconds)
            {
                descent = Mathf.Max(.1f, descentSeconds);
                reelStart = ExitStart(Mathf.Max(0, count - 1)) + CabinExitSeconds + descent;
            }

            public static float ExitStart(int slot) => FirstExit + (slot % 2) * .7f + (slot / 2) * 4.6f;
        }
        [Header("Aircraft and flight markers")]
        public GameObject visuals;
        public Transform approach, hover, departure, mainRotor, tailRotor;
        public GameObject doorModel;
        public AnimationClip doorOpen, doorClose;
        [Header("Insertion audio")]
        [SerializeField] private SoundEvent rotorLoop, doorOpenSound, doorCloseSound;
        [Header("Two ropes and character templates (never a fixed party)")]
        public Transform[] ropeAnchors = new Transform[2];
        public Transform[] floorAttachments = new Transform[2];
        public Transform[] ropes = new Transform[2];
        [Min(.1f)] public float descentSeconds = 1.8f;
        public HelicopterRappellerPose[] rappellers = new HelicopterRappellerPose[4];
        public PlayerCharacterId[] rappellerCharacters = { PlayerCharacterId.Brimstone, PlayerCharacterId.Clove, PlayerCharacterId.Gekko, PlayerCharacterId.Sage };
        public Transform[] arrivals = new Transform[4];
        public Camera shotCamera;
        [Tooltip("Local cabin floor positions, paired with the two sill anchors.")]
        public Vector3[] cabinStarts = { new Vector3(-.8f,.83f,-3.75f), new Vector3(-.8f,.83f,-2.95f) };

        private readonly InsertionAudio audio = new();
        private readonly Dictionary<Renderer, bool> hiddenPlayers = new();
        private Quaternion mainRest, tailRest;
        private Vector3 mainAxis, tailAxis;
        private bool initialized, presenting;
        private float nextVisibilityScan;
        private readonly List<CampaignInsertionParticipant> participants = new();
        private readonly List<HelicopterRappellerPose> actors = new();
        private readonly Dictionary<Camera, bool> hiddenPlayerCameras = new();
        private Vector3[] localRopeAnchors;
        private Renderer[] floorLeads;
        public IReadOnlyList<HelicopterRappellerPose> Actors => actors;
        public CampaignInsertionParticipant Participant(int slot) => participants[slot];

        private void Awake() { Initialize(); StopPresentation(); }
        private void Initialize()
        {
            if (initialized) return;
            // Non-Legacy clips need an Animator when sampled in a standalone player; it is authored on doorModel.
            if (Application.isPlaying && doorModel != null && doorModel.GetComponent<Animator>() == null)
                Debug.LogError("[HelicopterInsertionRappel] doorModel needs an authored Animator for its door clips.", doorModel);
            localRopeAnchors = new Vector3[ropeAnchors.Length];
            floorLeads = new Renderer[ropeAnchors.Length];
            for (int i = 0; i < ropeAnchors.Length; i++)
                if (ropeAnchors[i] != null)
                {
                    localRopeAnchors[i] = transform.InverseTransformPoint(ropeAnchors[i].position);
                    if (i < ropes.Length && ropes[i] != null && ropes[i].GetComponentInChildren<Renderer>(true) is Renderer ropeRenderer)
                    {
                        var ropeMaterial = ropeRenderer.sharedMaterial;
                        foreach (var renderer in ropeAnchors[i].GetComponentsInChildren<Renderer>(true))
                            if (renderer.sharedMaterial == ropeMaterial) floorLeads[i] = renderer;
                    }
                }
            if (mainRotor != null)
            {
                mainRest = mainRotor.localRotation;
                mainAxis = mainRotor.parent.InverseTransformDirection(transform.up);
            }
            if (tailRotor != null)
            {
                tailRest = tailRotor.localRotation;
                tailAxis = tailRotor.parent.InverseTransformDirection(transform.right);
            }
            initialized = true;
        }
        private void OnDisable() => StopPresentation();
        private void OnDestroy() => ClearCast();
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
            Evaluate(seconds * AuthoredDuration / Mathf.Max(.01f, campaign.settings.insertionSeconds), live: true);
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

        public float DurationForParty(int count, float configuredSeconds) =>
            new RappelSchedule(count, descentSeconds).CameraHandoff * Mathf.Max(.01f, configuredSeconds) / AuthoredDuration;

        /// <summary>Samples the presentation in authored seconds without moving any NetworkObject.</summary>
        public void Evaluate(float seconds) => Evaluate(seconds, live: false);

        private void Evaluate(float seconds, bool live)
        {
            Initialize();
            presenting = true;
            if (visuals == null || approach == null || hover == null || departure == null) return;
            var schedule = new RappelSchedule(participants.Count, descentSeconds);
            float t = Mathf.Max(0f, seconds);
            // A client can reach the scheduled cut before the new phase is replicated.
            bool visible = live || t < schedule.CameraHandoff;
            Vector3 center = Vector3.zero;
            foreach (var arrival in arrivals) center += arrival.position / arrivals.Length;
            int lanes = Mathf.Min(ropeAnchors.Length, Mathf.Min(2, participants.Count));
            Vector3 dropCenter = Vector3.zero;
            for (int lane = 0; lane < lanes; lane++) dropCenter += HoverAnchor(lane) / lanes;
            Vector3 flightOffset = lanes > 0 ? Vector3.ProjectOnPlane(center - dropCenter, Vector3.up) : Vector3.zero;

            visuals.SetActive(visible);
            SampleFlight(t, schedule.DepartureStart, flightOffset);
            if (mainRotor != null) mainRotor.localRotation = Quaternion.AngleAxis(t * 1440f, mainAxis) * mainRest;
            if (tailRotor != null) tailRotor.localRotation = Quaternion.AngleAxis(t * 2280f, tailAxis) * tailRest;
            if (doorModel != null && doorOpen != null && doorClose != null)
            {
                if (t < schedule.DepartureStart)
                    doorOpen.SampleAnimation(doorModel, Mathf.Clamp(t - ApproachSeconds, 0, doorOpen.length));
                else
                    doorClose.SampleAnimation(doorModel, Mathf.Min(t - schedule.DepartureStart, doorClose.length));
            }
            for (int lane = 0; lane < ropes.Length; lane++)
                SampleRope(lane, t, visible, schedule);
            for (int slot = 0; slot < actors.Count; slot++)
                SampleRider(slot, t, visible, schedule, flightOffset);
            SampleCamera(t, visible, schedule, center, flightOffset);
            if (live)
                audio.Sample(t, ApproachSeconds, schedule.DepartureStart, shotCamera, transform,
                    doorModel, rotorLoop, doorOpenSound, doorCloseSound);
        }

        private Vector3 HoverAnchor(int lane) =>
            hover.position + hover.rotation * Vector3.Scale(localRopeAnchors[lane], transform.lossyScale);

        private void SampleFlight(float t, float departureStart, Vector3 flightOffset)
        {
            if (t < ApproachSeconds)
            {
                float progress = Smooth(t / ApproachSeconds);
                transform.SetPositionAndRotation(Vector3.Lerp(approach.position, hover.position, progress) + flightOffset,
                    Quaternion.Slerp(approach.rotation, hover.rotation, progress));
                return;
            }
            Vector3 position = hover.position + flightOffset;
            position += Vector3.up * (Mathf.Sin(Mathf.Min(t, departureStart) * 2.2f) * .035f);
            if (t >= departureStart)
                position += (departure.position - hover.position) * ((t - departureStart) / DepartureMarkerTravelSeconds);
            transform.SetPositionAndRotation(position, hover.rotation);
        }

        private void SampleRope(int lane, float t, bool visible, RappelSchedule schedule)
        {
            if (lane >= ropeAnchors.Length || ropes[lane] == null || ropeAnchors[lane] == null) return;
            bool occupied = false;
            for (int slot = lane; slot < participants.Count; slot += 2) occupied |= participants[slot].connected;
            bool exposed = visible && occupied && t >= RopeDropStart && t < schedule.DepartureStart;
            ropes[lane].gameObject.SetActive(exposed);
            ropeAnchors[lane].gameObject.SetActive(exposed);
            if (floorLeads[lane] != null) floorLeads[lane].enabled = exposed;
            if (!exposed) return;

            Vector3 top = ropeAnchors[lane].position;
            float bottom = participants[lane].arrival.y - SpawnLift + .04f;
            float deployed = Smooth((t - RopeDropStart) / 1.1f);
            float remaining = 1 - Smooth((t - schedule.reelStart) / ReelSeconds);
            ropes[lane].SetPositionAndRotation(top, Quaternion.identity);
            ropes[lane].localScale = new Vector3(1, Mathf.Max(0f, top.y - bottom) * deployed * remaining, 1);
        }

        private void SampleRider(int slot, float t, bool visible, RappelSchedule schedule, Vector3 flightOffset)
        {
            var actor = actors[slot];
            var participant = participants[slot];
            float elapsed = t - RappelSchedule.ExitStart(slot);
            bool shown = visible && participant.connected && elapsed >= 0f;
            actor.gameObject.SetActive(shown);
            if (!shown) return;

            int lane = slot % 2;
            Vector3 ropeTop = ropeAnchors[lane].position;
            Vector3 hang = ropeTop - Vector3.up * 1.95f;
            Vector3 groundArrival = participant.arrival - Vector3.up * SpawnLift;
            Vector3 landing = HoverAnchor(lane) + flightOffset;
            landing.y = groundArrival.y;
            float groundedTime = t - (RappelSchedule.ExitStart(slot) + schedule.Touchdown);
            float release = Smooth(groundedTime / ReleaseSeconds);
            float dismount = Mathf.Clamp01((groundedTime - ReleaseSeconds) / DismountSeconds);

            Vector3 position;
            if (elapsed < CabinExitSeconds)
                position = Vector3.Lerp(transform.TransformPoint(cabinStarts[lane]), hang, Smooth(elapsed / CabinExitSeconds));
            else if (groundedTime < 0f)
                position = Vector3.Lerp(hang, landing, Smooth((elapsed - CabinExitSeconds) / schedule.descent));
            else
                position = Vector3.Lerp(landing, groundArrival, Smooth(dismount));

            var hangingRotation = hover.rotation * Quaternion.Euler(0f, 90f, 0f);
            actor.transform.SetPositionAndRotation(position, Quaternion.Slerp(hangingRotation, participant.rotation, release));
            actor.SamplePose(1 - release, groundedTime);
            if (release < 1f && actor.leftHand != null && actor.rightHand != null)
            {
                Vector3 grip = (actor.leftHand.position + actor.rightHand.position) * .5f;
                Vector3 target = Vector3.Lerp(position, landing, Smooth(elapsed / CabinExitSeconds));
                actor.transform.position -= Vector3.ProjectOnPlane(grip - target, Vector3.up) * (1 - release);
            }
            if (dismount > 0f && dismount < 1f)
                actor.StepToArrival(landing, groundArrival, dismount);
        }

        private void SampleCamera(float t, bool visible, RappelSchedule schedule, Vector3 center, Vector3 flightOffset)
        {
            if (shotCamera == null) return;
            shotCamera.enabled = visible;
            Vector3 eye, target;
            if (t < ApproachSeconds)
            {
                eye = transform.position + new Vector3(8, 5, -18);
                target = transform.position + Vector3.up * 2f;
            }
            else if (t < FirstExit)
            {
                eye = hover.position + flightOffset + new Vector3(4, 2.4f, -11);
                target = ropeAnchors[0].position - Vector3.up * .8f;
            }
            else
            {
                float land = Smooth((t - FirstExit) / Mathf.Max(.1f, schedule.reelStart - FirstExit));
                float follow = Smooth((t - schedule.DepartureStart) / 1.25f);
                eye = center + Vector3.Lerp(new Vector3(-7, 4, -10), new Vector3(-9, 3, -15), follow);
                target = Vector3.Lerp(center + Vector3.up * Mathf.Lerp(5.2f, 1.2f, land),
                    transform.position + Vector3.up * 2f, follow);
            }
            shotCamera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, Vector3.up));
        }

        private static float Smooth(float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(t));
        public void StopPresentation()
        {
            audio.Stop();
            if (visuals != null) visuals.SetActive(false);
            if (shotCamera != null) shotCamera.enabled=false;
            foreach(var actor in rappellers) if(actor!=null) actor.gameObject.SetActive(false);
            ClearCast();
            foreach(var rope in ropes) if(rope!=null) rope.gameObject.SetActive(false);
            if(floorLeads!=null)foreach(var lead in floorLeads)if(lead!=null)lead.enabled=true;
            foreach(var anchor in ropeAnchors) if(anchor!=null) anchor.gameObject.SetActive(false);
            foreach(var pair in hiddenPlayers) if(pair.Key!=null) pair.Key.forceRenderingOff=pair.Value;
            hiddenPlayers.Clear();
            foreach (var pair in hiddenPlayerCameras) if (pair.Key != null) pair.Key.enabled = pair.Value;
            hiddenPlayerCameras.Clear();
            presenting=false;
        }
    }
}
