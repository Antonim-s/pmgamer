using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using IslandOutposts.Game;

namespace IslandOutposts
{
    internal sealed class BoardView : Control
    {
        private Match match;

        public BoardView(GameMap map)
        {
            match = new Match(map);
            Dock = DockStyle.Fill;
            BackColor = UiTheme.Background;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void ShowMap(GameMap map)
        {
            match = new Match(map);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            float scale = Math.Min(ClientSize.Width / 800f, ClientSize.Height / 550f);
            if (scale <= 0) return;
            g.TranslateTransform((ClientSize.Width - 800 * scale) / 2,
                (ClientSize.Height - 550 * scale) / 2);
            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            GameMap map = match.Map;
            using var routePen = new Pen(UiTheme.Muted, 2);
            foreach (var route in map.Routes)
                g.DrawLine(routePen, map.Sites[route.First].Position, map.Sites[route.Second].Position);

            using var numberFont = new Font("Segoe UI", 17, FontStyle.Bold, GraphicsUnit.Pixel);
            using var nameFont = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);
            using var labelBrush = new SolidBrush(UiTheme.Ink);
            using var numberBrush = new SolidBrush(UiTheme.Background);
            using var center = new StringFormat {
                Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center
            };

            foreach (Fort fort in match.Forts)
            {
                PointF p = map.Sites[fort.Id].Position;
                var circle = new RectangleF(p.X - 24, p.Y - 24, 48, 48);
                Color color = fort.Owner == Player.Blue ? Color.SkyBlue :
                    fort.Owner == Player.Coral ? Color.LightSalmon : Color.PaleGoldenrod;
                using var fill = new SolidBrush(color);
                g.FillEllipse(fill, circle);
                g.DrawString(fort.Troops.ToString(), numberFont, numberBrush, circle, center);
                g.DrawString(fort.Name, nameFont, labelBrush,
                    new RectangleF(p.X - 73, p.Y + 25, 146, 25), center);
            }
        }
    }
}
