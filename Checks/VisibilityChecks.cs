using System;
using System.Linq;
using System.Text;
using IslandOutposts.Game;
using IslandOutposts.Network;
using static IslandOutposts.Checks.Program;

namespace IslandOutposts.Checks
{
    internal static class VisibilityChecks
    {
        public static void Run()
        {
            foreach (GameMap map in Maps.All)
            foreach (Player side in new[] { Player.Blue, Player.Coral })
            foreach (bool fog in new[] { false, true })
            {
                var game = new Match(map);
                var view = new MatchAuthority(map, fog).ViewFor(side);
                view.Validate(side);
                var owned = game.Forts.Where(f => f.Owner == side).Select(f => f.Id);
                var expected = game.Forts.Where(f => !fog || f.Owner == side || owned.Any(id => map.AreConnected(id, f.Id)));
                Check(expected.Select(f => f.Id).SequenceEqual(view.Forts.Select(f => f.Id)), "Свой обзор для каждой стороны");
                Check(view.Routes.Length == map.Routes.Count(r => view.Find(r.First) != null && view.Find(r.Second) != null),
                    "Маршруты только между раскрытыми базами");
                string json = Encoding.UTF8.GetString(JsonPeer.Encode(new Packet { Type = "state", State = view }));
                foreach (Fort hidden in game.Forts.Where(f => view.Find(f.Id) == null))
                    Check(!json.Contains(hidden.Name), "Имя скрытого острова попало в JSON");
            }
            Check(new MatchAuthority(Maps.Archipelago, true).ViewFor(Player.Blue).Find(7) != null, "Обзор через маяки");

            var sites = new[] { new Site("Дом",0,0,Player.Blue,2), new Site("Мост",1,0,Player.Neutral,0),
                new Site("Дальний",2,0,Player.Neutral,1), new Site("Порт",2,1,Player.Coral,5,ZoneKind.Harbor) };
            var mapWithBridge = new GameMap("Тест обзора", "", sites, new[] {(0,1),(1,2),(1,3)});
            var host = new MatchAuthority(mapWithBridge, true);
            Check(host.ViewFor(Player.Blue).Find(2) == null, "Дальний остров скрыт");
            Check(host.Apply(Player.Coral, new Packet {Type="pass", At=0}) != null, "Сервер отклонил чужой ход");
            Check(host.Apply(Player.Blue, new Packet {Type="move", From=0, To=2, At=0}) != null, "Ход в скрытую дальнюю точку");
            Check(host.Apply(Player.Blue, new Packet {Type="move", From=0, To=1, At=0}) == null, "Захват мостовой базы");
            Check(host.ViewFor(Player.Blue).Find(2) != null, "После захвата видна соседняя зона");
            Check(host.ViewFor(Player.Coral).LastEvent == "Соперник завершил ход.", "Закрытый журнал");
            Check(host.Apply(Player.Coral, new Packet {Type="pass", At=0}) != null && host.ViewFor(Player.Blue).Revision == 1,
                "Запоздалый ход не применён");
            Check(host.Apply(Player.Coral, new Packet {Type="move", From=3, To=1, At=1}) == null, "Потеря мостовой базы");
            Check(host.ViewFor(Player.Blue).Find(2) == null && host.ViewFor(Player.Blue).Find(3) == null,
                "После потери базы пропал обзор");
            Check(host.Apply(Player.Coral, new Packet {Type="rematch", At=2}) != null, "Только ведущий может предложить реванш");
        }
    }
}
