using UnityEngine;
using UnityEngine.Playables;

namespace FPS
{
    [DisallowMultipleComponent]
    public sealed class ColdLedgerCinematicController : MonoBehaviour
    {
        [SerializeField] private PlayableDirector insertionDirector;
        [SerializeField] private GameObject cinematicSquadDoubles;
        [SerializeField] private HelicopterInsertionRappel campaignInsertionPresentation;

        private bool campaignInsertion;

        private void OnDisable()
        {
            InputManager.CinematicInputBlocked = false;
            if (cinematicSquadDoubles != null)
                cinematicSquadDoubles.SetActive(false);
        }

        private void Update()
        {
            var campaign = CampaignMissionController.Instance;
            if (campaign != null)
            {
                bool insertion = campaign.IsSpawned && campaign.State.phase == CampaignPhase.Insertion;
                InputManager.CinematicInputBlocked = insertion;
                if (cinematicSquadDoubles != null) cinematicSquadDoubles.SetActive(insertion && campaignInsertionPresentation == null);
                if (campaignInsertionPresentation != null) StopDirector(insertionDirector);
                else if (insertion) SynchronizeDirector(insertionDirector, campaign.PhaseStarted);
                else if (campaignInsertion) StopDirector(insertionDirector);
                campaignInsertion = insertion;
                return;
            }
        }

        private static void SynchronizeDirector(PlayableDirector director, double stateStartedServerTime)
        {
            if (director == null || director.playableAsset == null)
                return;

            double serverNow = GetServerTime();
            double elapsed = System.Math.Max(0d, serverNow - stateStartedServerTime);
            double duration = director.playableAsset.duration;
            if (duration > 0d && elapsed >= duration)
            {
                director.time = duration;
                director.Evaluate();
                return;
            }

            if (director.state != PlayState.Playing)
                director.Play();

            if (System.Math.Abs(director.time - elapsed) > 0.1d)
            {
                director.time = elapsed;
                director.Evaluate();
            }
        }

        private static void StopDirector(PlayableDirector director)
        {
            if (director != null && director.state == PlayState.Playing)
                director.Stop();
        }

        private static double GetServerTime()
        {
            if (Unity.Netcode.NetworkManager.Singleton != null
                && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                return Unity.Netcode.NetworkManager.Singleton.ServerTime.Time;
            }

            return Time.timeAsDouble;
        }
    }
}
