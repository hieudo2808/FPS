using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI.Editor
{
    /// <summary>Curated third-party artwork. All runtime references are serialized by the workshop.</summary>
    internal static class SurvivalUiArt
    {
        internal const string Root = "Assets/FPS/Features/UI/Content/Sprites/Survival/Curated/";

        internal static Sprite Get(string key)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + key + ".png");
            if (sprite == null) throw new InvalidOperationException("Missing curated UI sprite: " + key);
            return sprite;
        }

        internal static void Assign(Image image, string key, Color color, bool sliced = false)
        {
            image.sprite = Get(key);
            image.color = color;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1;
        }

        internal static bool IsSurface(string name)
        {
            return name == "SettingsShell" || name == "PlayOnlineModal" || name == "PauseShell"
                || name == "RosterPanel" || name == "MissionPanel" || name == "LobbyHeader";
        }
    }
}
