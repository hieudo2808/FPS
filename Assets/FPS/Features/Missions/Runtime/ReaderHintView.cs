using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Parts of one reader key hint (ReaderHint.prefab); keycaps are added before the action label.</summary>
    public sealed class ReaderHintView : MonoBehaviour
    {
        [SerializeField] private TMP_Text action;
        [SerializeField] private Image holdTrack, holdFill;

        public TMP_Text Action => action;
        public Image HoldTrack => holdTrack;
        public Image HoldFill => holdFill;
    }
}
