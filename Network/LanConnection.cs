using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using IslandOutposts.Game;

namespace IslandOutposts.Network
{
    internal static class LanConnection
    {
        public const int DefaultPort = 45233;

        public static IPAddress[] LocalAddresses() => NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(u => u.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
            .Distinct().ToArray();

        internal static IPAddress ParseHostAddress(string address)
        {
            if (!IPAddress.TryParse(address.Trim(), out IPAddress ip) || ip.AddressFamily != AddressFamily.InterNetwork ||
                ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.Broadcast))
                throw new ArgumentException("Введите IPv4-адрес ведущего.");
            return ip;
        }

        public static Task<NetworkSession> HostAsync(int port, GameMap map, bool fog, CancellationToken cancel) =>
            HostAsync(new TcpListener(IPAddress.Any, port), map, fog, cancel);

        internal static async Task<NetworkSession> HostAsync(TcpListener listener, GameMap map, bool fog, CancellationToken cancel)
        {
            try
            {
                listener.Start(2);
                using (cancel.Register(listener.Stop))
                {
                    while (true)
                    {
                        cancel.ThrowIfCancellationRequested();
                        TcpClient client = await listener.AcceptTcpClientAsync();
                        bool accepted = false;
                        try
                        {
                            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                            timeout.CancelAfter(TimeSpan.FromSeconds(10));
                            try
                            {
                                NetworkSession session;
                                using (timeout.Token.Register(client.Close))
                                    session = await NetworkSession.StartHostAsync(new JsonPeer(client), map, fog);
                                timeout.Token.ThrowIfCancellationRequested();
                                accepted = true;
                                return session;
                            }
                            catch (Exception ex) when (timeout.IsCancellationRequested ||
                                NetworkSession.IsConnectionError(ex) || ex is InvalidOperationException)
                            {
                                cancel.ThrowIfCancellationRequested();
                            }
                        }
                        finally
                        {
                            if (!accepted) client.Close();
                        }
                    }
                }
            }
            catch (Exception) when (cancel.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancel);
            }
            finally { listener.Stop(); }
        }

        public static async Task<NetworkSession> JoinAsync(string address, int port, CancellationToken cancel)
        {
            IPAddress ip = ParseHostAddress(address);

            var client = new TcpClient(AddressFamily.InterNetwork);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(TimeSpan.FromSeconds(12));
            try
            {
                NetworkSession session;
                using (timeout.Token.Register(client.Close))
                {
                    await client.ConnectAsync(ip, port);
                    session = await NetworkSession.StartGuestAsync(new JsonPeer(client));
                }
                timeout.Token.ThrowIfCancellationRequested();
                return session;
            }
            catch (Exception) when (timeout.IsCancellationRequested)
            {
                client.Close();
                cancel.ThrowIfCancellationRequested();
                throw new IOException("Истекло время подключения. Проверьте адрес и порт ведущего.");
            }
            catch (InvalidOperationException ex)
            {
                client.Close();
                throw new IOException("Ведущий закрыл соединение при подключении.", ex);
            }
            catch { client.Close(); throw; }
        }
    }
}
