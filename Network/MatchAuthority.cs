using IslandOutposts.Game;

namespace IslandOutposts.Network
{
    internal sealed class MatchAuthority
    {
        private Match game;
        private readonly bool fog;
        private int revision;
        private Player lastActor = Player.Neutral;
        private string lastEvent = "Партия началась.";

        public MatchAuthority(GameMap map, bool fog)
        {
            game = new Match(map);
            this.fog = fog;
        }

        public PlayerView ViewFor(Player side)
        {
            string visibleEvent = fog && lastActor != Player.Neutral && lastActor != side
                ? "Соперник завершил ход." : lastEvent;
            return PlayerView.Create(game, side, fog, revision, visibleEvent);
        }

        public string? Apply(Player side, Packet command)
        {
            if (command.At != revision)
                return "Состояние партии изменилось. Повторите действие.";
            if (command.Type == "rematch")
            {
                if (side != Player.Blue || !game.IsFinished)
                    return "Реванш доступен ведущему после окончания партии.";
                game = new Match(game.Map);
                lastActor = Player.Neutral;
                lastEvent = "Началась новая партия.";
            }
            else
            {
                if (game.IsFinished) return "Партия завершена.";
                if (game.CurrentPlayer != side) return "Сейчас ход соперника.";
                string message;
                bool accepted;
                if (command.Type == "move" && command.From.HasValue && command.To.HasValue)
                    accepted = game.TrySend(command.From.Value, command.To.Value, out message);
                else if (command.Type == "pass")
                    accepted = game.TryPass(out message);
                else
                    return "Неизвестная или неполная команда.";
                if (!accepted) return message;
                lastActor = side;
                lastEvent = message;
            }
            revision++;
            return null;
        }
    }
}
