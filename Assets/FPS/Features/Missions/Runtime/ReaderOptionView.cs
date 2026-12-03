using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Parts of one reader option row (ReaderOption.prefab): paper box and pen mark, label, screen state.</summary>
    public sealed class ReaderOptionView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private LayoutElement layout;
        [SerializeField] private Image box;
        [SerializeField] private TMP_Text penMark, label, state;

        public Button Button => button;
        public Image Background => background;
        public LayoutElement Layout => layout;
        public Image Box => box;
        public TMP_Text PenMark => penMark;
        public TMP_Text Label => label;
        public TMP_Text State => state;
    }
}
