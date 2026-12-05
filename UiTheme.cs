using System.Drawing;
using System.Windows.Forms;

namespace IslandOutposts
{
    internal static class UiTheme
    {
        internal static readonly Color Background = Color.FromArgb(13, 26, 36);
        internal static readonly Color Surface = Color.FromArgb(19, 37, 50);
        internal static readonly Color Card = Color.FromArgb(26, 49, 62);
        internal static readonly Color Ink = Color.FromArgb(237, 244, 242);
        internal static readonly Color Muted = Color.FromArgb(168, 193, 200);
        internal static readonly Color Warning = Color.FromArgb(255, 182, 132);

        internal static TableLayoutPanel CreateTable(int columns, int rows, Color background)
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

        internal static Label CreateLabel(int size, Color color, FontStyle style = FontStyle.Regular, string text = "")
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

        internal static Button CreateButton(string text, Color background, Color foreground)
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
