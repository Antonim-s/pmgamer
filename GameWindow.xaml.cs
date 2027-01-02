using System;
using System.Linq;
using System.Windows;
using IslandOutposts.Game;
using IslandOutposts.Network;
using IslandOutposts.ViewModels;

namespace IslandOutposts
{
    public partial class GameWindow : Window
    {
        internal GameWindow(NetworkSession session)
        {
            InitializeComponent();
            var vm = new GameViewModel(session);
            DataContext = vm;
            vm.Disconnected += () => Dispatcher.BeginInvoke(new Action(() => { if (IsVisible) Close(); }));
            ContentRendered += (sender, args) => { _ = session.ReadUntilClosedAsync(); };
            Closing += (_, e) =>
            {
                if (vm.Active && MessageBox.Show(this, "Выйти из партии и закрыть соединение?",
                    "В лобби", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                    e.Cancel = true;
            };
            Closed += (_, __) => vm.Dispose();
        }

        private void Leave(object sender, RoutedEventArgs e) => Close();

        private void Rules(object sender, RoutedEventArgs e)
        {
            var zones = Enum.GetValues(typeof(ZoneKind)).Cast<ZoneKind>().Select(ZoneText.Describe);
            MessageBox.Show(this,
                "Синие начинают. Выберите свою базу и соседнюю цель. Свои войска складываются. " +
                "Для захвата нужно превысить защиту. При равенстве владелец сохраняется. " +
                "В тумане видны свои базы и их соседи. Esc или правая кнопка отменяют выбор.\n\n" +
                string.Join("\n", zones.Select(z => $"{z.Name} — {z.Rule}")) +
                $"\n\nЗахватите последнюю базу соперника или удерживайте больше баз после {Match.TurnLimit} ходов. При равенстве — ничья.",
                "Правила");
        }
    }
}
