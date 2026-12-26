using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>
    /// The parts of a UI prefab that code fills in: drag in the ones the prefab has, leave the rest empty.
    /// Used by the reader line, keycap and hint, and by the inventory row and group.
    /// </summary>
    public sealed class UiParts : MonoBehaviour
    {
        public Button button;
        public LayoutElement layout;
        public TMP_Text label, status;
        public Image icon, fill;
        public GameObject frame, badge;
        [Tooltip("HUD outline preset for text that can sit on a white monitor bezel.")]
        public Material outline;
    }
}
