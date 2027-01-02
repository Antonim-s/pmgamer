using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using IslandOutposts.Game;

namespace IslandOutposts.Network
{
    internal sealed class NetworkSession : IDisposable
    {
        private readonly JsonPeer peer;
        private readonly MatchAuthority? authority;
        private readonly SemaphoreSlim hostLock = new SemaphoreSlim(1, 1);
        private bool reading;

        private NetworkSession(JsonPeer peer, MatchAuthority? authority, PlayerView initial)
        {
            this.peer = peer;
            this.authority = authority;
            View = initial;
        }

        public PlayerView View { get; private set; }
        public string Error { get; private set; } = "";
        public bool Connected { get; private set; } = true;
        public bool Pending { get; private set; }
        public bool IsHost => authority != null;
        public bool CanMove => Connected && !Pending && !View.IsFinished && View.CurrentPlayer == View.Side;
        public event Action? Changed;

        public static async Task<NetworkSession> StartHostAsync(JsonPeer peer, GameMap map, bool fog)
        {
            Packet? hello = await peer.ReceiveAsync();
            if (hello?.Type != "hello") throw new InvalidDataException("Не получено приветствие игры.");
            var authority = new MatchAuthority(map, fog);
            await peer.SendAsync(new Packet { Type = "state", State = authority.ViewFor(Player.Coral) });
            return new NetworkSession(peer, authority, authority.ViewFor(Player.Blue));
        }

        public static async Task<NetworkSession> StartGuestAsync(JsonPeer peer)
        {
            await peer.SendAsync(new Packet { Type = "hello" });
            Packet? first = await peer.ReceiveAsync();
            if (first?.Type != "state" || first.State == null)
                throw new InvalidDataException("Ведущий не прислал начало партии.");
            first.State.Validate(Player.Coral);
            return new NetworkSession(peer, null, first.State);
        }

        public async Task ReadUntilClosedAsync()
        {
            if (reading) return;
            reading = true;
            try
            {
                while (Connected)
                {
                    Packet? packet = await peer.ReceiveAsync();
                    if (packet == null) break;
                    if (!Connected) break;
                    if (authority != null)
                        await ApplyOnHostAsync(Player.Coral, packet);
                    else
                    {
                        if ((packet.Type != "state" && packet.Type != "error") || packet.State == null)
                            throw new InvalidDataException("Неожиданный ответ ведущего.");
                        packet.State.Validate(Player.Coral);
                        if (packet.State.Revision < View.Revision)
                            throw new InvalidDataException("Неверный порядок состояний.");
                        View = packet.State;
                        Pending = false;
                        Error = packet.Type == "error" ? (packet.Text ?? "Ход отклонён.") : "";
                        Changed?.Invoke();
                    }
                }
                End("Соперник отключился.");
            }
            catch (Exception ex) when (IsConnectionError(ex)) { End("Связь прервана. " + ex.Message); }
        }

        public async Task SubmitAsync(string type, int? from = null, int? to = null)
        {
            bool rematch = type == "rematch" && IsHost && View.IsFinished;
            if (!Connected || Pending || (!CanMove && !rematch)) return;
            var command = new Packet { Type = type, At = View.Revision, From = from, To = to };
            Pending = true;
            Error = "";
            Changed?.Invoke();
            try
            {
                if (authority == null)
                    await peer.SendAsync(command);
                else
                    await ApplyOnHostAsync(Player.Blue, command);
            }
            catch (Exception ex) when (IsConnectionError(ex)) { End("Не удалось передать ход. " + ex.Message); }
            finally
            {
                if (IsHost && Connected)
                {
                    Pending = false;
                    Changed?.Invoke();
                }
            }
        }

        private async Task ApplyOnHostAsync(Player side, Packet command)
        {
            var host = authority ?? throw new InvalidOperationException("Обработать команду может только ведущий.");
            await hostLock.WaitAsync();
            try
            {
                if (!Connected) return;
                string? why = await Task.Run(() => host.Apply(side, command));
                if (!Connected) return;
                if (why != null)
                {
                    if (side == Player.Blue)
                        Error = why;
                    else
                        await peer.SendAsync(new Packet { Type = "error", Text = why, State = host.ViewFor(Player.Coral) });
                    return;
                }
                View = host.ViewFor(Player.Blue);
                Error = "";
                await peer.SendAsync(new Packet { Type = "state", State = host.ViewFor(Player.Coral) });
                if (Connected) Changed?.Invoke();
            }
            finally { hostLock.Release(); }
        }

        internal static bool IsConnectionError(Exception ex) =>
            ex is IOException || ex is InvalidDataException || ex is SocketException || ex is ObjectDisposedException;

        private void End(string reason)
        {
            if (!Connected) return;
            Connected = false;
            Pending = false;
            Error = reason;
            peer.Dispose();
            Changed?.Invoke();
        }

        public void Dispose() => End("Соединение закрыто.");
    }
}
