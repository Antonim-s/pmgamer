using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using IslandOutposts.Game;
using IslandOutposts.ViewModels;

namespace IslandOutposts
{
    // Viewbox applies the same transform to drawing and pointer coordinates.
    public sealed class Board : FrameworkElement
    {
        private GameViewModel? Model => DataContext as GameViewModel;
        private static readonly Brush Blue = Frozen(114, 226, 228);
        private static readonly Brush Coral = Frozen(255, 160, 134);
        private static readonly Brush Sand = Frozen(244, 208, 142);
        private static readonly Brush Land = Frozen(39, 76, 76);
        private static readonly Brush Sea = Frozen(15, 39, 49);
        private static readonly Brush Coast = Frozen(72, 118, 125);
        private static readonly Typeface Face = new Typeface("Segoe UI");

        private static Brush Frozen(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        public Board()
        {
            DataContextChanged += (_, e) =>
            {
                if (e.OldValue is GameViewModel old) old.PropertyChanged -= Redraw;
                if (e.NewValue is GameViewModel next) next.PropertyChanged += Redraw;
                InvalidateVisual();
            };
            MouseMove += (_, e) =>
            {
                int id = Hit(e.GetPosition(this));
                Cursor = id < 0 ? Cursors.Arrow : Cursors.Hand;
                Model?.Hover(id);
            };
            MouseLeave += (_, __) => Model?.Hover(-1);
            MouseRightButtonDown += (_, __) => Model?.Clear.Execute(null);
            MouseLeftButtonDown += (_, e) => Model?.Choose.Execute(Hit(e.GetPosition(this)));
        }

        private void Redraw(object sender, PropertyChangedEventArgs e) => InvalidateVisual();
        private static Point Center(Fort f) => new Point(f.X, f.Y);
        private static Brush Team(Player p) => p == Player.Blue ? Blue :
            p == Player.Coral ? Coral : Brushes.PaleGoldenrod;

        private FormattedText Text(string value, double size, Brush color) =>
            new FormattedText(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                Face, size, color, VisualTreeHelper.GetDpi(this).PixelsPerDip);

        private Rect Caption(Fort f, bool marker, out FormattedText text)
        {
            text = marker ? Text(ZoneText.Describe(f.Kind).Marker, 13, Sand) : Text(f.Name, 15, Brushes.White);
            return new Rect(f.X - text.Width / 2 - 5, f.Y + (marker ? 56 : 34), text.Width + 10, text.Height + 1);
        }

        private int Hit(Point point)
        {
            if (Model == null) return -1;
            foreach (var f in Model.View.Forts)
                if ((point - Center(f)).LengthSquared <= 37 * 37 ||
                    Caption(f, false, out _).Contains(point) ||
                    (f.Kind != ZoneKind.Standard && Caption(f, true, out _).Contains(point)))
                    return f.Id;
            return -1;
        }

        private static Geometry Island(Fort f)
        {
            var points = new Point[12];
            for (int i = 0; i < points.Length; i++)
            {
                double angle = i * Math.PI / 6 + f.Id * .13;
                double r = 39 + 5 * Math.Sin(i * 2.4 + f.Id * 1.7);
                points[i] = new Point(f.X + Math.Cos(angle) * r * 1.12, f.Y + Math.Sin(angle) * r * .86);
            }
            Point Mid(int i) => points[i] + (points[(i+1)%12] - points[i]) * .5;
            var shape = new StreamGeometry();
            using (var ctx = shape.Open())
            {
                ctx.BeginFigure(Mid(11), true, true);
                for (int i = 0; i < 12; i++) ctx.QuadraticBezierTo(points[i], Mid(i), true, true);
            }
            shape.Freeze();
            return shape;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            var vm = Model;
            if (vm == null) return;
            var view = vm.View;
            dc.DrawText(Text(view.MapName, 28, Brushes.White), new Point(28, 17));
            dc.DrawText(Text("Выбор — левая кнопка     Отмена — правая кнопка или Esc", 14, Brushes.LightGray), new Point(30, 55));
            var grid = new Pen(Coast, .45);
            dc.PushOpacity(.42);
            for (int x = 32; x <= 768; x += 32) dc.DrawLine(grid, new Point(x, 84), new Point(x, 532));
            for (int y = 84; y <= 532; y += 32) dc.DrawLine(grid, new Point(32, y), new Point(768, y));
            dc.Pop();
            foreach (var lane in view.Routes)
            {
                var a = view.Find(lane.A)!;
                var b = view.Find(lane.B)!;
                bool signal = a.Kind == ZoneKind.Beacon && b.Kind == ZoneKind.Beacon;
                bool active = vm.Selected == a.Id || vm.Selected == b.Id;
                bool pointed = vm.Hovered != vm.Selected && (vm.Hovered == a.Id || vm.Hovered == b.Id);
                var pen = active ? new Pen(Team(view.Side), pointed ? 4 : 2.5) :
                    new Pen(signal ? Sand : Brushes.LightSlateGray, 1.6)
                    { DashStyle = signal ? DashStyles.DashDot : DashStyles.Dash };
                if (signal)
                    dc.DrawGeometry(null, pen, new PathGeometry(new[] {
                        new PathFigure(Center(a), new PathSegment[] {
                            new QuadraticBezierSegment(new Point((a.X+b.X)/2.0, (a.Y+b.Y)/2.0+90), Center(b), true)
                        }, false)
                    }));
                else dc.DrawLine(pen, Center(a), Center(b));
            }
            foreach (var f in view.Forts)
            {
                var center = Center(f);
                dc.DrawGeometry(Land, new Pen(Coast, 1.5), Island(f));
                if (vm.Selected == f.Id || vm.Hovered == f.Id)
                    dc.DrawEllipse(null, new Pen(Brushes.White, 2), center, 30, 30);
                else if (vm.Selected is int id && view.AreConnected(id, f.Id))
                    dc.DrawEllipse(null, new Pen(Team(view.Side), 1.5), center, 29, 29);
                dc.DrawEllipse(Sea, new Pen(Team(f.Owner), 2.5), center, 23, 23);
                var count = Text(f.Troops.ToString(), f.Troops > 99 ? 16 : 22, Team(f.Owner));
                dc.DrawText(count, new Point(f.X-count.Width/2, f.Y-count.Height/2));
                void Label(bool marker)
                {
                    var rect = Caption(f, marker, out var label);
                    dc.DrawRoundedRectangle(Sea, null, rect, 4, 4);
                    dc.DrawText(label, new Point(rect.Left+5, rect.Top));
                }
                Label(false);
                if (f.Kind != ZoneKind.Standard) Label(true);
            }
            dc.DrawText(Text("●  Синие", 16, Blue), new Point(32, 547));
            dc.DrawText(Text("●  Коралловые", 16, Coral), new Point(163, 547));
            dc.DrawText(Text("●  Нейтральные", 16, Team(Player.Neutral)), new Point(330, 547));
            dc.DrawText(Text("– · –  Маршрут маяков", 15, Sand), new Point(555, 547));
        }
    }
}
