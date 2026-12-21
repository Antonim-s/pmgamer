using IslandOutposts.Game;

namespace IslandOutposts
{
    internal static class ZoneText
    {
        public static (string Name, string Marker, string Rule) Describe(ZoneKind kind)
        {
            switch (kind)
            {
                case ZoneKind.Barracks:
                    return ("Казармы", "+2 за ход", "Приносят двух бойцов в начале хода владельца.");
                case ZoneKind.Fortress:
                    return ("Крепость", "+2 к защите", "При каждой атаке укрепления поглощают первые два пункта урона.");
                case ZoneKind.Harbor:
                    return ("Десантный порт", "Весь гарнизон", "Отправляет всех бойцов. Пустой порт остаётся у владельца.");
                case ZoneKind.Beacon:
                    return ("Маяк", "Переход", "Открывает прямой маршрут к другим маякам на карте.");
                default:
                    return ("Обычная база", "", "Приносит одного бойца за ход и отправляет половину гарнизона.");
            }
        }
    }
}
