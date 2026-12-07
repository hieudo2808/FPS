using System;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// QA D6-01 and R1-2 (UI part, approved 2026-12-07): tells the host when a checkpoint write failed, what the last
    /// good save is, lets them retry from the Pause menu, and reports resumed slots that matched no player.
    /// Only the server writes saves, so only the server calls this; clients never see these notices.
    /// The calls come from <c>CampaignMissionController</c> (owned by the campaign content work).
    /// </summary>
    public static class CampaignSaveNotice
    {
        public const float ToastSeconds = 6f;
        public const string NoSaveYet = "No save yet";

        private static Action retry;
        public static bool SaveFailing { get; private set; }
        public static string LastSaveLabel { get; private set; } = NoSaveYet;
        public static bool CanRetry => SaveFailing && retry != null;
        /// <summary>Raised whenever <see cref="SaveFailing"/> or <see cref="LastSaveLabel"/> changes.</summary>
        public static event Action Changed;
        /// <summary>Toast sink; defaults to the campaign HUD. Tests replace it.</summary>
        public static Action<string, float> Toast = (text, seconds) => CampaignHUD.Instance?.ShowMessage(text, seconds);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            retry = null; SaveFailing = false; LastSaveLabel = NoSaveYet; Changed = null;
            Toast = (text, seconds) => CampaignHUD.Instance?.ShowMessage(text, seconds);
        }

        /// <summary>Checkpoint indices are chapter × 2, plus one for the pre-encounter (extraction) save.</summary>
        public static string Describe(int checkpointIndex)
        {
            if (checkpointIndex < 0) return NoSaveYet;
            int chapter = checkpointIndex / 2;
            string name = Enum.IsDefined(typeof(CampaignChapter), (byte)Mathf.Min(chapter, 255))
                ? ((CampaignChapter)chapter).ToString() : $"Chapter {chapter + 1}";
            return $"{name}, {(checkpointIndex % 2 == 0 ? "start" : "extraction")}";
        }

        public static string FailedText => $"Checkpoint not saved. Last save: {LastSaveLabel}.";

        public static void ReportSaved(int checkpointIndex)
        {
            bool recovered = SaveFailing;
            SaveFailing = false; retry = null;
            LastSaveLabel = Describe(checkpointIndex);
            if (recovered) Toast?.Invoke("Checkpoint saved.", ToastSeconds);
            Changed?.Invoke();
        }

        public static void ReportSaveFailed(int checkpointIndex, Action retrySave)
        {
            SaveFailing = true; retry = retrySave;
            Toast?.Invoke($"{FailedText}\n<color=#{ColorUtility.ToHtmlStringRGB(SelectedUiTheme.Current != null ? SelectedUiTheme.Current.Accent : new Color32(233, 166, 76, 255))}>Retry from the menu.</color>", ToastSeconds);
            Changed?.Invoke();
        }

        public static void Retry()
        {
            if (!CanRetry) return;
            retry.Invoke();
        }

        public static string UnrestoredText(int count) => count == 1
            ? "Checkpoint resumed. 1 saved operator is not in this room;\ntheir gear was not restored."
            : $"Checkpoint resumed. {count} saved operators are not in this room;\ntheir gear was not restored.";

        public static void ReportUnrestoredSlots(int count)
        {
            if (count <= 0) return;
            Toast?.Invoke(UnrestoredText(count), ToastSeconds);
        }
    }
}
