using System.Collections.Generic;
using System;
using Unity.Cinemachine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Plays the authored Factory insertion on every peer from the replicated clock. All motion, timing, framing and
    /// visibility live in FactoryInsertion.playable and the operator take Timelines; this component only binds the
    /// replicated roster to the authored slots and hides the gameplay view while the shot runs.
    /// </summary>
    // Hide gameplay renderers after SurvivalPresentation has applied its LateUpdate visibility.
    [DefaultExecutionOrder(31000)]
    [DisallowMultipleComponent]
    public sealed class HelicopterInsertionRappel : MonoBehaviour
    {
        [Header("Authored shot")]
        [SerializeField] private PlayableDirector shotDirector;
        [SerializeField] private CinemachineBrain shotBrain;
        public Camera shotCamera;
        [Tooltip("Index 0 is a party of one, index 3 a party of four.")]
        [SerializeField] private InsertionPartyCut[] parties = new InsertionPartyCut[4];
        [Header("Operators: inactive templates that carry their take Timeline")]
        public PlayableDirector[] operatorTemplates = new PlayableDirector[4];
        public PlayerCharacterId[] operatorCharacters = { PlayerCharacterId.Brimstone, PlayerCharacterId.Clove, PlayerCharacterId.Gekko, PlayerCharacterId.Sage };
#if UNITY_EDITOR
        private int previewFrame;
#endif

        private readonly InsertionAudio audio = new();
        private readonly Dictionary<Renderer, bool> hiddenPlayers = new();
        private readonly Dictionary<Camera, bool> hiddenPlayerCameras = new();
        private readonly List<CampaignInsertionParticipant> participants = new();
        private readonly List<PlayableDirector> operators = new();
        private readonly Dictionary<TrackAsset, UnityEngine.Object> authoredBindings = new();
        private bool presenting;
        private float nextVisibilityScan;

        public float Duration => (float)shotDirector.playableAsset.duration;
        public IReadOnlyList<PlayableDirector> Operators => operators;
        public InsertionPartyCut Party(int count) => parties[count - 1];

        private void Awake() { Initialize(); StopPresentation(); }
        private void OnDisable() => StopPresentation();
        private void OnDestroy() => ClearCast();

        private void Initialize()
        {
            if (authoredBindings.Count > 0) return;
            foreach (var party in parties)
                foreach (var track in Tracks(party.group))
                    authoredBindings[track] = shotDirector.GetGenericBinding(track);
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
                        if (!hiddenPlayers.ContainsKey(r)) hiddenPlayers.Add(r, r.forceRenderingOff);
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
            Evaluate((float)(campaign.Now - campaign.PhaseStarted), live: true);
            if (shotCamera != null && shotCamera.isActiveAndEnabled)
                NetworkGameManager.Instance?.NotifyInsertionPresented();
        }

        /// <summary>Consumes the replicated roster; editor review and tests use the same path with sample participants.</summary>
        public void SetParticipants(IReadOnlyList<CampaignInsertionParticipant> roster)
        {
            Initialize();
            if (roster.Count > parties.Length) throw new InvalidOperationException("The insertion is authored for at most " + parties.Length + " operators.");
            bool rebuild = roster.Count != participants.Count;
            for (int i = 0; !rebuild && i < roster.Count; i++)
                rebuild = roster[i].playerId != participants[i].playerId || roster[i].character != participants[i].character;
            if (rebuild) ClearCast();
            participants.Clear();
            participants.AddRange(roster);
            if (rebuild)
                for (int slot = 0; slot < roster.Count; slot++)
                {
                    int template = Array.IndexOf(operatorCharacters, roster[slot].character);
                    if (template < 0 || template >= operatorTemplates.Length || operatorTemplates[template] == null)
                        throw new InvalidOperationException("Missing insertion operator for " + roster[slot].character);
                    var mount = parties[roster.Count - 1].slots[slot].mount;
                    var actor = Instantiate(operatorTemplates[template], mount, false);
                    actor.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    actor.name = "Insertion_Player_" + roster[slot].playerId + "_" + roster[slot].character;
                    actor.gameObject.hideFlags = HideFlags.DontSave;
                    actor.gameObject.SetActive(false);
                    operators.Add(actor);
                }
            for (int slot = 0; slot < operators.Count; slot++)
                if (!participants[slot].connected) operators[slot].gameObject.SetActive(false);
            BindParty(participants.Count);
        }

        /// <summary>Deterministic sampling of the authored shot, also used by the editor review.</summary>
        public void Evaluate(float seconds) => Evaluate(seconds, live: false);

        private void Evaluate(float seconds, bool live)
        {
            Initialize();
            presenting = true;
            float t = Mathf.Clamp(seconds, 0, Duration);
            // A client can reach the scheduled cut before the new phase is replicated.
            bool visible = live || t < Duration;
            if (!shotDirector.playableGraph.IsValid()) shotDirector.Play();
            // Keep the last frame selected when a peer reaches the end before receiving Exploring.
            shotDirector.time = Math.Min(t, shotDirector.duration - .0001d);
            int shown = ActiveOperators();
            shotDirector.Evaluate();
            // An operator's control clip activates it; its take then poses it on the next evaluation.
            if (ActiveOperators() != shown) shotDirector.Evaluate();
            if (shotBrain != null && shotCamera != null)
            {
                shotBrain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
#if UNITY_EDITOR
                if (!Application.isPlaying) shotBrain.ManualUpdate(++previewFrame, -1f);
                else
#endif
                    shotBrain.ManualUpdate();
                shotCamera.enabled = visible;
            }
            if (live)
                audio.EnsureShotListener(shotCamera);
        }

        public void StopPresentation()
        {
            audio.Stop();
            if (shotDirector != null) shotDirector.Stop();
#if UNITY_EDITOR
            if (!Application.isPlaying && shotBrain != null) shotBrain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
#endif
            if (shotCamera != null) shotCamera.enabled = false;
            ClearCast();
            // The director can be destroyed first when the scene unloads.
            if (shotDirector != null)
            {
                foreach (var pair in authoredBindings) shotDirector.SetGenericBinding(pair.Key, pair.Value);
                foreach (var party in parties)
                    foreach (var slot in party.slots)
                        foreach (var clip in slot.operatorTrack.GetClips())
                            shotDirector.ClearReferenceValue(((ControlPlayableAsset)clip.asset).sourceGameObject.exposedName);
            }
            foreach (var pair in hiddenPlayers) if (pair.Key != null) pair.Key.forceRenderingOff = pair.Value;
            hiddenPlayers.Clear();
            foreach (var pair in hiddenPlayerCameras) if (pair.Key != null) pair.Key.enabled = pair.Value;
            hiddenPlayerCameras.Clear();
            presenting = false;
        }

        private void BindParty(int count)
        {
            for (int p = 0; p < parties.Length; p++)
            {
                var party = parties[p];
                bool selected = p == count - 1;
                foreach (var track in Tracks(party.group))
                    shotDirector.SetGenericBinding(track, selected && authoredBindings.TryGetValue(track, out var bound) ? bound : null);
                for (int slot = 0; slot < party.slots.Length; slot++)
                {
                    bool present = selected && slot < participants.Count && participants[slot].connected;
                    foreach (var clip in party.slots[slot].operatorTrack.GetClips())
                        shotDirector.SetReferenceValue(((ControlPlayableAsset)clip.asset).sourceGameObject.exposedName,
                            present ? operators[slot].gameObject : null);
                }
                if (!selected) continue;
                foreach (var rope in party.ropes)
                {
                    bool occupied = false;
                    foreach (int slot in rope.slots) occupied |= slot < participants.Count && participants[slot].connected;
                    if (!occupied)
                        foreach (var track in Tracks(rope.group)) shotDirector.SetGenericBinding(track, null);
                }
            }
            if (shotDirector.playableGraph.IsValid()) shotDirector.RebuildGraph();
        }

        private int ActiveOperators()
        {
            int count = 0;
            foreach (var actor in operators) if (actor != null && actor.gameObject.activeSelf) count++;
            return count;
        }

        private void ClearCast()
        {
            foreach (var actor in operators)
                if (actor != null)
                {
                    actor.gameObject.SetActive(false);
                    if (Application.isPlaying) Destroy(actor.gameObject);
                    else DestroyImmediate(actor.gameObject);
                }
            operators.Clear();
            participants.Clear();
        }

        private static IEnumerable<TrackAsset> Tracks(TrackAsset parent)
        {
            if (parent == null) yield break;
            foreach (var child in parent.GetChildTracks())
            {
                if (child is not GroupTrack) yield return child;
                foreach (var nested in Tracks(child)) yield return nested;
            }
        }
    }

    /// <summary>One party size of the Factory insertion as authored in FactoryInsertion.playable.</summary>
    [Serializable]
    public sealed class InsertionPartyCut
    {
        [Tooltip("The Timeline group this party size plays. The groups of the other party sizes stay unbound.")]
        public GroupTrack group;
        [Tooltip("Per slot, in roster order.")]
        public InsertionSlotCut[] slots = Array.Empty<InsertionSlotCut>();
        [Tooltip("Per rope: its Timeline group and the slots that ride it. A rope comes out while one of them is connected.")]
        public InsertionRopeCut[] ropes = Array.Empty<InsertionRopeCut>();
    }

    [Serializable]
    public sealed class InsertionSlotCut
    {
        [Tooltip("Animated by the slot path track; the operator stands on it.")]
        public Transform mount;
        [Tooltip("Plays the operator's own take Timeline; the clip window is when the operator is on screen.")]
        public ControlTrack operatorTrack;
    }

    [Serializable]
    public sealed class InsertionRopeCut
    {
        public GroupTrack group;
        public int[] slots = Array.Empty<int>();
    }

    /// <summary>
    /// Hands the active AudioListener to the insertion shot camera while FactoryInsertion.playable runs.
    /// Rotor and cabin-door cues are authored directly as AudioSources driven by ActivationTracks on the Timeline.
    /// </summary>
    internal sealed class InsertionAudio
    {
        private static AudioListener shotListener;
        private static AudioListener gameplayListener;
        private AudioListener ownedListener;

        internal void EnsureShotListener(Camera camera)
        {
            if (ownedListener == null && camera != null && camera.isActiveAndEnabled && GameAudio.CanPlay
                && camera.TryGetComponent(out AudioListener listener))
                AcquireListener(listener);
        }

        private void AcquireListener(AudioListener listener)
        {
            foreach (var candidate in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            {
                if (candidate == listener || !candidate.isActiveAndEnabled) continue;
                if (gameplayListener == null) gameplayListener = candidate;
                candidate.enabled = false;
            }
            ownedListener = shotListener = listener;
            listener.enabled = true;
            GameAudio.RefreshListener();
        }

        // Body-camera spawn and fallback selection can happen while the insertion is on screen.
        internal static AudioListener PreferShotListener(AudioListener requested)
        {
            if (shotListener == null || !shotListener.gameObject.activeInHierarchy) return requested;
            gameplayListener = requested;
            return shotListener;
        }

        internal void Stop()
        {
            if (ReferenceEquals(ownedListener, null) || !ReferenceEquals(ownedListener, shotListener)) return;

            if (ownedListener != null) ownedListener.enabled = false;
            ownedListener = shotListener = null;
            var restore = gameplayListener;
            gameplayListener = null;
            foreach (var active in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (active.isActiveAndEnabled) { GameAudio.RefreshListener(); return; }
            if (restore != null && restore.gameObject.activeInHierarchy)
                restore.enabled = true;
            else
                MouseMovement.EnableFallbackAudioListener();
            GameAudio.RefreshListener();
        }
    }
}
