using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using IslandOutposts.Game;
using IslandOutposts.Network;
using ReactiveUI;

namespace IslandOutposts.ViewModels
{
    internal sealed class LobbyViewModel : ReactiveObject
    {
        private CancellationTokenSource? connecting;
        private string status = "Для игры на одном ПК запустите второе окно и подключитесь к 127.0.0.1.";
        private bool busy;
        public bool Busy { get => busy; private set => this.RaiseAndSetIfChanged(ref busy, value); }
        public string Status { get => status; private set => this.RaiseAndSetIfChanged(ref status, value); }
        public IReadOnlyList<GameMap> MapsList => Maps.All;
        public GameMap Map { get; set; } = Maps.All.First();
        public bool Fog { get; set; }
        public string Address { get; set; } = IPAddress.Loopback.ToString();
        public string Port { get; set; } = LanConnection.DefaultPort.ToString();
        public string Addresses { get; private set; } = "Проверьте IPv4 через ipconfig";
        public ICommand Host { get; }
        public ICommand Join { get; }
        public ICommand Cancel { get; }
        public event Action<NetworkSession>? Connected;

        public LobbyViewModel()
        {
            Host = ReactiveCommand.CreateFromTask(() => ConnectAsync(true));
            Join = ReactiveCommand.CreateFromTask(() => ConnectAsync(false));
            Cancel = ReactiveCommand.Create(Stop);
        }

        public async Task LoadAddressesAsync()
        {
            try
            {
                var addresses = await Task.Run(LanConnection.LocalAddresses);
                if (addresses.Length == 0) return;
                Addresses = string.Join(", ", addresses.Select(a => a.ToString()));
                this.RaisePropertyChanged(nameof(Addresses));
            }
            catch (NetworkInformationException) { /* Оставляем подсказку ipconfig. */ }
        }

        public void Stop() => connecting?.Cancel();

        private async Task ConnectAsync(bool host)
        {
            if (Busy) return;
            if (!ushort.TryParse(Port, out ushort port) || port == 0)
            {
                Status = "Укажите порт от 1 до 65535.";
                return;
            }
            using var cancel = new CancellationTokenSource();
            connecting = cancel;
            Busy = true;
            Status = host ? $"Ожидание второго игрока на порту {port}…" : "Подключаемся…";
            try
            {
                using var session = host
                    ? await LanConnection.HostAsync(port, Map, Fog, cancel.Token)
                    : await LanConnection.JoinAsync(Address, port, cancel.Token);
                cancel.Token.ThrowIfCancellationRequested();
                Connected?.Invoke(session);
                Status = session.Connected ? "Партия закрыта. Можно играть снова." : session.Error;
            }
            catch (OperationCanceledException) { Status = "Подключение отменено."; }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.AddressAlreadyInUse)
            { Status = "Порт занят. Выберите другой порт в обоих окнах."; }
            catch (Exception e) when (NetworkSession.IsConnectionError(e) || e is ArgumentException)
            { Status = e.Message; }
            finally
            {
                connecting = null;
                Busy = false;
            }
        }
    }
}
