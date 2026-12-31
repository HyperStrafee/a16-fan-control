// Processor, graphics card and system pages of the main window.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace FanKontrol
{
    partial class MainForm
    {
        const int PageCount = 5;

        // Presets: PL1, PL1 while the graphics card is busy, PL2
        static readonly int[][] CpuPresets = { new[] { 35, 30, 60 }, new[] { 50, 45, 70 }, new[] { 70, 45, 82 }, new[] { 82, 60, 82 } };

        readonly Page[] pages = new Page[PageCount];
        readonly NavBar nav = new NavBar(
            new[] { L.T("Home", "Ana sayfa"), L.T("Processor", "İşlemci"), L.T("Graphics", "Ekran kartı"), L.T("Keyboard", "Klavye"), L.T("System", "Sistem") },
            new[] { Glyph.Home, Glyph.Chip, Glyph.Screen, Glyph.Keyboard, Glyph.Settings });

        // processor page
        readonly Card cpuLive = new Card(L.T("Live", "Canlı durum"));
        readonly TrendChart tPower = new TrendChart(L.T("Power", "Güç"), "W", 120), tClock = new TrendChart(L.T("Clock", "Hız"), "MHz", 5000), tTemp = new TrendChart(L.T("Temperature", "Sıcaklık"), "°", 105);
        readonly Toggle cpuManage = new Toggle(L.T("Let this program manage the limits", "Sınırları bu program yönetsin")) { BackColor = Theme.Surface, LabelLeft = true };
        readonly Segmented cpuPreset = new Segmented(L.T("Cool", "Serin"), L.T("Balanced", "Dengeli"), L.T("Fast", "Hızlı"), L.T("Maximum", "Maksimum"));
        readonly FlatSlider cpuPl1 = Watts(L.T("Sustained power (PL1)", "Sürekli güç (PL1)"), 15, 90);
        readonly FlatSlider cpuPl1Gpu = Watts(L.T("Sustained power in games (PL1)", "Oyunda sürekli güç (PL1)"), 15, 90);
        readonly FlatSlider cpuPl2 = Watts(L.T("Short boost power (PL2)", "Kısa süreli güç (PL2)"), 15, 115);
        readonly FlatSlider cpuTau = new FlatSlider { Label = L.T("Boost duration", "Kısa süreli gücün süresi"), Minimum = 1, Maximum = 128, Format = v => v + L.T(" s", " sn") };
        readonly FlatSlider cpuTempLimit = new FlatSlider { Label = L.T("Hardware brake starts at", "Donanım freni başlangıcı"), Minimum = 75, Maximum = 100, Format = v => v + "°" };
        readonly Toggle cpuSmart = new Toggle(L.T("Ignore spikes, slow down gently", "Ani sıçramaları yok say, yumuşak kıs")) { BackColor = Theme.Surface, LabelLeft = true };
        readonly FlatSlider cpuTarget = new FlatSlider { Label = L.T("Target average temperature", "Hedef ortalama sıcaklık"), Minimum = 65, Maximum = 97, Format = v => v + "°" };
        readonly FlatSlider cpuFilter = new FlatSlider { Label = L.T("Ignore spikes shorter than about", "Yok sayılacak sıçrama süresi"), Minimum = 1, Maximum = 30, Format = v => v + L.T(" s", " sn") };
        readonly Toggle cpuGuard = new Toggle(L.T("Remove the 25 W limit in games", "Oyunda 25 W frenini kaldır")) { BackColor = Theme.Surface, LabelLeft = true };
        readonly Note cpuGuardNote = new Note("");

        // graphics page
        readonly Card gpuLive = new Card(L.T("Live", "Canlı durum"));
        readonly TrendChart tGpuPower = new TrendChart(L.T("Power", "Güç"), "W", 120), tGpuClock = new TrendChart(L.T("Clock", "Hız"), "MHz", 3200), tGpuTemp = new TrendChart(L.T("Temperature", "Sıcaklık"), "°", 105);
        readonly FlatSlider gpuCore = Offset(L.T("Core clock offset", "Çekirdek hızı farkı"), -300, 300);
        readonly FlatSlider gpuMem = Offset(L.T("Memory clock offset", "Bellek hızı farkı"), -500, 1500);
        readonly FlatSlider gpuMax = new FlatSlider { Label = L.T("Highest core clock", "En yüksek çekirdek hızı"), Minimum = 60, Maximum = 155, Format = v => v >= 155 ? L.T("no limit", "sınırsız") : v * 20 + " MHz" };
        readonly FlatSlider gpuKeep = new FlatSlider { Label = L.T("Keep the card below (25 W limit removed)", "Kartı şunun altında tut (25 W freni kalkıkken)"), Minimum = 65, Maximum = 80, Format = v => v + "°" };
        readonly PushButton gpuApply = new PushButton(L.T("Apply", "Uygula"), true), gpuReset = new PushButton(L.T("Back to stock", "Fabrika ayarı"), false);
        readonly Toggle gpuBoot = new Toggle(L.T("Apply at every start", "Her açılışta uygula")) { BackColor = Theme.Surface, LabelLeft = true };
        readonly InfoRows gpuInfo = new InfoRows();

        // system page
        readonly FlatSlider sysEpp = new FlatSlider { Label = L.T("Power saving preference", "Tasarruf eğilimi"), Format = v => v == 0 ? L.T("full speed", "tam hız") : v + "%" };
        readonly Segmented sysBoost = new Segmented(L.T("Turbo off", "Turbo kapalı"), L.T("Normal", "Normal"), L.T("Aggressive", "Agresif"));
        readonly FlatSlider sysMaxP = Clock(L.T("Highest P-core clock", "P çekirdek en yüksek hız"), 50);
        readonly FlatSlider sysMaxE = Clock(L.T("Highest E-core clock", "E çekirdek en yüksek hız"), 37);
        readonly FlatSlider sysMin = new FlatSlider { Label = L.T("Lowest processor state", "En düşük işlemci hızı") };
        readonly FlatSlider sysPark = new FlatSlider { Label = L.T("Cores kept awake", "Uyanık tutulan çekirdek") };
        readonly FlatSlider sysCharge = new FlatSlider { Label = L.T("Stop charging at", "Şarjı şu seviyede durdur"), Minimum = 60, Maximum = 100, Value = 100 };
        readonly InfoRows sysInfo = new InfoRows();

        readonly CpuConfig cpu = CpuConfig.Load();
        readonly System.Windows.Forms.Timer cpuDelay = new System.Windows.Forms.Timer { Interval = 300 };
        readonly System.Windows.Forms.Timer sysDelay = new System.Windows.Forms.Timer { Interval = 500 };
        Action sysPending;
        bool loading, chargeKnown;

        static FlatSlider Watts(string label, int min, int max)
        {
            return new FlatSlider { Label = label, Minimum = min, Maximum = max, Format = v => v + " W" };
        }

        static FlatSlider Offset(string label, int min, int max)
        {
            return new FlatSlider { Label = label, Minimum = min, Maximum = max, Format = v => (v > 0 ? "+" : "") + v + " MHz" };
        }

        // In steps of 100 MHz; the top position means "no limit"
        static FlatSlider Clock(string label, int top)
        {
            return new FlatSlider { Label = label, Minimum = 10, Maximum = top, Format = v => v >= top ? L.T("no limit", "sınırsız") : (v / 10.0).ToString("0.0") + " GHz" };
        }

        static T Put<T>(Control parent, T c, float x, float y, float w, float h) where T : Control
        {
            c.Bounds = R(x, y, w, h);
            parent.Controls.Add(c);
            return c;
        }

        void ShowPage(int index)
        {
            for (int i = 0; i < PageCount; i++) pages[i].Visible = i == index;
            nav.SelectedIndex = index;
        }

        void BuildExtraPages()
        {
            nav.SelectedChanged += delegate { ShowPage(nav.SelectedIndex); };
            BuildCpuPage(pages[1]);
            BuildGpuPage(pages[2]);
            BuildSystemPage(pages[4]);
            ShowPage(0);
        }

        static void PutCharts(Card card, TrendChart a, TrendChart b, TrendChart c)
        {
            Put(card, a, 18, 38, 232, 112);
            Put(card, b, 274, 38, 232, 112);
            Put(card, c, 530, 38, 232, 112);
        }

        // ---------- processor ----------

        void BuildCpuPage(Page page)
        {
            Put(page, cpuLive, 20, 0, 780, 160);
            PutCharts(cpuLive, tPower, tClock, tTemp);

            var limits = Put(page, new Card(L.T("Power limits", "Güç sınırları")), 20, 172, 382, 318);
            Put(limits, cpuManage, 18, 40, 346, 28);
            Put(limits, cpuPreset, 16, 78, 350, 34);
            Put(limits, cpuPl1, 16, 122, 350, 44);
            Put(limits, cpuPl1Gpu, 16, 169, 350, 44);
            Put(limits, cpuPl2, 16, 216, 350, 44);
            Put(limits, cpuTau, 16, 263, 350, 44);

            var temp = Put(page, new Card(L.T("Temperature brake", "Sıcaklık freni")), 418, 172, 382, 206);
            Put(temp, cpuTempLimit, 16, 34, 350, 44);
            Put(temp, cpuSmart, 18, 84, 346, 28);
            Put(temp, cpuTarget, 16, 112, 350, 44);
            Put(temp, cpuFilter, 16, 156, 350, 44);

            var guard = Put(page, new Card(L.T("25 W limit", "25 W freni")), 418, 390, 382, 100);
            Put(guard, cpuGuard, 18, 34, 346, 26);
            Put(guard, cpuGuardNote, 18, 62, 346, 34);

            cpuDelay.Tick += delegate { cpuDelay.Stop(); cpu.Save(); Engine.SetConfig(cpu); };

            cpuManage.CheckedChanged += delegate
            {
                cpu.Manage = cpuManage.Checked && ModelCheck.ConfirmProcessorProfile();
                CpuChanged();
            };
            cpuPreset.SelectedChanged += delegate
            {
                if (!ModelCheck.ConfirmProcessorProfile()) { CpuToControls(); return; }
                int[] p = CpuPresets[cpuPreset.SelectedIndex];
                cpu.Pl1 = p[0]; cpu.Pl1Gpu = p[1]; cpu.Pl2 = p[2];
                cpu.Manage = true;
                CpuChanged();
            };
            // PL1 may not be above PL2: the slider that was not touched gives way
            cpuPl1.ValueChanged += delegate { cpu.Pl1 = cpuPl1.Value; cpu.Pl2 = Math.Max(cpu.Pl2, cpu.Pl1); CpuChanged(); };
            cpuPl1Gpu.ValueChanged += delegate { cpu.Pl1Gpu = cpuPl1Gpu.Value; cpu.Pl2 = Math.Max(cpu.Pl2, cpu.Pl1Gpu); CpuChanged(); };
            cpuPl2.ValueChanged += delegate { cpu.Pl2 = cpuPl2.Value; cpu.Pl1 = Math.Min(cpu.Pl1, cpu.Pl2); cpu.Pl1Gpu = Math.Min(cpu.Pl1Gpu, cpu.Pl2); CpuChanged(); };
            cpuTau.ValueChanged += delegate { cpu.Tau = cpuTau.Value; CpuChanged(); };
            cpuTempLimit.ValueChanged += delegate { cpu.TempLimit = cpuTempLimit.Value; CpuChanged(); };
            cpuSmart.CheckedChanged += delegate { cpu.Smart = cpuSmart.Checked; CpuChanged(); };
            cpuTarget.ValueChanged += delegate { cpu.Target = cpuTarget.Value; CpuChanged(); };
            cpuFilter.ValueChanged += delegate { cpu.Filter = cpuFilter.Value; CpuChanged(); };
            cpuGuard.CheckedChanged += delegate
            {
                if (cpuGuard.Checked && !ModelCheck.ConfirmProcessorProfile())
                {
                    cpuGuard.Checked = false;
                    return;
                }
                cpu.Guard = cpuGuard.Checked;
                if (cpu.Guard) cpu.Manage = true;
                VendorGuard.SetAutoStart(!cpu.Guard);
                CpuChanged();
            };
            CpuToControls();
        }

        void CpuChanged()
        {
            CpuToControls();
            cpuDelay.Stop();
            cpuDelay.Start();
        }

        void CpuToControls()
        {
            cpuManage.Checked = cpu.Manage;
            cpuPl1.Value = cpu.Pl1;
            cpuPl1Gpu.Value = cpu.Pl1Gpu;
            cpuPl2.Value = cpu.Pl2;
            cpuTau.Value = cpu.Tau;
            cpuTempLimit.Value = cpu.TempLimit;
            cpuSmart.Checked = cpu.Smart;
            cpuTarget.Value = cpu.Target;
            cpuFilter.Value = cpu.Filter;
            cpuGuard.Checked = cpu.Guard;
            profileCpu.Selected = cpu.Guard;
            profileGpu.Selected = !cpu.Guard;
            cpuPreset.SelectedIndex = Array.FindIndex(CpuPresets, p => p[0] == cpu.Pl1 && p[1] == cpu.Pl1Gpu && p[2] == cpu.Pl2);

            bool on = Cpu.Ready;
            cpuManage.Enabled = cpuPreset.Enabled = cpuGuard.Enabled = on;
            cpuPl1.Enabled = cpuPl1Gpu.Enabled = cpuPl2.Enabled = cpuTau.Enabled = cpuTempLimit.Enabled = cpuSmart.Enabled = on && cpu.Manage;
            cpuPl1Gpu.Enabled = cpuPl1Gpu.Enabled && !cpu.Guard; // decided by what the card leaves over
            gpuKeep.Enabled = cpu.Guard && cpu.Manage;
            gpuKeep.Value = cpu.GpuTarget;
            cpuTarget.Enabled = cpuFilter.Enabled = on && cpu.Manage && cpu.Smart;
        }

        // ---------- graphics card ----------

        void BuildGpuPage(Page page)
        {
            Put(page, gpuLive, 20, 0, 780, 160);
            PutCharts(gpuLive, tGpuPower, tGpuClock, tGpuTemp);

            var oc = Put(page, new Card(L.T("Clocks", "Hız ayarları")), 20, 172, 382, 318);
            Put(oc, gpuCore, 16, 40, 350, 44);
            Put(oc, gpuMem, 16, 84, 350, 44);
            Put(oc, gpuMax, 16, 128, 350, 44);
            Put(oc, gpuKeep, 16, 172, 350, 44);
            Put(oc, gpuBoot, 18, 226, 346, 28);
            gpuKeep.ValueChanged += delegate { cpu.GpuTarget = gpuKeep.Value; CpuChanged(); };
            Put(oc, gpuApply, 16, 262, 169, 38);
            Put(oc, gpuReset, 197, 262, 169, 38);

            var info = Put(page, new Card(L.T("Details", "Ayrıntılar")), 418, 172, 382, 318);
            Put(info, gpuInfo, 18, 40, 346, 172);
            Put(info, new Note(L.T(
                "Raise the core in steps of 25 MHz and test each step in a game. If the screen freezes, restart: values that were not stable for 1 minute are removed. The power limit of the card is set by the BIOS and cannot be raised.",
                "Çekirdeği 25 MHz'lik adımlarla artır, her adımı oyunda dene. Ekran donarsa yeniden başlat: 1 dakika sorunsuz çalışmayan ayar kendiliğinden kaldırılır. Kartın güç sınırını BIOS belirliyor, yükseltilemiyor.")), 18, 226, 346, 84);

            gpuCore.Value = GpuTuning.Core;
            gpuMem.Value = GpuTuning.Mem;
            gpuMax.Value = GpuTuning.MaxClock == 0 ? gpuMax.Maximum : GpuTuning.MaxClock / 20;
            gpuBoot.Checked = Settings.GetInt("gpu.boot", 0) == 1;
            gpuBoot.CheckedChanged += delegate { Settings.Set("gpu.boot", gpuBoot.Checked ? 1 : 0); };
            gpuApply.Click += delegate { ApplyGpu(); };
            gpuReset.Click += delegate
            {
                gpuCore.Value = 0;
                gpuMem.Value = 0;
                gpuMax.Value = gpuMax.Maximum;
                ApplyGpu();
            };
        }

        void ApplyGpu()
        {
            try
            {
                GpuTuning.Apply(gpuCore.Value, gpuMem.Value, gpuMax.Value == gpuMax.Maximum ? 0 : gpuMax.Value * 20);
                SetStatus(L.T("Graphics card settings applied.", "Ekran kartı ayarları uygulandı."));
            }
            catch (Exception ex) { SetStatus(L.T("Could not apply: ", "Uygulanamadı: ") + ex.Message); }
        }

        // ---------- system ----------

        void BuildSystemPage(Page page)
        {
            var win = Put(page, new Card(L.T("Windows processor behaviour (plugged in)", "Windows işlemci davranışı (şarjda)")), 20, 0, 382, 372);
            Put(win, sysBoost, 16, 42, 350, 34);
            Put(win, sysEpp, 16, 84, 350, 44);
            Put(win, sysMaxP, 16, 132, 350, 44);
            Put(win, sysMaxE, 16, 180, 350, 44);
            Put(win, sysMin, 16, 228, 350, 44);
            Put(win, sysPark, 16, 276, 350, 44);
            var reset = Put(win, new PushButton(L.T("Performance values", "Performans değerleri"), false), 16, 328, 350, 32);

            var battery = Put(page, new Card(L.T("Battery", "Pil")), 418, 0, 382, 132);
            Put(battery, sysCharge, 16, 34, 350, 44);
            Put(battery, new Note(L.T("If the laptop is always plugged in, 80% makes the battery last longer.", "Laptop hep prizdeyse %80 pilin ömrünü uzatır.")), 18, 90, 346, 34);

            var info = Put(page, new Card(L.T("Hardware", "Donanım")), 418, 144, 382, 256);
            Put(info, sysInfo, 18, 38, 346, 208);

            sysDelay.Tick += delegate
            {
                sysDelay.Stop();
                Action a = sysPending;
                sysPending = null;
                if (a == null) return;
                try { a(); SetStatus(L.T("Applied.", "Uygulandı.")); }
                catch (Exception ex) { SetStatus(L.T("Could not apply: ", "Uygulanamadı: ") + ex.Message); }
            };
            sysBoost.SelectedChanged += delegate { Later(() => PowerPlan.Set(sysBoost.SelectedIndex, PowerPlan.Boost)); };
            sysEpp.ValueChanged += delegate { Later(() => PowerPlan.Set(sysEpp.Value, PowerPlan.Epp, PowerPlan.EppP)); };
            sysMaxP.ValueChanged += delegate { Later(() => PowerPlan.Set(Mhz(sysMaxP), PowerPlan.MaxFreqP)); };
            sysMaxE.ValueChanged += delegate { Later(() => PowerPlan.Set(Mhz(sysMaxE), PowerPlan.MaxFreqE)); };
            sysMin.ValueChanged += delegate { Later(() => PowerPlan.Set(sysMin.Value, PowerPlan.MinState)); };
            sysPark.ValueChanged += delegate { Later(() => PowerPlan.Set(sysPark.Value, PowerPlan.Parking)); };
            sysCharge.ValueChanged += delegate { Later(() => Gb.ChargeLimit = sysCharge.Value); };
            reset.Click += delegate
            {
                Later(delegate
                {
                    PowerPlan.Set(2, PowerPlan.Boost);
                    PowerPlan.Set(0, PowerPlan.Epp, PowerPlan.EppP, PowerPlan.MaxFreqP, PowerPlan.MaxFreqE);
                    PowerPlan.Set(100, PowerPlan.MinState, PowerPlan.Parking);
                    LoadSystem();
                });
            };
            LoadSystem();
        }

        static int Mhz(FlatSlider s) { return s.Value >= s.Maximum ? 0 : s.Value * 100; }

        // Waits until the slider rests; a different control that is still waiting is applied first
        void Later(Action a)
        {
            if (loading) return;
            if (sysPending != null && sysPending.Method != a.Method)
                try { sysPending(); } catch { }
            sysPending = a;
            sysDelay.Stop();
            sysDelay.Start();
        }

        void LoadSystem()
        {
            loading = true;
            try
            {
                int boost = PowerPlan.Get(PowerPlan.Boost);
                sysBoost.SelectedIndex = boost == 0 ? 0 : boost == 1 ? 1 : 2;
                sysEpp.Value = PowerPlan.Get(PowerPlan.EppP);
                FromMhz(sysMaxP, PowerPlan.Get(PowerPlan.MaxFreqP));
                FromMhz(sysMaxE, PowerPlan.Get(PowerPlan.MaxFreqE));
                sysMin.Value = PowerPlan.Get(PowerPlan.MinState);
                sysPark.Value = PowerPlan.Get(PowerPlan.Parking);
            }
            catch (Exception ex) { SetStatus(L.T("Power plan could not be read: ", "Güç planı okunamadı: ") + ex.Message); }
            finally { loading = false; }
        }

        static void FromMhz(FlatSlider s, int mhz) { s.Value = mhz == 0 ? s.Maximum : mhz / 100; }

        void LoadCharge()
        {
            if (chargeKnown || !Gb.Ready) return;
            try
            {
                sysCharge.Value = Gb.ChargeLimit;
                chargeKnown = true;
            }
            catch { }
            sysCharge.Enabled = chargeKnown;
        }

        // ---------- once a second ----------

        void UpdateExtraPages(Snapshot s)
        {
            GpuTuning.Tick();
            LoadCharge();
            if (s.Cpu)
            {
                tPower.Add((float)s.CpuPower, (float)s.EffectivePl1);
                tClock.Add((float)s.CpuClock, 0);
                tTemp.Add(s.CpuTemp, s.TempLimit);
                string note = s.CpuLimiter;
                if (s.SmartCap > 0) note = L.T("Gentle control: ", "Yumuşak kısma: ") + s.SmartCap.ToString("0") + " W";
                if (s.ThermalPercent > 0) note += "  ·  " + L.T("heat brake " + s.ThermalPercent + "% of last minute", "son 1 dk'nın %" + s.ThermalPercent + "'i ısı freninde");
                cpuLive.Note = note;
            }
            else cpuLive.Note = PawnModule.Installed ? s.Error : L.T("Install PawnIO (pawnio.eu) to use this page", "Bu sayfa için PawnIO kur (pawnio.eu)");

            string guard = VendorGuard.Describe();
            if (cpuGuardNote.Text != guard) cpuGuardNote.Text = guard;

            if (s.Gpu)
            {
                tGpuPower.Add((float)s.GpuPower, (float)s.GpuLimit);
                tGpuClock.Add(s.GpuClock, 0);
                tGpuTemp.Add(s.GpuTemp, 87);
                gpuLive.Note = s.GpuCap > 0 ? L.T("Kept cool: at most ", "Serin tutuluyor: en çok ") + s.GpuCap + " MHz" : s.GpuLimiter;
                gpuInfo.Set(
                    L.T("Card", "Kart"), Nv.Name.Replace("NVIDIA GeForce ", ""),
                    L.T("Power limit now", "Şu anki güç sınırı"), s.GpuLimit.ToString("0") + " W",
                    L.T("Held back by", "Hızı sınırlayan"), s.GpuLimiter,
                    L.T("Memory clock", "Bellek hızı"), s.GpuMemClock + " MHz",
                    L.T("Applied offsets", "Uygulanan fark"), GpuTuning.Core.ToString("+0;-0;0") + " / " + GpuTuning.Mem.ToString("+0;-0;0") + " MHz",
                    L.T("Seen as", "Durum"), s.GpuBusy ? L.T("working (game limits)", "çalışıyor (oyun sınırları)") : L.T("idle", "boşta"));
            }
            else gpuLive.Note = Nv.Ready ? L.T("Left asleep on battery", "Pilde uyandırılmıyor") : L.T("NVIDIA driver needed", "NVIDIA sürücüsü gerekli");
            gpuApply.Enabled = gpuReset.Enabled = Nv.Ready;

            sysInfo.Set(
                L.T("PawnIO driver", "PawnIO sürücüsü"), s.Cpu ? L.T("working", "çalışıyor") : L.T("not available", "yok"),
                L.T("Limits in the processor", "İşlemcideki sınır"), s.Cpu ? s.Limits.Pl1.ToString("0") + " / " + s.Limits.Pl2.ToString("0") + " W" : "–",
                L.T("Limits in the chipset copy", "Yonga setindeki kopya"), s.Mmio.HasValue ? s.Mmio.Value.Pl1.ToString("0") + " / " + s.Mmio.Value.Pl2.ToString("0") + " W" : "–",
                L.T("Heat brake", "Isı freni"), s.Cpu ? s.TempLimit + "°" : "–",
                L.T("Case sensor (limit at 63°)", "Kasa algılayıcısı (63'te fren)"), s.CaseTemp > 0 ? s.CaseTemp + "°" + (s.FansBoosted ? L.T(" · fans 100%", " · fanlar %100") : "") : "–",
                "Gigabyte Control Center", VendorGuard.CenterRunning ? L.T("running", "çalışıyor") : L.T("closed", "kapalı"),
                L.T("Power source", "Güç kaynağı"), s.OnBattery ? L.T("battery", "pil") : L.T("charger", "adaptör"));
        }
    }
}
