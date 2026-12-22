using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using IslandOutposts.Game;
using IslandOutposts.Network;
using static IslandOutposts.UiTheme;

namespace IslandOutposts
{
    internal sealed class MainForm : Form
    {
        private readonly NetworkSession session;
        private PlayerView View => session.View;
        private int? selectedFort;
        private int drawnRevision = -1;
        private readonly BoardView board = new BoardView();
        private readonly Label turnCaption = CreateLabel(13, Muted, FontStyle.Bold);
        private readonly Label currentPlayer = CreateLabel(29, Ink, FontStyle.Bold);
        private readonly Label turnDetail = CreateLabel(13, Muted);
        private readonly Label blueCount = CreateLabel(16, BoardView.Blue, FontStyle.Bold);
        private readonly Label coralCount = CreateLabel(16, BoardView.Coral, FontStyle.Bold);
        private readonly Label orderTitle = CreateLabel(19, Ink, FontStyle.Bold);
        private readonly Label orderDetail = CreateLabel(14, Muted);
        private readonly Label eventLog = CreateLabel(13, Muted);
        private readonly Button passButton = CreateButton("Пропустить ход", Card, Ink);
        private readonly Button rematchButton = CreateButton("Реванш", Card, Ink);

        public MainForm(NetworkSession session)
        {
            this.session = session;
            Text = $"{Program.WindowTitle} · {Match.PlayerName(View.Side)}";
            ClientSize = new Size(1160, 734);
            MinimumSize = new Size(980, 670);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Background;
            ForeColor = Ink;

            var root = CreateTable(1, 2, Background);
            root.Padding = new Padding(22, 13, 22, 22);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 79));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildGameArea(), 0, 1);
            Controls.Add(root);

            board.FortClicked += OnFortClicked;
            board.SelectionCanceled += CancelSelection;
            board.HoverChanged += ShowOrderHint;
            passButton.Click += async (_, __) => await session.SubmitAsync("pass");
            rematchButton.Click += async (_, __) => await session.SubmitAsync("rematch");
            session.Changed += RefreshGame;
            RefreshGame();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _ = session.ReadUntilClosedAsync();
        }

        private Control BuildHeader()
        {
            var header = CreateTable(4, 2, Background);
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, session.IsHost ? 105 : 0));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
            header.Controls.Add(CreateLabel(32, Ink, FontStyle.Bold, "Островные форпосты"), 0, 0);
            string mode = View.Fog ? "Туман войны" : "Открытая карта";
            header.Controls.Add(CreateLabel(15, Muted, text: $"Ваша сторона — {Match.PlayerName(View.Side)}   ·   {mode}"), 0, 1);

            Button rules = CreateButton("Правила", Card, Ink);
            rules.Click += (_, __) => ShowRules();
            Button leave = CreateButton("В лобби", BoardView.Blue, Background);
            leave.Click += (_, __) => Close();
            Button[] buttons = { rules, rematchButton, leave };
            for (int i = 0; i < buttons.Length; i++)
            {
                Button button = buttons[i];
                button.Margin = new Padding(5, 14, 0, 14);
                header.Controls.Add(button, i + 1, 0);
                header.SetRowSpan(button, 2);
            }
            rematchButton.Visible = session.IsHost;
            return header;
        }

        private Control BuildGameArea()
        {
            var area = CreateTable(2, 1, Background);
            area.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            area.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 305));
            board.Dock = DockStyle.Fill;
            board.Margin = new Padding(0, 0, 15, 0);
            area.Controls.Add(board, 0, 0);
            area.Controls.Add(BuildSidebar(), 1, 0);
            return area;
        }

        private Control BuildSidebar()
        {
            var sidebar = CreateTable(1, 9, Surface);
            sidebar.Padding = new Padding(17, 13, 17, 14);
            foreach (int height in new[] { 26, 43, 27, 74, 17, 28, 96, 42 })
                sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            sidebar.Controls.Add(turnCaption, 0, 0);
            sidebar.Controls.Add(currentPlayer, 0, 1);
            sidebar.Controls.Add(turnDetail, 0, 2);

            var scores = CreateTable(2, 1, Surface);
            scores.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            scores.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            scores.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            scores.Controls.Add(BuildScore("Синие", blueCount, new Padding(0, 5, 5, 5)), 0, 0);
            scores.Controls.Add(BuildScore("Коралловые", coralCount, new Padding(5, 5, 0, 5)), 1, 0);
            sidebar.Controls.Add(scores, 0, 3);

            sidebar.Controls.Add(orderTitle, 0, 5);
            orderDetail.TextAlign = ContentAlignment.TopLeft;
            orderDetail.Padding = new Padding(0, 6, 0, 0);
            sidebar.Controls.Add(orderDetail, 0, 6);
            sidebar.Controls.Add(passButton, 0, 7);

            var log = CreateTable(1, 2, Surface);
            log.Padding = new Padding(0, 15, 0, 0);
            log.RowStyles.Add(new RowStyle(SizeType.Absolute, 29));
            log.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            log.Controls.Add(CreateLabel(15, Ink, FontStyle.Bold, "Последний ход"), 0, 0);
            eventLog.TextAlign = ContentAlignment.TopLeft;
            log.Controls.Add(eventLog, 0, 1);
            sidebar.Controls.Add(log, 0, 8);

            return sidebar;
        }

        private static Control BuildScore(string name, Label count, Padding margin)
        {
            var score = CreateTable(1, 2, Card);
            score.Padding = new Padding(10, 6, 6, 6);
            score.Margin = margin;
            score.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            score.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
            score.Controls.Add(CreateLabel(12, Muted, text: name), 0, 0);
            score.Controls.Add(count, 0, 1);
            return score;
        }

        private async void OnFortClicked(int id)
        {
            if (!session.CanMove) { ShowOrderHint(); return; }
            Fort? fort = View.Find(id);
            if (fort == null) { ShowFeedback("Выберите видимую базу на карте."); return; }
            if (selectedFort == id) { CancelSelection(); return; }
            if (selectedFort is int source)
            {
                if (!View.AreConnected(source, id)) { ShowFeedback("Выберите цель по подсвеченному маршруту."); return; }
                await session.SubmitAsync("move", source, id);
                return;
            }
            if (fort.Owner != View.Side) { ShowFeedback("Выберите базу своей стороны."); return; }
            if (fort.DetachmentSize == 0) { ShowFeedback("Гарнизона пока недостаточно для отправки."); return; }
            selectedFort = id;
            board.SetState(View, selectedFort);
            ShowOrderHint();
        }

        private void CancelSelection()
        {
            selectedFort = null;
            board.SetState(View, null);
            ShowOrderHint();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && selectedFort.HasValue) { CancelSelection(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private string Score(Player side)
        {
            int n = View.Forts.Count(f => f.Owner == side);
            if (!View.Fog) return $"{n} / {View.Forts.Length} баз";
            return side == View.Side ? $"своих: {n}" : $"видно: {n}";
        }

        private void RefreshGame()
        {
            if (drawnRevision != View.Revision || !session.CanMove) selectedFort = null;
            drawnRevision = View.Revision;
            turnCaption.Text = View.IsFinished ? "ПАРТИЯ ЗАВЕРШЕНА" : $"ХОД {View.TurnNumber:00} / {Match.TurnLimit}";
            Player shown = View.Winner ?? View.CurrentPlayer;
            currentPlayer.Text = View.IsFinished && View.Winner == null ? "Ничья" : Match.PlayerName(shown);
            currentPlayer.ForeColor = View.IsFinished && View.Winner == null ? Ink : BoardView.TeamColor(shown);
            turnDetail.Text = !session.Connected ? "Соединение закрыто" : View.IsFinished ? "Итог партии" :
                session.Pending ? "Отправка хода…" : session.CanMove ? "Ваш ход" : "Ход соперника";
            blueCount.Text = Score(Player.Blue);
            coralCount.Text = Score(Player.Coral);
            passButton.Enabled = session.CanMove;
            rematchButton.Enabled = session.IsHost && session.Connected && !session.Pending && View.IsFinished;
            eventLog.Text = View.LastEvent;
            board.SetState(View, selectedFort);
            ShowOrderHint();
            if (session.Error.Length > 0) ShowFeedback(session.Error);
            if (!session.Connected && IsHandleCreated && !Disposing && !IsDisposed)
                BeginInvoke(new Action(Close));
        }

        private void ShowOrderHint()
        {
            orderDetail.ForeColor = Muted;
            if (!session.Connected)
            {
                orderTitle.Text = "Связь прервана";
                orderDetail.Text = "Вернитесь в лобби, чтобы подключиться заново.";
                return;
            }
            if (View.IsFinished)
            {
                orderTitle.Text = !View.Winner.HasValue ? "Ничья" : View.Winner == View.Side ? "Вы победили" : "Вы проиграли";
                orderDetail.Text = session.IsHost ? "Нажмите «Реванш» для новой партии или вернитесь в лобби, чтобы сменить настройки." :
                    "Ведущий может начать реванш. Новую комнату можно открыть в лобби.";
                return;
            }
            Fort? hover = View.Find(board.HoveredFort);
            Fort? source = selectedFort.HasValue ? View.Find(selectedFort.Value) : null;
            if (source != null)
            {
                if (hover != null && hover.Id != source.Id)
                {
                    orderTitle.Text = hover.Name;
                    if (!View.AreConnected(source.Id, hover.Id)) { ShowFeedback("Прямого маршрута к этой базе нет."); return; }
                    MovePreview next = MovePreview.Calculate(source, hover);
                    orderDetail.Text = $"{ZoneText.Describe(hover.Kind).Name}. Отряд — {next.Sent}.\r\n" +
                        $"Итог — {next.Result}. Гарнизон до пополнения — {next.GarrisonAfter}.";
                    return;
                }
                orderTitle.Text = source.Name;
                orderDetail.Text = $"Отряд — {source.DetachmentSize}. Наведите на цель для прогноза, щёлкните для отправки. Esc снимает выбор.";
                return;
            }
            if (hover != null)
            {
                var zone = ZoneText.Describe(hover.Kind);
                orderTitle.Text = hover.Name;
                orderDetail.Text = $"{zone.Name} · {Match.PlayerName(hover.Owner)}.\r\n{zone.Rule}";
                return;
            }
            orderTitle.Text = session.CanMove ? "Выберите базу" : "Ожидание";
            orderDetail.Text = session.CanMove ? "Выберите свою базу, затем нажмите на цель по линии." :
                session.Pending ? "Ожидаем подтверждения хода." : "Сейчас ходит соперник. Можно осматривать видимые базы.";
        }

        private void ShowFeedback(string message)
        {
            orderDetail.ForeColor = Warning;
            orderDetail.Text = message;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && session.Connected && !View.IsFinished &&
                MessageBox.Show(this, "Выйти из партии и закрыть соединение?", "Выход в лобби",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                e.Cancel = true;
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                session.Changed -= RefreshGame;
                session.Dispose();
            }
            base.Dispose(disposing);
        }

        private void ShowRules()
        {
            var zones = new List<string>();
            foreach (ZoneKind kind in new[] { ZoneKind.Barracks, ZoneKind.Fortress, ZoneKind.Harbor, ZoneKind.Beacon })
            {
                var zone = ZoneText.Describe(kind);
                zones.Add($"{zone.Name}. {zone.Rule}");
            }
            string rules =
                "Каждый игрок управляет своей стороной в отдельном окне. При тумане войны видны свои базы и их прямые соседи. " +
                "Связь маяков тоже открывает соседнюю точку.\n\n" +
                "Синие ходят первыми. В начале хода свои базы получают по одному бойцу, казармы — по два. " +
                "Нейтральные гарнизоны сохраняют численность.\n\n" +
                "Выберите свою базу, затем цель по линии. Обычно уходит половина гарнизона с округлением вниз. " +
                "Союзники получают подкрепление. При атаке побеждает отряд, превосходящий суммарную защиту. " +
                "При равенстве база остаётся у владельца.\n\n" +
                string.Join("\n", zones) + "\n\n" +
                "За ход можно отправить один отряд или пропустить ход. Esc и правая кнопка снимают выбор. " +
                "Захват последней базы соперника приносит победу. Через " + Match.TurnLimit +
                " ходов решает число баз. При равенстве — ничья.";

            MessageBox.Show(this, rules, "Правила игры", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
