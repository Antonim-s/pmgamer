using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using IslandOutposts.Game;
using IslandOutposts.Network;
using ReactiveUI;

namespace IslandOutposts.ViewModels
{
    internal sealed class GameViewModel : ReactiveObject, IDisposable
    {
        private readonly NetworkSession session;
        private int? selected;
        private int hovered = -1;
        private string hint = "";
        public PlayerView View => session.View;
        public int? Selected => selected;
        public int Hovered => hovered;
        public bool Host => session.IsHost;
        public bool Active => session.Connected && !View.IsFinished;
        public bool CanMove => session.CanMove;
        public bool CanRestart => Host && session.Connected && !session.Pending && View.IsFinished;
        public string Hint { get => hint; private set => this.RaiseAndSetIfChanged(ref hint, value); }
        public string Header => $"{View.MapName}   /   {Match.PlayerName(View.Side)}   /   " +
            (View.Fog ? "Туман войны" : "Открытая карта");
        public string Turn => $"Ход {View.TurnNumber} из {Match.TurnLimit} · {Match.PlayerName(View.CurrentPlayer)}";
        public string Status => !session.Connected ? "Связь прервана" :
            View.IsFinished ? (View.Winner == null ? "Ничья" : View.Winner == View.Side ? "Вы победили" : "Вы проиграли") :
            session.Pending ? "Отправляем ход…" : CanMove ? "Ваш ход" : "Ход соперника";
        public string Blue => Score(Player.Blue);
        public string Coral => Score(Player.Coral);
        public ICommand Pass { get; }
        public ICommand Restart { get; }
        public ICommand Clear { get; }
        public ICommand Choose { get; }
        public event Action? Disconnected;

        public GameViewModel(NetworkSession session)
        {
            this.session = session;
            Pass = ReactiveCommand.CreateFromTask(() => session.SubmitAsync("pass"));
            Restart = ReactiveCommand.CreateFromTask(() => session.SubmitAsync("rematch"));
            Clear = ReactiveCommand.Create(CancelSelection);
            Choose = ReactiveCommand.CreateFromTask<int>(SelectAsync);
            session.Changed += Refresh;
            Refresh();
        }

        private string Score(Player side) =>
            $"{Match.PlayerName(side)}  ·  {(View.Fog && side != View.Side ? "видно " : "")}" +
            View.Forts.Count(f => f.Owner == side);

        private void Refresh()
        {
            selected = null;
            hovered = -1;
            foreach (string property in new[] { nameof(View), nameof(Selected), nameof(Hovered),
                nameof(Active), nameof(CanMove), nameof(CanRestart), nameof(Turn), nameof(Status),
                nameof(Blue), nameof(Coral) }) this.RaisePropertyChanged(property);
            Hint = session.Error.Length > 0 ? session.Error : Describe();
            if (!session.Connected) Disconnected?.Invoke();
        }

        public void Hover(int id)
        {
            if (id == hovered) return;
            hovered = id;
            this.RaisePropertyChanged(nameof(Hovered));
            Hint = Describe();
        }

        private void CancelSelection()
        {
            selected = null;
            this.RaisePropertyChanged(nameof(Selected));
            Hint = Describe();
        }

        private string Describe()
        {
            if (!Active) return session.Connected ? "Ведущий может начать реванш." : session.Error;
            var target = View.Find(hovered);
            if (selected is int id && View.Find(id) is Fort source)
            {
                if (target == null || target.Id == id)
                    return $"{source.Name} · отряд {source.DetachmentSize}. Выберите соседнюю базу.";
                if (!View.AreConnected(id, target.Id)) return "Прямого маршрута нет.";
                var move = MovePreview.Calculate(source, target);
                return $"{target.Name} · {move.Result}. Отряд {move.Sent}, гарнизон до пополнения {move.GarrisonAfter}.";
            }
            if (target == null) return CanMove ? "Выберите свою базу, затем цель." : "Можно осматривать видимые базы.";
            var zone = ZoneText.Describe(target.Kind);
            return $"{target.Name} · {zone.Name}. {zone.Rule}";
        }

        private async Task SelectAsync(int id)
        {
            if (!CanMove) { Hint = Status; return; }
            var fort = View.Find(id);
            if (fort == null) { Hint = "Выберите видимую базу."; return; }
            if (selected == id) { CancelSelection(); return; }
            if (selected is int from)
            {
                if (!View.AreConnected(from, id)) { Hint = "Прямого маршрута нет."; return; }
                await session.SubmitAsync("move", from, id);
                return;
            }
            if (fort.Owner != View.Side) { Hint = "Выберите свою базу."; return; }
            if (fort.DetachmentSize == 0) { Hint = "Недостаточно бойцов."; return; }
            selected = id;
            this.RaisePropertyChanged(nameof(Selected));
            Hint = Describe();
        }

        public void Dispose() => session.Changed -= Refresh;
    }
}
