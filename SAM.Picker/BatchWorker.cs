using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SAM.Shared;

namespace SAM.Picker
{
    internal static class BatchWorker
    {
        public static Task<BatchResult> Start(uint id, ulong user, CancellationToken token) =>
            Task.Run(() => Run(Path.Combine(Application.StartupPath, "SAM.Game.exe"), "--batch", id, user, token));

        internal static BatchResult Run(string executable, string arguments, uint id, ulong user, CancellationToken token)
        {
            var start = new ProcessStartInfo(executable, arguments)
            {
                UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true
            };
            using var worker = Process.Start(start);
            bool approved = false;
            try
            {
                string Receive(int seconds)
                {
                    var line = worker.StandardOutput.ReadLineAsync();
                    if (!line.Wait(TimeSpan.FromSeconds(seconds))) throw new TimeoutException();
                    return line.Result;
                }
                worker.StandardInput.WriteLine(FormattableString.Invariant($"{id} {user}"));
                string message = Receive(45);
                if (message == "READY")
                {
                    approved = !token.IsCancellationRequested;
                    worker.StandardInput.WriteLine(approved ? "APPLY" : "STOP");
                    message = Receive(75);
                }
                if (!worker.WaitForExit(5000) || worker.ExitCode != 0) throw new IOException();
                var result = BatchResult.Parse(message);
                if (result.Status == Outcome.Verified && !approved) throw new InvalidDataException();
                return result;
            }
            catch (Exception)
            {
                // Never retry an interrupted write. Only terminate this picker-owned helper.
                if (!worker.HasExited)
                {
                    worker.Kill();
                    worker.WaitForExit(5000);
                }
                return new BatchResult(approved ? Outcome.Unconfirmed : Outcome.Failed);
            }
        }
    }
}
