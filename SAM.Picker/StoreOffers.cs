using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using SAM.Shared;
using Json = System.Collections.Generic.Dictionary<string, object>;

namespace SAM.Picker
{
    internal enum OfferKind { None, Free, Giveaway }

    internal interface IOfferSource
    {
        Task<List<GameInfo>> Search(bool specials, CancellationToken token);
        Task<GameInfo> Lookup(uint id, CancellationToken token);
    }

    // Public, unauthenticated store data. Only Steam can grant a license or confirm a regional price.
    internal sealed class StoreOffers : IOfferSource
    {
        public const string Browse = "https://store.steampowered.com/search/?maxprice=free&category1=998";
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);
        private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline;
        private static readonly Regex Rows = new(@"<a\s+([^>]+)>(.*?)</a>", Options, Timeout);
        private static readonly Regex Title = new(@"<span\s+class=[""']title[""']\s*>(.*?)</span>", Options, Timeout);
        private static readonly Regex Tags = new("<[^>]+>", Options, Timeout);
        private static readonly Regex Free = new(@"\bfree(?: to play)?\b", Options, Timeout);

        public static bool TryAppId(string input, out uint id)
        {
            input = input.Trim();
            if (Uri.TryCreate(input, UriKind.Absolute, out var url) &&
                url.Scheme == Uri.UriSchemeHttps && url.Host == "store.steampowered.com" &&
                url.IsDefaultPort && url.UserInfo == "" && url.AbsolutePath.StartsWith("/app/", StringComparison.Ordinal))
                input = url.AbsolutePath.Split('/')[2];
            return uint.TryParse(input, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id != 0;
        }

        public async Task<List<GameInfo>> Search(bool specials, CancellationToken token)
        {
            string url = "https://store.steampowered.com/search/results/?start=0&count=50&maxprice=free" +
                "&category1=998&infinite=1&l=english" + (specials ? "&specials=1" : "");
            var bytes = await Downloads.GetAsync(url, token).ConfigureAwait(false);
            return ParseSearch(Encoding.UTF8.GetString(bytes), specials);
        }

        public async Task<GameInfo> Lookup(uint id, CancellationToken token)
        {
            var url = $"https://store.steampowered.com/api/appdetails?appids={id}&l=english";
            var bytes = await Downloads.GetAsync(url, token).ConfigureAwait(false);
            return ParseDetails(Encoding.UTF8.GetString(bytes), id);
        }

        private static Json Parse(string text) => new JavaScriptSerializer { RecursionLimit = 64, MaxJsonLength = 4194304 }
            .DeserializeObject(text) as Json ?? throw new InvalidDataException();

        private static object Get(Json json, string key) =>
            json != null && json.TryGetValue(key, out var value) ? value : null;

        private static GameInfo Offer(uint id, string name, OfferKind kind) => new(id, "normal")
        {
            Name = name.Trim(), Offer = kind,
            ImageUrl = $"https://cdn.cloudflare.steamstatic.com/steam/apps/{id}/capsule_184x69.jpg"
        };

        internal static GameInfo ParseDetails(string text, uint id)
        {
            var result = Get(Parse(text), id.ToString(CultureInfo.InvariantCulture)) as Json;
            if (result == null) throw new InvalidDataException();
            if (Get(result, "success") is not true || Get(result, "data") is not Json data ||
                Get(data, "type") as string != "game" || Get(data, "name") is not string name ||
                string.IsNullOrWhiteSpace(name)) return null;
            var price = Get(data, "price_overview") as Json;
            if (Get(price, "initial") is int initial && initial > 0 && Get(price, "final") is 0 &&
                Get(price, "discount_percent") is 100) return Offer(id, name, OfferKind.Giveaway);
            if (Get(data, "package_groups") is object[] groups)
            {
                foreach (var group in groups.OfType<Json>())
                {
                    if (Get(group, "subs") is not object[] subs) continue;
                    if (subs.OfType<Json>().Any(sub => Get(sub, "percent_savings") is 100 &&
                        Get(sub, "price_in_cents_with_discount") is 0)) return Offer(id, name, OfferKind.Giveaway);
                }
            }
            return Get(data, "is_free") is true && (price == null || Get(price, "final") is 0)
                ? Offer(id, name, OfferKind.Free) : null;
        }

        private static string Attribute(string html, string name) =>
            Regex.Match(html, @"\s" + name + @"\s*=\s*[""']([^""']*)[""']", Options, Timeout).Groups[1].Value;

        internal static List<GameInfo> ParseSearch(string text, bool specials)
        {
            var response = Parse(text);
            if (Get(response, "results_html") is not string html) throw new InvalidDataException();
            var results = new Dictionary<uint, GameInfo>();
            foreach (Match row in Rows.Matches(html))
            {
                string attributes = row.Groups[1].Value, body = row.Groups[2].Value;
                if (!uint.TryParse(Attribute(" " + attributes, "data-ds-appid"), NumberStyles.None,
                    CultureInfo.InvariantCulture, out uint id) || id == 0) continue;
                string item = Attribute(" " + attributes, "data-ds-itemkey");
                if (item != "" && item != "App_" + id && item != "app_" + id) continue;
                var title = Title.Match(body);
                if (!title.Success) continue;
                string name = WebUtility.HtmlDecode(Tags.Replace(title.Groups[1].Value, "")).Trim();
                if (name.Length == 0) continue;
                string price = Attribute(body, "data-price-final");
                if (price != "" && price != "0") continue;
                string description = WebUtility.HtmlDecode(Tags.Replace(body.Substring(title.Index + title.Length), " "));
                bool giveaway = price == "0" && (Attribute(body, "data-discount") == "100" || description.Contains("-100%"));
                if (!giveaway && (specials || !Free.IsMatch(description) ||
                    description.IndexOf("free weekend", StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                results[id] = Offer(id, name, giveaway ? OfferKind.Giveaway : OfferKind.Free);
            }
            if (!specials && results.Count == 0 && Get(response, "total_count") is not 0)
                throw new InvalidDataException();
            return results.Values.ToList();
        }
    }
}
