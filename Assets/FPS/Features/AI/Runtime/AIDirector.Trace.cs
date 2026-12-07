using System;
using System.IO;
using UnityEngine;

namespace FPS
{
    /// <summary>Server-side DDA trace (QA audit D1-04): appends every evaluation to a CSV file.</summary>
    public partial class AIDirector
    {
        private bool traceSubscribed;
        private bool traceFailed;

        /// <summary>The CSV file of this Director's run; null until the first evaluation is written.</summary>
        public string TracePath { get; private set; }

        private void SubscribeTrace()
        {
            if (traceSubscribed || !IsServer) return;
            EvaluationCompleted += WriteTrace;
            traceSubscribed = true;
        }

        private void UnsubscribeTrace()
        {
            if (!traceSubscribed) return;
            EvaluationCompleted -= WriteTrace;
            traceSubscribed = false;
        }

        private void WriteTrace(DirectorEvaluationRecord record)
        {
            if (traceFailed || record == null) return;
            try
            {
                string directory = Path.Combine(Application.persistentDataPath, "DirectorTrace");
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, DirectorEvaluationCsv.FileName(record.RunId));
                bool newFile = !File.Exists(path);
                using (var writer = new StreamWriter(path, append: true))
                {
                    if (newFile) writer.WriteLine(DirectorEvaluationCsv.Header);
                    foreach (string row in DirectorEvaluationCsv.ToRows(record, adaptiveStateMachine?.Phase ?? DirectorPhase.Calm))
                        writer.WriteLine(row);
                }
                TracePath = path;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Logged once; the trace must never disturb the match.
                traceFailed = true;
                Debug.LogWarning("Director trace disabled: " + e.Message);
            }
        }
    }
}
