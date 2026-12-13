using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.ComponentModel;
using System.Runtime.InteropServices;
#endif

namespace FPS
{
    public static class ProductMigration
    {
        public const string Marker = "ProductMigrated.v1";
        private const string LegacyProduct = "FPS";
        private const string Product = "Outbreak Protocol";
        private const string ProfileKey = "OnlineAuthenticationProfile";
        private const string LegacyRegistryPath = @"Software\HieuDHM\FPS";
        private static readonly UTF8Encoding Utf8 = new(false, true);

        private enum PreferenceKind { Int, Float, String }

        private static readonly Dictionary<string, PreferenceKind> KnownKeys = new(StringComparer.Ordinal)
        {
            { "GraphicsQuality", PreferenceKind.Int }, { "ResolutionWidth", PreferenceKind.Int },
            { "ResolutionHeight", PreferenceKind.Int }, { "Fullscreen", PreferenceKind.Int },
            { "ResolutionConfigured", PreferenceKind.Int }, { "WindowMode", PreferenceKind.Int },
            { "ReduceMotion", PreferenceKind.Int }, { "HighContrast", PreferenceKind.Int },
            { "MouseSensitivity", PreferenceKind.Float }, { "MouseSensitivity.v2", PreferenceKind.Float },
            { "FieldOfView", PreferenceKind.Float }, { "Brightness", PreferenceKind.Float },
            { "sfx", PreferenceKind.Float }, { "sfx.v2", PreferenceKind.Float },
            { "music", PreferenceKind.Float }, { "music.v2", PreferenceKind.Float },
            { "master", PreferenceKind.Float }, { "master.v2", PreferenceKind.Float },
            { "HudPanelOpacity", PreferenceKind.Float }, { "InputBindings", PreferenceKind.String },
            { ProfileKey, PreferenceKind.String }, { "PlayerName", PreferenceKind.String }
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Migrate()
        {
            if (Application.productName != Product || PlayerPrefs.HasKey(Marker)) return;

            var legacy = LegacyCheckpointPath(CampaignCheckpoint.SavePath);
            try { CopyCheckpoints(legacy, CampaignCheckpoint.SavePath); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { Debug.LogWarning("Outbreak Protocol could not copy the legacy checkpoint."); }

            MigratePreferences();
            PlayerPrefs.SetInt(Marker, 1);
            PlayerPrefs.Save();
        }

        public static string LegacyCheckpointPath(string destination)
        {
            var checkpoint = new FileInfo(destination);
            return Path.Combine(checkpoint.Directory.Parent.FullName, LegacyProduct, checkpoint.Name);
        }

        public static void CopyCheckpoints(string source, string destination)
        {
            foreach (string suffix in new[] { "", ".previous" })
            {
                string target = destination + suffix;
                if (File.Exists(target) || File.Exists(target + ".completed") || !File.Exists(source + suffix)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                string staged = target + ".migration-" + Guid.NewGuid().ToString("N");
                try
                {
                    File.Copy(source + suffix, staged);
                    try { File.Move(staged, target); }
                    catch (IOException) when (File.Exists(target)) { }
                }
                finally { File.Delete(staged); }
            }
        }

        public static string LegacyPreferenceKey(string registryName)
        {
            int hash = registryName.LastIndexOf("_h", StringComparison.Ordinal);
            if (hash > 0 && uint.TryParse(registryName.AsSpan(hash + 2), System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out _))
                return registryName.Substring(0, hash);
            return registryName;
        }

        public static bool TryDecodePreference(string key, uint registryType, byte[] data, out object value)
        {
            value = null;
            if (!KnownKeys.TryGetValue(key, out var kind))
            {
                if (!key.StartsWith("Input_", StringComparison.Ordinal)) return false;
                kind = PreferenceKind.String;
            }
            return TryDecode(kind, registryType, data, out value);
        }

        private static bool TryDecode(PreferenceKind kind, uint registryType, byte[] data, out object value)
        {
            value = null;
            if (kind == PreferenceKind.Int && registryType == 4 && data.Length == sizeof(int))
                value = BinaryPrimitives.ReadInt32LittleEndian(data);
            else if (kind == PreferenceKind.Float && registryType == 3 && data.Length == sizeof(double))
            {
                var number = (float)BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(data));
                if (float.IsFinite(number)) value = number;
            }
            // Windows PlayerPrefs can store a float as raw IEEE 754 bits in a DWORD.
            else if (kind == PreferenceKind.Float && (registryType == 3 || registryType == 4) && data.Length == sizeof(float))
            {
                var number = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(data));
                if (float.IsFinite(number)) value = number;
            }
            else if (kind == PreferenceKind.String && (registryType == 3 || registryType == 1))
            {
                try { value = (registryType == 3 ? Utf8 : Encoding.Unicode).GetString(data).TrimEnd('\0'); }
                catch (DecoderFallbackException) { }
            }
            return value != null;
        }

        private static void MigratePreferences()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                using var root = LegacyKey.Open(LegacyRegistryPath);
                if (root == null) return;
                bool malformed = false;
                var names = root.GetValueNames();
                foreach (string name in names)
                {
                    string key = LegacyPreferenceKey(name);
                    if ((!KnownKeys.ContainsKey(key) && !key.StartsWith("Input_", StringComparison.Ordinal))
                        || PlayerPrefs.HasKey(key)) continue;
                    var data = ReadValue(root.Handle, name, out uint registryType);
                    if (!TryDecodePreference(key, registryType, data, out object value))
                    {
                        malformed = true;
                        continue;
                    }
                    switch (value)
                    {
                        case int integer: PlayerPrefs.SetInt(key, integer); break;
                        case float real: PlayerPrefs.SetFloat(key, real); break;
                        case string text: PlayerPrefs.SetString(key, text); break;
                    }
                }

                // Checkpoint owners are keyed by the UGS identity. Keep the same
                // cached identity when an anonymous player updates the product.
                string prefix = $"{Application.cloudProjectId}.{PlayerPrefs.GetString(ProfileKey, "default")}.unity.services.authentication.";
                foreach (string name in names)
                {
                    string key = LegacyPreferenceKey(name);
                    if ((key != prefix + "session_token" && key != prefix + "player_id") || PlayerPrefs.HasKey(key)) continue;
                    var data = ReadValue(root.Handle, name, out uint registryType);
                    if (TryDecode(PreferenceKind.String, registryType, data, out var value))
                        PlayerPrefs.SetString(key, (string)value);
                    else malformed = true;
                }
                if (malformed) WarnPreferences();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException
                or Win32Exception or DllNotFoundException or EntryPointNotFoundException)
            { WarnPreferences(); }
            PlayerPrefs.Save();
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private static void WarnPreferences() => Debug.LogWarning("Outbreak Protocol could not read some legacy preferences. Defaults will be used for missing settings.");

