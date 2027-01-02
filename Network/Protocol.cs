using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using IslandOutposts.Game;

namespace IslandOutposts.Network
{
    [DataContract]
    internal sealed class Packet
    {
        public const int CurrentVersion = 1;
        [DataMember(Name = "v", IsRequired = true)] public int Version { get; set; } = CurrentVersion;
        [DataMember(Name = "type", IsRequired = true)] public string Type { get; set; } = "";
        [DataMember(Name = "at", EmitDefaultValue = false)] public int? At { get; set; }
        [DataMember(Name = "from", EmitDefaultValue = false)] public int? From { get; set; }
        [DataMember(Name = "to", EmitDefaultValue = false)] public int? To { get; set; }
        [DataMember(Name = "state", EmitDefaultValue = false)] public PlayerView? State { get; set; }
        [DataMember(Name = "text", EmitDefaultValue = false)] public string? Text { get; set; }
    }

    [DataContract]
    internal sealed class Lane
    {
        public Lane(int a, int b) { A = a; B = b; }
        [DataMember(Name = "a", IsRequired = true)] public int A { get; private set; }
        [DataMember(Name = "b", IsRequired = true)] public int B { get; private set; }

        public bool Connects(int a, int b) => (A == a && B == b) || (A == b && B == a);
    }

    [DataContract]
    internal sealed class PlayerView
    {
        [DataMember(Name = "map", IsRequired = true)] public string MapName { get; set; } = "";
        [DataMember(Name = "fog", IsRequired = true)] public bool Fog { get; set; }
        [DataMember(Name = "you", IsRequired = true)] public Player Side { get; set; }
        [DataMember(Name = "active", IsRequired = true)] public Player CurrentPlayer { get; set; }
        [DataMember(Name = "turn", IsRequired = true)] public int TurnNumber { get; set; }
        [DataMember(Name = "revision", IsRequired = true)] public int Revision { get; set; }
        [DataMember(Name = "finished", IsRequired = true)] public bool IsFinished { get; set; }
        [DataMember(Name = "winner", EmitDefaultValue = false)] public Player? Winner { get; set; }
        [DataMember(Name = "forts", IsRequired = true)] public Fort[] Forts { get; set; } = Array.Empty<Fort>();
        [DataMember(Name = "routes", IsRequired = true)] public Lane[] Routes { get; set; } = Array.Empty<Lane>();
        [DataMember(Name = "event", IsRequired = true)] public string LastEvent { get; set; } = "";

        public int CountVisibleForts(Player side) => Forts.Count(f => f.Owner == side);
        public Fort? Find(int id) => Forts.FirstOrDefault(fort => fort.Id == id);
        public bool AreConnected(int a, int b) => Routes.Any(lane => lane.Connects(a, b));

        public static PlayerView Create(Match game, Player side, bool fog, int revision, string lastEvent)
        {
            IEnumerable<Fort> forts = game.Forts;
            IEnumerable<(int First, int Second)> routes = game.Map.Routes;
            if (fog)
            {
                var visible = game.Map.VisibleSites(game.Forts, side);
                forts = forts.Where(f => visible.Contains(f.Id));
                routes = game.Map.RoutesWithin(visible);
            }

            return new PlayerView
            {
                MapName = game.Map.Name,
                Fog = fog,
                Side = side,
                CurrentPlayer = game.CurrentPlayer,
                TurnNumber = game.TurnNumber,
                IsFinished = game.IsFinished,
                Winner = game.Winner,
                Revision = revision,
                LastEvent = lastEvent,
                Forts = forts.Select(f => f.Copy()).ToArray(),
                Routes = routes.Select(r => new Lane(r.First, r.Second)).ToArray()
            };
        }

        public void Validate(Player expectedSide)
        {
            GameMap? map = Maps.All.FirstOrDefault(m => m.Name == MapName);
            if (map == null || Side != expectedSide || (CurrentPlayer != Player.Blue && CurrentPlayer != Player.Coral) ||
                TurnNumber < 1 || TurnNumber > Match.TurnLimit || Revision < 0 ||
                (Winner.HasValue && (!IsFinished || (Winner != Player.Blue && Winner != Player.Coral))) ||
                LastEvent == null || LastEvent.Length > 300 || Forts == null || Forts.Length > map.Sites.Count ||
                (!Fog && Forts.Length != map.Sites.Count) || Routes == null || Routes.Length > map.Routes.Count)
                throw new InvalidDataException("Сервер прислал некорректное состояние партии.");

            var ids = new HashSet<int>();
            foreach (Fort fort in Forts)
            {
                if (fort == null || !ids.Add(fort.Id) || fort.Troops < 0 || fort.Troops > 4096 ||
                    !Enum.IsDefined(typeof(Player), fort.Owner))
                    throw new InvalidDataException("Некорректная база в сообщении сервера.");
                if (!map.MatchesSite(fort))
                    throw new InvalidDataException("Схемы карты на компьютерах различаются.");
            }
            if (Routes.Any(r => r == null || !ids.Contains(r.A) || !ids.Contains(r.B) || !map.AreConnected(r.A, r.B)))
                throw new InvalidDataException("Некорректные маршруты в сообщении сервера.");
        }
    }
}
