using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Parts of one squad inventory / journal list row (TeamInventoryRow.prefab).</summary>
    public sealed class TeamInventoryRowView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private LayoutElement layout;
        [SerializeField] private GameObject selectionFrame;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text label, status;
        [SerializeField] private GameObject newTag;

        public Button Button => button;
        public LayoutElement Layout => layout;
        public GameObject SelectionFrame => selectionFrame;
        public Image Icon => icon;
        public TMP_Text Label => label;
        public TMP_Text Status => status;
        public GameObject NewTag => newTag;
    }
}
