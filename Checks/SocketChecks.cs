using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IslandOutposts.Game;
using IslandOutposts.Network;
using static IslandOutposts.Checks.Program;

namespace IslandOutposts.Checks
{
    internal static class SocketChecks
    {
        public static async Task RunAsync(bool useStreams)
        {
            HostAddresses();
            await BufferedFrames();
            foreach (GameMap map in Maps.All)
                foreach (bool fog in new[] { false, true })
                    await TwoProcesses(map, fog, useStreams);
            if (!useStreams) await Framing();
            string transport = useStreams ? "каналы процессов" : "TCP";
            Console.WriteLine($"Проверено сетевых сценариев ({transport}) — {Maps.All.Count * 2}.");
        }

        // Берём любое безопасное направление. Партия должна дойти до лимита
        // даже на карте с одной базой у каждой стороны и без нейтральных зон.
        private static Lane? Opening(PlayerView view)
        {
            foreach (var edge in view.Routes.OrderBy(e => view.Find(e.A)!.Owner == view.Find(e.B)!.Owner ? 1 : 0))
            foreach (var move in new[] { edge, new Lane(edge.B, edge.A) })
            {
                var source = view.Find(move.A)!;
                var target = view.Find(move.B)!;
                if (source.Owner == view.Side && source.DetachmentSize > 0 &&
                    (target.Owner == Player.Neutral || target.Owner == view.Side)) return move;
            }
            return null;
        }

        private static Task FirstAction(NetworkSession game)
        {
            var move = Opening(game.View);
            return move == null ? game.SubmitAsync("pass") : game.SubmitAsync("move", move.A, move.B);
        }

        private static Player? ExpectedWinner(GameMap map, bool fog)
        {
            var reference = new Match(map);
            for (int i = 0; i < Match.TurnLimit; i++)
            {
                var move = i < 2 ? Opening(PlayerView.Create(reference, reference.CurrentPlayer, fog, i, "")) : null;
                bool ok = move == null ? reference.TryPass(out _) : reference.TrySend(move.A, move.B, out _);
                Check(ok, "Ошибка эталонной партии");
            }
            return reference.Winner;
        }

        private sealed class ChunkStream : MemoryStream
        {
            private readonly int firstChunk;
            public ChunkStream(byte[] bytes, int firstChunk) : base(bytes) { this.firstChunk = firstChunk; }
            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token) =>
                base.ReadAsync(buffer, offset, Position == 0 ? Math.Min(count, firstChunk) : count, token);
        }

        private static async Task BufferedFrames()
        {
            byte[] hello = JsonPeer.Encode(new Packet { Type = "hello", Text = "Маяк" });
            byte[] frames = hello.Concat(JsonPeer.Encode(new Packet { Type = "pass", At = 3 })).ToArray();
            for (int split = 1; split <= hello.Length; split++)
            {
                using var peer = new JsonPeer(new ChunkStream(frames, split), Stream.Null);
                Check((await peer.ReceiveAsync())?.Text == "Маяк" && (await peer.ReceiveAsync())?.At == 3 &&
                    await peer.ReceiveAsync() == null, "Границы JSON и многобайтные символы");
            }
        }

        private static void HostAddresses()
        {
            foreach (string address in new[] { "127.0.0.1", "127.00.00.1" })
                Check(LanConnection.ParseHostAddress(address).Equals(IPAddress.Loopback), "Принят локальный адрес " + address);
            Check(LanConnection.ParseHostAddress(" 192.168.1.20 ").Equals(IPAddress.Parse("192.168.1.20")),
                "Адрес ведущего в локальной сети");
            foreach (string address in new[] { "", "0.0.0.0", "255.255.255.255", "::1", "ошибка" })
            {
                try { LanConnection.ParseHostAddress(address); }
                catch (ArgumentException) { continue; }
                throw new InvalidOperationException("Принят недопустимый адрес ведущего '" + address + "'.");
            }
        }

