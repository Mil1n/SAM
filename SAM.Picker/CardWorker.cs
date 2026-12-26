using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SAM.Shared;

namespace SAM.Picker
{
    internal static class CardWorker
    {
        public delegate Task<CardState> Launch(uint game, ulong owner, int minutes, IProgress<CardState> progress,
            CancellationToken stop);

        public static Task<CardState> Start(uint game, ulong owner, int minutes, IProgress<CardState> progress,
            CancellationToken stop) => Task.Run(() =>
                Run(Path.Combine(Application.StartupPath, "SAM.Game.exe"), "--cards", game, owner, minutes, progress, stop));

        internal static CardState Run(string executable, string args, uint game, ulong owner, int minutes,
            IProgress<CardState> progress, CancellationToken stop)
        {
            if (stop.IsCancellationRequested) return CardState.Stopped;
            var start = new ProcessStartInfo(executable, args)
            {
                UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8, CreateNoWindow = true
            };
            using var worker = Process.Start(start);
            try
            {
                worker.StandardInput.WriteLine(FormattableString.Invariant($"{game} {owner} {minutes}"));
                var line = worker.StandardOutput.ReadLineAsync();
                var remaining = TimeSpan.FromSeconds(30);
                var elapsed = Stopwatch.StartNew();
                bool running = false, stopping = false;
                while (true)
                {
                    if (!stopping && stop.IsCancellationRequested)
                    {
                        stopping = true;
                        worker.StandardInput.Close();
                        remaining = TimeSpan.FromSeconds(5);
                        elapsed.Restart();
                    }
                    if (elapsed.Elapsed > remaining) return CardState.Failed;
                    if (!line.Wait(200)) continue;
                    if (!Enum.TryParse(line.Result, out CardState state) || !Enum.IsDefined(typeof(CardState), state))
                        return CardState.Failed;
                    if (state != CardState.Running)
                    {
                        if (!stopping) worker.StandardInput.Close();
                        if (!worker.WaitForExit(5000) || worker.ExitCode != 0 ||
                            state == CardState.Finished && !running) return CardState.Failed;
                        return state;
                    }
                    if (running) return CardState.Failed;
                    running = true;
                    if (!stopping)
                    {
                        progress.Report(state);
                        remaining = TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(10);
                        elapsed.Restart();
                    }
                    line = worker.StandardOutput.ReadLineAsync();
                }
            }
            finally
            {
                // A hung native Steam call must not outlive the session's time limit.
                if (!worker.HasExited)
                {
                    worker.Kill();
                    worker.WaitForExit(5000);
                }
            }
        }
    }
}
