using System.Collections.Generic;
using System;
using UnityEngine;

namespace FPS
{
    /// <summary>Plays received transmissions: the subtitle line, its voice, and the record the journal shows.</summary>
    public sealed class CampaignHudRadio
    {
        private readonly CampaignHUD hud;

        public CampaignHudRadio(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private readonly CampaignRadioPlayback radio = new();
        private readonly CampaignRadioAudio radioAudio = new();

        // Completion state lives in Missions; this record keeps only received transmissions.
        public event Action JournalRecordChanged;

        public string JournalRecordText() => CampaignDialogue.Journal(radio.Transcript).TrimStart();

        public void EnqueueDialogue(CampaignDialogueId id, CampaignRadioVoice first, CampaignRadioVoice second, ulong subject, CampaignChapter chapter)
        {
            var definition = Campaign?.Dialogue(id);
            if (definition == null) return;
            var continuation = id == CampaignDialogueId.ClientSuppressionOrder
                ? Campaign.Dialogue(CampaignDialogueId.CommandRejectsOrder) : null;
            radio.Enqueue(definition, continuation, first, second, subject, chapter, (float)GameplayClock.Now());
        }

        public void ResetDialogue(bool newSession = false)
        {
            radio.Clear();
            if (newSession)
            {
                bool hadTranscript = radio.Transcript.Count > 0;
                radio.ResetTranscript();
                if (hadTranscript) JournalRecordChanged?.Invoke();
                hud.Hints.ResetForNewSession();
                hud.ReaderScroll.Forget();
            }
            hud.subtitle.text = string.Empty;
            hud.Bands.RefreshPresentation();
            radioAudio.Stop();
        }

        internal void UpdateSubtitles()
        {
            int previousCueCount = radio.Transcript.Count;
            if (!radio.Advance((float)GameplayClock.Now(), Campaign.State.chapter, Campaign.State.phase, out string text, out var clip)) return;
            hud.subtitle.text = CampaignTextHighlight.Format(text, Theme);
            hud.Bands.RefreshPresentation();
            radioAudio.Present(text, clip);
            if (radio.Transcript.Count != previousCueCount) JournalRecordChanged?.Invoke();
        }

        public void Stop() => radioAudio.Stop();
    }

    public sealed class CampaignRadioPlayback
    {
        private const float AlertLifetime = 8f;
        private readonly Queue<Call> story = new();
        private readonly Queue<Call> alerts = new();
        private readonly List<string> transcript = new();
        public IReadOnlyList<string> Transcript => transcript;
        private string text = string.Empty;
        private string interrupted;
        private float until, remaining;
        private bool showingAlert;

        private sealed class Call
        {
            public readonly CampaignDialogueId id;
            public readonly ulong subject;
            public readonly CampaignChapter chapter;
            private readonly Queue<(string text, AudioClip clip)> cues = new();
            public bool HasStarted { get; private set; }
            public float expires;
            public int Count => cues.Count;

            public Call(CampaignDialogueDefinition scene, CampaignDialogueDefinition continuation,
                CampaignRadioVoice first, CampaignRadioVoice second, ulong subject, CampaignChapter chapter, float expires)
            {
                id = scene.id;
                this.subject = subject;
                this.chapter = chapter;
                this.expires = expires;
                Add(scene, first, second);
                if (continuation != null) Add(continuation, first, second);
            }

            private void Add(CampaignDialogueDefinition scene, CampaignRadioVoice first, CampaignRadioVoice second)
            {
                if (scene.CuesFor(second) is not { Length: > 0 } lines) return;
                foreach (var line in lines)
                    if (line != null && !string.IsNullOrWhiteSpace(line.english))
                        cues.Enqueue((line.Format(first, second), line == lines[0] ? scene.audio : null));
            }

            public (string text, AudioClip clip) Take()
            {
                HasStarted = true;
                return cues.Dequeue();
            }

