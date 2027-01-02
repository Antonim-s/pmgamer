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
            // Имя карты служит ключом в PlayerView.Validate.
            var names = new HashSet<string>();
            Check(Maps.All.Any(), "Нет карт для создания партии");
            foreach (GameMap map in Maps.All)
            {
                Check(!string.IsNullOrWhiteSpace(map.Name) && names.Add(map.Name), "Неоднозначное имя карты в сети");
                ValidateLayout(map);
                CheckNetworkStart(map);
                for (int seed = 0; seed < 60; seed++)
                    PlayMatch(map, new Random(seed));
            }
            InvalidLayouts();
        }

        private static void InvalidLayouts()
        {
            var blue = new Site("А", 100, 200, Player.Blue, 4);
            var coral = new Site("Б", 300, 200, Player.Coral, 2);
            var pair = new[] { blue, coral };
            void Reject(Site[] sites, params (int, int)[] routes)
            {
                try { ValidateLayout(new GameMap("Тест", "", sites, routes)); }
                catch (InvalidOperationException) { return; }
                throw new Exception("Принята некорректная карта");
            }
            ValidateLayout(new GameMap("Дуэль", "", pair, new[] { (1, 0) }));
            Reject(pair);
            Reject(pair, (0, 1), (0, 0));
            Reject(pair, (0, 1), (1, 0));
            Reject(pair, (0, 1), (1, 2));
            Reject(new[] { blue, new Site("Б", 300, 200, Player.Neutral, 1) }, (0, 1));
            Reject(new[] { blue, new Site("Б", 300, 200, Player.Coral, -1) }, (0, 1));
        }

        private static IEnumerable<int> Neighbors(GameMap map, int id)
        {
            return Enumerable.Range(0, map.Sites.Count).Where(candidate => map.AreConnected(id, candidate));
        }

        private static HashSet<int> Reachable(GameMap map, int start)
        {
            var pending = new Queue<int>();
            var reached = new HashSet<int> { start };
            pending.Enqueue(start);
            while (pending.Count > 0)
                foreach (int next in Neighbors(map, pending.Dequeue()))
                    if (reached.Add(next))
                        pending.Enqueue(next);
            return reached;
        }

        private static void ValidateLayout(GameMap map)
        {
            foreach (Player side in new[] { Player.Blue, Player.Coral })
                Check(map.Sites.Any(site => site.StartingOwner == side), $"Нет начальной базы {side} на карте {map.Name}");
            foreach (var site in map.Sites)
                Check(site.StartingTroops >= 0 && Enum.IsDefined(typeof(Player), site.StartingOwner) &&
                    Enum.IsDefined(typeof(ZoneKind), site.Kind), $"Некорректная база {site.Name} на карте {map.Name}");
            var seen = new HashSet<(int, int)>();
            foreach ((int first, int second) in map.Routes)
            {
                Check(first >= 0 && first < map.Sites.Count && second >= 0 && second < map.Sites.Count &&
                    first != second && seen.Add((Math.Min(first, second), Math.Max(first, second))),
                    $"Недопустимый или повторный маршрут на карте {map.Name}");
            }
            Check(Reachable(map, 0).Count == map.Sites.Count, $"Доступность островов на карте {map.Name}");
        }

        // Сетевой протокол разрешает только карты из каталога.
        private static void CheckNetworkStart(GameMap map)
        {
            var match = new Match(map);
            for (int i = 0; i < 2; i++)
            {
                var side = match.CurrentPlayer;
                IslandOutposts.Network.PlayerView.Create(match, side, false, i, "").Validate(side);
                Check(match.TryPass(out _) && !match.IsFinished && match.CurrentPlayer != side,
                    $"Не передаётся ход на карте {map.Name}");
            }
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
