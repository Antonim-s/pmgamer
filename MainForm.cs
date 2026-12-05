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
            layout.Controls.Add(UiTheme.CreateLabel(20, UiTheme.Ink, FontStyle.Bold, "  Архипелаг"), 0, 0);
            layout.Controls.Add(board, 0, 1);
            Controls.Add(layout);
        }
    }
}
