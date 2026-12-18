using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.QaPlaytest
{
    /// <summary>
    /// Temporary QA probe: listens to the Multiplayer Tools metric frames NGO dispatches after each send pass
    /// and writes one line per second to persistentDataPath/qa-traffic-PID.jsonl (bytes by message type,
    /// RPC/NetworkVariable bytes by behaviour, peak bytes in one frame, spawned objects by name, queue errors).
    /// </summary>
    public sealed class QaNetTraffic : MonoBehaviour
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static int sendFull, recvFull;

        readonly Dictionary<string, long> bytes = new();
        readonly Dictionary<string, int> counts = new();
        readonly Dictionary<Type, PropertyInfo[]> props = new();
        string path;
        Delegate handler;
        EventInfo publisher;
        long frameSent, frameSentMax, windowSent;
        int frames, capHits, frameEvents;
        float dtMax, nextFlush;

        void Awake()
        {
            path = Path.Combine(Application.persistentDataPath, $"qa-traffic-{Process.GetCurrentProcess().Id}.jsonl");
            Application.logMessageReceivedThreaded += OnLog;
            Type t = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("Unity.Multiplayer.Tools.MetricEvents.MetricEventPublisher", false))
                .FirstOrDefault(x => x != null);
            publisher = t?.GetEvent("OnMetricsReceived", Any);
            if (publisher == null) { UnityEngine.Debug.LogWarning("[QA traffic] MetricEventPublisher not found"); return; }
            handler = Delegate.CreateDelegate(publisher.EventHandlerType, this, GetType().GetMethod(nameof(OnMetrics), Any));
            publisher.GetAddMethod(true).Invoke(null, new object[] { handler });
        }

        void OnDestroy()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            if (publisher != null && handler != null) publisher.GetRemoveMethod(true).Invoke(null, new object[] { handler });
        }

        static void OnLog(string message, string stack, LogType type)
        {
            if (message == null) return;
            if (message.Contains("send queue full")) Interlocked.Increment(ref sendFull);
            else if (message.Contains("Receive queue is full")) Interlocked.Increment(ref recvFull);
        }

        PropertyInfo[] Props(Type t)
        {
            if (!props.TryGetValue(t, out var p)) props[t] = p = t.GetProperties(Any);
            return p;
        }

        object Get(object o, string name) => Props(o.GetType()).FirstOrDefault(p => p.Name == name)?.GetValue(o);

        void Add(string key, long b)
        {
            bytes.TryGetValue(key, out long v); bytes[key] = v + b;
            counts.TryGetValue(key, out int c); counts[key] = c + 1;
        }

        void OnMetrics(object collection)
        {
            frameEvents = 0;
            if (Get(collection, "Metrics") is not IEnumerable metrics) return;
            foreach (object metric in metrics)
            {
                string name = Get(metric, "Name") as string ?? "?";
                if (Get(metric, "Values") is IEnumerable values)
                {
                    if (!name.EndsWith("Sent", StringComparison.Ordinal)) continue;
                    foreach (object e in values)
                    {
                        frameEvents++;
                        long b = Convert.ToInt64(Get(e, "BytesCount") ?? 0L);
                        string kind = Get(e, "NetworkBehaviourName")?.ToString();
                        string label = Get(e, "Name")?.ToString();
                        string obj = Get(e, "NetworkId") is { } id ? Get(id, "Name")?.ToString() : null;
                        string key = kind != null ? $"{name}|{kind}.{label}" : obj != null ? $"{name}|{obj}" : $"{name}|{label}";
                        Add(key, b);
                    }
                }
                else if (Get(metric, "Value") is long v && v > 0 && name.Contains("Sent"))
                {
                    Add("C|" + name, v);
                    if (name.Contains("Bytes")) frameSent += v;
                }
            }
            if (frameEvents >= 1000) capHits++;
        }

        void LateUpdate()
        {
            frames++;
            dtMax = Mathf.Max(dtMax, Time.unscaledDeltaTime);
            frameSentMax = Math.Max(frameSentMax, frameSent);
            windowSent += frameSent; frameSent = 0;
            if (Time.unscaledTime < nextFlush) return;
            nextFlush = Time.unscaledTime + 1f;
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening) Flush(nm);
            bytes.Clear(); counts.Clear(); frames = 0; dtMax = 0; frameSentMax = 0; windowSent = 0; capHits = 0;
        }

        void Flush(NetworkManager nm)
        {
            var sb = new StringBuilder(2048);
            sb.Append($"{{\"t\":\"{DateTime.Now:HH:mm:ss}\",\"scene\":\"{SceneManager.GetActiveScene().name}\",\"srv\":{(nm.IsServer ? 1 : 0)}");
            sb.Append($",\"peers\":{(nm.IsServer ? nm.ConnectedClientsIds.Count : 1)},\"frames\":{frames},\"dtMax\":{dtMax:0.000}");
            sb.Append($",\"sent\":{windowSent},\"frameMax\":{frameSentMax},\"capHits\":{capHits}");
            sb.Append($",\"sendFull\":{Interlocked.Exchange(ref sendFull, 0)},\"recvFull\":{Interlocked.Exchange(ref recvFull, 0)}");
            sb.Append(",\"by\":{");
            bool first = true;
            foreach (var kv in bytes.OrderByDescending(k => k.Value).Take(25))
            {
                if (!first) sb.Append(','); first = false;
                sb.Append($"\"{kv.Key.Replace("\"", "'")}\":[{kv.Value},{counts[kv.Key]}]");
            }
            sb.Append("},\"objs\":{");
            first = true;
            foreach (var g in nm.SpawnManager.SpawnedObjectsList.Where(o => o).GroupBy(o => o.name.Replace("(Clone)", "").Trim()).OrderByDescending(g => g.Count()).Take(15))
            {
                if (!first) sb.Append(','); first = false;
                sb.Append($"\"{g.Key.Replace("\"", "'")}\":{g.Count()}");
            }
            sb.Append("}}");
            try { File.AppendAllText(path, sb.Append('\n').ToString()); }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[QA traffic] " + e.Message); }
        }
    }
}
