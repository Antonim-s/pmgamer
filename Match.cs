using System;
using System.Collections.Generic;
using System.Linq;

namespace IslandOutposts.Game
{
    internal enum Player
    {
        Neutral,
        Blue,
        Coral
    }

    internal sealed class Fort
    {
        public Fort(int id, Site site)
        {
            Id = id;
            Name = site.Name;
            Kind = site.Kind;
            Owner = site.StartingOwner;
            Troops = site.StartingTroops;
        }

        public int Id { get; }
        public string Name { get; }
        public ZoneKind Kind { get; }
        public Player Owner { get; internal set; }
        public int Troops { get; internal set; }
    }

    internal sealed class Match
    {
        public Match(GameMap map)
        {
            Map = map;
            Forts = Array.AsReadOnly(map.Sites.Select((site, id) => new Fort(id, site)).ToArray());
        }

        public GameMap Map { get; }
        public IReadOnlyList<Fort> Forts { get; }
    }
}
