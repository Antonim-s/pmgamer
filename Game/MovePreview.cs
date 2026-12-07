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
            return sent > target.Troops
                ? new MovePreview(sent, source.Owner, sent - target.Troops, "захват")
                : new MovePreview(sent, target.Owner, target.Troops - sent, "оборона устояла");
        }
    }
}
