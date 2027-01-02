using System.Reactive.Concurrency;
using System.Windows;
using System.Windows.Threading;
using ReactiveUI;

namespace IslandOutposts
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            RxApp.MainThreadScheduler = new SynchronizationContextScheduler(
                new DispatcherSynchronizationContext(Dispatcher));
            base.OnStartup(e);
        }
    }
}
