namespace IslandOutposts.Game
{
    internal static class Maps
    {
        public static GameMap Archipelago { get; } = new GameMap(
            "Архипелаг", "Сеть островов с несколькими путями к центру.",
            new[]
            {
                new Site("Маяк",    125, 205, Player.Blue,    7, ZoneKind.Beacon),
                new Site("Причал",  125, 391, Player.Blue,    5, ZoneKind.Harbor),
                new Site("Риф",     265, 163, Player.Neutral, 2, ZoneKind.Barracks),
                new Site("Лагуна",  265, 435, Player.Neutral, 2),
                new Site("Форпост", 400, 299, Player.Neutral, 4, ZoneKind.Fortress),
                new Site("Отмель",  535, 163, Player.Neutral, 2, ZoneKind.Barracks),
                new Site("Бухта",   535, 435, Player.Neutral, 2),
                new Site("Дозор",   675, 205, Player.Coral,   7, ZoneKind.Beacon),
                new Site("Гавань",  675, 391, Player.Coral,   5, ZoneKind.Harbor)
            },
            new[]
            {
                (0, 1), (0, 2), (1, 3), (2, 3), (2, 4), (2, 5), (3, 4),
                (3, 6), (4, 5), (4, 6), (5, 6), (5, 7), (6, 8), (7, 8)
            });
    }
}
