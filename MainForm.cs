using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using IslandOutposts.Game;

namespace IslandOutposts
{
    internal sealed class MainForm : Form
    {
        private static readonly Color Background = Color.FromArgb(13, 26, 36);
        private static readonly Color Surface = Color.FromArgb(19, 37, 50);
        private static readonly Color Card = Color.FromArgb(26, 49, 62);
        private static readonly Color Ink = Color.FromArgb(237, 244, 242);
        private static readonly Color Muted = Color.FromArgb(168, 193, 200);
        private static readonly Color Warning = Color.FromArgb(255, 182, 132);

        private Match match = new Match();
        private int? selectedFort;
        private readonly List<string> recentEvents = new List<string>();
        private readonly BoardView board = new BoardView();
        private readonly ComboBox mapChoice = new ComboBox();
        private readonly Label turnCaption = CreateLabel(13, Muted, FontStyle.Bold);
        private readonly Label currentPlayer = CreateLabel(29, Ink, FontStyle.Bold);
        private readonly Label turnDetail = CreateLabel(13, Muted);
        private readonly Label blueCount = CreateLabel(16, BoardView.Blue, FontStyle.Bold);
        private readonly Label coralCount = CreateLabel(16, BoardView.Coral, FontStyle.Bold);
        private readonly Label orderTitle = CreateLabel(19, Ink, FontStyle.Bold);
        private readonly Label orderDetail = CreateLabel(14, Muted);
        private readonly Label eventLog = CreateLabel(13, Muted);
        private readonly Button passButton = CreateButton("Пропустить ход", Card, Ink);

        public MainForm()
        {
            Text = "Островные форпосты";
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
            passButton.Click += (_, __) => PassTurn();
            AddEvent("Партия началась.");
            RefreshGame();
            ShowOrderHint();
        }

