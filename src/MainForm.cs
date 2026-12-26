// Main window.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FanKontrol
{
    partial class MainForm : Form
    {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, int w, int l);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

        // GiMATE's default; restored on exit and before sleep
        const FanMode DefaultMode = FanMode.Gaming;
        const int TitleHeight = 60, PageTop = 64, WindowWidth = 920, NavWidth = 100;

        static readonly string[] ModeNames = 
        {
            L.T("Quiet", "Sessiz"), L.T("Normal", "Normal"), L.T("Gaming", "Oyun"), L.T("Maximum", "Maksimum")
        };
        // The watt figures were measured on the tested model only, so they are hidden on others
        static string ModeDesc(FanMode m)
        {
            string fans = m == FanMode.Max ? L.T("Fans 100%", "Fan %100") : L.T("Automatic", "Otomatik");
            return !ModelCheck.IsTested ? fans : fans + (m == FanMode.Gaming || m == FanMode.Max ? " · 85 W" : " · 50 W");
        }
        static readonly string[] ModeIcons = { Glyph.Quiet, Glyph.Balance, Glyph.Game, Glyph.Rocket };
        static readonly Color[] Presets =
        {
            Color.White, Color.FromArgb(255, 32, 32), Color.FromArgb(255, 110, 0), Color.FromArgb(255, 210, 0),
            Color.FromArgb(30, 230, 90), Color.FromArgb(0, 215, 255), Color.FromArgb(30, 90, 255),
            Color.FromArgb(140, 60, 255), Color.FromArgb(255, 40, 150)
        };

        readonly Dial gCpu = new Dial { Caption = L.T("temperature", "sıcaklık") }, gGpu = new Dial { Caption = L.T("temperature", "sıcaklık") };
        readonly StatBar cpuWatt = new StatBar(L.T("Power", "Güç")), cpuMhz = new StatBar(L.T("Clock", "Hız")), cpuUse = new StatBar(L.T("Load", "Kullanım"));
        readonly StatBar gpuWatt = new StatBar(L.T("Power / limit", "Güç / sınır")), gpuMhz = new StatBar(L.T("Clock", "Hız")), gpuVram = new StatBar(L.T("Memory clock", "Bellek hızı"));
        readonly Card fanCard = new Card(L.T("Fans", "Fanlar"));
        readonly FanSpin fan1 = new FanSpin(), fan2 = new FanSpin();
        readonly ProfileTile profileGpu = new ProfileTile { Title = L.T("GRAPHICS GAME", "EKRAN KARTI OYUNU"), Desc = L.T("Story games · full graphics power", "Hikâye oyunları · tam ekran kartı gücü"), Icon = Glyph.Game };
        readonly ProfileTile profileCpu = new ProfileTile { Title = L.T("PROCESSOR GAME", "İŞLEMCİ OYUNU"), Desc = L.T("Fortnite · power to the processor · fans 100%", "Fortnite · güç işlemciye · fan %100"), Icon = Glyph.Bolt };
        readonly System.Windows.Forms.Timer animation = new System.Windows.Forms.Timer { Interval = 33 };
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
        int tickCount;
        bool fansBoosted; // full speed requested by the engine; the chosen mode stays selected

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
            ClientSize = new Size(Theme.S(WindowWidth), Theme.S(664));

            Engine.Start(cpu);
            BuildLayout();
            BuildExtraPages();
            LoadState();
            BuildTray();

            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.SessionEnding += delegate { GpuTuning.Confirm(); Engine.Stop(); RestoreDefault(); };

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
            try
            {
                string message = GpuTuning.OnStart();
                if (message != null) SetStatus(message);
            }
            catch (Exception ex) { SetStatus(L.T("Graphics card settings could not be applied: ", "Ekran kartı ayarları uygulanamadı: ") + ex.Message); }
            timer.Start();
            OnTick(null, null);
        }

        // ---------- layout ----------

        void BuildLayout()
        {
            // title bar buttons
            var btnMin = new TitleButton(false) { Bounds = R(WindowWidth - 92, 14, 34, 30) };
            var btnClose = new TitleButton(true) { Bounds = R(WindowWidth - 52, 14, 34, 30) };
            btnMin.Click += delegate { HideToTray(); };
            btnClose.Click += delegate { Close(); };
            Controls.Add(btnMin);
            Controls.Add(btnClose);
            nav.Bounds = new Rectangle(1, 1, Theme.S(NavWidth), ClientSize.Height - 2);
            Controls.Add(nav);
            for (int i = 0; i < PageCount; i++)
            {
                pages[i] = new Page { Bounds = R(NavWidth, PageTop, WindowWidth - NavWidth - 1, 550), Visible = i == 0 };
                Controls.Add(pages[i]);
            }
            Page home = pages[0];

            // game profiles
            profileGpu.Bounds = R(20, 0, 398, 74);
            profileCpu.Bounds = R(402, 0, 398, 74);
            profileGpu.Click += delegate { SetProfile(false); };
            profileCpu.Click += delegate { SetProfile(true); };
            home.Controls.Add(profileGpu);
            home.Controls.Add(profileCpu);

            // two large gauges with details
            BuildGauge(home, L.T("Processor", "İşlemci"), 20, gCpu, cpuWatt, cpuMhz, cpuUse);
            BuildGauge(home, L.T("Graphics card", "Ekran kartı"), 418, gGpu, gpuWatt, gpuMhz, gpuVram);

            // fans
            fanCard.Bounds = R(20, 360, 780, 186);
            fan1.Bounds = R(18, 42, 104, 130);
            fan2.Bounds = R(128, 42, 104, 130);
            fanCard.Controls.Add(fan1);
            fanCard.Controls.Add(fan2);
            for (int i = 0; i < 4; i++)
            {
                var t = new ModeTile
                {
                    Title = ModeNames[i],
                    Desc = ModeDesc((FanMode)i),
                    Icon = ModeIcons[i],
                    Tag = (FanMode)i,
                    Bounds = R(248 + i * 130, 44, 122, 124)
                };
                t.Click += OnTileClick;
                tiles[i] = t;
                fanCard.Controls.Add(t);
            }
            home.Controls.Add(fanCard);

            // keyboard light
            kbCard.Bounds = R(20, 0, 780, 336);
            kbEffect.Bounds = R(24, 52, 732, 40);
            kbEffect.SelectedChanged += delegate { kb.Effect = (KbEffect)kbEffect.SelectedIndex; KbChanged(); };
            kbCard.Controls.Add(kbEffect);
            float step = (732 - 44) / (float)(Presets.Length - 1);
            for (int i = 0; i < Presets.Length; i++)
            {
                var sw = new Swatch(Presets[i]) { Bounds = R(24 + i * step, 112, 44, 44) };
                sw.Click += OnSwatchClick;
                swatches[i] = sw;
                kbCard.Controls.Add(sw);
            }
            kbHue.Bounds = R(24, 170, 732, 44);
            kbHue.Format = v => "";
            kbHue.ValueChanged += delegate { kb.Color = FlatSlider.HueColor(kbHue.Value); KbChanged(); };
            kbBright.Bounds = R(24, 222, 732, 44);
            kbBright.ValueChanged += delegate { kb.Brightness = kbBright.Value; KbChanged(); };
            kbSpeed.Bounds = R(24, 274, 732, 44);
            kbSpeed.ValueChanged += delegate { kb.Speed = kbSpeed.Value; KbChanged(); };
            kbCard.Controls.Add(kbHue);
            kbCard.Controls.Add(kbBright);
            kbCard.Controls.Add(kbSpeed);
            pages[3].Controls.Add(kbCard);

            animation.Tick += delegate
            {
                if (!Visible || !home.Visible) return;
                gCpu.Animate();
                gGpu.Animate();
                fan1.Animate();
                fan2.Animate();
            };
            animation.Start();

            // bottom bar
            status.Bounds = R(NavWidth + 22, 620, 520, 34);
            status.ForeColor = Theme.Muted;
            status.BackColor = Theme.Bg;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.Font = Theme.Font(9f);
            status.AutoEllipsis = true;
            Controls.Add(status);

            autoStart.Bounds = R(WindowWidth - 20 - 240, 620, 240, 34);
            autoStart.Checked = AutoStart.IsEnabled();
            autoStart.CheckedChanged += OnAutoStartChanged;
            Controls.Add(autoStart);
        }

        static void BuildGauge(Control page, string title, float x, Dial dial, params StatBar[] stats)
        {
            var card = new Card(title) { Bounds = R(x, 86, 382, 262) };
            dial.Bounds = R(12, 38, 222, 216);
            card.Controls.Add(dial);
            for (int i = 0; i < stats.Length; i++)
            {
                stats[i].Bounds = R(246, 52 + i * 66, 118, 52);
                card.Controls.Add(stats[i]);
            }
            page.Controls.Add(card);
        }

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

            float x = Theme.F(NavWidth + 22), cy = Theme.F(TitleHeight / 2f);
            // faint diagonal light and a red line under the title
            using (var pen = new Pen(Color.FromArgb(14, Color.White), Theme.F(6)))
                for (int i = 0; i < 9; i++)
                    g.DrawLine(pen, Theme.F(WindowWidth - 130 - i * 22), 1, Theme.F(WindowWidth - 168 - i * 22), Theme.F(TitleHeight - 6));
            using (var b = new LinearGradientBrush(new RectangleF(x - 1, 0, Theme.F(420), 2), Theme.Accent, Color.FromArgb(0, Theme.Accent), 0f))
                g.FillRectangle(b, x, Theme.F(TitleHeight - 7), Theme.F(418), Theme.F(2));
            using (var f = Theme.Font(16f, true))
            using (var b = new SolidBrush(Theme.Text))
            {
                var sz = g.MeasureString(L.Upper(L.AppName), f);
                g.DrawString(L.Upper(L.AppName), f, b, x - Theme.F(3), cy - sz.Height / 2 - Theme.F(2));
                x += sz.Width + Theme.F(4);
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
                    using (var b = new SolidBrush(Theme.AccentFill))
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

        static string Percent(int p) { return L.T(p + "%", "%" + p); }

        // ---------- full fan speed ----------

        readonly FanHold fanHold = new FanHold();

        // On some models (reported for the A16 CMH) the fans drop back a few seconds after 100% was set
        void HoldFullSpeed(int rpm)
        {
            if (!fansBoosted && mode != FanMode.Max) { fanHold.Reset(); return; }
            if (!fanHold.ShouldRepeat(rpm)) return;
            Gb.RepeatFullSpeed();
            SetStatus(L.T("The fans slowed down, full speed was requested again.", "Fanlar yavaşladı, tam hız yeniden istendi."));
        }

        // ---------- game profile ----------

        // Processor game: every 25 W brake removed. Graphics game: everything as Gigabyte ships it, card at 85 W.
        void SetProfile(bool processor)
        {
            if (processor && !Cpu.Ready)
            {
                SetStatus(L.T("Install PawnIO first (pawnio.eu).", "Önce PawnIO kurulmalı (pawnio.eu)."));
                if (!PawnModule.Installed && MessageBox.Show(
                    L.T("This profile needs the free PawnIO driver.\n\nOpen its website (pawnio.eu)? Install it, then start this program again.",
                        "Bu profil için ücretsiz PawnIO sürücüsü gerekiyor.\n\nSitesini (pawnio.eu) açayım mı? Kurduktan sonra bu programı yeniden başlat."),
                    L.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                    Process.Start("https://pawnio.eu/");
                return;
            }
            if (processor && !ModelCheck.ConfirmProcessorProfile()) return;
            ConfigureProfile(cpu, processor);
            CpuChanged();
            if (!processor && (mode == FanMode.Quiet || mode == FanMode.Normal)) SelectMode(FanMode.Gaming); // these two hold the card at 50 W
            SetStatus(processor ? L.T("Processor game: the 25 W limit is removed.", "İşlemci oyunu: 25 W freni kaldırıldı.")
                : L.T("Graphics game: the card runs with its normal power limit.", "Ekran kartı oyunu: kart normal güç sınırıyla çalışıyor."));
        }

        static void ConfigureProfile(CpuConfig c, bool processor)
        {
            c.Guard = c.Manage = processor;
            if (processor) c.Pl1 = c.Pl2 = Engine.ProcessorWatts;
            VendorGuard.SetAutoStart(!processor);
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
                Gb.Apply(fansBoosted ? FanMode.Max : mode);
                Engine.FanModeApplied();
                SetStatus(fansBoosted ? L.T("Fans at 100% while the 25 W limit is removed.", "25 W freni kalkıkken fanlar sürekli %100.")
                    : ModeNames[(int)mode] + L.T(" mode applied.", " modu uygulandı."));
            }
            catch (Exception ex)
            {
                SetStatus(L.T("Could not apply: ", "Uygulanamadı: ") + ex.Message);
            }
        }

        void OnTick(object sender, EventArgs e)
        {
            tickCount++;
            Engine.WindowVisible = Visible;
            if (Gb.Ready && fansBoosted != Engine.WantFullFans)
            {
                fansBoosted = Engine.WantFullFans;
                fanCard.Note = fansBoosted ? L.T("Processor game: always 100%", "İşlemci oyununda hep %100") : "";
                Apply();
            }
            Snapshot snap = Engine.Last;
            if (snap.Cpu)
            {
                cpuWatt.Set(snap.CpuPower.ToString("0") + " W", (float)snap.CpuPower / 90);
                cpuMhz.Set((snap.CpuClock / 1000).ToString("0.0") + " GHz", (float)snap.CpuClock / 4900);
                cpuUse.Set(Percent((int)Math.Round(snap.CpuLoad)), (float)snap.CpuLoad / 100);
            }
            if (snap.Gpu)
            {
                gpuWatt.Set(snap.GpuPower.ToString("0") + " / " + snap.GpuLimit.ToString("0") + " W", (float)(snap.GpuPower / Math.Max(1, snap.GpuLimit)));
                gpuMhz.Set(snap.GpuClock + " MHz", snap.GpuClock / 3090f);
                gpuVram.Set(snap.GpuMemClock + " MHz", snap.GpuMemClock / 12001f);
            }
            UpdateExtraPages(snap);

            if (!Gb.Ready)
            {
                if (tickCount % 5 == 0) TryInit(false);
                gCpu.SetValue(0, false);
                gGpu.SetValue(0, false);
                return;
            }
            try
            {
                int cpu = Gb.Get("getCpuTemp");
                int gpu = Gb.Get("getGpuTemp1");
                gCpu.SetValue(cpu, true);
                gGpu.SetValue(gpu, true);
                int rpm1 = Gb.Get("getRpm1"), rpm2 = Gb.Get("getRpm2");
                fan1.SetRpm(rpm1);
                fan2.SetRpm(rpm2);
                HoldFullSpeed(Math.Max(rpm1, rpm2));
                tray.Text = L.AppName + " - CPU " + cpu + "°C, GPU " + gpu + "°C";
            }
            catch (Exception ex)
            {
                SetStatus(L.T("Read error: ", "Okuma hatası: ") + ex.Message);
            }
        }

        void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend)
            {
                Engine.Suspend();
                RestoreDefault();
            }
            else if (e.Mode == PowerModes.Resume)
                BeginInvoke(new Action(delegate
                {
                    Apply();
                    Engine.Resume();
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
            animation.Stop();
            GpuTuning.Confirm(); // closed on purpose, so it did not freeze
            Engine.Stop();
            RestoreDefault();
            tray.Visible = false;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            base.OnFormClosing(e);
        }

        // A copy in another folder is already running (usually an older version): offer to take over
        static bool ReplaceOtherVersion(Mutex mutex)
        {
            foreach (string name in new[] { "FanKontrol", "A16FanControl" })
                foreach (Process p in Process.GetProcessesByName(name))
                    try
                    {
                        string path = p.MainModule.FileName;
                        if (p.Id == Process.GetCurrentProcess().Id) continue;
                        // the same program is already open and up to date
                        if (path.Equals(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) && p.StartTime > System.IO.File.GetLastWriteTime(path)) return false;
                        if (MessageBox.Show(L.T("Another version is running:\n", "Başka bir sürüm çalışıyor:\n") + path + L.T("\n\nClose it and open this one?", "\n\nOnu kapatıp bunu açayım mı?"),
                            L.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
                        p.Kill();
                        p.WaitForExit(3000);
                    }
                    catch { }
            try { return mutex.WaitOne(3000); }
            catch (AbandonedMutexException) { return true; } // the closed copy still owned it; now it is ours
        }

        [STAThread]
        static void Main(string[] args)
        {
            bool created;
            var mutex = new Mutex(true, "FanKontrol_GigabyteA16", out created);
            if (!created && !ReplaceOtherVersion(mutex)) return;
            using (mutex)
            {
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
                // /cpu and /gpu start with that game profile
                bool toCpu = ModelCheck.IsTested && Array.Exists(args, a => a.Equals("/cpu", StringComparison.OrdinalIgnoreCase));
                if (toCpu || Array.Exists(args, a => a.Equals("/gpu", StringComparison.OrdinalIgnoreCase)))
                {
                    var c = CpuConfig.Load();
                    if (c.Manage) Settings.Set(Engine.DirtyKey, 1); // a closed copy may have left its limits behind
                    ConfigureProfile(c, toCpu);
                    c.Save();
                }
                Application.Run(new MainForm(tray));
            }
        }
    }
}
