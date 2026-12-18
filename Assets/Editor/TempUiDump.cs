#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace FPS.TempTools
{
    static class TempUiDump
    {
        [MenuItem("Tools/Temp/Ui Dump")]
        static void Run()
        {
            var sb = new StringBuilder();
            var root = GameObject.Find("Canvas").transform.Find(File.ReadAllText("Temp/ui-req.txt").Trim());
            void Walk(Transform t, int depth)
            {
                var rt = t as RectTransform;
                var comps = string.Join(",", t.GetComponents<Component>().Where(c => c && !(c is Transform)).Select(c => c.GetType().Name));
                var txt = t.GetComponent<TMPro.TMP_Text>();
                sb.AppendLine($"{new string(' ', depth * 2)}{t.name} [{(t.gameObject.activeSelf ? "on" : "off")}] {comps}{(rt ? $" aMin={rt.anchorMin} aMax={rt.anchorMax} pos={rt.anchoredPosition} size={rt.sizeDelta}" : "")}{(txt ? " text='" + txt.text.Replace("\n", "|") + "'" : "")}");
                if (depth < 6) foreach (Transform c in t) Walk(c, depth + 1);
            }
            Walk(root, 0);
            File.WriteAllText("Temp/ui-dump.txt", sb.ToString());
        }
    }
}
#endif
