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
            var connections = routes.ToList();
            int[] beacons = Enumerable.Range(0, sites.Length)
                .Where(id => sites[id].Kind == ZoneKind.Beacon).ToArray();
            for (int i = 0; i < beacons.Length; i++)
            {
                for (int j = i + 1; j < beacons.Length; j++)
                {
                    int from = beacons[i], to = beacons[j];
                    if (!connections.Contains((from, to)) && !connections.Contains((to, from)))
                        connections.Add((from, to));
                }
            }
            Routes = connections.AsReadOnly();
        }

        public string Name { get; }
        public string Description { get; }
        public IReadOnlyList<Site> Sites { get; }
        public IReadOnlyList<(int First, int Second)> Routes { get; }

        public IReadOnlyList<Fort> CreateForts() =>
            Array.AsReadOnly(Sites.Select((site, id) => new Fort(id, site)).ToArray());

        public bool MatchesSite(Fort fort)
        {
            if (fort.Id < 0 || fort.Id >= Sites.Count) return false;
            Site site = Sites[fort.Id];
            return fort.Name == site.Name && fort.Kind == site.Kind && fort.Position == site.Position;
        }

        public HashSet<int> VisibleSites(IReadOnlyList<Fort> forts, Player side)
        {
            var visible = new HashSet<int>(forts.Where(f => f.Owner == side).Select(f => f.Id));
            // Обзор распространяется только от своих баз, а не от всех уже открытых.
            foreach (var (a, b) in Routes)
            {
                if (forts[a].Owner == side) visible.Add(b);
                if (forts[b].Owner == side) visible.Add(a);
            }
            return visible;
        }

        public IEnumerable<(int First, int Second)> RoutesWithin(ISet<int> visible) =>
            Routes.Where(r => visible.Contains(r.First) && visible.Contains(r.Second));

        public bool AreConnected(int first, int second)
        {
            return Routes.Any(route =>
                (route.First == first && route.Second == second) ||
                (route.First == second && route.Second == first));
        }
    }
}
