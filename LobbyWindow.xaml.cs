using System.Windows;
using IslandOutposts.ViewModels;

namespace IslandOutposts
{
    public partial class LobbyWindow : Window
    {
        public LobbyWindow()
        {
            InitializeComponent();
            var vm = new LobbyViewModel();
            DataContext = vm;
            Loaded += async (_, __) => await vm.LoadAddressesAsync();
            Closing += (_, __) => vm.Stop();
            vm.Connected += session =>
            {
                Hide();
                try { new GameWindow(session).ShowDialog(); }
                finally { Show(); Activate(); }
            };
        }
    }
}
