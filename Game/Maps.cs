using System;
using System.Collections.Generic;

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

        public static GameMap Strait { get; } = new GameMap(
            "Пролив", "Единственный путь к сопернику проходит через Бастион.",
            new[]
            {
                new Site("Западный порт", 100, 205, Player.Blue,    5, ZoneKind.Harbor),
                new Site("Камыши",        132, 404, Player.Blue,    4, ZoneKind.Barracks),
                new Site("Белая коса",    260, 304, Player.Neutral, 2),
                new Site("Бастион",       400, 245, Player.Neutral, 3, ZoneKind.Fortress),
                new Site("Чёрная коса",   540, 304, Player.Neutral, 2),
                new Site("Сосны",         668, 404, Player.Coral,   4, ZoneKind.Barracks),
                new Site("Восточный порт",700, 205, Player.Coral,   5, ZoneKind.Harbor)
            },
            new[] { (0, 1), (0, 2), (1, 2), (2, 3), (3, 4), (4, 5), (4, 6), (5, 6) });

        public static GameMap Ring { get; } = new GameMap(
            "Кольцо", "К сопернику ведут две дуги. На каждой есть казармы и крепость.",
            new[]
            {
                new Site("Прибой", 105, 295, Player.Blue,    7, ZoneKind.Harbor),
                new Site("Ветер",  207, 165, Player.Blue,    5),
                new Site("Север",  400, 132, Player.Neutral, 2, ZoneKind.Barracks),
                new Site("Утёс",   593, 165, Player.Neutral, 2, ZoneKind.Fortress),
                new Site("Отлив",  695, 295, Player.Coral,   7, ZoneKind.Harbor),
                new Site("Штиль",  593, 415, Player.Coral,   5),
                new Site("Юг",     400, 448, Player.Neutral, 2, ZoneKind.Barracks),
                new Site("Круча",  207, 415, Player.Neutral, 2, ZoneKind.Fortress)
            },
            new[] { (0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (6, 7), (0, 7) });

        public static IReadOnlyList<GameMap> All { get; } = Array.AsReadOnly(new[] { Archipelago, Strait, Ring });
    }
}
