using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace FPS
{
    public static class BuildIdentity
    {
        public const string FileName = "BuildIdentity.txt";

        // ConnectionPayload reserves one byte of its 64-byte build field for the length.
        private const int MaxPayloadVersionBytes = 63;
        private static readonly Lazy<(string Id, string BuiltUtc)> identity = new(ReadIdentity);

        public static string Id => identity.Value.Id;
        public static string BuiltUtc => identity.Value.BuiltUtc;
        public static string MenuLabel => $"{Application.version} · {Id} · Protocol {NetworkProtocol.Version}";

        public static string PayloadVersion(string applicationVersion, string id)
        {
            string version = FitUtf8(applicationVersion ?? string.Empty, MaxPayloadVersionBytes);
            int remaining = MaxPayloadVersionBytes - Encoding.UTF8.GetByteCount(version);
            return remaining == 0 ? version : version + "+" + FitUtf8(id ?? string.Empty, remaining - 1);
        }

        public static string VersionPart(string payloadVersion)
        {
            if (payloadVersion == null)
                return string.Empty;

            int separator = payloadVersion.IndexOf('+');
            return separator < 0 ? payloadVersion : payloadVersion.Substring(0, separator);
        }

        private static string FitUtf8(string value, int maxBytes)
        {
            if (Encoding.UTF8.GetByteCount(value) <= maxBytes)
                return value;

            byte[] bytes = Encoding.UTF8.GetBytes(value);
            int length = maxBytes;
            // Back up if the first excluded byte is inside a UTF-8 character.
            while ((bytes[length] & 0xC0) == 0x80)
                length--;

            return Encoding.UTF8.GetString(bytes, 0, length);
        }

        private static (string Id, string BuiltUtc) ReadIdentity()
        {
            try
            {
                if (Application.isEditor)
                    return ("editor", string.Empty);

                using var reader = new StreamReader(Path.Combine(Application.dataPath, FileName));
                string id = reader.ReadLine();
                return string.IsNullOrWhiteSpace(id)
                    ? ("unknown", string.Empty)
                    : (id, reader.ReadLine() ?? string.Empty);
            }
            catch (Exception)
            {
                return ("unknown", string.Empty);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LogStartup()
        {
            string message = $"[Build] id={Id} built={BuiltUtc} version={Application.version} protocol={NetworkProtocol.Version} "
                + $"snapshotSchema={NetworkProtocol.SnapshotSchemaVersion} unity={Application.unityVersion} development={Debug.isDebugBuild}";
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            GameLog.Info(message);
#else
            Debug.Log(message);
#endif
        }
    }
}
