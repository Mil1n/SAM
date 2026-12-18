using System;
using SAM.API;
using SAM.API.Types;

namespace SAM.Game
{
    internal interface IGame
    {
        uint Id { get; }
        ulong User { get; }
        string Name { get; }
        event Action<UserStatsReceived> Received;
        event Action<UserStatsStored> Stored;
        void Poll();
        bool Request();
        GameData Read();
        void Submit(GameData changes);
        bool Reset(bool achievements);
    }

    internal sealed class SteamGame : IGame
    {
        private readonly Client _client;
        public uint Id { get; }
        public ulong User { get; }
        public string Name { get; }
        public event Action<UserStatsReceived> Received;
        public event Action<UserStatsStored> Stored;

        public SteamGame(Client client, uint id)
        {
            _client = client;
            Id = id;
            User = client.SteamUser.GetSteamId();
            Name = client.SteamApps001.GetAppData(id, "name") ?? $"App {id}";
            client.CreateAndRegisterCallback<API.Callbacks.UserStatsReceived>().OnRun += data => Received?.Invoke(data);
            client.CreateAndRegisterCallback<API.Callbacks.UserStatsStored>().OnRun += data => Stored?.Invoke(data);
        }

        public void Poll() => _client.RunCallbacks(false);
        public bool Request() => _client.SteamUserStats.RequestUserStats(User) != CallHandle.Invalid;

        public GameData Read()
        {
            var schema = GameSchema.Load(Id, _client.SteamApps008.GetCurrentGameLanguage());
            return GameData.Read(schema, _client.SteamUserStats);
        }

        private void CheckAccount()
        {
            if (User == 0 || User != _client.SteamUser.GetSteamId() || Id != _client.SteamUtils.GetAppId())
                throw new InvalidOperationException(Shared.Preferences.L(
                    "The Steam account or game changed. Reopen the game.",
                    "Игра или аккаунт Steam изменились. Откройте игру заново."));
        }

        public void Submit(GameData changes)
        {
            CheckAccount();
            changes.Submit(_client.SteamUserStats);
        }

        public bool Reset(bool achievements)
        {
            CheckAccount();
            return _client.SteamUserStats.ResetAllStats(achievements);
        }
    }
}
