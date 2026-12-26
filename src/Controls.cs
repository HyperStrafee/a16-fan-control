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
        public static readonly Color Bg = Color.FromArgb(9, 9, 11);
        public static readonly Color Nav = Color.FromArgb(14, 13, 16);
        public static readonly Color Surface = Color.FromArgb(20, 19, 23);
        public static readonly Color Surface2 = Color.FromArgb(31, 29, 35);
        public static readonly Color Hover = Color.FromArgb(44, 40, 48);
        public static readonly Color Border = Color.FromArgb(56, 50, 59);
        public static readonly Color Track = Color.FromArgb(54, 50, 58);
        public static readonly Color Text = Color.FromArgb(246, 245, 248);
        public static readonly Color Muted = Color.FromArgb(163, 159, 171);
        public static readonly Color Ink = Color.FromArgb(14, 14, 16);
        public static readonly Color Accent = Color.FromArgb(255, 34, 58);      // lines, lights
        public static readonly Color AccentFill = Color.FromArgb(214, 18, 42);  // areas with white text
        public static readonly Color AccentDark = Color.FromArgb(112, 6, 24);

        public static float Scale = 1f;

        public static int S(float v) { return (int)Math.Round(v * Scale); }
        public static float F(float v) { return v * Scale; }

        public static Font Font(float pt, bool bold = false)
        {
            return new Font("Bahnschrift", pt, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }

        public static void Hq(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // Rectangle with the top left and bottom right corners cut off
        public static GraphicsPath Cut(RectangleF r, float c)
        {
            c = Math.Min(c, Math.Min(r.Width, r.Height) / 2);
            var p = new GraphicsPath();
            p.AddPolygon(new[] { new PointF(r.X + c, r.Y), new PointF(r.Right, r.Y), new PointF(r.Right, r.Bottom - c),
                new PointF(r.Right - c, r.Bottom), new PointF(r.X, r.Bottom), new PointF(r.X, r.Y + c) });
            return p;
        }

        public static GraphicsPath Slant(RectangleF r, float s)
        {
            var p = new GraphicsPath();
            p.AddPolygon(new[] { new PointF(r.X + s, r.Y), new PointF(r.Right, r.Y), new PointF(r.Right - s, r.Bottom), new PointF(r.X, r.Bottom) });
            return p;
        }

        public static void FillCut(Graphics g, Color c, RectangleF r, float cut)
        {
            using (var p = Cut(r, cut)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void DrawCut(Graphics g, Color c, RectangleF r, float cut, float width = 1f)
        {
            using (var p = Cut(r, cut)) using (var pen = new Pen(c, width)) g.DrawPath(pen, p);
        }

        // Red area with a slight change of tone
        public static void FillAccent(Graphics g, RectangleF r, float cut)
        {
            using (var p = Cut(r, cut)) using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), AccentFill, Color.FromArgb(150, 8, 30), 25f)) g.FillPath(b, p);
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
            float cut = Theme.F(16);
            Theme.FillCut(g, Theme.Surface, r, cut);
            Theme.DrawCut(g, Theme.Border, r, cut);
            // red light along the cut corners
            using (var pen = new Pen(Theme.Accent, Theme.F(2)))
            {
                g.DrawLines(pen, new[] { new PointF(r.X, r.Y + cut + Theme.F(16)), new PointF(r.X, r.Y + cut), new PointF(r.X + cut, r.Y), new PointF(r.X + cut + Theme.F(44), r.Y) });
                g.DrawLines(pen, new[] { new PointF(r.Right, r.Bottom - cut - Theme.F(10)), new PointF(r.Right, r.Bottom - cut), new PointF(r.Right - cut, r.Bottom), new PointF(r.Right - cut - Theme.F(22), r.Bottom) });
            }
            using (var f = Theme.Font(10f, true))
            {
                var tr = new RectangleF(Theme.F(18), Theme.F(12), Width - Theme.F(36), Theme.F(22));
                Theme.DrawText(g, L.Upper(Text), f, Theme.Text, tr, StringAlignment.Near, StringAlignment.Center);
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

    // Fan mode tile; the selected one is white with dark text
    class ModeTile : Ctl
    {
        bool selected;
        public string Title = "", Desc = "", Icon = "";

        public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }

        public ModeTile() { BackColor = Theme.Surface; Cursor = Cursors.Hand; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            if (selected) Theme.FillAccent(g, r, Theme.F(12));
            else Theme.FillCut(g, hover && Enabled ? Theme.Hover : Theme.Surface2, r, Theme.F(12));
            Theme.DrawCut(g, selected ? Theme.Accent : Theme.Border, r, Theme.F(12), Theme.F(selected ? 1.6f : 1f));

            Color title = !Enabled ? Theme.Muted : Theme.Text;
            Color desc = selected ? Color.FromArgb(255, 222, 226) : Theme.Muted;
            float pad = Theme.F(14);
            Glyph.Draw(g, Icon, 20f, selected ? Color.White : Theme.Muted, new RectangleF(pad - Theme.F(4), pad, Theme.F(36), Theme.F(34)));
            using (var f = Theme.Font(12.5f, true))
                Theme.DrawText(g, Title, f, title, new RectangleF(pad, Height * 0.5f, Width - 1.4f * pad, Theme.F(24)), StringAlignment.Near, StringAlignment.Center);
            using (var f = Theme.Font(8.5f))
                Theme.DrawText(g, Desc, f, desc, new RectangleF(pad, Height * 0.5f + Theme.F(25), Width - 1.2f * pad, Theme.F(20)), StringAlignment.Near, StringAlignment.Center);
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
            Theme.FillCut(g, Theme.Surface2, r, Theme.F(9));
            Theme.DrawCut(g, Theme.Border, r, Theme.F(9));
            using (var f = Theme.Font(9.5f, true))
            {
                for (int i = 0; i < items.Length; i++)
                {
                    var pr = Part(i);
                    Color c = !Enabled ? Color.FromArgb(104, 100, 111) : Theme.Muted;
                    if (i == selected && Enabled)
                    {
                        Theme.FillAccent(g, pr, Theme.F(8));
                        c = Color.White;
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
                Theme.DrawText(g, Label, f, Enabled ? Theme.Muted : Color.FromArgb(104, 100, 111), top, StringAlignment.Near, StringAlignment.Center);
                Theme.DrawText(g, Format(value), f, Enabled ? Theme.Text : Color.FromArgb(104, 100, 111), top, StringAlignment.Far, StringAlignment.Center);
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
                using (var b = new SolidBrush(Theme.Track)) g.FillRectangle(b, t);
                if (frac > 0 && Enabled)
                    using (var b = new LinearGradientBrush(new RectangleF(t.X - 1, t.Y, t.Width * frac + 2, t.Height), Theme.AccentDark, Theme.Accent, 0f)) g.FillRectangle(b, t.X, t.Y, t.Width * frac, t.Height);
            }

            float k = Theme.F(dragging || hover ? 9 : 8);
            var kr = new RectangleF(kx - k, t.Y + t.Height / 2 - k, 2 * k, 2 * k);
            if (HueMode)
            {
                using (var b = new SolidBrush(HueColor(value))) g.FillEllipse(b, kr);
                using (var pen = new Pen(Theme.Text, Theme.F(2.5f))) g.DrawEllipse(pen, kr);
                return;
            }
            // slanted handle
            float sx = Theme.F(4), hw = Theme.F(6), hh = k;
            float my = t.Y + t.Height / 2;
            var knob = new[] { new PointF(kx - hw + sx, my - hh), new PointF(kx + hw + sx / 2, my - hh), new PointF(kx + hw - sx, my + hh), new PointF(kx - hw - sx / 2, my + hh) };
            if (Enabled)
                using (var pen = new Pen(Color.FromArgb(70, Theme.Accent), Theme.F(6))) g.DrawPolygon(pen, knob);
            using (var b = new SolidBrush(Enabled ? Color.White : Theme.Track)) g.FillPolygon(b, knob);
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

        public bool LabelLeft; // label at the left edge instead of next to the switch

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
            if (on && Enabled) Theme.FillAccent(g, pill, Theme.F(6)); else Theme.FillCut(g, Theme.Track, pill, Theme.F(6));
            float k = h - Theme.F(6);
            float kx = on ? pill.Right - k - Theme.F(3) : pill.X + Theme.F(3);
            Theme.FillCut(g, Color.White, new RectangleF(kx, pill.Y + Theme.F(3), k, k), Theme.F(4));
            using (var f = Theme.Font(9f))
                Theme.DrawText(g, Text, f, hover ? Theme.Text : Theme.Muted, new RectangleF(0, 0, pill.X - Theme.F(10), Height), LabelLeft ? StringAlignment.Near : StringAlignment.Far, StringAlignment.Center);
        }
    }

    // Push button; the primary one is white
    class PushButton : Ctl
    {
        readonly bool primary;

        public PushButton(string label, bool isPrimary) { Text = label; primary = isPrimary; BackColor = Theme.Surface; Cursor = Cursors.Hand; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            if (primary && Enabled) Theme.FillAccent(g, r, Theme.F(10));
            else Theme.FillCut(g, hover && Enabled ? Theme.Hover : Theme.Surface2, r, Theme.F(10));
            Theme.DrawCut(g, primary && Enabled ? Theme.Accent : hover && Enabled ? Theme.Muted : Theme.Border, r, Theme.F(10));
            Color c = Enabled ? Theme.Text : Theme.Muted;
            using (var f = Theme.Font(9.5f, true))
                Theme.DrawText(g, Text, f, c, r, StringAlignment.Center, StringAlignment.Center);
        }
    }

    // Wrapped paragraph
    class Note : Ctl
    {
        public Note(string text) { Text = text; BackColor = Theme.Surface; ForeColor = Theme.Muted; }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.Hq(e.Graphics);
            using (var f = Theme.Font(8.5f))
            using (var b = new SolidBrush(ForeColor))
                e.Graphics.DrawString(Text, f, b, new RectangleF(0, 0, Width, Height));
        }
    }

    // Name on the left, value on the right, one line each
    class InfoRows : Ctl
    {
        string[] rows = new string[0];

        public InfoRows() { BackColor = Theme.Surface; }

        // name, value, name, value ...
        public void Set(params string[] pairs) { rows = pairs; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            float h = Theme.F(28);
            using (var f = Theme.Font(9f))
            using (var fb = Theme.Font(9f, true))
            using (var pen = new Pen(Theme.Border))
                for (int i = 0; i + 1 < rows.Length; i += 2)
                {
                    float y = i / 2 * h;
                    if (i > 0) g.DrawLine(pen, 0, y, Width, y);
                    Theme.DrawText(g, rows[i], f, Theme.Muted, new RectangleF(0, y, Width * 0.48f, h), StringAlignment.Near, StringAlignment.Center);
                    Theme.DrawText(g, rows[i + 1], fb, Theme.Text, new RectangleF(Width * 0.42f, y, Width * 0.58f, h), StringAlignment.Far, StringAlignment.Center);
                }
        }
    }

    // Line of the last two minutes for one measurement. Hover shows the value at that moment.
    class TrendChart : Ctl
    {
        const int Capacity = 120;
        readonly System.Collections.Generic.List<float> values = new System.Collections.Generic.List<float>();
        readonly string title, unit;
        readonly float max;
        float limit;
        int hot = -1;

        public TrendChart(string name, string unitText, float maximum)
        {
            title = name; unit = unitText; max = maximum;
            BackColor = Theme.Surface;
        }

        // limitLine: dashed line for the active limit, 0 = none
        public void Add(float v, float limitLine)
        {
            values.Add(v);
            if (values.Count > Capacity) values.RemoveAt(0);
            limit = limitLine;
            Invalidate();
        }

        string Unit { get { return unit == "°" ? unit : " " + unit; } }

        RectangleF Plot() { return new RectangleF(0, Theme.F(28), Width - Theme.F(4), Height - Theme.F(46)); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = Plot();
            int slot = (int)Math.Round((e.X - p.X) / p.Width * (Capacity - 1));
            int i = slot - (Capacity - values.Count);
            hot = i >= 0 && i < values.Count ? i : -1;
            Invalidate();
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            var p = Plot();
            var top = new RectangleF(0, 0, Width, Theme.F(24));
            bool any = values.Count > 0;
            int shown = hot >= 0 && hot < values.Count ? hot : values.Count - 1;
            using (var f = Theme.Font(9f))
            using (var fb = Theme.Font(12f, true))
            {
                Theme.DrawText(g, title, f, Theme.Muted, top, StringAlignment.Near, StringAlignment.Center);
                Theme.DrawText(g, any ? values[shown].ToString("0") + Unit : "–", fb, Theme.Text, top, StringAlignment.Far, StringAlignment.Center);
            }
            using (var pen = new Pen(Theme.Border))
            {
                g.DrawLine(pen, p.X, p.Bottom, p.Right, p.Bottom);
                g.DrawLine(pen, p.X, p.Y, p.Right, p.Y);
            }
            using (var f = Theme.Font(7.5f))
            {
                var foot = new RectangleF(0, p.Bottom + Theme.F(1), Width, Theme.F(16));
                int ago = values.Count - 1 - shown;
                Theme.DrawText(g, hot >= 0 ? L.T(ago + " s ago", ago + " sn önce") : L.T("last 2 min", "son 2 dk"), f, Theme.Muted, foot, StringAlignment.Near, StringAlignment.Center);
                Theme.DrawText(g, limit > 0 ? L.T("limit ", "sınır ") + limit.ToString("0") + Unit : "0–" + max.ToString("0"), f, Theme.Muted, foot, StringAlignment.Far, StringAlignment.Center);
            }
            Func<float, float> y = v => p.Bottom - Math.Max(0, Math.Min(1, v / max)) * p.Height;
            Func<int, float> x = i => p.X + (Capacity - values.Count + i) * p.Width / (Capacity - 1);
            if (limit > 0 && limit <= max)
                using (var pen = new Pen(Theme.Muted, Theme.F(1)) { DashStyle = DashStyle.Dash })
                    g.DrawLine(pen, p.X, y(limit), p.Right, y(limit));
            if (values.Count > 1)
            {
                var pts = new PointF[values.Count];
                for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(x(i), y(values[i]));
                var area = new PointF[pts.Length + 2];
                pts.CopyTo(area, 0);
                area[pts.Length] = new PointF(pts[pts.Length - 1].X, p.Bottom);
                area[pts.Length + 1] = new PointF(pts[0].X, p.Bottom);
                using (var b = new LinearGradientBrush(new RectangleF(p.X, p.Y - 1, p.Width, p.Height + 2), Color.FromArgb(110, Theme.Accent), Color.FromArgb(6, Theme.Accent), 90f)) g.FillPolygon(b, area);
                using (var pen = new Pen(Theme.Accent, Theme.F(2)) { LineJoin = LineJoin.Round })
                    g.DrawLines(pen, pts);
            }
            if (hot >= 0 && hot < values.Count)
            {
                using (var pen = new Pen(Theme.Muted, 1)) g.DrawLine(pen, x(hot), p.Y, x(hot), p.Bottom);
                float d = Theme.F(8);
                using (var b = new SolidBrush(Theme.Text)) g.FillEllipse(b, x(hot) - d / 2, y(values[hot]) - d / 2, d, d);
            }
        }
    }

    // One page of the window
    class Page : Ctl
    {
        public Page() { BackColor = Theme.Bg; }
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
            if (hover) Theme.FillCut(g, close ? Theme.AccentFill : Theme.Surface2, new RectangleF(0, 0, Width - 1, Height - 1), Theme.F(8));
            Color c = hover ? Theme.Text : Theme.Muted;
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
