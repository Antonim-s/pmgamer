using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Runtime.Serialization;

namespace IslandOutposts.Game
{
    internal enum Player
    {
        Neutral,
        Blue,
        Coral
    }

    [DataContract]
    internal sealed class Fort
    {
        public Fort(int id, Site site)
        {
            Id = id;
            Name = site.Name;
            X = (int)site.Position.X;
            Y = (int)site.Position.Y;
            Kind = site.Kind;
            Owner = site.StartingOwner;
            Troops = site.StartingTroops;
        }

        [DataMember(Name = "id", IsRequired = true)] public int Id { get; private set; }
        [DataMember(Name = "name", IsRequired = true)] public string Name { get; private set; }
        [DataMember(Name = "kind", IsRequired = true)] public ZoneKind Kind { get; private set; }
        [DataMember(Name = "x", IsRequired = true)] public int X { get; private set; }
        [DataMember(Name = "y", IsRequired = true)] public int Y { get; private set; }
        public PointF Position => new PointF(X, Y);
        public int Reinforcement => Kind == ZoneKind.Barracks ? 2 : 1;
        public int DefenseBonus => Kind == ZoneKind.Fortress ? 2 : 0;
        public int DetachmentSize => Kind == ZoneKind.Harbor ? Troops : Troops / 2;
        [DataMember(Name = "owner", IsRequired = true)] public Player Owner { get; internal set; }
        [DataMember(Name = "troops", IsRequired = true)] public int Troops { get; internal set; }

        internal Fort Copy() => (Fort)MemberwiseClone();
    }

    internal sealed class Match
    {
        public const int TurnLimit = 40;

        public Match(GameMap? map = null)
        {
            Map = map ?? Maps.Archipelago;
            Forts = Array.AsReadOnly(Map.Sites.Select((site, id) =>
                new Fort(id, site)).ToArray());
            ReinforceCurrentPlayer();
        }

        public GameMap Map { get; }
        public IReadOnlyList<Fort> Forts { get; }
        public Player CurrentPlayer { get; private set; } = Player.Blue;
        public int TurnNumber { get; private set; } = 1;
        public bool IsFinished { get; private set; }
        public Player? Winner { get; private set; }

        public static string PlayerName(Player player)
        {
            switch (player)
            {
                case Player.Blue: return "Синие";
                case Player.Coral: return "Коралловые";
                default: return "Нейтральные";
            }
        }

        public int CountForts(Player player)
        {
            return Forts.Count(fort => fort.Owner == player);
        }

        public string? GetSelectionError(int sourceId)
        {
            if (IsFinished)
                return "Партия уже завершена. Можно начать новую.";
            if (sourceId < 0 || sourceId >= Forts.Count)
                return "Выберите базу на карте.";

            Fort source = Forts[sourceId];
            if (source.Owner != CurrentPlayer)
                return "Отряд можно отправить со своей базы.";
            if (source.DetachmentSize == 0)
                return source.Kind == ZoneKind.Harbor
                    ? $"{source.Name}: в порту пока нет бойцов."
                    : $"{source.Name}: для отправки нужно хотя бы два бойца.";

            return null;
        }

        public MovePreview? PreviewMove(int sourceId, int targetId, out string message)
        {
            string? selectionError = GetSelectionError(sourceId);
            if (selectionError != null)
            {
                message = selectionError;
                return null;
            }

            if (!Map.AreConnected(sourceId, targetId))
            {
                message = "Выберите соседнюю базу, соединённую линией.";
                return null;
            }

            Fort source = Forts[sourceId];
            Fort target = Forts[targetId];
            message = string.Empty;
            return MovePreview.Calculate(source, target);
        }

        public bool TrySend(int sourceId, int targetId, out string message)
        {
            MovePreview? move = PreviewMove(sourceId, targetId, out message);
            if (move == null)
                return false;

            Fort source = Forts[sourceId];
            Fort target = Forts[targetId];
            source.Troops -= move.Sent;
            target.Owner = move.OwnerAfter;
            target.Troops = move.GarrisonAfter;
            message = $"{source.Name} → {target.Name}: {move.Result} (отряд {move.Sent}).";
            AdvanceTurn();
            return true;
        }

        public bool TryPass(out string message)
        {
            if (IsFinished)
            {
                message = "Партия уже завершена. Можно начать новую.";
                return false;
            }

            message = $"{PlayerName(CurrentPlayer)} пропустили ход.";
            AdvanceTurn();
            return true;
        }

        private void AdvanceTurn()
        {
            Player opponent = CurrentPlayer == Player.Blue ? Player.Coral : Player.Blue;
            if (CountForts(opponent) == 0)
            {
                Winner = CurrentPlayer;
                IsFinished = true;
                return;
            }

            if (TurnNumber == TurnLimit)
            {
                int blue = CountForts(Player.Blue);
                int coral = CountForts(Player.Coral);
                if (blue != coral)
                    Winner = blue > coral ? Player.Blue : Player.Coral;
                IsFinished = true;
                return;
            }

            CurrentPlayer = opponent;
            TurnNumber++;
            ReinforceCurrentPlayer();
        }

        private void ReinforceCurrentPlayer()
        {
            foreach (Fort fort in Forts.Where(fort => fort.Owner == CurrentPlayer))
                fort.Troops += fort.Reinforcement;
        }
    }
}
