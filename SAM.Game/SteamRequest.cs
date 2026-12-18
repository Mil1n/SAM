using System;
using SAM.API.Types;

namespace SAM.Game
{
    internal enum RequestKind { Idle, Load, Store, Reset }

    // Steam sends callbacks for other games too. Only complete a matching outstanding operation.
    internal sealed class SteamRequest
    {
        private readonly uint _appId;
        private readonly ulong _user;
        private DateTime _deadline;
        public RequestKind Kind { get; private set; }
        public bool Busy => Kind != RequestKind.Idle;

        public SteamRequest(uint appId, ulong user)
        {
            _appId = appId;
            _user = user;
        }

        public void Begin(RequestKind kind)
        {
            if (Busy) throw new InvalidOperationException("A Steam request is already in progress.");
            Kind = kind;
            _deadline = DateTime.UtcNow.AddSeconds(30);
        }

        public void Finish() => Kind = RequestKind.Idle;
        public bool Expired(DateTime now) => Busy && now >= _deadline;
        public bool Matches(UserStatsReceived result) => Kind == RequestKind.Load && result.GameId == _appId &&
            (result.SteamIdUser == 0 || result.SteamIdUser == _user);
        public bool Matches(UserStatsStored result) =>
            (Kind == RequestKind.Store || Kind == RequestKind.Reset) && result.GameId == _appId;
    }
}
