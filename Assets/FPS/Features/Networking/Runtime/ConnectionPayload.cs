using System.IO;
using System.Text;
using System;
using UnityEngine;

namespace FPS
{
    public enum ConnectionIntent : byte
    {
        NewPlayer,
        Reconnect
    }

    [Serializable]
    public struct ConnectionPayload
    {
        private const int BuildFieldBytes = 64;
        private const int PlayerIdFieldBytes = 64;
        private const int TokenFieldBytes = 64;
        private const int PlayerNameFieldBytes = 64;
        public const int EncodedSize = 2 + 1 + 8 + BuildFieldBytes + PlayerIdFieldBytes + TokenFieldBytes + PlayerNameFieldBytes;

        public ushort protocolVersion;
        public string buildVersion;
        public string unityPlayerId;
        public ConnectionIntent intent;
        public ulong sessionPlayerId;
        public string reconnectToken;
        public string playerName;

        public static byte[] Encode(ConnectionPayload payload)
        {
            var bytes = new byte[EncodedSize];
            bytes[0] = (byte)payload.protocolVersion;
            bytes[1] = (byte)(payload.protocolVersion >> 8);
            bytes[2] = (byte)payload.intent;
            WriteUInt64(bytes, 3, payload.sessionPlayerId);
            int offset = 11;
            WriteFixedUtf8(bytes, ref offset, BuildFieldBytes, payload.buildVersion);
            WriteFixedUtf8(bytes, ref offset, PlayerIdFieldBytes, payload.unityPlayerId);
            WriteFixedUtf8(bytes, ref offset, TokenFieldBytes, payload.reconnectToken);
            WriteFixedUtf8(bytes, ref offset, PlayerNameFieldBytes, payload.playerName);
            return bytes;
        }

        public static bool TryDecode(byte[] bytes, out ConnectionPayload payload)
        {
            payload = default;
            if (bytes == null || bytes.Length != EncodedSize)
                return false;

            try
            {
                payload.protocolVersion = (ushort)(bytes[0] | (bytes[1] << 8));
                payload.intent = (ConnectionIntent)bytes[2];
                payload.sessionPlayerId = ReadUInt64(bytes, 3);
                int offset = 11;
                payload.buildVersion = ReadFixedUtf8(bytes, ref offset, BuildFieldBytes);
                payload.unityPlayerId = ReadFixedUtf8(bytes, ref offset, PlayerIdFieldBytes);
                payload.reconnectToken = ReadFixedUtf8(bytes, ref offset, TokenFieldBytes);
                payload.playerName = ReadFixedUtf8(bytes, ref offset, PlayerNameFieldBytes);
                return payload.protocolVersion != 0
                    && Enum.IsDefined(typeof(ConnectionIntent), payload.intent)
                    && !string.IsNullOrWhiteSpace(payload.buildVersion)
                    && !string.IsNullOrWhiteSpace(payload.unityPlayerId);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void WriteFixedUtf8(byte[] destination, ref int offset, int fieldBytes, string value)
        {
            byte[] encoded = Encoding.UTF8.GetBytes(value ?? string.Empty);
            if (encoded.Length > fieldBytes - 1)
                throw new ArgumentException($"Connection field exceeds {fieldBytes - 1} UTF-8 bytes.");

            destination[offset] = (byte)encoded.Length;
            Buffer.BlockCopy(encoded, 0, destination, offset + 1, encoded.Length);
            offset += fieldBytes;
        }

        private static string ReadFixedUtf8(byte[] source, ref int offset, int fieldBytes)
        {
            int length = source[offset];
            if (length > fieldBytes - 1)
                throw new FormatException("Invalid fixed UTF-8 field length.");

            string value = Encoding.UTF8.GetString(source, offset + 1, length);
            offset += fieldBytes;
            return value;
        }

        private static void WriteUInt64(byte[] destination, int offset, ulong value)
        {
            for (int i = 0; i < 8; i++)
                destination[offset + i] = (byte)(value >> (i * 8));
        }

        private static ulong ReadUInt64(byte[] source, int offset)
        {
            ulong value = 0;
            for (int i = 0; i < 8; i++)
                value |= (ulong)source[offset + i] << (i * 8);
            return value;
        }
    }

    public static class BuildIdentity
    {
        public const string FileName = "BuildIdentity.txt";

        // ConnectionPayload reserves one byte of its 64-byte build field for the length.
        private static readonly Lazy<(string Id, string BuiltUtc)> identity = new(ReadIdentity);

        public static string Id => identity.Value.Id;
        public static string BuiltUtc => identity.Value.BuiltUtc;
        public static string MenuLabel => $"{Application.version} · {Id} · Protocol {NetworkProtocol.Version}";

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