        private Control BuildHeader()
        {
            var header = CreateTable(4, 2, Background);
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 164));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 107));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 146));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));

            Label title = CreateLabel(32, Ink, FontStyle.Bold, "Островные форпосты");
            Label subtitle = CreateLabel(14, Muted, text: "Пошаговая дуэль для двух игроков");
            header.Controls.Add(title, 0, 0);
            header.Controls.Add(subtitle, 0, 1);

            var mapField = CreateTable(1, 2, Background);
            mapField.Margin = new Padding(0, 2, 14, 5);
            mapField.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            mapField.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            mapField.Controls.Add(CreateLabel(13, Muted, text: "Карта"), 0, 0);
            mapChoice.AccessibleName = "Выбор карты";
            mapChoice.DropDownStyle = ComboBoxStyle.DropDownList;
            mapChoice.FlatStyle = FlatStyle.Flat;
            mapChoice.BackColor = Card;
            mapChoice.ForeColor = Ink;
            mapChoice.Font = new Font("Segoe UI", 15, FontStyle.Regular, GraphicsUnit.Pixel);
            mapChoice.Dock = DockStyle.Top;
            mapChoice.Margin = Padding.Empty;
            mapChoice.DisplayMember = nameof(GameMap.Name);
            foreach (GameMap map in Maps.All)
                mapChoice.Items.Add(map);
            mapChoice.SelectedItem = match.Map;
            mapChoice.SelectionChangeCommitted += (_, __) =>
            {
                if (mapChoice.SelectedItem is GameMap chosen && chosen != match.Map)
                    StartNewMatch(chosen);
            };
            mapField.Controls.Add(mapChoice, 0, 1);
            header.Controls.Add(mapField, 1, 0);
            header.SetRowSpan(mapField, 2);

            Button rules = CreateButton("Правила", Card, Ink);
            rules.Dock = DockStyle.None;
            rules.Anchor = AnchorStyles.Left;
            rules.Size = new Size(92, 40);
            rules.Click += (_, __) => ShowRules();
            header.Controls.Add(rules, 2, 0);
            header.SetRowSpan(rules, 2);

            Button restart = CreateButton("Новая партия", BoardView.Blue, Background);
            restart.Dock = DockStyle.None;
            restart.Anchor = AnchorStyles.Left;
            restart.Size = new Size(146, 40);
            restart.Click += (_, __) => StartNewMatch(match.Map);
            header.Controls.Add(restart, 3, 0);
            header.SetRowSpan(restart, 2);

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
            log.Controls.Add(CreateLabel(15, Ink, FontStyle.Bold, "Журнал партии"), 0, 0);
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

        private void OnFortClicked(int clickedFort)
        {
            if (match.IsFinished)
                return;

            if (clickedFort < 0)
            {
                ShowFeedback("Щёлкните по базе на карте.");
                return;
            }

            if (selectedFort == clickedFort)
            {
                CancelSelection();
                return;
            }

            if (!selectedFort.HasValue)
            {
                string? error = match.GetSelectionError(clickedFort);
                if (error != null)
                {
                    ShowFeedback(error);
                    return;
                }

                selectedFort = clickedFort;
                RefreshGame();
                ShowOrderHint();
                return;
            }

            if (match.TrySend(selectedFort.Value, clickedFort, out string message))
                CompleteAction(message);
            else
                ShowFeedback(message);
        }

        private void PassTurn()
        {
            if (match.TryPass(out string message))
                CompleteAction(message);
        }

        private void CancelSelection()
        {
            if (selectedFort.HasValue)
            {
                selectedFort = null;
                RefreshGame();
                ShowOrderHint();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && selectedFort.HasValue)
            {
                CancelSelection();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void CompleteAction(string message)
        {
            selectedFort = null;
            AddEvent(message);
            RefreshGame();
            ShowOrderHint();
        }

        private void RefreshGame()
        {
            bool hasWinner = match.Winner.HasValue;
            turnCaption.Text = match.IsFinished ? "ПАРТИЯ ЗАВЕРШЕНА" : $"ХОД {match.TurnNumber:00} / {Match.TurnLimit}";
            Player shownPlayer = match.Winner ?? match.CurrentPlayer;
            currentPlayer.Text = match.IsFinished && !hasWinner ? "Ничья" : Match.PlayerName(shownPlayer);
            currentPlayer.ForeColor = match.IsFinished && !hasWinner ? Ink : BoardView.TeamColor(shownPlayer);
            turnDetail.Text = match.IsFinished ? (hasWinner ? "Победители" : "Равное число баз") : "Пополнение баз +1, казарм +2";
            blueCount.Text = $"{match.CountForts(Player.Blue)} / {match.Forts.Count} баз";
            coralCount.Text = $"{match.CountForts(Player.Coral)} / {match.Forts.Count} баз";
            passButton.Enabled = !match.IsFinished;
            board.SetState(match, selectedFort);
        }

        private void ShowOrderHint()
        {
            orderDetail.ForeColor = Muted;
            if (match.IsFinished)
            {
                if (match.Winner is Player winner)
                {
                    Player loser = winner == Player.Blue ? Player.Coral : Player.Blue;
                    orderTitle.Text = "Победа";
                    orderDetail.Text = $"{Match.PlayerName(winner)} победили. {Match.PlayerName(loser)} проиграли.";
                }
                else
                {
                    orderTitle.Text = "Ничья";
                    orderDetail.Text = "Лимит ходов исчерпан. Игроки удержали одинаковое число баз.";
                }
                return;
            }

            int hovered = board.HoveredFort;
            if (selectedFort is int sourceId)
            {
                Fort source = match.Forts[sourceId];
                if (hovered >= 0 && hovered != sourceId)
                {
                    Fort target = match.Forts[hovered];
                    orderTitle.Text = target.Name;
                    MovePreview? move = match.PreviewMove(sourceId, hovered, out string why);
                    if (move == null)
                        ShowFeedback(why);
                    else
                        orderDetail.Text = $"{ZoneText.Describe(target.Kind).Name}. Отряд — {move.Sent}.\r\n" +
                            $"Итог — {move.Result}. Гарнизон до пополнения — {move.GarrisonAfter}.";
                    return;
                }
                orderTitle.Text = source.Name;
                orderDetail.Text = $"{ZoneText.Describe(source.Kind).Name}. Отряд — {source.DetachmentSize}. " +
                    "Наведите на цель для прогноза. Щелчок подтвердит ход, Esc отменит выбор.";
                return;
            }

            if (hovered >= 0)
            {
                Fort fort = match.Forts[hovered];
                var zone = ZoneText.Describe(fort.Kind);
                orderTitle.Text = fort.Name;
                orderDetail.Text = $"{zone.Name} · {Match.PlayerName(fort.Owner)}.\r\n{zone.Rule}";
                return;
            }

            orderTitle.Text = "Выберите базу";
            orderDetail.Text = "Выберите свою базу и цель по линии. Из порта можно отправить даже одного бойца.";
        }

        private void ShowFeedback(string message)
        {
            orderDetail.ForeColor = Warning;
            orderDetail.Text = message;
        }

        private void AddEvent(string message)
        {
            recentEvents.Insert(0, message);
            if (recentEvents.Count > 3)
                recentEvents.RemoveAt(3);
            eventLog.Text = string.Join("\r\n", recentEvents);
        }

        private void StartNewMatch(GameMap nextMap)
        {
            if (!match.IsFinished && match.TurnNumber > 1)
            {
                DialogResult answer = MessageBox.Show(this, $"Начать новую партию на карте «{nextMap.Name}»? Текущая партия завершится.",
                    "Новая партия", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes)
                {
                    mapChoice.SelectedItem = match.Map;
                    return;
                }
            }

            match = new Match(nextMap);
            selectedFort = null;
            recentEvents.Clear();
            AddEvent($"Открыта карта «{nextMap.Name}».");
            RefreshGame();
            ShowOrderHint();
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

        private static TableLayoutPanel CreateTable(int columns, int rows, Color background)
        {
            return new TableLayoutPanel
            {
                ColumnCount = columns,
                RowCount = rows,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                BackColor = background
            };
        }

        private static Label CreateLabel(int size, Color color, FontStyle style = FontStyle.Regular, string text = "")
        {
            return new Label
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Font = new Font("Segoe UI", size, style, GraphicsUnit.Pixel),
                ForeColor = color,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = text
            };
        }

        private static Button CreateButton(string text, Color background, Color foreground)
        {
            var button = new Button
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Text = text,
                BackColor = background,
                ForeColor = foreground,
                Font = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderColor = Color.FromArgb(65, 91, 103);
            return button;
        }
    }
}
