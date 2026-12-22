using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using IslandOutposts.Game;
using IslandOutposts.Network;

namespace IslandOutposts
{
    internal sealed class BoardView : Control
    {
        public static readonly Color Blue = Color.FromArgb(114, 226, 228);
        public static readonly Color Coral = Color.FromArgb(255, 160, 134);
        private static readonly Color Neutral = Color.FromArgb(197, 200, 169);
        private static readonly Color Pale = Color.FromArgb(224, 238, 235);
        private static readonly Color Sand = Color.FromArgb(244, 208, 142);
        private static readonly Color Waterline = Color.FromArgb(51, 89, 100);
        private static readonly Color WaterShadow = Color.FromArgb(15, 39, 49);

        private const float MapWidth = 800;
        private const float MapHeight = 590;
        private const float HitRadius = 37;

        private readonly Font headingFont = new Font("Georgia", 27, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font numberFont = new Font("Segoe UI", 22, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font nameFont = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font effectFont = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font legendFont = new Font("Segoe UI", 15, FontStyle.Regular, GraphicsUnit.Pixel);
        private PlayerView? view;
        private int? selectedFort;
        private int hoveredFort = -1;

        public BoardView()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            AccessibleName = "Карта архипелага";
        }

        public event Action<int>? FortClicked;
        public event Action? SelectionCanceled;
        public event Action? HoverChanged;
        public int HoveredFort => hoveredFort;

        public void SetState(PlayerView newView, int? newSelection)
        {
            if (view?.MapName != newView.MapName || newView.Find(hoveredFort) == null)
                hoveredFort = -1;
            view = newView;
            selectedFort = newSelection;
            Cursor = !view.IsFinished && hoveredFort >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        public static Color TeamColor(Player player)
        {
            switch (player)
            {
                case Player.Blue: return Blue;
                case Player.Coral: return Coral;
                default: return Neutral;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (ClientSize.Width < 2 || ClientSize.Height < 2)
                return;

            Graphics graphics = e.Graphics;
            using (var sea = new LinearGradientBrush(ClientRectangle,
                Color.FromArgb(29, 66, 76), WaterShadow, 95f))
                graphics.FillRectangle(sea, ClientRectangle);

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            (float scale, float left, float top) = GetMapTransform();
            GraphicsState saved = graphics.Save();
            graphics.TranslateTransform(left, top);
            graphics.ScaleTransform(scale, scale);
            DrawGrid(graphics);
            if (view != null)
            {
                DrawRoutes(graphics, view);
                foreach (Fort fort in view.Forts)
                    DrawFort(graphics, fort);
            }
            DrawMapLabels(graphics);
            graphics.Restore(saved);

            using (var border = new Pen(Waterline))
                graphics.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        private static void DrawGrid(Graphics graphics)
        {
            using (var grid = new Pen(Color.FromArgb(68, Waterline), 1))
            using (var divider = new Pen(Color.FromArgb(148, Waterline), 1))
            {
                for (int x = 32; x < MapWidth - 30; x += 32)
                    graphics.DrawLine(grid, x, 83, x, 522);
                for (int y = 93; y < 530; y += 32)
                    graphics.DrawLine(grid, 32, y, MapWidth - 32, y);

                graphics.DrawLine(divider, 32, 83, MapWidth - 32, 83);
                graphics.DrawLine(divider, 32, 524, MapWidth - 32, 524);
            }
        }

        private void DrawMapLabels(Graphics graphics)
        {
            if (view == null)
                return;
            using (var ink = new SolidBrush(Pale))
            {
                graphics.DrawString(view.MapName, headingFont, ink, 28, 13);
                string description = view.Fog ? "Разведка показывает свои базы и соседей в одном переходе." :
                    Maps.All.First(map => map.Name == view.MapName).Description;
                graphics.DrawString(description, legendFont, ink, 30, 52);
            }

            DrawLegendItem(graphics, "Синие", Blue, 33);
            DrawLegendItem(graphics, "Коралловые", Coral, 133);
            DrawLegendItem(graphics, "Нейтральные", Neutral, 272);
            if (view.Forts.Count(fort => fort.Kind == ZoneKind.Beacon) > 1)
            {
                using (var signal = new Pen(Sand, 2) { DashStyle = DashStyle.DashDot })
                using (var ink = new SolidBrush(Pale))
                {
                    graphics.DrawLine(signal, 465, 555, 500, 555);
                    graphics.DrawString("Маршрут маяков", legendFont, ink, 505, 544);
                }
            }
        }

        private void DrawLegendItem(Graphics graphics, string label, Color color, float x)
        {
            using (var symbol = new SolidBrush(color))
            using (var ink = new SolidBrush(Pale))
            {
                graphics.FillEllipse(symbol, x, 550, 9, 9);
                graphics.DrawString(label, legendFont, ink, x + 16, 544);
            }
        }

        private void DrawRoutes(Graphics graphics, PlayerView currentView)
        {
            Color active = TeamColor(currentView.CurrentPlayer);
            using (var route = new Pen(Color.FromArgb(125, 160, 163), 1.5f) { DashPattern = new[] { 4f, 4f } })
            using (var beacon = new Pen(Sand, 1.8f) { DashStyle = DashStyle.DashDot })
            using (var available = new Pen(Color.FromArgb(185, active), 2.6f))
            using (var pointed = new Pen(active, 4f))
            {
                foreach (Lane lane in currentView.Routes)
                {
                    int first = lane.A, second = lane.B;
                    Fort origin = currentView.Find(first)!;
                    Fort target = currentView.Find(second)!;
                    bool betweenBeacons = origin.Kind == ZoneKind.Beacon && target.Kind == ZoneKind.Beacon;
                    Pen pen = betweenBeacons ? beacon : route;
                    if (selectedFort == first || selectedFort == second)
                    {
                        bool pointsAtDestination = hoveredFort != selectedFort && (hoveredFort == first || hoveredFort == second);
                        pen = pointsAtDestination ? pointed : available;
                    }
                    PointF a = origin.Position, b = target.Position;
                    if (betweenBeacons)
                    {
                        float step = (b.X - a.X) / 3;
                        graphics.DrawBezier(pen, a, new PointF(a.X + step, a.Y + 60),
                            new PointF(b.X - step, b.Y + 60), b);
                    }
                    else
                        graphics.DrawLine(pen, a, b);
                }
            }
        }

        private void DrawFort(Graphics graphics, Fort fort)
        {
            PointF center = fort.Position;
            Color color = TeamColor(fort.Owner);
            bool isSelected = selectedFort == fort.Id;
            bool isDestination = selectedFort.HasValue && view!.AreConnected(selectedFort.Value, fort.Id);
            bool isHovered = hoveredFort == fort.Id && view?.IsFinished == false;

            using (var contour = new Pen(Color.FromArgb(103, Waterline), 1.2f))
            using (var coast = new Pen(Color.FromArgb(171, Waterline), 1.3f))
            using (var land = new SolidBrush(Color.FromArgb(39, 76, 76)))
            {
                graphics.DrawClosedCurve(contour, IslandOutline(center, fort.Id, 1.28f), 0.32f, FillMode.Winding);
                PointF[] shore = IslandOutline(center, fort.Id, 1f);
                graphics.FillClosedCurve(land, shore, FillMode.Winding, 0.32f);
                graphics.DrawClosedCurve(coast, shore, 0.32f, FillMode.Winding);
            }

            if (isSelected || isDestination || isHovered)
            {
                Color highlight = isSelected || isHovered ? Pale : Color.FromArgb(173, TeamColor(view!.CurrentPlayer));
                using (var ring = new Pen(highlight, isSelected ? 2.5f : 1.5f))
                    graphics.DrawEllipse(ring, Around(center, 29));
            }

            using (var disk = new SolidBrush(WaterShadow))
            using (var ownership = new Pen(color, 2.5f))
            using (var team = new SolidBrush(color))
            using (var label = new SolidBrush(Pale))
            using (var labelBacking = new SolidBrush(WaterShadow))
            using (var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                RectangleF badge = Around(center, 23);
                graphics.FillEllipse(disk, badge);
                graphics.DrawEllipse(ownership, badge);
                graphics.DrawString(fort.Troops.ToString(), numberFont, team, badge, centered);

                RectangleF nameBox = LabelBounds(center, fort.Name, nameFont, 34, 22);
                graphics.FillRectangle(labelBacking, nameBox);
                graphics.DrawString(fort.Name, nameFont, label, nameBox, centered);
                string marker = ZoneText.Describe(fort.Kind).Marker;
                if (marker.Length > 0)
                {
                    RectangleF effectBox = LabelBounds(center, marker, effectFont, 56, 19);
                    using (var effectInk = new SolidBrush(Sand))
                    {
                        graphics.FillRectangle(labelBacking, effectBox);
                        graphics.DrawString(marker, effectFont, effectInk, effectBox, centered);
                    }
                }
            }
        }

        private static RectangleF LabelBounds(PointF center, string text, Font font, float offset, float height)
        {
            int width = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding).Width + 10;
            return new RectangleF(center.X - width / 2f, center.Y + offset, width, height);
        }

        private static PointF[] IslandOutline(PointF center, int id, float scale)
        {
            var points = new PointF[12];
            for (int index = 0; index < points.Length; index++)
            {
                double angle = index * Math.PI / 6 + id * 0.13;
                double radius = (39 + 5 * Math.Sin(index * 2.4 + id * 1.7)) * scale;
                points[index] = new PointF(center.X + (float)(Math.Cos(angle) * radius * 1.12),
                    center.Y + (float)(Math.Sin(angle) * radius * 0.86));
            }
            return points;
        }

        private static RectangleF Around(PointF center, float radius)
        {
            return new RectangleF(center.X - radius, center.Y - radius, radius * 2, radius * 2);
        }

        private (float Scale, float Left, float Top) GetMapTransform()
        {
            float scale = Math.Min(ClientSize.Width / MapWidth, ClientSize.Height / MapHeight);
            return (scale, (ClientSize.Width - MapWidth * scale) / 2, (ClientSize.Height - MapHeight * scale) / 2);
        }

        private int HitTest(Point pointer)
        {
            (float scale, float left, float top) = GetMapTransform();
            if (scale <= 0 || view == null)
                return -1;

            float x = (pointer.X - left) / scale;
            float y = (pointer.Y - top) / scale;
            foreach (Fort target in view.Forts)
            {
                int id = target.Id;
                PointF fort = target.Position;
                float dx = x - fort.X;
                float dy = y - fort.Y;
                bool hitsBadge = dx * dx + dy * dy <= HitRadius * HitRadius;
                if (hitsBadge)
                    return id;
                if (dy < 34 || dy > 75)
                    continue;
                string marker = ZoneText.Describe(target.Kind).Marker;
                if (LabelBounds(fort, target.Name, nameFont, 34, 22).Contains(x, y) ||
                    (marker.Length > 0 && LabelBounds(fort, marker, effectFont, 56, 19).Contains(x, y)))
                    return id;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            UpdateHover(view?.IsFinished == false ? HitTest(e.Location) : -1);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            UpdateHover(-1);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left)
                FortClicked?.Invoke(HitTest(e.Location));
            if (e.Button == MouseButtons.Right)
                SelectionCanceled?.Invoke();
        }

        private void UpdateHover(int fortId)
        {
            if (hoveredFort == fortId)
                return;
            hoveredFort = fortId;
            Cursor = fortId < 0 ? Cursors.Default : Cursors.Hand;
            HoverChanged?.Invoke();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                headingFont.Dispose();
                numberFont.Dispose();
                nameFont.Dispose();
                effectFont.Dispose();
                legendFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
