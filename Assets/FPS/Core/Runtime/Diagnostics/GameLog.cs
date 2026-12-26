using System;
using System.Diagnostics;
using UnityDebug = UnityEngine.Debug;

namespace FPS
{
    public static class GameLog
    {
        [Conditional("UNITY_EDITOR")]
        [Conditional("DEVELOPMENT_BUILD")]
        public static void Info(string message)
        {
            // Info lines run during combat; a stack trace on each one made the log many times larger.
            UnityDebug.LogFormat(UnityEngine.LogType.Log, UnityEngine.LogOption.NoStacktrace, null, "{0}", message);
        }

        [Conditional("UNITY_EDITOR")]
        [Conditional("DEVELOPMENT_BUILD")]
        public static void Info(Func<string> messageFactory)
        {
            if (messageFactory != null)
                Info(messageFactory());
        }

        [Conditional("UNITY_EDITOR")]
        [Conditional("DEVELOPMENT_BUILD")]
        public static void Warning(string message)
        {
            UnityDebug.LogWarning(message);
        }

        [Conditional("UNITY_EDITOR")]
        [Conditional("DEVELOPMENT_BUILD")]
        public static void Warning(Func<string> messageFactory)
        {
            if (messageFactory != null)
                UnityDebug.LogWarning(messageFactory());
        }

        public static void Error(string message)
        {
            UnityDebug.LogError(message);
        }
    }
}
