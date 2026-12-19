using System;
using UnityEngine;
using UnityEngine.Playables;

namespace FPS
{
    public sealed partial class CampaignMissionController
    {
        [Header("Closing report · Factory to Northbridge")]
        [SerializeField] private AnimationClip cabinOpen, mainRotorSpin, tailRotorSpin;
        [SerializeField] private AudioSource insertionRotor;
        private Camera reportCamera;
        private Transform aircraft, rotorRig;
        private AudioSource reportRotor;
        private EndingNewsOverlay viewfinder;
        private readonly InsertionAudio reportListener = new();
        private bool endingFinished, endingStarted;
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
            if (time < duration)
            {
                if (endingDirector != null && endingDirector.playableAsset != null)
                    EvaluateEnding(time, duration);
                return;
            }

            // A peer joining during the debrief must not start a second recording.
            StopEnding();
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
                reportCamera = endingDirector.GetComponentInChildren<Camera>(true);
                reportCamera.nearClipPlane = .035f;
                reportCamera.farClipPlane = 450;
                reportCamera.useOcclusionCulling = false;
                if (GameAudio.CanPlay && !reportCamera.TryGetComponent<AudioListener>(out _))
                    reportCamera.gameObject.AddComponent<AudioListener>().enabled = false;
                // Clone only the opening aircraft visual. Its insertion director and cast stay dormant.
                aircraft = Instantiate(insertionPresentation.doorModel, endingDirector.transform, false).transform;
                aircraft.gameObject.SetActive(true);
                cabinOpen.SampleAnimation(aircraft.gameObject, 0);
                rotorRig = aircraft.Find("Mi24_Helicopter");
                viewfinder = new EndingNewsOverlay(endingDirector.transform);
            }

            endingDirector.time = Math.Clamp(time, 0d, duration - .001d);
            endingDirector.Evaluate();
            SampleReportFlight(time);
            viewfinder.Sample(time);
            if (!GameAudio.CanPlay) return;

            reportListener.EnsureShotListener(reportCamera);
            if (reportRotor == null)
            {
                reportRotor = Instantiate(insertionRotor, aircraft, false);
                reportRotor.spatialBlend = 0;
                reportRotor.playOnAwake = false;
                reportRotor.gameObject.SetActive(true);
                reportRotor.time = time % reportRotor.clip.length;
                reportRotor.Play();
            }
            reportRotor.volume = insertionRotor.volume * Mathf.InverseLerp(15, 14, time);
        }

        private void SampleReportFlight(float time)
        {
            // The imported Mi-24 faces local -Z, with the open cabin on -X.
            float lean = Mathf.SmoothStep(0, 1, time / 2f);
            float pan = Mathf.SmoothStep(0, 1, (time - .6f) / 2.2f);
            float approach = Mathf.SmoothStep(0, 1, (time - 5) / 3.5f);
            float settle = Mathf.SmoothStep(0, 1, (time - 9) / 5);
            float distance = 28 * time - 1.73f * Mathf.Pow(Mathf.Max(0, time - 8), 2);
            var heading = Quaternion.Euler(0, 24, 0);
            var position = new Vector3(-79, 72 - 9 * approach + .42f * Mathf.Sin(time * 1.5f), -131)
                + heading * Vector3.forward * distance;
            float bank = 1.1f * Mathf.Sin(time * .92f);
            aircraft.SetPositionAndRotation(position, heading * Quaternion.Euler(-3, 180, bank));
            mainRotorSpin.SampleAnimation(rotorRig.gameObject, time % mainRotorSpin.length);
            tailRotorSpin.SampleAnimation(rotorRig.gameObject, time % tailRotorSpin.length);

            var eye = aircraft.TransformPoint(-.68f - 1.94f * lean, 1.98f, -3.38f);
            float pitch = Mathf.Lerp(14, 48, pan) - 18 * approach + 8 * settle;
            float yaw = Mathf.Lerp(86, 18, pan) - 4 * approach + 15 * settle + 1.3f * Mathf.Sin(time * .71f);
            var handheld = Quaternion.Euler(.25f * Mathf.Sin(time * 5) + .055f * Mathf.Sin(time * 51),
                .32f * Mathf.Sin(time * 3.5f), -bank + .15f * Mathf.Sin(time * 7));
            reportCamera.transform.SetPositionAndRotation(eye, heading * Quaternion.Euler(pitch, yaw, 0) * handheld);
            reportCamera.fieldOfView = Mathf.Lerp(68, 51, pan) - 6 * approach + 3 * settle;
        }

        private void StopEnding()
        {
            reportListener.Stop();
            if (endingDirector != null && endingDirector.playableGraph.IsValid()) endingDirector.Stop();
            viewfinder?.Dispose();
            viewfinder = null;
            if (aircraft != null)
            {
                aircraft.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(aircraft.gameObject);
                else DestroyImmediate(aircraft.gameObject);
            }
            reportRotor = null;
            aircraft = rotorRig = null;
            reportCamera = null;
            endingStarted = endingFinished = false;
        }
    }
}
