using TMPro;
using UnityEngine;

namespace FPS
{
    /// <summary>One line of reader text (ReaderLine.prefab): choice question, power total or hint note.</summary>
    public sealed class ReaderLineView : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        // HUD outline preset for the note under the page, which can sit on a white monitor bezel.
        [SerializeField] private Material outlineMaterial;

        public TMP_Text Text => text;
        public Material OutlineMaterial => outlineMaterial;
    }
}
