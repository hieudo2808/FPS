using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace FPS
{
    internal sealed class BrightnessResources : ScriptableObject
    {
        [SerializeField] private PostProcessResources postProcessing;
        internal PostProcessResources PostProcessing => postProcessing;
    }
}
