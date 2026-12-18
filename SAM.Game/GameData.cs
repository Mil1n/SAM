using System;
using System.Collections.Generic;
using System.Linq;
using SAM.API;
using SAM.Game.Stats;
using static SAM.Shared.Preferences;

namespace SAM.Game
{
    internal enum AchievementFilter { All, Locked, Unlocked, Edited }

    internal sealed class GameData
    {
        public List<AchievementInfo> Achievements { get; } = new();
        public List<StatInfo> Statistics { get; } = new();
        public int Pending => Achievements.Count(a => a.IsModified) + Statistics.Count(s => s.IsModified);
        public int Unavailable { get; private set; }

        public static GameData Read(GameSchema schema, IUserStats client)
        {
            var data = new GameData();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var def in schema.Achievements)
            {
                if (string.IsNullOrEmpty(def.Id) || !seen.Add(def.Id)) continue;
                if (client.GetAchievementAndUnlockTime(def.Id, out bool unlocked, out uint time))
                    data.Achievements.Add(new AchievementInfo(def, unlocked, time));
                else data.Unavailable++;
            }

            seen.Clear();
            foreach (var stat in schema.Statistics)
            {
                if (string.IsNullOrEmpty(stat.Id) || !seen.Add(stat.Id)) continue;
                if (stat is IntegerStatDefinition integer && client.GetStatValue(stat.Id, out int i))
                    data.Statistics.Add(new IntStatInfo(integer, i));
                else if (stat is FloatStatDefinition number && client.GetStatValue(stat.Id, out float f))
                    data.Statistics.Add(new FloatStatInfo(number, f));
                else data.Unavailable++;
            }
            return data;
        }

        public List<AchievementInfo> Filter(string search, AchievementFilter filter)
        {
            bool Matches(string value) => value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
            return Achievements.Where(a =>
                (filter switch
                {
                    AchievementFilter.Locked => !a.IsAchieved,
                    AchievementFilter.Unlocked => a.IsAchieved,
                    AchievementFilter.Edited => a.IsModified,
                    _ => true,
                }) && (Matches(a.Id) || Matches(a.Name) || Matches(a.Description))).ToList();
        }

        public IEnumerable<string> Preview()
        {
            foreach (var a in Achievements.Where(a => a.IsModified))
            {
                var operation = a.Selected ? L("Unlock", "Открыть") : L("Lock", "Закрыть");
                yield return $"{operation}    {a.Name}  [{a.Id}]";
            }
            foreach (var s in Statistics.Where(s => s.IsModified))
                yield return $"{s.DisplayName}  [{s.Id}]    {s.Original} → {s.Value}";
        }

        public void Discard()
        {
            foreach (var a in Achievements) a.Set(a.IsAchieved);
            foreach (var s in Statistics) s.Discard();
        }

        public bool MatchesSubmittedValues(GameData current)
        {
            var achievements = current.Achievements.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
            var statistics = current.Statistics.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);
            return Achievements.Where(a => a.IsModified).All(a =>
                achievements.TryGetValue(a.Id, out var saved) && a.Selected == saved.IsAchieved)
                && Statistics.Where(s => s.IsModified).All(s =>
                    statistics.TryGetValue(s.Id, out var saved) && s.Value == saved.Original);
        }

        // A true return from StoreStats only starts the request. Retain the draft until Steam responds.
        public void Submit(IUserStats client)
        {
            if (Pending == 0) throw new InvalidOperationException(L("No changes", "Нет изменений"));
            foreach (var a in Achievements.Where(a => a.IsModified))
            {
                if (a.IsProtected || !client.SetAchievement(a.Id, a.Selected))
                    throw new InvalidOperationException(a.Id);
            }
            foreach (var s in Statistics.Where(s => s.IsModified))
            {
                if (!s.Apply(client)) throw new InvalidOperationException(s.Id);
            }
            if (!client.StoreStats()) throw new InvalidOperationException("StoreStats");
        }
    }
}
