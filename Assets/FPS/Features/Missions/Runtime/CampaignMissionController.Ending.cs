using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

namespace FPS
{
    public sealed partial class CampaignMissionController
    {
        private readonly List<Animator> dockActors = new(4);
        [SerializeField] private Transform[] dockFormations;
        [Tooltip("Presentation rigs in PlayerCharacterId order.")]
        [SerializeField] private Animator[] dockModels;
        [SerializeField] private AnimationCurve dockWalkSpeed;

        private bool endingFinished, endingStarted;
        private float previousEndingTime;
        internal bool EndingFinished => endingFinished;

        private void TickEnding()
        {
            if (state.phase != CampaignPhase.Completed)
            {
                if (endingStarted || endingFinished) StopEnding();
                return;
            }
            if (endingFinished) return;
            float time = Mathf.Max(0, (float)(Now - phaseStarted.Value));
            double duration = endingDirector != null && endingDirector.playableAsset != null
                ? endingDirector.playableAsset.duration : settings.endingSeconds;
            if (endingDirector != null && endingDirector.playableAsset != null)
                EvaluateEnding(time, duration);
            if (time < duration || CampaignHUD.Instance?.HasEndingDialogue == true) return;
            endingFinished = true;
            SyncCinematicInputBlock();
        }

        private void EvaluateEnding(float time, double duration)
        {
            if (!endingStarted)
            {
                endingStarted = true;
                endingDirector.timeUpdateMode = DirectorUpdateMode.Manual;
                endingDirector.Play();
            }
            if (dockActors.Count == 0 && runSummary?.members != null && runSummary.survivors > 0)
                CreateDockActors(runSummary);
            endingDirector.time = Math.Clamp(time, 0d, Math.Max(0d, duration - .001d));
            endingDirector.Evaluate();
            AdvanceDockActors((float)endingDirector.time);
        }

        private void CreateDockActors(CampaignRunSummary summary)
        {
            if (summary.survivors <= 0 || dockFormations == null || dockFormations.Length == 0) return;
            foreach (var member in summary.members)
            {
                if (member == null || member.lifeState != PlayerLifeState.Alive || !member.connected) continue;
                int index = (int)member.character;
                if (index >= dockModels.Length || dockModels[index] == null) continue;
                var actor = Instantiate(dockModels[index], endingDirector.transform, false);
                actor.name = "Extracted " + member.character;
                actor.fireEvents = false;
                actor.Rebind();
                for (int layer = 1; layer < actor.layerCount; layer++) actor.SetLayerWeight(layer, 0);
                actor.speed = 0;
                dockActors.Add(actor);
                if (dockActors.Count >= summary.survivors || dockActors.Count >= dockFormations.Length) break;
            }
            if (dockActors.Count == 0) return;
            var formation = dockFormations[dockActors.Count - 1];
            for (int i = 0; i < dockActors.Count; i++)
            {
                var actor = dockActors[i];
                actor.transform.SetParent(formation.GetChild(i), false);
                actor.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                actor.SetBool("Grounded", true);
            }
        }

        // Advance only the roster-dependent locomotion. Timeline owns the camera and formation.
        private void AdvanceDockActors(float time)
        {
            float speed = dockWalkSpeed.Evaluate(time);
            float dt = Mathf.Max(0, time - previousEndingTime);
            previousEndingTime = time;
            foreach (var actor in dockActors)
            {
                actor.SetFloat("Speed", speed);
                actor.speed = 1;
                actor.Update(dt);
                actor.speed = 0;
            }
        }

        private void StopEnding()
        {
            if (endingDirector != null && endingDirector.playableGraph.IsValid()) endingDirector.Stop();
            foreach (var actor in dockActors) if (actor != null) Destroy(actor.gameObject);
            dockActors.Clear();
            previousEndingTime = 0;
            endingStarted = endingFinished = false;
        }
    }
}
