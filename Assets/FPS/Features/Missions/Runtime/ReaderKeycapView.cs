using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Parts of one reader keycap (ReaderKeycap.prefab).</summary>
    public sealed class ReaderKeycapView : MonoBehaviour
    {
        [SerializeField] private TMP_Text key;
        [SerializeField] private LayoutElement layout;

        public TMP_Text Key => key;
        public LayoutElement Layout => layout;
    }
}
