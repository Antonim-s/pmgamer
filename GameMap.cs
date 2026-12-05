using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace IslandOutposts.Game
{
    internal enum ZoneKind
    {
        Standard,
        Barracks,
        Fortress,
        Harbor,
        Beacon
    }

    internal sealed class Site
    {
        public Site(string name, int x, int y, Player owner, int troops, ZoneKind kind = ZoneKind.Standard)
        {
            Name = name;
            Position = new PointF(x, y);
            StartingOwner = owner;
            StartingTroops = troops;
            Kind = kind;
        }

        public string Name { get; }
        public PointF Position { get; }
        public Player StartingOwner { get; }
        public int StartingTroops { get; }
        public ZoneKind Kind { get; }
    }

    internal sealed class GameMap
    {
        public GameMap(string name, string description, Site[] sites, (int First, int Second)[] routes)
        {
            Name = name;
            Description = description;
            Sites = Array.AsReadOnly(sites);
            Routes = Array.AsReadOnly(routes);
        }

        public string Name { get; }
        public string Description { get; }
        public IReadOnlyList<Site> Sites { get; }
        public IReadOnlyList<(int First, int Second)> Routes { get; }

        public bool AreConnected(int first, int second)
        {
            return Routes.Any(route =>
                (route.First == first && route.Second == second) ||
                (route.First == second && route.Second == first));
        }
    }
}
