using System;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Plays the closing helicopter report on every peer once the campaign is completed. Flight, framing, rotors and
    /// sound live in HelicopterReport.playable; this part only follows the replicated clock.
    /// </summary>
    public sealed class CampaignEnding
    {
        private readonly CampaignMissionController mission;
        private readonly InsertionAudio listener = new();
        private Camera lens;

        public CampaignEnding(CampaignMissionController mission) => this.mission = mission;

        public bool Finished { get; private set; }

        public void Tick()
        {
            if (mission.State.phase != CampaignPhase.Completed)
            {
                if (lens != null || Finished) Stop();
                return;
            }
            if (Finished) return;
            double time = Math.Max(0, mission.Now - mission.PhaseStarted);
            double duration = mission.EndingDirector != null ? mission.EndingDirector.playableAsset.duration : 0;
            if (time < duration)
            {
                Evaluate(time, duration);
                return;
            }

            // A peer joining during the debrief must not start a second recording.
            Stop();
            Finished = true;
            mission.SyncCinematicInputBlock();
        }

        public void Evaluate(double time, double duration)
        {
            var director = mission.EndingDirector;
            if (lens == null)
            {
                lens = mission.ReportAircraft.GetComponentInChildren<Camera>(true);
                director.Play();
            }
            director.time = Math.Min(time, duration - .001d);
            director.Evaluate();
            listener.EnsureShotListener(lens);
        }

        public void Stop()
        {
            listener.Stop();
            Finished = false;
            if (lens == null) return;
            lens = null;
            if (mission.EndingDirector != null) mission.EndingDirector.Stop();
            // Timeline applies its post-playback state after Stop returns, a frame late in play.
            if (mission.ReportAircraft != null) mission.ReportAircraft.SetActive(false);
        }
    }
}
