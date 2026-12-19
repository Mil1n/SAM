using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using SAM.API.Types;
using SAM.Shared;

namespace SAM.Game
{
    internal static class BatchUnlock
    {
        // SteamAppId belongs to the process. Each instance handles one game and exits.
        internal delegate BatchResult Job(uint id, ulong user, Func<bool> approve);

        public static void Listen(Job run = null)
        {
            if (!Console.IsInputRedirected || !Console.IsOutputRedirected) return;
            // Windows can prepend a byte-order mark to redirected input depending on the console code page.
            using var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8, true);
            using var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
            Worker(input, output, run ?? SteamJob);
        }

        internal static void Worker(TextReader input, TextWriter output, Job run)
        {
            var job = input.ReadLine()?.Split(' ');
            if (job?.Length != 2 || !uint.TryParse(job[0], NumberStyles.None, CultureInfo.InvariantCulture, out uint id) ||
                !ulong.TryParse(job[1], NumberStyles.None, CultureInfo.InvariantCulture, out ulong user) ||
                id == 0 || user == 0)
            {
                output.WriteLine(new BatchResult(Outcome.Unavailable));
                return;
            }
            var result = run(id, user, () =>
            {
                output.WriteLine("READY");
                output.Flush();
                return input.ReadLine() == "APPLY";
            });
            output.WriteLine(result);
        }

        private static BatchResult SteamJob(uint id, ulong user, Func<bool> approve)
        {
            try
            {
                using var client = new API.Client();
                client.Initialize(id);
                bool SameSession() => client.SteamUser.GetSteamId() == user && client.SteamUtils.GetAppId() == id;
                if (!SameSession()) return new BatchResult(Outcome.SessionChanged);
                if (!client.SteamApps008.IsSubscribedApp(id)) return new BatchResult(Outcome.Unavailable);
                return Run(new SteamGame(client, id), user,
                    () => approve() && SameSession() && client.SteamApps008.IsSubscribedApp(id));
            }
            catch (Exception) { return new BatchResult(Outcome.Failed); }
        }

        internal static BatchResult Run(IGame game, ulong user, Func<bool> approve)
        {
            if (user == 0 || game.User != user) return new BatchResult(Outcome.SessionChanged);
            var request = new SteamRequest(game.Id, user);
            bool ok = false, submitted = false;
            void Received(UserStatsReceived data)
            {
                if (!request.Matches(data)) return;
                ok = data.Result == 1;
                request.Finish();
            }
            void Stored(UserStatsStored data)
            {
                if (!request.Matches(data)) return;
                ok = data.Result == 1;
                request.Finish();
            }
            bool Wait()
            {
                while (request.Busy)
                {
                    if (request.Expired(DateTime.UtcNow)) return false;
                    game.Poll();
                    if (request.Busy) Thread.Sleep(40);
                }
                return ok;
            }
            bool Load()
            {
                request.Begin(RequestKind.Load);
                return game.Request() && Wait();
            }

            game.Received += Received;
            game.Stored += Stored;
            try
            {
                if (!Load()) return new BatchResult(Outcome.Failed);
                var data = game.Read();
                if (data.Pending != 0) return new BatchResult(Outcome.Failed);
                foreach (var achievement in data.Achievements) achievement.Set(true);
                int count = data.Pending;
                if (count == 0) return new BatchResult(data.Unavailable > 0 ? Outcome.Unavailable : Outcome.Skipped);
                if (!approve()) return new BatchResult(Outcome.Cancelled);
                if (game.User != user) return new BatchResult(Outcome.SessionChanged);

                request.Begin(RequestKind.Store);
                submitted = true;
                game.Submit(data);
                if (!Wait() || !Load() || !data.MatchesSubmittedValues(game.Read()))
                    return new BatchResult(Outcome.Unconfirmed);
                return new BatchResult(Outcome.Verified, count);
            }
            catch (Exception) { return new BatchResult(submitted ? Outcome.Unconfirmed : Outcome.Failed); }
            finally
            {
                game.Received -= Received;
                game.Stored -= Stored;
            }
        }
    }
}
