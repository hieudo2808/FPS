using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Label and optional progress track for a reader action (ReaderHint.prefab).</summary>
    public sealed class ReaderHintView : MonoBehaviour
    {
        [SerializeField] private TMP_Text action;
        [SerializeField] private Image holdFill;

        public TMP_Text Action => action;
        public Image HoldFill => holdFill;
    }
}