            public bool IsOutdated(CampaignChapter currentChapter, CampaignPhase phase)
            {
                if (phase == CampaignPhase.Completed) return id != CampaignDialogueId.Completed;
                if (id == CampaignDialogueId.Boarding && phase == CampaignPhase.Transitioning && currentChapter == chapter) return true;
                // The spoken descent can outlast the six-second ride. Let it finish before B2's greeting.
                return (byte)chapter < (byte)currentChapter && !(HasStarted && id == CampaignDialogueId.AsylumTransition);
            }
        }

        public void Enqueue(CampaignDialogueDefinition scene, CampaignDialogueDefinition continuation,
            CampaignRadioVoice first, CampaignRadioVoice second, ulong subject, CampaignChapter chapter, float now)
        {
            bool alert = CampaignDialogue.IsAlert(scene.id);
            if (scene.id == CampaignDialogueId.Revived)
                foreach (var call in alerts)
                    if (call.id == CampaignDialogueId.OperatorDowned && call.subject == subject)
                        call.expires = now;
            var next = new Call(scene, continuation, first, second, subject, chapter, now + AlertLifetime);
            if (next.Count > 0) (alert ? alerts : story).Enqueue(next);
        }

        public bool Advance(float now, CampaignChapter chapter, CampaignPhase phase, out string caption, out AudioClip clip)
        {
            caption = string.Empty;
            clip = null;
            while (alerts.Count > 0 && (alerts.Peek().expires <= now || alerts.Peek().Count == 0))
                alerts.Dequeue();
            bool hasAlert = alerts.Count > 0;
            if (now < until)
            {
                if (showingAlert || !hasAlert) return false;
                interrupted = text;
                remaining = until - now;
            }

            while (story.Count > 0 && (story.Peek().IsOutdated(chapter, phase)
                || (interrupted == null && story.Peek().Count == 0)))
            {
                story.Dequeue();
                interrupted = null;
            }
            if (hasAlert) (caption, clip) = alerts.Peek().Take();
            else if (interrupted != null)
            {
                caption = text = interrupted;
                interrupted = null;
                showingAlert = false;
                until = now + Mathf.Max(1.2f, remaining);
                return true;
            }
            else if (story.Count > 0)
            {
                (caption, clip) = story.Peek().Take();
                transcript.Add(caption);
            }

            if (caption.Length == 0 && text.Length == 0) return false;
            showingAlert = hasAlert;
            text = caption;
            until = caption.Length == 0 ? now : now + Mathf.Max(1.6f, .25f + caption.Length / 19f, clip != null ? clip.length : 0f);
            return true;
        }

        public void ResetTranscript() => transcript.Clear();

        public void Clear()
        {
            story.Clear(); alerts.Clear();
            text = string.Empty; interrupted = null; until = 0; showingAlert = false;
        }
    }

    internal sealed class CampaignRadioAudio
    {
        private AudioVoice squelch, speech;

        internal void Present(string caption, AudioClip clip)
        {
            Stop();
            var settings = GameAudioSettings.Load();
            Select(caption, clip, settings, out var onset, out var bed);
            squelch = GameAudio.PlayCue(onset, AudioBus.World, Vector3.zero, local: true);
            if (string.IsNullOrEmpty(caption)) return;
            speech = clip != null
                ? GameAudio.PlayClip(clip, AudioBus.World, Vector3.zero, local: true)
                : GameAudio.PlayCue(bed, AudioBus.World, Vector3.zero, local: true, loop: true, volume: 0.25f);
        }

        internal static void Select(string caption, AudioClip clip, GameAudioSettings settings,
            out SoundEvent onset, out SoundEvent bed)
        {
            bool hasCaption = !string.IsNullOrEmpty(caption);
            onset = hasCaption ? settings?.radioSquelch : null;
            bed = hasCaption && clip == null ? settings?.radioVoiceBed : null;
        }

        internal void Stop()
        {
            GameAudio.Stop(squelch, 0f);
            GameAudio.Stop(speech, 0f);
            squelch = speech = default;
        }
    }
}
