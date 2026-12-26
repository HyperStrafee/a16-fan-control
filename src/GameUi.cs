// Animated controls of the home page and the navigation bar.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FanKontrol
{
    // Icons from the font that ships with Windows 10 and 11
    static class Glyph
    {
        public const string Home = "\uE80F", Chip = "\uE950", Screen = "\uE7F4", Keyboard = "\uE92E", Settings = "\uE713",
            Game = "\uE7FC", Bolt = "\uE945", Quiet = "\uE708", Balance = "\uE9E9", Rocket = "\uE7C1";

        public static void Draw(Graphics g, string glyph, float pt, Color c, RectangleF r)
        {
            using (var f = new Font("Segoe MDL2 Assets", pt, GraphicsUnit.Point))
                Theme.DrawText(g, glyph, f, c, r, StringAlignment.Center, StringAlignment.Center);
        }
    }

    // Large round gauge: a ring of ticks that light up, with the value in the middle
    class Dial : Ctl
    {
        const int Ticks = 61;
        const float Start = 135, Sweep = 270;
        float target, shown;
        public float Maximum = 100;
        public string Caption = "", Unit = "°";
        bool known;

        public Dial() { BackColor = Theme.Surface; }

        public void SetValue(float v, bool isKnown) { target = isKnown ? v : 0; known = isKnown; }

        // Moves towards the new value; called by the animation timer
        public void Animate()
        {
            float d = target - shown;
            if (Math.Abs(d) < 0.05f) return;
            shown += Math.Abs(d) < 0.4f ? d : d * 0.14f;
            Invalidate();
        }

        public void Finish() { shown = target; Invalidate(); }

        static PointF At(PointF c, float radius, float degrees)
        {
            double a = degrees * Math.PI / 180;
            return new PointF(c.X + (float)(radius * Math.Cos(a)), c.Y + (float)(radius * Math.Sin(a)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            float size = Math.Min(Width, Height) - Theme.F(4);
            var c = new PointF(Width / 2f, Height / 2f);
            float r = size / 2;
            float frac = Math.Max(0, Math.Min(1, shown / Maximum));

            // soft light behind the lit part
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(c.X - r, c.Y - r, 2 * r, 2 * r);
                using (var b = new PathGradientBrush(p))
                {
                    b.CenterColor = Color.FromArgb((int)(26 + 60 * frac), Theme.Accent);
                    b.SurroundColors = new[] { Color.FromArgb(0, Theme.Accent) };
                    g.FillPath(b, p);
                }
            }
            for (int i = 0; i < Ticks; i++)
            {
                float t = i / (float)(Ticks - 1), angle = Start + Sweep * t;
                bool lit = known && t <= frac && frac > 0;
                bool major = i % 10 == 0;
                float outer = r - Theme.F(3), inner = outer - Theme.F(major ? 18 : 13);
                Color col = lit ? Theme.Mix(Theme.AccentDark, Theme.Accent, 0.25f + 0.75f * t / Math.Max(frac, 0.01f)) : Theme.Track;
                PointF a = At(c, inner, angle), b = At(c, outer, angle);
                if (lit)
                    using (var glow = new Pen(Color.FromArgb(50, Theme.Accent), Theme.F(7))) g.DrawLine(glow, a, b);
                using (var pen = new Pen(col, Theme.F(major ? 3.4f : 2.4f))) g.DrawLine(pen, a, b);
            }
            float ring = r - Theme.F(29);
            using (var pen = new Pen(Theme.Border, Theme.F(1.2f)))
                g.DrawArc(pen, c.X - ring, c.Y - ring, 2 * ring, 2 * ring, Start, Sweep);
            if (known && frac > 0.01f)
            {
                using (var pen = new Pen(Theme.Accent, Theme.F(2)))
                    g.DrawArc(pen, c.X - ring, c.Y - ring, 2 * ring, 2 * ring, Start, Sweep * frac);
                PointF dot = At(c, ring, Start + Sweep * frac);
                float d = Theme.F(5);
                using (var b = new SolidBrush(Color.FromArgb(80, Theme.Accent))) g.FillEllipse(b, dot.X - 2 * d, dot.Y - 2 * d, 4 * d, 4 * d);
                using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, dot.X - d * 0.7f, dot.Y - d * 0.7f, d * 1.4f, d * 1.4f);
            }
            using (var f = Theme.Font(36f, true))
                Theme.DrawText(g, known ? Math.Round(shown) + Unit : "–", f, Theme.Text, new RectangleF(0, c.Y - Theme.F(38), Width, Theme.F(66)), StringAlignment.Center, StringAlignment.Center);
            using (var f = Theme.Font(9f))
                Theme.DrawText(g, Caption, f, Theme.Muted, new RectangleF(0, c.Y + Theme.F(26), Width, Theme.F(20)), StringAlignment.Center, StringAlignment.Center);
        }
    }

    // Value with a name and a thin level bar
    class StatBar : Ctl
    {
        string value = "–";
        float level;
        public StatBar(string name) { Text = name; BackColor = Theme.Surface; }

        public void Set(string text, float fraction)
        {
            fraction = Math.Max(0, Math.Min(1, fraction));
            if (text == value && Math.Abs(fraction - level) < 0.005f) return;
            value = text; level = fraction;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            using (var f = Theme.Font(8.5f))
                Theme.DrawText(g, Text, f, Theme.Muted, new RectangleF(0, 0, Width, Theme.F(16)), StringAlignment.Near, StringAlignment.Center);
            using (var f = Theme.Font(13f, true))
                Theme.DrawText(g, value, f, Theme.Text, new RectangleF(0, Theme.F(15), Width, Theme.F(24)), StringAlignment.Near, StringAlignment.Center);
            // slanted segments
            int n = 14;
            float w = Width / (float)n, y = Height - Theme.F(8), h = Theme.F(6), s = Theme.F(3);
            for (int i = 0; i < n; i++)
            {
                float x = i * w;
                var p = new[] { new PointF(x + s, y), new PointF(x + w - Theme.F(2), y), new PointF(x + w - Theme.F(2) - s, y + h), new PointF(x, y + h) };
                bool lit = level > 0 && i < Math.Max(1, (int)Math.Round(level * n));
                using (var b = new SolidBrush(lit ? Theme.Mix(Theme.AccentDark, Theme.Accent, (i + 1) / (float)n + 0.2f) : Theme.Track)) g.FillPolygon(b, p);
            }
        }
    }

    // Wide slanted tile for the game profile
    class ProfileTile : Ctl
    {
        bool selected;
        public string Title = "", Desc = "", Icon = "";
        public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }

        public ProfileTile() { BackColor = Theme.Bg; Cursor = Cursors.Hand; }

        // Only the slanted shape belongs to the tile, so two tiles can stand close together
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width < 10 || Height < 10) return;
            using (var p = Theme.Slant(new RectangleF(-1, -1, Width + 2, Height + 2), Theme.F(22))) Region = new Region(p);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            var r = new RectangleF(1, 1, Width - 3, Height - 3);
            using (var p = Theme.Slant(r, Theme.F(22)))
            {
                if (selected)
                    using (var b = new LinearGradientBrush(r, Theme.AccentFill, Theme.AccentDark, 20f)) g.FillPath(b, p);
                else
                    using (var b = new SolidBrush(hover ? Theme.Hover : Theme.Surface)) g.FillPath(b, p);
                // diagonal stripes at the right end
                g.SetClip(p);
                using (var pen = new Pen(Color.FromArgb(selected ? 34 : 14, Color.White), Theme.F(5)))
                    for (int i = 0; i < 5; i++)
                    {
                        float x = r.Right - Theme.F(18 + i * 15);
                        g.DrawLine(pen, x + Theme.F(14), r.Y - 2, x - Theme.F(12), r.Bottom + 2);
                    }
                g.ResetClip();
                using (var pen = new Pen(selected ? Theme.Accent : hover ? Theme.Muted : Theme.Border, Theme.F(1.5f))) g.DrawPath(pen, p);
            }
            Glyph.Draw(g, Icon, 22f, selected ? Color.White : Theme.Muted, new RectangleF(Theme.F(26), 0, Theme.F(44), Height));
            float left = Theme.F(84);
            using (var f = Theme.Font(14f, true))
                Theme.DrawText(g, Title, f, Theme.Text, new RectangleF(left, Theme.F(14), Width - left - Theme.F(20), Theme.F(26)), StringAlignment.Near, StringAlignment.Center);
            using (var f = Theme.Font(9f))
                Theme.DrawText(g, Desc, f, selected ? Color.FromArgb(255, 222, 226) : Theme.Muted, new RectangleF(left, Theme.F(41), Width - left - Theme.F(20), Theme.F(20)), StringAlignment.Near, StringAlignment.Center);
        }
    }

    // Fan that turns with the measured speed
    class FanSpin : Ctl
    {
        float angle, speed;
        string caption = "–";
        public FanSpin() { BackColor = Theme.Surface; }

        public void SetRpm(int rpm)
        {
            speed = Math.Min(30, rpm / 220f);
            string s = rpm > 0 ? rpm.ToString("N0") : "–";
            if (s != caption) { caption = s; Invalidate(); }
        }

        public void Animate()
        {
            if (speed <= 0) return;
            angle = (angle + speed) % 360;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            float d = Height - Theme.F(24), r = d / 2;
            var c = new PointF(Width / 2f, r + 1);
            using (var pen = new Pen(Theme.Border, Theme.F(2))) g.DrawEllipse(pen, c.X - r + 2, c.Y - r + 2, d - 4, d - 4);
            using (var pen = new Pen(Theme.Accent, Theme.F(2)))
                for (int i = 0; i < 4; i++) g.DrawArc(pen, c.X - r + 2, c.Y - r + 2, d - 4, d - 4, 32 + i * 90, 26);
            var state = g.Save();
            g.TranslateTransform(c.X, c.Y);
            g.RotateTransform(angle);
            float k = r * 0.84f;
            for (int i = 0; i < 9; i++)
            {
                using (var p = new GraphicsPath())
                {
                    p.AddBezier(k * 0.24f, 0, k * 0.55f, -k * 0.16f, k * 0.85f, -k * 0.05f, k, k * 0.22f);
                    p.AddBezier(k, k * 0.22f, k * 0.75f, k * 0.2f, k * 0.5f, k * 0.14f, k * 0.2f, k * 0.14f);
                    p.CloseFigure();
                    using (var b = new SolidBrush(i % 3 == 0 ? Theme.AccentFill : Color.FromArgb(92, 90, 100))) g.FillPath(b, p);
                }
                g.RotateTransform(40);
            }
            g.Restore(state);
            using (var b = new SolidBrush(Theme.Surface2)) g.FillEllipse(b, c.X - r * 0.24f, c.Y - r * 0.24f, r * 0.48f, r * 0.48f);
            using (var pen = new Pen(Theme.Accent, Theme.F(1.5f))) g.DrawEllipse(pen, c.X - r * 0.24f, c.Y - r * 0.24f, r * 0.48f, r * 0.48f);
            using (var f = Theme.Font(10f, true))
                Theme.DrawText(g, caption, f, Theme.Text, new RectangleF(0, Height - Theme.F(21), Width, Theme.F(20)), StringAlignment.Center, StringAlignment.Center);
        }
    }

    // Icons with names on the left side
    class NavBar : Ctl
    {
        readonly string[] names, icons;
        int selected, hot = -1;
        public event EventHandler SelectedChanged;
        public int SelectedIndex { get { return selected; } set { selected = value; Invalidate(); } }

        public NavBar(string[] labels, string[] glyphs) { names = labels; icons = glyphs; BackColor = Theme.Nav; Cursor = Cursors.Hand; }

        RectangleF Part(int i) { return new RectangleF(0, Theme.F(84 + i * 84), Width, Theme.F(76)); }

        int HitTest(Point p)
        {
            for (int i = 0; i < names.Length; i++) if (Part(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h != hot) { hot = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h >= 0 && h != selected)
            {
                selected = h;
                Invalidate();
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
            // brand mark: two slanted bars
            float x = Width / 2f, y = Theme.F(24);
            for (int i = 0; i < 3; i++)
            {
                float bx = x - Theme.F(24) + i * Theme.F(16), s = Theme.F(9), w = Theme.F(10), h = Theme.F(26);
                using (var b = new SolidBrush(i == 1 ? Color.White : Theme.Accent))
                    g.FillPolygon(b, new[] { new PointF(bx + s, y), new PointF(bx + s + w, y), new PointF(bx + w, y + h), new PointF(bx, y + h) });
            }
            for (int i = 0; i < names.Length; i++)
            {
                RectangleF r = Part(i);
                if (i == selected)
                {
                    using (var b = new LinearGradientBrush(new RectangleF(-1, r.Y, Width + 2, r.Height), Color.FromArgb(120, Theme.Accent), Color.FromArgb(0, Theme.Accent), 0f)) g.FillRectangle(b, 0, r.Y, Width - 1, r.Height);
                    using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, 0, r.Y, Theme.F(4), r.Height);
                }
                Color c = i == selected ? Color.White : i == hot ? Theme.Text : Theme.Muted;
                Glyph.Draw(g, icons[i], 17f, c, new RectangleF(0, r.Y + Theme.F(10), Width, Theme.F(32)));
                using (var f = Theme.Font(9f, i == selected))
                    Theme.DrawText(g, names[i], f, c, new RectangleF(0, r.Y + Theme.F(44), Width, Theme.F(20)), StringAlignment.Center, StringAlignment.Center);
            }
        }
    }
}
