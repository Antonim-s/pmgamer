using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using IslandOutposts.Game;
using IslandOutposts.Network;
using static IslandOutposts.UiTheme;

namespace IslandOutposts
{
    internal sealed class LobbyForm : Form
    {
        private readonly ComboBox mapChoice = Choice("Карта");
        private readonly ComboBox visionChoice = Choice("Видимость");
        private readonly TextBox hostAddress = Input("IPv4 ведущего");
        private readonly NumericUpDown port = new NumericUpDown();
        private readonly Label status = CreateLabel(15, Muted);
        private readonly Button hostButton = CreateButton("Создать партию", BoardView.Blue, Background);
        private readonly Button joinButton = CreateButton("Подключиться", BoardView.Coral, Background);
        private readonly Button cancelButton = CreateButton("Отменить", Card, Ink);
        private CancellationTokenSource? connecting;
        private bool closing;

        public LobbyForm()
        {
            Text = $"{Program.WindowTitle} · Сетевая игра";
            ClientSize = new Size(850, 570);
            MinimumSize = new Size(720, 585);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Background;
            var root = CreateTable(1, 5, Background);
            root.Padding = new Padding(24, 16, 24, 16);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
            root.Controls.Add(CreateLabel(32, Ink, FontStyle.Bold, "Островные форпосты"), 0, 0);
            root.Controls.Add(CreateLabel(16, Muted, text: "Сетевая партия для двух игроков"), 0, 1);

            var cards = CreateTable(2, 1, Background);
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            cards.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var host = MakeCard();
            host.Margin = new Padding(0, 0, 7, 0);
            var guest = MakeCard();
            guest.Margin = new Padding(7, 0, 0, 0);
            host.Controls.Add(CreateLabel(23, BoardView.Blue, FontStyle.Bold, "Ведущий"), 0, 0);
            host.Controls.Add(CreateLabel(15, Muted, text: "Вы играете за синих. Передайте второму игроку свой IPv4 и порт."), 0, 1);
            host.Controls.Add(CreateLabel(13, Muted, text: "Карта"), 0, 2);
            mapChoice.DisplayMember = nameof(GameMap.Name);
            foreach (GameMap map in Maps.All) mapChoice.Items.Add(map);
            mapChoice.SelectedIndex = 0;
            host.Controls.Add(mapChoice, 0, 3);
            host.Controls.Add(CreateLabel(13, Muted, text: "Видимость"), 0, 4);
            visionChoice.Items.AddRange(new[] { "Открытая карта", "Туман войны" });
            visionChoice.SelectedIndex = 0;
            host.Controls.Add(visionChoice, 0, 5);
            host.Controls.Add(CreateLabel(13, Muted, text: "Ваш IPv4"), 0, 6);
            var addresses = Input("Адреса этого компьютера");
            addresses.ReadOnly = true;
            try { addresses.Text = string.Join(", ", LanConnection.LocalAddresses().Select(a => a.ToString())); }
            catch (NetworkInformationException) { }
            if (addresses.Text.Length == 0) addresses.Text = "Посмотрите IPv4 командой ipconfig";
            host.Controls.Add(addresses, 0, 7);
            host.Controls.Add(hostButton, 0, 9);
            guest.Controls.Add(CreateLabel(23, BoardView.Coral, FontStyle.Bold, "Второй игрок"), 0, 0);
            guest.Controls.Add(CreateLabel(15, Muted, text: "Вы играете за коралловых. Для игры по сети введите IPv4 ведущего."), 0, 1);
            guest.Controls.Add(CreateLabel(13, Muted, text: "IPv4 ведущего"), 0, 2);
            hostAddress.TextChanged += (_, __) =>
            {
                bool loopback = IPAddress.TryParse(hostAddress.Text.Trim(), out IPAddress ip) &&
                    ip.AddressFamily == AddressFamily.InterNetwork && IPAddress.IsLoopback(ip);
                joinButton.Text = loopback ? "Подключиться к себе" : "Подключиться";
            };
            hostAddress.Text = IPAddress.Loopback.ToString();
            guest.Controls.Add(hostAddress, 0, 3);
            var note = CreateLabel(15, Muted, text: "Чтобы сыграть на этом ПК, запустите игру дважды. В первом окне создайте партию, во втором подключитесь к 127.0.0.1.");
            guest.Controls.Add(note, 0, 5);
            guest.SetRowSpan(note, 3);
            guest.Controls.Add(joinButton, 0, 9);
            cards.Controls.Add(host, 0, 0);
            cards.Controls.Add(guest, 1, 0);
            root.Controls.Add(cards, 0, 2);

            var tools = CreateTable(4, 1, Background);
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 83));
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 99));
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            tools.Controls.Add(CreateLabel(14, Muted, text: "Порт TCP"), 0, 0);
            port.Minimum = 1;
            port.Maximum = 65535;
            port.Value = LanConnection.DefaultPort;
            port.Anchor = AnchorStyles.Left;
            port.AccessibleName = "Порт TCP";
            port.Width = 91;
            port.Font = hostAddress.Font;
            tools.Controls.Add(port, 1, 0);
            cancelButton.Margin = new Padding(0, 9, 0, 4);
            cancelButton.Visible = false;
            tools.Controls.Add(cancelButton, 3, 0);
            root.Controls.Add(tools, 0, 3);
            status.Text = "У ведущего и второго игрока должен быть указан один и тот же порт.";
            root.Controls.Add(status, 0, 4);
            Controls.Add(root);

            hostButton.Click += async (_, __) => await OpenGameAsync(true);
            joinButton.Click += async (_, __) => await OpenGameAsync(false);
            cancelButton.Click += (_, __) => connecting?.Cancel();
        }

        private static TableLayoutPanel MakeCard()
        {
            var card = CreateTable(1, 10, Surface);
            card.Padding = new Padding(16);
            foreach (int height in new[] { 36, 44, 21, 33, 21, 33, 21, 33 })
                card.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            return card;
        }

        private static ComboBox Choice(string name) => new ComboBox
        {
            AccessibleName = name, DropDownStyle = ComboBoxStyle.DropDownList,
            Dock = DockStyle.Top, Font = new Font("Segoe UI", 15, FontStyle.Regular, GraphicsUnit.Pixel)
        };

        private static TextBox Input(string name) => new TextBox
        {
            AccessibleName = name, Dock = DockStyle.Top,
            Font = new Font("Segoe UI", 15, FontStyle.Regular, GraphicsUnit.Pixel)
        };

        private void SetBusy(bool busy)
        {
            hostButton.Enabled = joinButton.Enabled = hostAddress.Enabled = !busy;
            port.Enabled = mapChoice.Enabled = visionChoice.Enabled = !busy;
            cancelButton.Visible = busy;
        }

        private async Task OpenGameAsync(bool host)
        {
            if (connecting != null) return;
            using var cancel = new CancellationTokenSource();
            connecting = cancel;
            SetBusy(true);
            int chosenPort = (int)port.Value;
            status.ForeColor = Muted;
            status.Text = host ? $"Ожидание второго игрока на порту {chosenPort}…" : "Подключаемся к ведущему…";
            try
            {
                using NetworkSession session = host
                    ? await LanConnection.HostAsync(chosenPort, (GameMap)mapChoice.SelectedItem, visionChoice.SelectedIndex == 1, cancel.Token)
                    : await LanConnection.JoinAsync(hostAddress.Text, chosenPort, cancel.Token);
                if (closing || cancel.IsCancellationRequested) return;
                using var game = new MainForm(session);
                Hide();
                game.ShowDialog();
                if (!closing)
                {
                    status.ForeColor = session.Connected ? Muted : Warning;
                    status.Text = session.Connected
                        ? "Можно создать новую партию или подключиться к другому ведущему."
                        : session.Error + " Можно подключиться заново.";
                }
            }
            catch (OperationCanceledException) { if (!closing) status.Text = "Подключение отменено."; }
            catch (Exception ex) when (NetworkSession.IsConnectionError(ex) || ex is ArgumentException || ex is NetworkInformationException)
            {
                if (!closing)
                {
                    status.ForeColor = Warning;
                    status.Text = ex is SocketException socket && socket.SocketErrorCode == SocketError.AddressAlreadyInUse
                        ? "Порт уже занят. Укажите другой порт в обоих окнах." : ex.Message;
                }
            }
            finally
            {
                connecting = null;
                if (!closing && !IsDisposed) { SetBusy(false); Show(); }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing = true;
            connecting?.Cancel();
            base.OnFormClosing(e);
        }
    }
}
