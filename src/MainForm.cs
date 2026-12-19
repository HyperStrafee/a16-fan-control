// Main window.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FanKontrol
{
    class MainForm : Form
    {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, int w, int l);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

        // GiMATE's default; restored on exit and before sleep
        const FanMode DefaultMode = FanMode.Gaming;
        const int TitleHeight = 56;

        static readonly string[] ModeNames = 
        {
            L.T("Quiet", "Sessiz"), L.T("Normal", "Normal"), L.T("Gaming", "Oyun"), L.T("Maximum", "Maksimum")
        };
        // The watt figures were measured on the tested model only, so they are hidden on others
        static string ModeDesc(FanMode m)
        {
            string fans = m == FanMode.Max ? L.T("Fans 100%", "Fanlar %100") : L.T("BIOS control", "BIOS kontrolü");
            if (!ModelCheck.IsTested) return fans;
            return fans + (m == FanMode.Gaming || m == FanMode.Max ? " · GPU 85 W" : " · GPU 50 W");
        }
        static readonly Color[] Presets =
        {
            Color.White, Color.FromArgb(255, 32, 32), Color.FromArgb(255, 110, 0), Color.FromArgb(255, 210, 0),
            Color.FromArgb(30, 230, 90), Color.FromArgb(0, 215, 255), Color.FromArgb(30, 90, 255),
            Color.FromArgb(140, 60, 255), Color.FromArgb(255, 40, 150)
        };

        readonly ArcGauge gCpu = new ArcGauge(), gGpu = new ArcGauge(), gPower = new ArcGauge();
        readonly ModeTile[] tiles = new ModeTile[4];
        readonly Card kbCard = new Card(L.T("Keyboard light", "Klavye ışığı"));
        readonly Segmented kbEffect = new Segmented(L.T("Static", "Sabit"), L.T("Breathing", "Nefes"), L.T("Wave", "Dalga"), L.T("Off", "Kapalı"));
        readonly Swatch[] swatches = new Swatch[Presets.Length];
        readonly FlatSlider kbHue = new FlatSlider { Label = L.T("Hue", "Renk tonu"), HueMode = true, Maximum = 359 };
        readonly FlatSlider kbBright = new FlatSlider { Label = L.T("Brightness", "Parlaklık") };
        readonly FlatSlider kbSpeed = new FlatSlider { Label = L.T("Effect speed", "Efekt hızı") };
        readonly Toggle autoStart = new Toggle(L.T("Start with Windows", "Windows açılınca başlat"));
        readonly Label status = new Label();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Icon appIcon = MakeIcon();

        FanMode mode = DefaultMode;
        readonly KbState kb = new KbState();
        bool startHidden, classRegisterTried;
        int tickCount, powerBusy;
        double[] gpuPower;

        public MainForm(bool startInTray)
        {
            startHidden = startInTray;
            using (var g = CreateGraphics()) Theme.Scale = g.DpiX / 96f;

            Text = L.AppName;
            Icon = appIcon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Font(9f);
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Theme.S(820), Theme.S(604));

            BuildLayout();
            LoadState();
            BuildTray();

            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.SessionEnding += delegate { RestoreDefault(); };

            timer.Interval = 1000;
            timer.Tick += OnTick;
            TryInit(true);
            if (Kb.Open())
            {
                UpdateKbControls();
                if (Settings.Has("kb.effect")) Kb.Apply(kb);
            }
            else
            {
                kbCard.Note = L.T("not found", "klavye bulunamadı");
                SetKbEnabled(false);
            }
            timer.Start();
            OnTick(null, null);
        }

        // ---------- layout ----------

        void BuildLayout()
        {
            // title bar buttons
            var btnMin = new TitleButton(false) { Bounds = R(820 - 92, 12, 34, 30) };
            var btnClose = new TitleButton(true) { Bounds = R(820 - 52, 12, 34, 30) };
            btnMin.Click += delegate { HideToTray(); };
            btnClose.Click += delegate { Close(); };
            Controls.Add(btnMin);
            Controls.Add(btnClose);

            // top row: three gauges
            string[] titles = { "CPU", "GPU", L.T("GPU power", "GPU gücü") };
            ArcGauge[] gauges = { gCpu, gGpu, gPower };
            for (int i = 0; i < 3; i++)
            {
                var card = new Card(titles[i]) { Bounds = R(20 + i * 265.33f, TitleHeight + 4, 249.33f, 186) };
                gauges[i].Bounds = R(10, 36, 229.33f, 142);
                card.Controls.Add(gauges[i]);
                Controls.Add(card);
            }

            // fan mode
            var fanCard = new Card(L.T("Fan mode", "Fan modu")) { Bounds = R(20, 262, 382, 284) };
            for (int i = 0; i < 4; i++)
            {
                var t = new ModeTile
                {
                    Title = ModeNames[i],
                    Desc = ModeDesc((FanMode)i),
                    Tag = (FanMode)i,
                    Bounds = R(16 + (i % 2) * 181, 46 + (i / 2) * 116, 169, 104)
                };
                t.Click += OnTileClick;
                tiles[i] = t;
                fanCard.Controls.Add(t);
            }
            Controls.Add(fanCard);

            // keyboard light
            kbCard.Bounds = R(418, 262, 382, 284);
            kbEffect.Bounds = R(16, 46, 350, 34);
            kbEffect.SelectedChanged += delegate { kb.Effect = (KbEffect)kbEffect.SelectedIndex; KbChanged(); };
            kbCard.Controls.Add(kbEffect);

            float step = (350 - 30) / (float)(Presets.Length - 1);
            for (int i = 0; i < Presets.Length; i++)
            {
                var sw = new Swatch(Presets[i]) { Bounds = R(16 + i * step, 92, 30, 30) };
                sw.Click += OnSwatchClick;
                swatches[i] = sw;
                kbCard.Controls.Add(sw);
            }

            kbHue.Bounds = R(16, 132, 350, 44);
            kbHue.Format = v => "";
            kbHue.ValueChanged += delegate { kb.Color = FlatSlider.HueColor(kbHue.Value); KbChanged(); };
            kbBright.Bounds = R(16, 180, 350, 44);
            kbBright.ValueChanged += delegate { kb.Brightness = kbBright.Value; KbChanged(); };
            kbSpeed.Bounds = R(16, 228, 350, 44);
            kbSpeed.ValueChanged += delegate { kb.Speed = kbSpeed.Value; KbChanged(); };
            kbCard.Controls.Add(kbHue);
            kbCard.Controls.Add(kbBright);
            kbCard.Controls.Add(kbSpeed);
            Controls.Add(kbCard);

            // bottom bar
            status.Bounds = R(24, 558, 520, 32);
            status.ForeColor = Theme.Muted;
            status.BackColor = Theme.Bg;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.Font = Theme.Font(9f);
            status.AutoEllipsis = true;
            Controls.Add(status);

            autoStart.Bounds = R(820 - 20 - 260, 558, 260, 32);
            autoStart.Checked = AutoStart.IsEnabled();
            autoStart.CheckedChanged += OnAutoStartChanged;
            Controls.Add(autoStart);
        }

        static string TempCaption { get { return L.T("TEMP", "SICAKLIK"); } }
        static string Percent(int p) { return L.T(p + "%", "%" + p); }

        static Rectangle R(float x, float y, float w, float h)
        {
            return new Rectangle(Theme.S(x), Theme.S(y), Theme.S(w), Theme.S(h));
        }

        void LoadState()
        {
            int m = Settings.GetInt("mode", (int)DefaultMode);
            mode = Enum.IsDefined(typeof(FanMode), m) ? (FanMode)m : DefaultMode;
            for (int i = 0; i < 4; i++) tiles[i].Selected = i == (int)mode;

            int effect = Settings.GetInt("kb.effect", 0);
            kb.Effect = Enum.IsDefined(typeof(KbEffect), effect) ? (KbEffect)effect : KbEffect.Static;
            kb.Color = Color.FromArgb(255, Color.FromArgb(Settings.GetInt("kb.color", Color.White.ToArgb())));
            kb.Brightness = Settings.GetInt("kb.bright", 100);
            kb.Speed = Settings.GetInt("kb.speed", 50);

            kbEffect.SelectedIndex = (int)kb.Effect;
            kbHue.Value = (int)kb.Color.GetHue();
            kbBright.Value = kb.Brightness;
            kbSpeed.Value = kb.Speed;
            UpdateKbControls();
        }

        // ---------- title bar / window ----------

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;      // CS_DROPSHADOW
                cp.Style |= 0x20000 | 0x80000; // WS_MINIMIZEBOX | WS_SYSMENU: allow minimizing from the taskbar
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = 2; // rounded corners on Windows 11, ignored on Windows 10
            try { DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Y < Theme.S(TitleHeight))
            {
                ReleaseCapture();
                SendMessage(Handle, 0xA1, 2, 0); // WM_NCLBUTTONDOWN, HTCAPTION
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Hq(g);
            using (var pen = new Pen(Theme.Border))
                g.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);

            float x = Theme.F(24), cy = Theme.F(TitleHeight / 2f + 2);
            float ic = Theme.F(22);
            g.DrawIcon(appIcon, new Rectangle((int)x, (int)(cy - ic / 2), (int)ic, (int)ic));
            x += ic + Theme.F(12);
            using (var f = Theme.Font(12f, true))
            using (var b = new SolidBrush(Theme.Text))
            {
                var sz = g.MeasureString(L.Upper(L.AppName), f);
                g.DrawString(L.Upper(L.AppName), f, b, x, cy - sz.Height / 2);
                x += sz.Width + Theme.F(6);
            }
            using (var f = Theme.Font(9.5f))
            using (var b = new SolidBrush(Theme.Muted))
            {
                var sz = g.MeasureString("Gigabyte GAMING A16", f);
                g.DrawString("Gigabyte GAMING A16", f, b, x, cy - sz.Height / 2 + Theme.F(1));
            }
        }

        // with /tray the program starts in the tray without showing the window
        protected override void SetVisibleCore(bool value)
        {
            if (startHidden && !IsHandleCreated)
            {
                CreateHandle();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        void ShowWindow()
        {
            startHidden = false;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        void HideToTray()
        {
            Hide();
            tray.ShowBalloonTip(1500, L.AppName, L.T("Running in the background.", "Arka planda çalışıyor."), ToolTipIcon.Info);
        }

        void BuildTray()
        {
            tray.Icon = appIcon;
            tray.Text = L.AppName;
            tray.DoubleClick += delegate { ShowWindow(); };
            var menu = new ContextMenuStrip();
            menu.Items.Add(L.T("Show", "Göster"), null, delegate { ShowWindow(); });
            menu.Items.Add(ModeNames[(int)FanMode.Max], null, delegate { SelectMode(FanMode.Max); });
            menu.Items.Add(L.T("Gaming (default)", "Oyun (varsayılan)"), null, delegate { SelectMode(FanMode.Gaming); });
            menu.Items.Add(L.T("Exit (restore default)", "Çıkış (varsayılana dön)"), null, delegate { Close(); });
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            Resize += delegate { if (WindowState == FormWindowState.Minimized) Hide(); };
        }

        // Fan icon: white circle with three dark blades
        static Icon MakeIcon()
        {
            using (var bmp = new Bitmap(64, 64))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    Theme.Hq(g);
                    g.FillEllipse(Brushes.White, 2, 2, 60, 60);
                    using (var b = new SolidBrush(Theme.Ink))
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            var st = g.Save();
                            g.TranslateTransform(32, 32);
                            g.RotateTransform(i * 120);
                            using (var p = new GraphicsPath())
                            {
                                p.AddBezier(0, -4, 10, -24, 22, -14, 20, -2);
                                p.AddBezier(20, -2, 14, 2, 6, 2, 0, 4);
                                g.FillPath(b, p);
                            }
                            g.Restore(st);
                        }
                        g.FillEllipse(b, 26, 26, 12, 12);
                    }
                    g.FillEllipse(Brushes.White, 29, 29, 6, 6);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        // ---------- fan ----------

        void SetStatus(string s)
        {
            status.Text = DateTime.Now.ToString("HH:mm:ss") + "   " + s;
        }

        void OnTileClick(object sender, EventArgs e)
        {
            SelectMode((FanMode)((Control)sender).Tag);
        }

        void SelectMode(FanMode m)
        {
            if (!Gb.Ready) return;
            mode = m;
            for (int i = 0; i < 4; i++) tiles[i].Selected = i == (int)m;
            Settings.Set("mode", (int)m);
            Apply();
        }

        // If the BIOS interface is missing the modes stay locked and OnTick retries every 5 seconds
        // (the WMI service can start late at boot). The first failure writes a report.
        void TryInit(bool first)
        {
            try
            {
                Gb.Init();
                foreach (var t in tiles) t.Enabled = true;
                Apply();
            }
            catch (Exception ex)
            {
                if (!classRegisterTried && ClassRegistrar.IsInvalidClass(ex))
                {
                    classRegisterTried = true;
                    string regError = ClassRegistrar.Register();
                    if (regError == null)
                    {
                        TryInit(first);
                        return;
                    }
                    ex = new InvalidOperationException(ex.Message.Trim() + L.T(" / class registration failed: ", " / sınıf kaydı başarısız: ") + regError, ex);
                }
                foreach (var t in tiles) t.Enabled = false;
                string msg = L.T("Could not connect to the BIOS fan interface: ", "BIOS fan arayüzüne bağlanılamadı: ") + ex.Message;
                if (first) msg += "  " + Diagnostics.Write(ex.GetType().Name + ": " + ex.Message);
                SetStatus(msg);
            }
        }

        void Apply()
        {
            try
            {
                Gb.Apply(mode);
                SetStatus(ModeNames[(int)mode] + L.T(" mode applied.", " modu uygulandı."));
            }
            catch (Exception ex)
            {
                SetStatus(L.T("Could not apply: ", "Uygulanamadı: ") + ex.Message);
            }
        }

        void OnTick(object sender, EventArgs e)
        {
            tickCount++;
            // nvidia-smi runs every 3 seconds and not on the UI thread
            if (tickCount % 3 == 1 && Interlocked.CompareExchange(ref powerBusy, 1, 0) == 0)
                ThreadPool.QueueUserWorkItem(delegate { gpuPower = GpuPower.Read(); powerBusy = 0; });

            double[] pw = gpuPower;
            if (pw != null)
                gPower.Set((float)pw[0], (float)pw[1], Math.Round(pw[0]).ToString(), L.T("DRAW  ·  W", "ÇEKİŞ  ·  W"), "Limit " + Math.Round(pw[1]) + " W");
            else
                gPower.Set(0, 1, "–", L.T("POWER", "GÜÇ"), L.T("NVIDIA driver needed", "NVIDIA sürücüsü gerekli"));

            if (!Gb.Ready)
            {
                if (tickCount % 5 == 0) TryInit(false);
                gCpu.Set(0, 100, "–", TempCaption, L.T("No BIOS connection", "BIOS bağlantısı yok"));
                gGpu.Set(0, 100, "–", TempCaption, "");
                return;
            }
            try
            {
                int cpu = Gb.Get("getCpuTemp");
                int gpu = Gb.Get("getGpuTemp1");
                gCpu.Set(cpu, 100, cpu + "°", TempCaption, Gb.Get("getRpm1") + " RPM  ·  " + Percent(Gb.Get("GetCPUFanDuty")));
                gGpu.Set(gpu, 100, gpu + "°", TempCaption, Gb.Get("getRpm2") + " RPM");
                tray.Text = L.AppName + " - CPU " + cpu + "°C, GPU " + gpu + "°C";
            }
            catch (Exception ex)
            {
                SetStatus(L.T("Read error: ", "Okuma hatası: ") + ex.Message);
            }
        }

        void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend) RestoreDefault();
            else if (e.Mode == PowerModes.Resume)
                BeginInvoke(new Action(delegate
                {
                    Apply();
                    if (Settings.Has("kb.effect")) Kb.Apply(kb);
                }));
        }

        static void RestoreDefault()
        {
            try { Gb.Apply(DefaultMode); } catch { }
        }

        // ---------- keyboard ----------

        void OnSwatchClick(object sender, EventArgs e)
        {
            kb.Color = ((Swatch)sender).Fill;
            if (kb.Color != Color.White) kbHue.Value = (int)kb.Color.GetHue();
            if (kb.Effect == KbEffect.Wave || kb.Effect == KbEffect.Off)
            {
                kb.Effect = KbEffect.Static;
                kbEffect.SelectedIndex = 0;
            }
            KbChanged();
        }

        void KbChanged()
        {
            UpdateKbControls();
            Settings.Set("kb.effect", (int)kb.Effect);
            Settings.Set("kb.color", kb.Color.ToArgb());
            Settings.Set("kb.bright", kb.Brightness);
            Settings.Set("kb.speed", kb.Speed);
            Kb.Apply(kb);
        }

        void UpdateKbControls()
        {
            bool colored = kb.Effect == KbEffect.Static || kb.Effect == KbEffect.Breathing;
            foreach (var sw in swatches)
            {
                sw.Enabled = colored && Kb.Available;
                sw.Selected = colored && sw.Fill.ToArgb() == kb.Color.ToArgb();
            }
            kbHue.Enabled = colored && Kb.Available;
            kbBright.Enabled = kb.Effect != KbEffect.Off && Kb.Available;
            kbSpeed.Enabled = (kb.Effect == KbEffect.Breathing || kb.Effect == KbEffect.Wave) && Kb.Available;
        }

        void SetKbEnabled(bool on)
        {
            kbEffect.Enabled = on;
            foreach (var sw in swatches) sw.Enabled = on;
            kbHue.Enabled = kbBright.Enabled = kbSpeed.Enabled = on;
        }

        // ---------- settings ----------

        void OnAutoStartChanged(object sender, EventArgs e)
        {
            try
            {
                if (autoStart.Checked) AutoStart.Enable();
                else AutoStart.Disable();
                SetStatus(autoStart.Checked ? L.T("Will start with Windows.", "Windows açılışında otomatik başlayacak.") : L.T("Automatic start turned off.", "Otomatik başlatma kapatıldı."));
            }
            catch (Exception ex)
            {
                SetStatus(L.T("Could not change automatic start: ", "Otomatik başlatma ayarlanamadı: ") + ex.Message);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            timer.Stop();
            RestoreDefault();
            tray.Visible = false;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            base.OnFormClosing(e);
        }

        [STAThread]
        static void Main(string[] args)
        {
            bool created;
            using (new Mutex(true, "FanKontrol_GigabyteA16", out created))
            {
                if (!created) return; // already running
                if (Array.Exists(args, a => a.Equals("/report", StringComparison.OrdinalIgnoreCase)))
                {
                    ModelCheck.Read();
                    MessageBox.Show(Diagnostics.Write("(started by hand)"), L.AppName);
                    return;
                }
                bool tray = Array.Exists(args, a => a.Equals("/tray", StringComparison.OrdinalIgnoreCase));
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (!ModelCheck.Confirm()) return; // before anything is written to the BIOS
                Application.Run(new MainForm(tray));
            }
        }
    }
}
