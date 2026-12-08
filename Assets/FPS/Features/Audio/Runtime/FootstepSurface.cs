using UnityEngine;

namespace FPS
{
    [DisallowMultipleComponent]
    public sealed class FootstepSurface : MonoBehaviour
    {
        public enum Material { Concrete, Metal, Gravel }

        public Material surface;
    }
}
