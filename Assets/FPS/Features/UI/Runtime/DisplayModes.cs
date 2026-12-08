using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    public enum DisplayWindowMode { Windowed, Borderless, Fullscreen }

    internal static class DisplayModes
    {
        public static int SecondsRemaining(float deadline, float now) =>
            Mathf.Max(0, Mathf.CeilToInt(deadline - now));

        public const float ConfirmSeconds = 10f;

        public static DisplayWindowMode ReadMode(int mode, bool? legacyFullscreen) =>
            mode is >= 0 and <= 2 ? (DisplayWindowMode)mode :
            legacyFullscreen == false ? DisplayWindowMode.Windowed : DisplayWindowMode.Borderless;

        public static FullScreenMode ToScreenMode(DisplayWindowMode mode) => mode switch
        {
            DisplayWindowMode.Windowed => FullScreenMode.Windowed,
            DisplayWindowMode.Fullscreen => FullScreenMode.ExclusiveFullScreen,
            _ => FullScreenMode.FullScreenWindow
        };

        public static List<Resolution> Collect(Resolution[] available, Resolution desktop, int width, int height)
        {
            var sizes = new Dictionary<(int, int), Resolution>();
            foreach (Resolution mode in available)
                Add(mode);
            Add(desktop);
            if (!sizes.ContainsKey((width, height)))
                Add(new Resolution { width = width, height = height });

            var result = new List<Resolution>(sizes.Values);
            result.Sort((a, b) => a.width == b.width ? a.height.CompareTo(b.height) : a.width.CompareTo(b.width));
            return result;

            void Add(Resolution mode)
            {
                if (mode.width <= 0 || mode.height <= 0) return;
                var size = (mode.width, mode.height);
                if (!sizes.TryGetValue(size, out Resolution previous) ||
                    mode.refreshRateRatio.value > previous.refreshRateRatio.value)
                    sizes[size] = mode;
            }
        }
    }
}