        private static async Task Framing()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using var sender = new TcpClient();
                Task<TcpClient> accept = listener.AcceptTcpClientAsync();
                await sender.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
                using var reader = new JsonPeer(await accept);
                var bytes = JsonPeer.Encode(new Packet {Type="hello", Text="Маяк"});
                byte[] second = JsonPeer.Encode(new Packet {Type="pass", At=2});
                int split = Array.IndexOf(bytes, (byte)0xD0) + 1;
                if (split <= 0) split = bytes.Length / 2;
                NetworkStream stream = sender.GetStream();
                await stream.WriteAsync(bytes, 0, split);
                Task<Packet?> first = reader.ReceiveAsync();
                byte[] remainder = bytes.Skip(split).Concat(second).ToArray();
                await stream.WriteAsync(remainder, 0, remainder.Length);
                Check((await first)?.Text == "Маяк" && (await reader.ReceiveAsync())?.Type == "pass",
                    "Разделение и объединение сообщений в TCP");
                sender.Close();
                Check(await reader.ReceiveAsync() == null, "Завершение сетевого потока");
            }
            finally { listener.Stop(); }
        }

        private static async Task WaitFor(Func<bool> ready, string condition)
        {
            var clock = Stopwatch.StartNew();
            while (!ready())
            {
                if (clock.Elapsed > TimeSpan.FromSeconds(10)) throw new TimeoutException(condition);
                await Task.Delay(8);
            }
        }

        private static async Task TwoProcesses(GameMap map, bool fog, bool useStreams)
        {
            var listener = useStreams ? null : new TcpListener(IPAddress.Loopback, 0);
            using var cancel = new CancellationTokenSource();
            try
            {
                var host = listener == null ? null : LanConnection.HostAsync(listener, map, fog, cancel.Token);
                if (host?.IsFaulted == true) await host;
                int port = listener == null ? 0 : ((IPEndPoint)listener.LocalEndpoint).Port;
                await PlayWithGuest(map, fog, host, port);
            }
            finally
            {
                cancel.Cancel();
                listener?.Stop();
            }
        }

        private static async Task PlayWithGuest(GameMap map, bool fog, Task<NetworkSession>? host, int port)
        {
            bool useStreams = host == null;
            string role = useStreams ? "--stream-peer" : "--socket-peer";
            var info = new ProcessStartInfo(typeof(Program).Assembly.Location,
                $"{role} {port} \"{map.Name}\" {(fog ? 1 : 0)}")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true,
                RedirectStandardInput = useStreams, RedirectStandardOutput = useStreams
            };
            using var child = Process.Start(info) ?? throw new Exception("Не удалось запустить второй процесс.");
            try
            {
                using var pipe = useStreams ? new JsonPeer(child.StandardOutput.BaseStream, child.StandardInput.BaseStream) : null;
                var start = host ?? NetworkSession.StartHostAsync(pipe!, map, fog);
                await WaitFor(() => start.IsCompleted || child.HasExited, "Приветствие второго процесса");
                Check(start.IsCompleted, "Второй процесс завершился до получения состояния.");
                using var game = await start;
                Task reading = game.ReadUntilClosedAsync();
                Check(game.IsHost && game.CanMove && game.View.Side == Player.Blue, "Роль ведущего");
                await FirstAction(game);
                for (int turn = 3; turn <= Match.TurnLimit; turn += 2)
                {
                    await WaitFor(() => game.CanMove || !game.Connected, "Ход гостя");
                    Check(game.CanMove && game.View.TurnNumber == turn, "Согласование номера хода");
                    await game.SubmitAsync("pass");
                }
                await WaitFor(() => game.View.IsFinished || !game.Connected, "Исход партии");
                Check(game.View.Winner == ExpectedWinner(map, fog) && game.View.Revision == Match.TurnLimit, "Итог на сервере");
                await game.SubmitAsync("rematch");
                Check(game.View.TurnNumber == 1 && game.View.Revision == Match.TurnLimit + 1, "Реванш");
                await WaitFor(() => reading.IsCompleted, "Обнаружение отключения гостя");
                await reading;
                Check(!game.Connected && !game.CanMove, "Разорванную партию нельзя продолжить");
                Check(child.WaitForExit(5000) && child.ExitCode == 0, "Проверка второго процесса");
            }
            finally
            {
                if (!child.HasExited) { child.Kill(); child.WaitForExit(2500); }
                string error = child.StandardError.ReadToEnd();
                if (error.Length > 0) Console.Error.WriteLine(error);
            }
        }

        public static async Task GuestProcess(int port, string map, bool fog, bool useStreams)
        {
            using var pipe = useStreams ? new JsonPeer(Console.OpenStandardInput(), Console.OpenStandardOutput()) : null;
            using var game = pipe != null
                ? await NetworkSession.StartGuestAsync(pipe)
                : await LanConnection.JoinAsync(fog ? "127.00.00.1" : "127.0.0.1", port, CancellationToken.None);
            Check(!game.CanMove && !game.IsHost && game.View.MapName == map && game.View.Fog == fog, "Настройки пришли от ведущего");
            await game.SubmitAsync("pass");
            Check(game.View.Revision == 0 && !game.Pending, "Гость не может ходить за ведущего");
            var expected = ExpectedWinner(Maps.All.Single(m => m.Name == map), fog);
            int sawResult = 0;
            game.Changed += () =>
            {
                var snapshot = game.View;
                if (snapshot.IsFinished && snapshot.Winner == expected && snapshot.Revision == Match.TurnLimit)
                    Interlocked.Exchange(ref sawResult, 1);
            };
            Task reading = game.ReadUntilClosedAsync();
            for (int turn = 2; turn <= Match.TurnLimit; turn += 2)
            {
                await WaitFor(() => game.CanMove || !game.Connected, "Ход ведущего");
                Check(game.CanMove && game.View.TurnNumber == turn, "Синхронизация гостя");
                if (turn == 2)
                {
                    if (fog) Check(game.View.LastEvent == "Соперник завершил ход.", "Скрытый ход по сети");
                    await game.SubmitAsync("move", int.MaxValue, 0);
                    await WaitFor(() => !game.Pending, "Ответ на неверный ход");
                    Check(game.CanMove && game.Error.Length > 0 && game.View.Revision == 1,
                        "Ведущий отклоняет неверный ход и сохраняет очередь гостя");
                    await FirstAction(game);
                }
                else await game.SubmitAsync("pass");
            }
            await WaitFor(() => game.View.Revision >= Match.TurnLimit + 1 || !game.Connected, "Получение реванша");
            Check(Volatile.Read(ref sawResult) == 1, "Гость получил результат партии перед реваншем");
            Check(game.View.Revision == Match.TurnLimit + 1 && game.View.TurnNumber == 1 && game.View.Side == Player.Coral, "Та же сторона после реванша");
            game.Dispose();
            if (!useStreams) await reading;
        }
    }
}
