using System;
using System.Collections.Generic;
using System.Linq;
using IslandOutposts.Game;
using static IslandOutposts.Checks.Program;

namespace IslandOutposts.Checks
{
    internal static class MapChecks
    {
        public static void Run()
        {
            Check(Maps.All.Count == 3 && Maps.All.Select(m => m.Name).Distinct().Count() == 3, "Каталог карт");
            foreach (GameMap map in Maps.All)
            {
                ValidateLayout(map);
                for (int seed = 0; seed < 60; seed++)
                    PlayMatch(map, new Random(seed));
            }
            Check(!Reachable(Maps.Strait, 0, skip: 3).Contains(6), "Бастион разделяет берега Пролива");
            Check(Maps.Ring.Sites.Select((s, id) => Neighbors(Maps.Ring, id).Count()).All(degree => degree == 2),
                "Кольцо состоит из одного цикла");
        }

        private static IEnumerable<int> Neighbors(GameMap map, int id)
        {
            return Enumerable.Range(0, map.Sites.Count).Where(candidate => map.AreConnected(id, candidate));
        }

        private static HashSet<int> Reachable(GameMap map, int start, int skip = -1)
        {
            var pending = new Queue<int>();
            var reached = new HashSet<int> { start };
            pending.Enqueue(start);
            while (pending.Count > 0)
                foreach (int next in Neighbors(map, pending.Dequeue()))
                    if (next != skip && reached.Add(next))
                        pending.Enqueue(next);
            return reached;
        }

        private static void ValidateLayout(GameMap map)
        {
            Check(map.Sites.Select(site => site.Name).Distinct().Count() == map.Sites.Count, $"Имена на карте {map.Name}");
            var seen = new HashSet<(int, int)>();
            foreach ((int first, int second) in map.Routes)
            {
                Check(first >= 0 && first < map.Sites.Count && second >= 0 && second < map.Sites.Count &&
                    first != second && seen.Add((Math.Min(first, second), Math.Max(first, second))),
                    $"Недопустимый или повторный маршрут на карте {map.Name}");
            }
            Check(Reachable(map, 0).Count == map.Sites.Count, $"Доступность островов на карте {map.Name}");

            IEnumerable<(ZoneKind Kind, int Troops)> Start(Player side) => map.Sites
                .Where(site => site.StartingOwner == side)
                .Select(site => (Kind: site.Kind, Troops: site.StartingTroops)).OrderBy(x => x.Kind).ThenBy(x => x.Troops);
            Check(Start(Player.Blue).SequenceEqual(Start(Player.Coral)), $"Равные стартовые силы на карте {map.Name}");
        }

        private static void PlayMatch(GameMap map, Random random)
        {
            var game = new Match(map);
            string start = State(game);
            for (int turn = 1; turn <= Match.TurnLimit && !game.IsFinished; turn++)
            {
                var moves = map.Routes.SelectMany(r => new[] { (From: r.First, To: r.Second), (From: r.Second, To: r.First) })
                    .Where(r => game.GetSelectionError(r.From) == null).ToArray();
                if (moves.Length == 0 || random.Next(8) == 0)
                {
                    Check(game.TryPass(out _), "Пропуск хода");
                    continue;
                }

                var move = moves[random.Next(moves.Length)];
                MovePreview preview = game.PreviewMove(move.From, move.To, out _) ?? throw new Exception("Пропал маршрут.");
                Check(game.TrySend(move.From, move.To, out _), "Ход по разрешённому маршруту");
                Fort target = game.Forts[move.To];
                int growth = !game.IsFinished && game.CurrentPlayer == target.Owner ? target.Reinforcement : 0;
                Check(target.Owner == preview.OwnerAfter && target.Troops == preview.GarrisonAfter + growth,
                    $"Прогноз и бой на карте {map.Name}");
                Check(game.Forts.All(fort => fort.Troops >= 0), "Численность гарнизона");
            }

            int blue = game.CountForts(Player.Blue), coral = game.CountForts(Player.Coral);
            Player? winner = blue == coral ? (Player?)null : blue > coral ? Player.Blue : Player.Coral;
            Check(game.IsFinished && game.Winner == winner, $"Итог партии на карте {map.Name}");
            Check(State(new Match(map)) == start, $"Стартовая схема {map.Name} сохранилась после игры");
        }
    }
}
