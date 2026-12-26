using UnityEngine;

namespace FPS
{
    public class Singleton<T> : MonoBehaviour where T : Component
    {
        private static T instance;
        private static bool applicationIsQuitting;

        public static T Instance => applicationIsQuitting ? null : instance;
        public static bool HasInstance => Instance != null;

        protected virtual void Awake()
        {
            if (instance == null)
            {
                // Static fields survive a new Play Mode session when domain reload is disabled.
                applicationIsQuitting = false;
                instance = this as T;
                if (transform.parent != null)
                    transform.SetParent(null);
                if (Application.isPlaying)
                    DontDestroyOnLoad(gameObject);
            }
            else if (instance != this)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
            }
        }

        protected virtual void OnApplicationQuit() => applicationIsQuitting = true;

        protected virtual void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }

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
