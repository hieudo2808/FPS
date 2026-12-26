using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace FPS.QaPlaytest
{
    /// QA-only: keeps every frame time in memory and, for slow frames, what the engine spent that frame on.
    /// Nothing touches the disk until the component is destroyed, so writing cannot cause the stalls it measures.
    public sealed class QaFrameRecorder : MonoBehaviour
    {
        const float SlowSeconds = .05f;
        public string folder, markers;
        readonly List<float> frames = new(200000);
        readonly StringBuilder slow = new(1 << 20);
        readonly List<(string name, ProfilerRecorder recorder)> recorders = new();
        IntPtr thread; long lastCpu; int lastGc; uint lastFaults;

        void Start()
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            var all = handles.Select(h => (handle: h, about: ProfilerRecorderHandle.GetDescription(h))).ToList();
            File.WriteAllLines(Path.Combine(folder, "markers.txt"), all.Select(a => $"{a.about.Category} | {a.about.Name} | {a.about.UnitType}").OrderBy(l => l));
            foreach (string name in (markers ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var found = all.FirstOrDefault(a => a.about.Name == name);
                if (found.about.Name != name) continue;
                var recorder = new ProfilerRecorder(found.handle, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.SumAllSamplesInFrame);
                recorder.Start();
                recorders.Add((name, recorder));
            }
            thread = GetCurrentThread();
            lastCpu = Cpu(); lastGc = GC.CollectionCount(0); lastFaults = Faults();
        }

        void Update()
        {
            // unscaledDeltaTime and LastValue both describe the frame that has just ended.
            float seconds = Time.unscaledDeltaTime;
            frames.Add(seconds);
            long cpu = Cpu(); int gc = GC.CollectionCount(0); uint faults = Faults();
            if (seconds >= SlowSeconds)
            {
                var state = CampaignMissionController.Instance ? CampaignMissionController.Instance.State : null;
                slow.Append($"{DateTime.Now:HH:mm:ss.fff}|frame={Time.frameCount}|ms={seconds * 1000:F0}|cpu={(cpu - lastCpu) / 10000}|faults={faults - lastFaults}|gc={gc - lastGc}|{state?.chapter}/{state?.phase}|enemies={EnemyAI.PressureRoster.Count}");
                foreach (var (name, recorder) in recorders)
                    if (recorder.LastValue is var value && (recorder.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds ? value > 0 : value > 2000000))
                        slow.Append(recorder.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds ? $"|{name}={value / 1000000}" : $"|{name}={value}");
                slow.Append('\n');
            }
            lastCpu = cpu; lastGc = gc; lastFaults = faults;
        }

        void OnDestroy()
        {
            foreach (var (_, recorder) in recorders) recorder.Dispose();
            string stamp = DateTime.Now.ToString("HHmmss");
            File.WriteAllText(Path.Combine(folder, $"slow-{stamp}.txt"), slow.ToString());
            File.WriteAllText(Path.Combine(folder, $"frames-{stamp}.txt"), string.Join("\n", frames.Select(f => (f * 1000).ToString("F2", System.Globalization.CultureInfo.InvariantCulture))));
        }

        long Cpu() => GetThreadTimes(thread, out _, out _, out long kernel, out long user) ? kernel + user : 0;

        static uint Faults()
        {
            var m = new MemoryCounters { size = (uint)Marshal.SizeOf<MemoryCounters>() };
            return K32GetProcessMemoryInfo(GetCurrentProcess(), ref m, m.size) ? m.pageFaults : 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryCounters { public uint size, pageFaults; public UIntPtr a, b, c, d, e, f, g, h; }
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool GetThreadTimes(IntPtr thread, out long created, out long exited, out long kernel, out long user);
        [DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(IntPtr process, ref MemoryCounters counters, uint size);
    }
}
