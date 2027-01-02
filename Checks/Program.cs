using System;
using System.Linq;
using IslandOutposts.Game;

namespace IslandOutposts.Checks
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 4 && (args[0] == "--socket-peer" || args[0] == "--stream-peer"))
                {
                    SocketChecks.GuestProcess(int.Parse(args[1]), args[2], args[3] == "1", args[0] == "--stream-peer").GetAwaiter().GetResult();
                    return 0;
                }
                Reinforcements();
                Harbor();
                Fortress();
                BeaconAndInvalidMoves();
                Endings();
                MapChecks.Run();
                VisibilityChecks.Run();
                SocketChecks.RunAsync(args.Length == 1 && args[0] == "--stdio").GetAwaiter().GetResult();
                Console.WriteLine("Все проверки пройдены.");
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }

        internal static void Check(bool success, string detail)
        {
            if (!success)
                throw new InvalidOperationException(detail);
        }

        private static Match Scenario(ZoneKind origin, int troops, ZoneKind target, int guards,
            Player targetOwner = Player.Neutral)
        {
            var sites = new[]
            {
                new Site("Старт", 100, 200, Player.Blue, troops, origin),
                new Site("Цель", 300, 200, targetOwner, guards, target),
                new Site("Тыл", 500, 200, Player.Coral, 4)
            };
            return new Match(new GameMap("Проверка", "", sites, new[] { (0, 1), (1, 2) }));
        }

        private static void Reinforcements()
        {
            var game = Scenario(ZoneKind.Barracks, 3, ZoneKind.Barracks, 1);
            Check(game.Forts[0].Troops == 5 && game.Forts[1].Troops == 1, "Стартовые и нейтральные казармы");
            game.TryPass(out _);
            Check(game.Forts[0].Troops == 5 && game.Forts[2].Troops == 5, "Пополнение только текущей стороны");
            game.TryPass(out _);
            Check(game.Forts[0].Troops == 7, "Казармы на следующем ходу");

            Check(game.TrySend(0, 1, out _), "Захват нейтральных казарм");
            Check(game.Forts[1].Owner == Player.Blue && game.Forts[1].Troops == 2, "Округление отряда вниз");
            game.TryPass(out _);
            Check(game.Forts[1].Troops == 4, "Бонус казарм перешёл новому владельцу");
        }

        private static void Harbor()
        {
            var game = Scenario(ZoneKind.Harbor, 0, ZoneKind.Standard, 0);
            Check(game.Forts[0].Troops == 1, "Один боец в порту в начале хода");
            Check(game.TrySend(0, 1, out _) && game.Forts[1].Troops == 1, "Отправка одного бойца");
            Check(game.Forts[0].Troops == 0 && game.Forts[0].Owner == Player.Blue, "Порт пуст и принадлежит игроку");
            game.TryPass(out _);
            Check(game.Forts[0].Troops == 1, "Пустой порт вновь получил подкрепление");

            game = Scenario(ZoneKind.Harbor, 5, ZoneKind.Fortress, 2, Player.Blue);
            Check(game.TrySend(0, 1, out _) && game.Forts[1].Troops == 9, "Переброска шести бойцов в союзную крепость");
        }

        private static void Fortress()
        {
            (int Sent, int Left, bool Taken)[] examples =
                { (1, 3, false), (2, 3, false), (4, 1, false), (5, 0, false), (6, 1, true) };
            foreach (var example in examples)
            {
                var game = Scenario(ZoneKind.Harbor, example.Sent - 1, ZoneKind.Fortress, 3);
                string before = State(game);
                MovePreview? preview = game.PreviewMove(0, 1, out _);
                Check(preview != null && preview.GarrisonAfter == example.Left && State(game) == before,
                    $"Прогноз крепости при отряде {example.Sent}");
                Check(game.TrySend(0, 1, out _) && game.Forts[1].Troops == example.Left &&
                    (game.Forts[1].Owner == Player.Blue) == example.Taken, "Совпадение боя с прогнозом");
            }
        }

        internal static string State(Match game)
        {
            return $"{game.CurrentPlayer}/{game.TurnNumber}/{game.Winner}/{game.IsFinished} " +
                string.Join(" ", game.Forts.Select(f => $"{f.Owner}:{f.Troops}"));
        }

        internal static GameMap BeaconScenario() => new GameMap("Маяки", "", new[]
        {
            new Site("А", 100, 200, Player.Blue, 7, ZoneKind.Beacon),
            new Site("Б", 300, 200, Player.Neutral, 2),
            new Site("В", 500, 200, Player.Neutral, 1),
            new Site("Г", 700, 200, Player.Coral, 7, ZoneKind.Beacon)
        }, new[] { (0, 1), (1, 2), (2, 3) });

        private static void BeaconAndInvalidMoves()
        {
            var game = new Match(BeaconScenario());
            Check(game.Map.AreConnected(0, 3) && game.Map.AreConnected(3, 0), "Маршрут между маяками");
            string before = State(game);
            foreach (var request in new[] { (0, 0), (0, 2), (0, -1), (3, 0), (1, 0), (99, 0) })
            {
                Check(!game.TrySend(request.Item1, request.Item2, out string why) && why.Length > 0 &&
                    State(game) == before, "Недопустимый ход изменил партию");
            }
            Check(game.TrySend(0, 3, out _) && game.Forts[3].Troops == 4, "Атака по маршруту маяков");
        }

        private static void Endings()
        {
            var duel = new GameMap("Дуэль", "", new[] { new Site("А", 0, 0, Player.Blue, 5),
                new Site("Б", 1, 1, Player.Coral, 1) }, new[] { (0, 1) });
            var game = new Match(duel);
            Check(game.TrySend(0, 1, out _) && game.IsFinished && game.Winner == Player.Blue, "Захват последней базы");
            Check(!game.TrySend(0, 1, out _) && !game.TryPass(out _), "Блокировка после завершения");
            game = new Match(BeaconScenario());
            for (int i = 0; i < Match.TurnLimit && !game.IsFinished; i++) game.TryPass(out _);
            Check(game.IsFinished && game.TurnNumber == Match.TurnLimit && game.Winner == null, "Ничья по лимиту");
            game = new Match(BeaconScenario());
            Check(game.TrySend(0, 1, out _), "Захват нейтральной базы");
            for (int i = 0; i < Match.TurnLimit && !game.IsFinished; i++) game.TryPass(out _);
            Check(game.Winner == Player.Blue, "Победа по числу баз");
        }
    }
}
