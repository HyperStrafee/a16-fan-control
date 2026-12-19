// Dark theme and owner-drawn controls.
// All sizes are written for 96 DPI and converted with Theme.S.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace FanKontrol
{
    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(12, 12, 14);
        public static readonly Color Surface = Color.FromArgb(22, 22, 25);
        public static readonly Color Surface2 = Color.FromArgb(32, 32, 36);
        public static readonly Color Hover = Color.FromArgb(42, 42, 47);
        public static readonly Color Border = Color.FromArgb(44, 44, 50);
        public static readonly Color Track = Color.FromArgb(52, 52, 58);
        public static readonly Color Text = Color.FromArgb(242, 242, 244);
        public static readonly Color Muted = Color.FromArgb(140, 140, 150);
        public static readonly Color Ink = Color.FromArgb(14, 14, 16); // text on white

        public static float Scale = 1f;

        public static int S(float v) { return (int)Math.Round(v * Scale); }
        public static float F(float v) { return v * Scale; }

        public static Font Font(float pt, bool bold = false)
        {
            return new Font(bold ? "Segoe UI Semibold" : "Segoe UI", pt, GraphicsUnit.Point);
        }

        public static void Hq(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Color c, RectangleF r, float radius)
        {
            using (var p = Round(r, radius))
            using (var b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        public static void DrawRound(Graphics g, Color c, RectangleF r, float radius, float width = 1f)
        {
            using (var p = Round(r, radius))
            using (var pen = new Pen(c, width))
                g.DrawPath(pen, p);
        }

        public static void DrawText(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h, StringAlignment v)
        {
            using (var sf = new StringFormat { Alignment = h, LineAlignment = v, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            using (var b = new SolidBrush(c))
                g.DrawString(s, f, b, r, sf);
        }
    }

    class Ctl : Control
    {
        protected bool hover, pressed;

        public Ctl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            ForeColor = Theme.Text;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    }

    // Rounded card with a title and an optional note at the top right
    class Card : Ctl
    {
        string note = "";

        public string Note { get { return note; } set { note = value ?? ""; Invalidate(); } }

        public Card(string title)
        {
            Text = title;
            BackColor = Theme.Bg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRound(g, Theme.Surface, r, Theme.F(14));
            Theme.DrawRound(g, Theme.Border, r, Theme.F(14));
            using (var f = Theme.Font(8.5f, true))
            {
                var tr = new RectangleF(Theme.F(18), Theme.F(12), Width - Theme.F(36), Theme.F(22));
                Theme.DrawText(g, L.Upper(Text), f, Theme.Muted, tr, StringAlignment.Near, StringAlignment.Center);
            }
            if (note.Length > 0)
            {
                using (var f = Theme.Font(8.5f))
                {
                    var nr = new RectangleF(Theme.F(18), Theme.F(12), Width - Theme.F(36), Theme.F(22));
                    Theme.DrawText(g, note, f, Theme.Muted, nr, StringAlignment.Far, StringAlignment.Center);
                }
            }
        }
    }

    // 270 degree arc gauge with a large value in the middle
    class ArcGauge : Ctl
    {
        float value, max = 100;
        string valueText = "–", caption = "", sub = "";

        public ArcGauge() { BackColor = Theme.Surface; }

        public void Set(float v, float maximum, string text, string cap, string subText)
        {
            value = v; max = maximum > 0 ? maximum : 1; valueText = text; caption = cap; sub = subText;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            float subH = Theme.F(22);
            float d = Math.Min(Width - Theme.F(8), Height - subH - Theme.F(4));
            var arc = new RectangleF((Width - d) / 2, Theme.F(2), d, d);
            float w = Theme.F(9);
            arc.Inflate(-w / 2, -w / 2);

            using (var track = new Pen(Theme.Track, w) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(track, arc, 135, 270);
            float frac = Math.Max(0, Math.Min(1, value / max));
            if (frac > 0.005f)
                using (var pen = new Pen(Theme.Text, w) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, arc, 135, 270 * frac);

            using (var big = Theme.Font(22f, true))
            {
                var vr = new RectangleF(arc.X, arc.Y + arc.Height * 0.22f, arc.Width, arc.Height * 0.42f);
                Theme.DrawText(g, valueText, big, Theme.Text, vr, StringAlignment.Center, StringAlignment.Center);
            }
            using (var small = Theme.Font(7.5f, true))
            {
                var cr = new RectangleF(arc.X, arc.Y + arc.Height * 0.62f, arc.Width, arc.Height * 0.16f);
                Theme.DrawText(g, caption, small, Theme.Muted, cr, StringAlignment.Center, StringAlignment.Center);
            }
            using (var f = Theme.Font(9f))
            {
                var sr = new RectangleF(0, Height - subH, Width, subH);
                Theme.DrawText(g, sub, f, Theme.Muted, sr, StringAlignment.Center, StringAlignment.Center);
            }
        }
    }

    // Fan mode tile; the selected one is white with dark text
    class ModeTile : Ctl
    {
        bool selected;
        public string Title = "", Desc = "";

        public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }

        public ModeTile() { BackColor = Theme.Surface; Cursor = Cursors.Hand; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color bg = selected ? Theme.Text : (hover && Enabled ? Theme.Hover : Theme.Surface2);
            Theme.FillRound(g, bg, r, Theme.F(10));
            if (!selected) Theme.DrawRound(g, Theme.Border, r, Theme.F(10));

            Color title = !Enabled ? Theme.Track : selected ? Theme.Ink : Theme.Text;
            Color desc = selected ? Color.FromArgb(90, 90, 98) : Theme.Muted;
            float pad = Theme.F(14);
            using (var f = Theme.Font(11.5f, true))
                Theme.DrawText(g, Title, f, title, new RectangleF(pad, pad, Width - 2 * pad, Height * 0.42f), StringAlignment.Near, StringAlignment.Center);
            using (var f = Theme.Font(8.5f))
                Theme.DrawText(g, Desc, f, desc, new RectangleF(pad, pad + Height * 0.40f, Width - 2 * pad, Height * 0.3f), StringAlignment.Near, StringAlignment.Near);

            if (selected)
            {
                float dot = Theme.F(8);
                using (var b = new SolidBrush(Theme.Ink))
                    g.FillEllipse(b, Width - pad - dot, pad + Theme.F(4), dot, dot);
            }
        }
    }

    // Horizontal segmented selector
    class Segmented : Ctl
    {
        readonly string[] items;
        int selected, hot = -1;

        public event EventHandler SelectedChanged;

        public int SelectedIndex
        {
            get { return selected; }
            set { if (value == selected) return; selected = value; Invalidate(); }
        }

        public Segmented(params string[] options)
        {
            items = options;
            BackColor = Theme.Surface;
            Cursor = Cursors.Hand;
        }

        RectangleF Part(int i)
        {
            float pad = Theme.F(3);
            float w = (Width - 2 * pad) / items.Length;
            return new RectangleF(pad + i * w, pad, w, Height - 2 * pad);
        }

        int HitTest(Point p)
        {
            for (int i = 0; i < items.Length; i++)
                if (Part(i).Contains(p)) return i;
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
            if (h >= 0 && h != selected && Enabled)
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
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRound(g, Theme.Surface2, r, Height / 2f);
            using (var f = Theme.Font(9.5f, true))
            {
                for (int i = 0; i < items.Length; i++)
                {
                    var pr = Part(i);
                    Color c = !Enabled ? Theme.Track : Theme.Muted;
                    if (i == selected && Enabled)
                    {
                        Theme.FillRound(g, Theme.Text, pr, pr.Height / 2);
                        c = Theme.Ink;
                    }
                    else if (i == hot && Enabled) c = Theme.Text;
                    Theme.DrawText(g, items[i], f, c, pr, StringAlignment.Center, StringAlignment.Center);
                }
            }
        }
    }

    // Slider with label and value above the track.
    // In HueMode the track is a rainbow and the value is the hue angle.
    class FlatSlider : Ctl
    {
        int min, max = 100, value;
        bool dragging;
        public string Label = "";
        public bool HueMode;
        public Func<int, string> Format = v => v + "%";

        public event EventHandler ValueChanged;

        public int Minimum { get { return min; } set { min = value; Invalidate(); } }
        public int Maximum { get { return max; } set { max = value; Invalidate(); } }

        public int Value
        {
            get { return value; }
            set
            {
                int v = Math.Max(min, Math.Min(max, value));
                if (v == this.value) return;
                this.value = v;
                Invalidate();
            }
        }

        public FlatSlider() { BackColor = Theme.Surface; Cursor = Cursors.Hand; }

        RectangleF TrackRect()
        {
            float knob = Theme.F(8);
            float h = HueMode ? Theme.F(8) : Theme.F(4);
            float cy = Height - knob - Theme.F(2);
            return new RectangleF(knob, cy - h / 2, Width - 2 * knob, h);
        }

        void SetFromX(int x)
        {
            var t = TrackRect();
            float frac = Math.Max(0, Math.Min(1, (x - t.X) / t.Width));
            int v = min + (int)Math.Round(frac * (max - min));
            if (v != value)
            {
                value = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Enabled && e.Button == MouseButtons.Left) { dragging = true; Capture = true; SetFromX(e.X); }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) SetFromX(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            dragging = false;
            Capture = false;
            base.OnMouseUp(e);
        }

        public static Color HueColor(int hue)
        {
            double h = (hue % 360) / 60.0;
            int i = (int)Math.Floor(h);
            double f = h - i;
            int q = (int)Math.Round(255 * (1 - f)), t = (int)Math.Round(255 * f);
            switch (i)
            {
                case 0: return Color.FromArgb(255, t, 0);
                case 1: return Color.FromArgb(q, 255, 0);
                case 2: return Color.FromArgb(0, 255, t);
                case 3: return Color.FromArgb(0, q, 255);
                case 4: return Color.FromArgb(t, 0, 255);
                default: return Color.FromArgb(255, 0, q);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            var top = new RectangleF(0, 0, Width, Height - Theme.F(20));
            using (var f = Theme.Font(9f))
            {
                Theme.DrawText(g, Label, f, Enabled ? Theme.Muted : Theme.Track, top, StringAlignment.Near, StringAlignment.Center);
                Theme.DrawText(g, Format(value), f, Enabled ? Theme.Text : Theme.Track, top, StringAlignment.Far, StringAlignment.Center);
            }

            var t = TrackRect();
            float frac = max > min ? (value - min) / (float)(max - min) : 0;
            float kx = t.X + t.Width * frac;
            if (HueMode)
            {
                using (var p = Theme.Round(t, t.Height / 2))
                using (var b = new LinearGradientBrush(new RectangleF(t.X - 1, t.Y, t.Width + 2, t.Height), Color.Red, Color.Red, 0f))
                {
                    var blend = new ColorBlend();
                    blend.Colors = new[] { HueColor(0), HueColor(60), HueColor(120), HueColor(180), HueColor(240), HueColor(300), HueColor(359) };
                    blend.Positions = new[] { 0f, 1 / 6f, 2 / 6f, 3 / 6f, 4 / 6f, 5 / 6f, 1f };
                    b.InterpolationColors = blend;
                    g.FillPath(b, p);
                    if (!Enabled) using (var dim = new SolidBrush(Color.FromArgb(170, Theme.Surface))) g.FillPath(dim, p);
                }
            }
            else
            {
                Theme.FillRound(g, Theme.Track, t, t.Height / 2);
                if (frac > 0) Theme.FillRound(g, Enabled ? Theme.Text : Theme.Muted, new RectangleF(t.X, t.Y, Math.Max(t.Height, t.Width * frac), t.Height), t.Height / 2);
            }

            float k = Theme.F(dragging || hover ? 9 : 8);
            var kr = new RectangleF(kx - k, t.Y + t.Height / 2 - k, 2 * k, 2 * k);
            using (var b = new SolidBrush(HueMode ? HueColor(value) : (Enabled ? Theme.Text : Theme.Muted)))
                g.FillEllipse(b, kr);
            using (var pen = new Pen(HueMode ? Theme.Text : Theme.Surface, Theme.F(HueMode ? 2.5f : 2f)))
                g.DrawEllipse(pen, kr);
        }
    }

    // Color swatch; the selected one has a white ring
    class Swatch : Ctl
    {
        bool selected;

        public Color Fill { get; private set; }

        public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }

        public Swatch(Color c) { Fill = c; BackColor = Theme.Surface; Cursor = Cursors.Hand; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            float ring = Theme.F(2), gap = Theme.F(3);
            var outer = new RectangleF(ring / 2 + 0.5f, ring / 2 + 0.5f, Width - ring - 1.5f, Height - ring - 1.5f);
            var inner = RectangleF.Inflate(outer, -(ring + gap) + ring / 2, -(ring + gap) + ring / 2);
            if (selected || hover)
                using (var pen = new Pen(selected ? Theme.Text : Theme.Track, ring))
                    g.DrawEllipse(pen, outer);
            Color c = Enabled ? Fill : Color.FromArgb(60, Fill);
            using (var b = new SolidBrush(c))
                g.FillEllipse(b, inner);
        }
    }

    // Toggle switch with a label
    class Toggle : Ctl
    {
        bool on;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return on; }
            set { if (on == value) return; on = value; Invalidate(); }
        }

        public Toggle(string label) { Text = label; BackColor = Theme.Bg; Cursor = Cursors.Hand; }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            on = !on;
            Invalidate();
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            float h = Theme.F(20), w = Theme.F(36);
            var pill = new RectangleF(Width - w - 1, (Height - h) / 2, w, h);
            Theme.FillRound(g, on ? Theme.Text : Theme.Track, pill, h / 2);
            float k = h - Theme.F(6);
            float kx = on ? pill.Right - k - Theme.F(3) : pill.X + Theme.F(3);
            using (var b = new SolidBrush(on ? Theme.Ink : Theme.Text))
                g.FillEllipse(b, kx, pill.Y + Theme.F(3), k, k);
            using (var f = Theme.Font(9f))
                Theme.DrawText(g, Text, f, hover ? Theme.Text : Theme.Muted, new RectangleF(0, 0, pill.X - Theme.F(10), Height), StringAlignment.Far, StringAlignment.Center);
        }
    }

    // Title bar button: minimize or close
    class TitleButton : Ctl
    {
        readonly bool close;

        public TitleButton(bool isClose) { close = isClose; BackColor = Theme.Bg; Cursor = Cursors.Hand; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            if (hover) Theme.FillRound(g, close ? Theme.Text : Theme.Surface2, new RectangleF(0, 0, Width - 1, Height - 1), Theme.F(8));
            Color c = hover && close ? Theme.Ink : (hover ? Theme.Text : Theme.Muted);
            float cx = Width / 2f, cy = Height / 2f, s = Theme.F(5);
            using (var pen = new Pen(c, Theme.F(1.6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (close)
                {
                    g.DrawLine(pen, cx - s, cy - s, cx + s, cy + s);
                    g.DrawLine(pen, cx - s, cy + s, cx + s, cy - s);
                }
                else g.DrawLine(pen, cx - s, cy, cx + s, cy);
            }
        }
    }
}
