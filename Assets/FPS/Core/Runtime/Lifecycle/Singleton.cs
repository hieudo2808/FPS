using UnityEngine;

namespace FPS
{
    public class Singleton<T> : MonoBehaviour where T : Component
    {
        private static T instance;
        private static bool applicationIsQuitting;

        public static T Instance => applicationIsQuitting ? null : instance;
        public static bool HasInstance => instance != null;

        protected virtual void Awake()
        {
            if (instance == null)
            {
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
}
