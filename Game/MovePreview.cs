using System;

namespace IslandOutposts.Game
{
    internal sealed class MovePreview
    {
        public MovePreview(int sent, Player ownerAfter, int garrisonAfter, string result)
        {
            Sent = sent;
            OwnerAfter = ownerAfter;
            GarrisonAfter = garrisonAfter;
            Result = result;
        }

        public int Sent { get; }
        public Player OwnerAfter { get; }
        public int GarrisonAfter { get; }
        public string Result { get; }

        public static MovePreview Calculate(Fort source, Fort target)
        {
            int sent = source.DetachmentSize;
            if (target.Owner == source.Owner)
                return new MovePreview(sent, source.Owner, target.Troops + sent, "подкрепление");
            int attack = Math.Max(0, sent - target.DefenseBonus);
            return attack > target.Troops
                ? new MovePreview(sent, source.Owner, attack - target.Troops, "захват")
                : new MovePreview(sent, target.Owner, target.Troops - attack, "оборона устояла");
        }
    }
}