        // The player profile (.NET Standard 2.1) has no Microsoft.Win32.Registry, so read the
        // legacy PlayerPrefs key through advapi32 directly.
        private sealed class LegacyKey : IDisposable
        {
            private static readonly IntPtr CurrentUser = new IntPtr(unchecked((int)0x80000001));
            private const int KeyRead = 0x20019;
            private const int FileNotFound = 2;
            private const int NoMoreItems = 259;

            public IntPtr Handle { get; private set; }

            public static LegacyKey Open(string path)
            {
                int result = RegOpenKeyExW(CurrentUser, path, 0, KeyRead, out IntPtr handle);
                if (result == FileNotFound) return null;
                if (result != 0) throw new Win32Exception(result);
                return new LegacyKey { Handle = handle };
            }

            public string[] GetValueNames()
            {
                var names = new List<string>();
                var buffer = new StringBuilder(16384);
                for (uint index = 0; ; index++)
                {
                    uint length = (uint)buffer.Capacity;
                    int result = RegEnumValueW(Handle, index, buffer, ref length, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                    if (result == NoMoreItems) break;
                    if (result != 0) throw new Win32Exception(result);
                    names.Add(buffer.ToString(0, (int)length));
                }
                return names.ToArray();
            }

            public void Dispose()
            {
                if (Handle == IntPtr.Zero) return;
                RegCloseKey(Handle);
                Handle = IntPtr.Zero;
            }
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegOpenKeyExW(IntPtr key, string subKey, uint options, int desired, out IntPtr result);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegEnumValueW(IntPtr key, uint index, StringBuilder name, ref uint nameLength,
            IntPtr reserved, IntPtr type, IntPtr data, IntPtr dataLength);

        [DllImport("advapi32.dll", ExactSpelling = true)]
        private static extern int RegCloseKey(IntPtr key);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegQueryValueExW(IntPtr key, string valueName, IntPtr reserved,
            out uint type, [Out] byte[] data, ref uint size);

        private static byte[] ReadValue(IntPtr root, string name, out uint type)
        {
            uint size = 0;
            int result = RegQueryValueExW(root, name, IntPtr.Zero, out type, null, ref size);
            if (result != 0) throw new Win32Exception(result);
            var bytes = new byte[size];
            result = RegQueryValueExW(root, name, IntPtr.Zero, out type, bytes, ref size);
            if (result != 0) throw new Win32Exception(result);
            Array.Resize(ref bytes, (int)size);
            return bytes;
        }
#endif
    }
}
