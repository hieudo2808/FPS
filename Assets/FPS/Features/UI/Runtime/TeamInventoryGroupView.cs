using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Parts of one squad inventory / journal group title (TeamInventoryGroup.prefab).</summary>
    public sealed class TeamInventoryGroupView : MonoBehaviour
    {
        [SerializeField] private LayoutElement layout;
        [SerializeField] private TMP_Text label, count;

        public LayoutElement Layout => layout;
        public TMP_Text Label => label;
        public TMP_Text Count => count;
    }
}
