using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using SAM.Shared;

namespace SAM.Game
{
    // One SteamAppId per helper. This mode never requests or stores achievements or statistics.
    internal static class CardSession
    {
        internal delegate CardState Run(uint appId, ulong owner, TimeSpan duration, Task stop, Action ready);

        public static void Listen(Run run = null)
        {
            if (!Console.IsInputRedirected || !Console.IsOutputRedirected) return;
            using var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8, true);
            using var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
            Worker(input, output, run ?? SteamSession);
        }

        internal static void Worker(TextReader input, TextWriter output, Run run)
        {
            var fields = input.ReadLine()?.Split(' ');
            if (fields?.Length != 3 ||
                !uint.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out uint id) || id == 0 ||
                !ulong.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out ulong owner) || owner == 0 ||
                !int.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out int minutes) ||
                minutes < 1 || minutes > 240)
            {
                output.WriteLine(CardState.Unavailable);
                return;
            }

            // A stop message and a closed pipe (picker exit) both end the session.
            var stop = Task.Run(() => input.ReadLine());
            var result = run(id, owner, TimeSpan.FromMinutes(minutes), stop, () => output.WriteLine(CardState.Running));
            output.WriteLine(result);
        }

        private static CardState SteamSession(uint id, ulong owner, TimeSpan duration, Task stop, Action ready)
        {
            try
            {
                using var client = new API.Client();
                client.Initialize(id);
                return Hold(duration, stop, ready, () =>
                {
                    client.RunCallbacks(false);
                    if (!client.SteamUser.IsLoggedIn() || client.SteamUser.GetSteamId() != owner ||
                        client.SteamUtils.GetAppId() != id) return CardState.SessionChanged;
                    return client.SteamApps008.IsSubscribedApp(id) ? CardState.Running : CardState.Unavailable;
                });
            }
            catch (Exception) { return CardState.Failed; }
        }

        internal static CardState Hold(TimeSpan duration, Task stop, Action ready, Func<CardState> poll)
        {
            var elapsed = Stopwatch.StartNew();
            bool started = false;
            while (!stop.IsCompleted)
            {
                var state = poll();
                if (state != CardState.Running) return state;
                if (!started) { ready(); started = true; }
                var left = duration - elapsed.Elapsed;
                if (left <= TimeSpan.Zero) return CardState.Finished;
                if (stop.Wait((int)Math.Min(1000, Math.Ceiling(left.TotalMilliseconds)))) break;
            }
            return CardState.Stopped;
        }
    }
}
