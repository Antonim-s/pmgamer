using System.Drawing;
using System.Windows.Forms;
using IslandOutposts.Game;

namespace IslandOutposts
{
    internal sealed class MainForm : Form
    {
        public MainForm()
        {
            Text = "Островные форпосты";
            ClientSize = new Size(900, 600);
            MinimumSize = new Size(600, 420);
            StartPosition = FormStartPosition.CenterScreen;
            var board = new BoardView(Maps.Archipelago);
            var layout = UiTheme.CreateTable(1, 2, UiTheme.Surface);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var maps = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                DisplayMember = nameof(GameMap.Name),
                Anchor = AnchorStyles.Left,
                Width = 190,
                Margin = new Padding(12, 0, 0, 0)
            };
            foreach (GameMap map in Maps.All)
                maps.Items.Add(map);
            maps.SelectedItem = Maps.Archipelago;
            maps.SelectedIndexChanged += (_, __) =>
            {
                if (maps.SelectedItem is GameMap map)
                    board.ShowMap(map);
            };
            layout.Controls.Add(maps, 0, 0);
            layout.Controls.Add(board, 0, 1);
            Controls.Add(layout);
        }
    }
}
