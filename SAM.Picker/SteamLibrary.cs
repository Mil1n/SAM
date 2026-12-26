using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SAM.Picker
{
    internal interface IGameLibrary
    {
        event Action<uint> DataChanged;
        void Poll();
        ulong User { get; }
        bool Owns(uint id);
        void ReadDetails(GameInfo game);
        HashSet<uint> Installed();
        Dictionary<uint, string> Cached();
        Task<Dictionary<uint, string>> Fetch(CancellationToken token);
    }

    internal sealed class SteamLibrary : IGameLibrary
    {
        private readonly API.Client _client;
        private readonly string _language;
        public event Action<uint> DataChanged;

        public SteamLibrary(API.Client client)
        {
            _client = client;
            _language = client.SteamApps008.GetCurrentGameLanguage();
            client.CreateAndRegisterCallback<API.Callbacks.AppDataChanged>().OnRun += data =>
            {
                if (data.Result) DataChanged?.Invoke(data.Id);
            };
        }

        public void Poll() => _client.RunCallbacks(false);
        public ulong User => _client.SteamUser.GetSteamId();
        public bool Owns(uint id) => _client.SteamApps008.IsSubscribedApp(id);
        public HashSet<uint> Installed() => Catalog.Installed(API.Steam.GetInstallPath());
        public Dictionary<uint, string> Cached()
        {
            var cache = Catalog.Cached();
            foreach (uint id in Catalog.KnownSchemas(API.Steam.GetInstallPath()))
                if (!cache.ContainsKey(id)) cache.Add(id, "normal");
            return cache;
        }
        public Task<Dictionary<uint, string>> Fetch(CancellationToken token) => Catalog.Fetch(token);

        public void ReadDetails(GameInfo game)
        {
            string Read(string key) => _client.SteamApps001.GetAppData(game.Id, key);
            game.Name = Read("name") ?? "App " + game.AppId;
            // Steam Store category 29 marks games with Steam Trading Cards. It does not tell us the remaining drops.
            game.HasCards = Read("category/category_29") == "1" || Read("common/category/category_29") == "1";
            var capsule = Read("small_capsule/" + _language);
            if (string.IsNullOrEmpty(capsule) && _language != "english") capsule = Read("small_capsule/english");
            if (!string.IsNullOrEmpty(capsule))
            {
                game.ImageUrl = $"https://shared.cloudflare.steamstatic.com/store_item_assets/steam/apps/{game.AppId}/{capsule}";
                return;
            }
            var logo = Read("logo");
            game.ImageUrl = string.IsNullOrEmpty(logo) ? null :
                $"https://cdn.steamstatic.com/steamcommunity/public/images/apps/{game.AppId}/{logo}.jpg";
        }
    }
}
