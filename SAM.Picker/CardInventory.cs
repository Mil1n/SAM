using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using SAM.Shared;
using Json = System.Collections.Generic.Dictionary<string, object>;

namespace SAM.Picker
{
    internal readonly struct CardCount
    {
        public int Regular { get; }
        public int Foil { get; }
        public int Total => checked(Regular + Foil);

        public CardCount(int regular, int foil)
        {
            Regular = regular;
            Foil = foil;
        }
    }

    // Only public Steam Community inventory data. No cookies or account credentials are needed.
    internal static class CardInventory
    {
        public static Task<CardCount> Read(ulong user, uint appId, CancellationToken token) =>
            Read(user, appId, token, Downloads.GetAsync);

        internal static async Task<CardCount> Read(ulong user, uint appId, CancellationToken token,
            Func<string, CancellationToken, Task<byte[]>> download)
        {
            if (user == 0 || appId == 0) throw new ArgumentOutOfRangeException();
            string url = FormattableString.Invariant($"https://steamcommunity.com/inventory/{user}/753/6?l=english&count=1000");
            var ids = new HashSet<string>();
            var cursors = new HashSet<ulong>();
            var descriptions = new Dictionary<string, Kind>();
            int regular = 0, foil = 0;
            string cursor = "";
            for (int page = 0; page < 20; page++)
            {
                token.ThrowIfCancellationRequested();
                var bytes = await download(url + cursor, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                var json = new JavaScriptSerializer { RecursionLimit = 32, MaxJsonLength = 16 * 1024 * 1024 }
                    .DeserializeObject(Encoding.UTF8.GetString(bytes)) as Json;
                if (Get(json, "success") is not (1 or true)) throw new InvalidDataException();
                if (page == 0 && Get(json, "total_inventory_count") is 0 &&
                    Get(json, "assets") is null or object[] { Length: 0 } && Get(json, "more_items") is null or 0 or false)
                    return new CardCount(0, 0);

                foreach (var item in Entries(json, "descriptions"))
                    descriptions[Key(item)] = Classify(item, appId);

                foreach (var asset in Entries(json, "assets"))
                {
                    if (!ids.Add(Required(asset, "assetid"))) continue;
                    if (!descriptions.TryGetValue(Key(asset), out var kind)) throw new InvalidDataException();
                    if (kind == Kind.Other) continue;
                    if (!int.TryParse(Required(asset, "amount"), NumberStyles.None, CultureInfo.InvariantCulture,
                        out int quantity) || quantity <= 0) throw new InvalidDataException();
                    if (kind == Kind.Foil) foil = checked(foil + quantity);
                    else regular = checked(regular + quantity);
                }

                if (Get(json, "more_items") is null or 0 or false)
                {
                    // A partial response must not be reported as a successful count.
                    if (Get(json, "total_inventory_count") is int total && ids.Count != total)
                        throw new InvalidDataException();
                    return new CardCount(regular, foil);
                }
                if (!ulong.TryParse(Required(json, "last_assetid"), NumberStyles.None, CultureInfo.InvariantCulture,
                    out ulong next) || next == 0 || !cursors.Add(next)) throw new InvalidDataException();
                cursor = "&start_assetid=" + next.ToString(CultureInfo.InvariantCulture);
            }
            throw new InvalidDataException();
        }

        private enum Kind { Other, Regular, Foil }

        private static Kind Classify(Json item, uint appId)
        {
            if (Get(item, "tags") is not object[] values) return Kind.Other;
            string Tag(string name) => Get(values.OfType<Json>().FirstOrDefault(
                t => Get(t, "category") as string == name), "internal_name") as string;
            if (Tag("item_class") != "item_class_2") return Kind.Other;
            var id = appId.ToString(CultureInfo.InvariantCulture);
            string game = Tag("Game");
            if (game != null ? game != "app_" + id : Get(item, "market_fee_app")?.ToString() != id)
                return Kind.Other;
            return Tag("cardborder") == "cardborder_1" ? Kind.Foil : Kind.Regular;
        }

        private static string Key(Json data) => Required(data, "classid") + "/" + (Get(data, "instanceid") ?? "0");

        private static object Get(Json json, string key) =>
            json != null && json.TryGetValue(key, out var value) ? value : null;

        private static string Required(Json data, string key) =>
            Get(data, key)?.ToString() ?? throw new InvalidDataException();

        private static IEnumerable<Json> Entries(Json data, string key)
        {
            if (Get(data, key) is not object[] list) throw new InvalidDataException();
            foreach (var item in list) yield return item as Json ?? throw new InvalidDataException();
        }
    }
}
