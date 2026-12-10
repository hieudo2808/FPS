using UnityEngine;

namespace FPS
{
    public class SceneSingleton<T> : MonoBehaviour where T : Component
    {
        public static T Instance { get; private set; }
        public static bool HasInstance => Instance != null;

        protected virtual void Awake()
        {
            if (Instance == null)
                Instance = this as T;
            else if (Instance != this)
                Destroy(gameObject);
        }

        protected virtual void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
