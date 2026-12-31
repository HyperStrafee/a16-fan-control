// Background loop: reads the sensors once a second and keeps the chosen processor limits in place.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace FanKontrol
{
    class CpuConfig
    {
        public bool Manage;            // write the power limits
        public int Pl1 = 70;           // sustained watts, graphics card idle
        public int Pl1Gpu = 45;        // sustained watts while the graphics card is working
        public int Pl2 = 82;           // short boost watts
        public int Tau = 56;           // seconds
        public int TempLimit = 95;     // hardware throttle point, Gigabyte ships 95
        public bool Smart;             // lower the limits gently on the average temperature
        public int Target = 88;
        public int Filter = 10;        // seconds of averaging; shorter spikes are ignored
        public bool Guard;             // remove the 25 W limit in games (see Engine.FreeProcessor)
        public int GpuTarget = 77;     // degrees; upper limit for the graphics card

        public CpuConfig Clone() { return (CpuConfig)MemberwiseClone(); }

        public static CpuConfig Load()
        {
            var d = new CpuConfig();
            return new CpuConfig
            {
                Manage = Settings.GetInt("cpu.manage", 0) == 1,
                Pl1 = Clamp(Settings.GetInt("cpu.pl1", d.Pl1), 15, 90),
                Pl1Gpu = Clamp(Settings.GetInt("cpu.pl1gpu", d.Pl1Gpu), 15, 90),
                Pl2 = Clamp(Settings.GetInt("cpu.pl2", d.Pl2), 15, 115),
                Tau = Clamp(Settings.GetInt("cpu.tau", d.Tau), 1, 128),
                TempLimit = Clamp(Settings.GetInt("cpu.templimit", d.TempLimit), 75, 100),
                Smart = Settings.GetInt("cpu.smart", 0) == 1,
                Target = Clamp(Settings.GetInt("cpu.target", d.Target), 65, 97),
                Filter = Clamp(Settings.GetInt("cpu.filter", d.Filter), 1, 30),
                Guard = Settings.GetInt("cpu.guard", 0) == 1,
                GpuTarget = Clamp(Settings.GetInt("gpu.target", d.GpuTarget), 65, 80)
            };
        }

        public void Save()
        {
            Settings.Set("cpu.manage", Manage ? 1 : 0);
            Settings.Set("cpu.pl1", Pl1);
            Settings.Set("cpu.pl1gpu", Pl1Gpu);
            Settings.Set("cpu.pl2", Pl2);
            Settings.Set("cpu.tau", Tau);
            Settings.Set("cpu.templimit", TempLimit);
            Settings.Set("cpu.smart", Smart ? 1 : 0);
            Settings.Set("cpu.target", Target);
            Settings.Set("cpu.filter", Filter);
            Settings.Set("cpu.guard", Guard ? 1 : 0);
            Settings.Set("gpu.target", GpuTarget);
        }

        static int Clamp(int v, int min, int max) { return Math.Max(min, Math.Min(max, v)); }
    }

    // One reading; never changed after it is published
    class Snapshot
    {
        public bool Cpu, Gpu, OnBattery, GpuBusy;
        public double CpuPower, CpuClock, CpuTempAvg, CpuLoad; // load in percent
        public int CpuTemp;
        public uint CpuReasons;
        public PowerLimit Limits;
        public PowerLimit? Mmio;
        public int TempLimit;
        public double SmartCap;    // watts, 0 = not limiting
        public double GpuPower, GpuLimit;
        public bool BoostOff;      // Dynamic Boost is switched off
        public int CaseTemp;       // slow sensor of the embedded controller, 0 = unknown
        public bool FansBoosted;
        public int GpuCap;         // MHz set by the temperature control, 0 = none
        public int GpuClock, GpuMemClock, GpuTemp;
        public ulong GpuReasons;
        public int ThermalPercent; // share of the last 60 seconds spent in thermal throttling
        public string Error = "";

        // The lower of the two registers is the one that counts
        public double EffectivePl1 { get { return Mmio.HasValue ? Math.Min(Limits.Pl1, Mmio.Value.Pl1) : Limits.Pl1; } }
        public double EffectivePl2 { get { return Mmio.HasValue ? Math.Min(Limits.Pl2, Mmio.Value.Pl2) : Limits.Pl2; } }

        // Under full load the processor should reach one of the visible limits. If it stays far below them
        // without heat, a third limit is active that software cannot read. Measured on the A16 CVH:
        // 24 W / 2.0 GHz while the graphics card works, although both registers allow 45 W or more.
        public bool HiddenLimit
        {
            get
            {
                if (!Cpu || OnBattery || (CpuReasons & 3) != 0 || CpuPower <= 5) return false;
                // "Power limited" although the visible limits are far away: also seen at the partial load of a game
                if ((CpuReasons & 0xC00) != 0 && CpuLoad > 20 && CpuPower < 31 && EffectivePl1 >= 45) return true;
                return CpuLoad > 75 && CpuPower < EffectivePl1 * 0.75;
            }
        }

        public string CpuLimiter
        {
            get
            {
                if (!Cpu) return "–";
                if ((CpuReasons & 1) != 0) return L.T("External brake (PROCHOT)", "Dış fren (PROCHOT)");
                if ((CpuReasons & 2) != 0) return L.T("Temperature limit " + TempLimit + "°", "Sıcaklık sınırı " + TempLimit + "°");
                if (HiddenLimit) return L.T("Hidden firmware limit, about ", "Gizli donanım sınırı, yaklaşık ") + CpuPower.ToString("0") + " W";
                if ((CpuReasons & 0x800) != 0) return L.T("Short boost limit ", "Kısa süreli sınır ") + EffectivePl2.ToString("0") + " W (PL2)";
                // The hardware does not flag PL1 on this model, so it is derived from the measured power
                if (CpuPower > EffectivePl1 * 0.92) return L.T("Sustained limit ", "Sürekli sınır ") + EffectivePl1.ToString("0") + " W (PL1)";
                return L.T("Not limited", "Sınırlama yok");
            }
        }

        public string GpuLimiter
        {
            get
            {
                if (!Gpu) return "–";
                if ((GpuReasons & 0x8) != 0 || (GpuReasons & 0x40) != 0) return L.T("Overheating brake", "Aşırı ısınma freni");
                if ((GpuReasons & 0x20) != 0) return L.T("Temperature limit", "Sıcaklık sınırı");
                if ((GpuReasons & 0x4) != 0) return L.T("Power limit", "Güç sınırı");
                if ((GpuReasons & 0x1) != 0) return L.T("Idle", "Boşta");
                return L.T("Not limited", "Sınırlama yok");
            }
        }
    }

    static class Engine
    {
        // Factory limits: measured on the CVH, read at the first start on other models
        static double stockPl1 = 70, stockPl2 = 82, stockTau = 56;
        public static int ProcessorWatts { get { return (int)Math.Min(82, Math.Round(stockPl2)); } }
        const int BatteryPl1 = 30, BatteryPl2 = 45;
        // The embedded controller cuts the processor to about 25 W after both chips together have averaged roughly
        // 100 W for 10 to 30 seconds. Measured on the CVH: every run above that was cut, at 60 as well as at 84
        // degrees; runs that settled at 90 W or less never were. The exact rule inside the controller is not known.
        const double SharedBudget = 88, SmallestBudget = 78;
        // The processor limit never goes below this; whatever is too much is taken from the graphics card
        const double ProcessorFloor = 55, LightGpu = 25;
        // A second, milder cut comes even with a lightly used card: when the slow case sensor reached 63 degrees the
        // controller allowed 55 W and 40 seconds later only 45 W. So the power is trimmed before that point.
        const int CaseGoal = 62;
        // Once the cut is active it stays until the graphics card draws clearly less (22 W was enough, 50 W was not)
        const int BrakeSeconds = 2, ReleaseSeconds = 3, ReleaseClock = 1200, ReleasePause = 8, ClockAfterRelease = 1500;
        const int GpuCapFloor = 1200;
        const double SmartFloor = 25; // the gentle control never goes below this (ProcessorFloor in the processor profile)

        static volatile CpuConfig config = new CpuConfig();
        static volatile Snapshot last = new Snapshot();
        static volatile bool running, suspended;
        static Thread worker;
        static readonly object sync = new object();
        static readonly Queue<bool> thermal = new Queue<bool>();
        static double average, averagePower, smartCap, gpuAverage;
        static int busyCount, idleCount, stockOffset = 5;
        static bool gpuBusy, limitsTouched, offsetTouched, boostTouched, boostOff;
        static int ticks, gpuCap, caseTemp, braked, releasing, sinceRelease = ReleasePause;
        public static int Releases; // how often the cut had to be ended
        static double budget = SharedBudget;
        static volatile bool wantFans, recheckBoost;

        public static volatile bool WindowVisible = true;
        public static Snapshot Last { get { return last; } }
        public static CpuConfig Config { get { return config; } }

        // The window applies the fan mode, because it also knows which mode the user has chosen
        public static bool WantFullFans { get { return wantFans; } }
        // Applying a fan mode switches Dynamic Boost on again
        public static void FanModeApplied() { recheckBoost = true; }

        // Set while our limits may be in the processor; still set at the next start if the program was killed
        public const string DirtyKey = "engine.dirty";

        public static void SetConfig(CpuConfig c)
        {
            if (c.Manage && Settings.GetInt(DirtyKey, 0) == 0) Settings.Set(DirtyKey, 1);
            config = c.Clone();
        }

        public static void Start(CpuConfig c)
        {
            config = c.Clone();
            if (Cpu.Init())
            {
                // Remember the factory value the first time, so a crash cannot turn our value into "factory"
                if (!Settings.Has("cpu.stock.offset")) Settings.Set("cpu.stock.offset", Cpu.TccOffset);
                stockOffset = Settings.GetInt("cpu.stock.offset", 5);
                if (!ModelCheck.IsTested)
                {
                    PowerLimit now = Cpu.Limits;
                    if (!Settings.Has("cpu.stock.pl1"))
                    {
                        Settings.Set("cpu.stock.pl1", (int)Math.Round(now.Pl1));
                        Settings.Set("cpu.stock.pl2", (int)Math.Round(now.Pl2));
                        Settings.Set("cpu.stock.tau", (int)Math.Round(now.Tau));
                    }
                    stockPl1 = Settings.GetInt("cpu.stock.pl1", 45);
                    stockPl2 = Settings.GetInt("cpu.stock.pl2", 60);
                    stockTau = Math.Max(1, Settings.GetInt("cpu.stock.tau", 28));
                }
            }
            if (Nv.Init() && Settings.GetInt(DirtyKey, 0) == 1) try { Nv.SetMaxClock(GpuTuning.MaxClock); } catch { }
            if (Cpu.Ready && Settings.GetInt(DirtyKey, 0) == 1) limitsTouched = offsetTouched = true; // the first round puts them back if they are not wanted
            SetConfig(c);
            running = true;
            worker = new Thread(Loop) { IsBackground = true, Name = "Engine" };
            worker.Start();
        }

        // Hands the processor back with Gigabyte's own values
        public static void Stop()
        {
            running = false;
            if (worker != null) worker.Join(3000);
            Restore();
            Settings.Set(DirtyKey, 0);
        }

        public static void Suspend() { suspended = true; Restore(); }
        public static void Resume() { average = 0; smartCap = 0; suspended = false; }

        static void Restore()
        {
            if (!Cpu.Ready) return;
            lock (sync)
            {
                try
                {
                    if (limitsTouched) Cpu.Limits = Cpu.Limits.With(stockPl1, stockPl2, stockTau);
                    if (offsetTouched) Cpu.TccOffset = stockOffset;
                    limitsTouched = offsetTouched = false;
                }
                catch { }
                ReleaseProcessor();
            }
        }

        static void Loop()
        {
            while (running)
            {
                var sw = Stopwatch.StartNew();
                if (!suspended)
                {
                    lock (sync)
                    {
                        try { Tick(); }
                        catch (Exception ex) { last = new Snapshot { Error = ex.Message }; }
                    }
                }
                while (running && sw.ElapsedMilliseconds < 1000) Thread.Sleep(50);
            }
        }

        static void Tick()
        {
            if (!running || suspended) return;
            CpuConfig c = config;
            var s = new Snapshot
            {
                Cpu = Cpu.Ready,
                Error = Cpu.Error,
                OnBattery = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline
            };

            // Reading the graphics card keeps it awake, so on battery it is left alone while the window is hidden
            if (Nv.Ready && (!s.OnBattery || WindowVisible))
            {
                s.Gpu = true;
                s.GpuPower = Nv.Power;
                s.GpuLimit = Nv.PowerLimit;
                s.GpuClock = Nv.Clock(Nv.Graphics);
                s.GpuMemClock = Nv.Clock(Nv.Memory);
                s.GpuTemp = Nv.Temp;
                s.GpuReasons = Nv.Reasons;
            }
            // Busy after 3 seconds over 25 W, idle again after 10 seconds under 15 W
            busyCount = s.GpuPower > 25 ? busyCount + 1 : 0;
            idleCount = s.GpuPower < 15 ? idleCount + 1 : 0;
            if (busyCount >= 3) gpuBusy = true;
            if (idleCount >= 10) gpuBusy = false;
            s.GpuBusy = gpuBusy;

            if (s.Cpu)
            {
                s.CpuPower = Cpu.PackagePower();
                s.CpuClock = Cpu.EffectiveClock();
                s.CpuTemp = Cpu.PackageTemp();
                s.CpuLoad = Cpu.Load();
                s.CpuReasons = Cpu.Reasons();
                thermal.Enqueue((s.CpuReasons & 3) != 0);
                while (thermal.Count > 60) thermal.Dequeue();
                int hot = 0;
                foreach (bool b in thermal) if (b) hot++;
                s.ThermalPercent = hot * 100 / thermal.Count;

                s.Limits = Cpu.Limits;
                s.Mmio = Cpu.MmioLimits;
                FreeProcessor(c, s);
                Smart(c, s);
                ApplyLimits(c, s);
                ApplyTempLimit(c);

                s.Limits = Cpu.Limits;
                s.Mmio = Cpu.MmioLimits;
                s.TempLimit = Cpu.TjMax - Cpu.TccOffset;
            }
            VendorGuard.Tick(c.Guard, s);
            last = s;
        }

        // Removes the brakes that hold the processor at 25 W while the graphics card works (A16 CVH, FB06):
        // 1. Control Center writes PL1 = 25 W            -> VendorGuard closes it
        // 2. Dynamic Boost gives the watts to the card   -> switched off in the BIOS
        // 3. The embedded controller cuts the processor when both chips draw too much together
        //                                                -> the graphics card gives way, never the processor
        static void FreeProcessor(CpuConfig c, Snapshot s)
        {
            gpuAverage += (s.GpuPower - gpuAverage) / 3;
            if (!c.Guard || !c.Manage || s.OnBattery)
            {
                ReleaseProcessor();
                return;
            }
            if (ticks++ % 3 == 0 || recheckBoost)
            {
                recheckBoost = false;
                boostTouched = true;
                boostOff = DynamicBoost.Set(false);
            }
            wantFans = true;
            s.BoostOff = boostOff;
            if (ticks % 3 == 0)
            {
                int t = EmbeddedController.CaseTemp();
                if (t > 0) caseTemp = t; // otherwise keep the last reading
            }
            s.CaseTemp = caseTemp;
            s.FansBoosted = wantFans;
            if (s.Gpu && !EndBrake(s)) HoldGpu(c.GpuTarget, s);
            s.GpuCap = gpuCap;
        }

        // True while the graphics card is being held back
        static bool EndBrake(Snapshot s)
        {
            sinceRelease++;
            if (releasing > 0)
            {
                if (--releasing > 0) return true;
                // Not straight back to full speed, that would bring the cut back within seconds
                try { Nv.SetMaxClock(ClockAfterRelease); gpuCap = ClockAfterRelease; } catch { }
                sinceRelease = 0;
                budget = Math.Max(SmallestBudget, budget - 5);
                return false;
            }
            braked = s.HiddenLimit && s.CpuPower < 31 ? braked + 1 : 0;
            if (braked < BrakeSeconds || sinceRelease < ReleasePause) return false;
            try { Nv.SetMaxClock(ReleaseClock); } catch { return false; }
            braked = 0;
            releasing = ReleaseSeconds + 1;
            Releases++;
            return true;
        }

        // Degrees or watts the graphics card is over its share, negative = room left
        public static double GpuExcess(double gpuWatts, double cpuWatts, double total)
        {
            // What the processor really uses plus some room to grow, at most its guaranteed part
            double reserved = Math.Max(20, Math.Min(ProcessorFloor, cpuWatts + 6));
            return gpuWatts - (total - reserved);
        }

        static void HoldGpu(int target, Snapshot s)
        {
            int top = GpuTuning.MaxClock > 0 ? GpuTuning.MaxClock : Nv.MaxClock(Nv.Graphics), next = gpuCap;
            double over = Math.Max(s.GpuTemp - target, GpuExcess(gpuAverage, averagePower, WarmBudget(budget, caseTemp)));
            if (over > 0) next = Math.Max(GpuCapFloor, Math.Min(gpuCap > 0 ? gpuCap : top, s.GpuClock) - (int)Math.Ceiling(15 * over));
            else if (gpuCap > 0 && over < -2) next = gpuCap + (int)Math.Min(60, -8 * over);
            if (next >= top) next = 0;
            if (next == gpuCap) return;
            try { Nv.SetMaxClock(next > 0 ? next : GpuTuning.MaxClock); gpuCap = next; } catch { }
        }

        // Watts the processor may use in the processor profile
        public static double ProcessorLimit(double gpuWatts, double total)
        {
            // With a lightly used card (Fortnite) no cut appeared in minutes at the full 82 W
            if (gpuWatts < LightGpu) return ProcessorWatts;
            return Math.Max(ProcessorFloor, Math.Round((total - gpuWatts) / 5) * 5);
        }

        // 82 W while the case is cool, falling to the guaranteed part at 62 degrees
        public static double CaseLimit(int caseDegrees)
        {
            if (caseDegrees == 0) return ProcessorWatts;
            return Math.Max(ProcessorFloor, Math.Min(ProcessorWatts, ProcessorFloor + 5 * (CaseGoal - caseDegrees)));
        }

        // Once the processor is down to its guaranteed part, the graphics card has to give way further
        public static double WarmBudget(double total, int caseDegrees)
        {
            return Math.Max(ProcessorFloor + 17, total - 4 * Math.Max(0, caseDegrees - CaseGoal + 1));
        }

        static void ReleaseProcessor()
        {
            if (releasing > 0) { try { Nv.SetMaxClock(GpuTuning.MaxClock); } catch { } releasing = 0; }
            if (gpuCap > 0) { try { Nv.SetMaxClock(GpuTuning.MaxClock); } catch { } gpuCap = 0; }
            if (boostTouched) DynamicBoost.Set(true);
            boostTouched = boostOff = wantFans = false;
            budget = SharedBudget;
            caseTemp = 0;
        }

        // Average instead of the momentary value: a spike shorter than the filter time changes nothing.
        // Moves 2 W per second at most. The hardware limit still protects the processor underneath.
        static void Smart(CpuConfig c, Snapshot s)
        {
            average = average <= 0 ? s.CpuTemp : average + (s.CpuTemp - average) / Math.Max(1, c.Filter);
            averagePower += (s.CpuPower - averagePower) / 5;
            s.CpuTempAvg = average;
            if (!c.Manage || !c.Smart) { smartCap = 0; return; }
            double top = c.Pl2, floor = c.Guard ? ProcessorFloor : SmartFloor;
            if (smartCap <= 0 || smartCap > top) smartCap = top;
            if (average > c.Target + 1 && averagePower > floor)
                // Start from what is really being used, otherwise the first steps have no effect
                smartCap = Math.Max(floor, Math.Min(smartCap, averagePower + 4) - Math.Min(2, average - c.Target));
            else if (average < c.Target - 1) smartCap = Math.Min(top, smartCap + 1);
            s.SmartCap = smartCap < top ? smartCap : 0;
        }

        static void ApplyLimits(CpuConfig c, Snapshot s)
        {
            if (!c.Manage)
            {
                if (limitsTouched)
                {
                    Cpu.Limits = Cpu.Limits.With(stockPl1, stockPl2, stockTau);
                    limitsTouched = false;
                }
                return;
            }
            double pl2 = c.Pl2, pl1 = s.GpuBusy ? c.Pl1Gpu : c.Pl1;
            if (c.Guard && !s.OnBattery)
            {
                // Everything the graphics card does not use goes to the processor
                // Both limits are the same: this processor stays at PL2 for minutes, PL1 alone would not hold it
                double rest = Math.Min(ProcessorLimit(gpuAverage, budget), CaseLimit(caseTemp));
                pl1 = Math.Min(c.Pl1, rest);
                pl2 = Math.Min(c.Pl2, rest);
            }
            if (s.OnBattery) { pl1 = Math.Min(pl1, BatteryPl1); pl2 = Math.Min(pl2, BatteryPl2); }
            if (smartCap > 0) { pl1 = Math.Min(pl1, smartCap); pl2 = Math.Min(pl2, smartCap); }
            pl1 = Math.Min(pl1, pl2);

            PowerLimit now = Cpu.Limits;
            if (now.Locked) return;
            PowerLimit want = now.With(pl1, pl2, c.Tau);
            if (want.Raw != now.Raw) Cpu.Limits = want;
            limitsTouched = true;
        }

        static void ApplyTempLimit(CpuConfig c)
        {
            if (!c.Manage && !offsetTouched) return;
            int want = c.Manage ? Math.Max(0, Cpu.TjMax - c.TempLimit) : stockOffset;
            if (Cpu.TccOffset != want && !Cpu.TccLocked) Cpu.TccOffset = want;
            offsetTouched = c.Manage;
        }
    }

    // Gigabyte Control Center writes PL1 = 25 W as soon as the graphics card gets busy, to the MSR and also to
    // the memory mapped copy, which PawnIO can only read. So Control Center has to be closed while the copy
    // still holds the high value. This removes one of three brakes: on the A16 CVH the processor also drops to
    // about 25 W with Control Center closed; see Engine.FreeProcessor for the other two.
    static class VendorGuard
    {
        const string TaskName = "GimateServiceHelper";
        const double HealthyPl1 = 45;
        static readonly string[] Names = { "GCC", "GimateServiceHelper", "OSDwindow" };

        public enum State { Off, Clean, Waiting, NeedsRestart, NotReadable }
        public static volatile State Current = State.Off;
        public static volatile bool CenterRunning;

        static List<Process> Find()
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"GIGABYTE\Control Center\");
            var found = new List<Process>();
            foreach (string name in Names)
                foreach (Process p in Process.GetProcessesByName(name))
                {
                    // Checks the folder too: the GNU compiler is also called gcc.exe
                    bool match = false;
                    try { match = p.MainModule.FileName.StartsWith(folder, StringComparison.OrdinalIgnoreCase); } catch { }
                    if (match) found.Add(p); else p.Dispose();
                }
            return found;
        }

        public static void Tick(bool on, Snapshot s)
        {
            List<Process> running = Find();
            try
            {
                CenterRunning = running.Count > 0;
                if (!on) { Current = State.Off; return; }
                if (!s.Mmio.HasValue) { Current = State.NotReadable; return; }
                bool healthy = s.Mmio.Value.Pl1 >= HealthyPl1;
                if (running.Count == 0) { Current = healthy ? State.Clean : State.NeedsRestart; return; }
                if (!healthy) { Current = State.Waiting; return; }
                foreach (Process p in running) try { p.Kill(); } catch { }
                Current = State.Clean;
            }
            finally { foreach (Process p in running) p.Dispose(); }
        }

        // Keeps Control Center from starting with Windows; reversible
        public static void SetAutoStart(bool allowed)
        {
            const string Key = "gcc.disabled";
            if (allowed && Settings.GetInt(Key, 0) == 0) return; // it was not switched off here
            if (AutoStart.Schtasks("/Change /TN " + TaskName + (allowed ? " /ENABLE" : " /DISABLE")) == 0)
                Settings.Set(Key, allowed ? 0 : 1);
        }

        public static string Describe()
        {
            switch (Current)
            {
                case State.Clean: return Engine.Last.BoostOff ? L.T("Active. Power the graphics card does not use goes to the processor.", "Etkin. Ekran kartının kullanmadığı güç işlemciye gidiyor.")
                    : L.T("Control Center is closed, but the BIOS did not accept the switch.", "Kontrol Merkezi kapalı ama BIOS komutu kabul etmedi.");
                case State.Waiting: return L.T("Waiting: the limit is at 25 W right now. Control Center will be closed when the graphics card is idle.", "Bekliyor: sınır şu an 25 W'ta. Ekran kartı boşa çıkınca Kontrol Merkezi kapatılacak.");
                case State.NeedsRestart: return L.T("The low limit is stuck in the hardware. Restart the laptop once.", "Düşük sınır donanımda takılı kalmış. Laptopu bir kez yeniden başlat.");
                case State.NotReadable: return L.T("The hardware limit cannot be read.", "Donanım sınırı okunamıyor.");
                default:
                    return CenterRunning
                        ? L.T("Off. Control Center sets PL1 to 25 W in games.", "Kapalı. Kontrol Merkezi oyunda PL1'i 25 W yapıyor.")
                        : L.T("Off. Control Center is not running now.", "Kapalı. Kontrol Merkezi şu an çalışmıyor.");
            }
        }
    }

    // Overclock with a safety net: if the computer freezes within a minute of applying,
    // the values are dropped at the next start instead of being applied again.
    static class GpuTuning
    {
        const string Pending = "gpu.pending";
        static DateTime applied;

        public static int Core { get { return Settings.GetInt("gpu.core", 0); } }
        public static int Mem { get { return Settings.GetInt("gpu.mem", 0); } }
        public static int MaxClock { get { return Settings.GetInt("gpu.max", 0); } }

        public static void Apply(int core, int mem, int max)
        {
            bool stock = core == 0 && mem == 0;
            if (!stock) { Settings.Set(Pending, 1); applied = DateTime.UtcNow; }
            Nv.SetOffset(Nv.Graphics, core);
            Nv.SetOffset(Nv.Memory, mem);
            Nv.SetMaxClock(max);
            Settings.Set("gpu.core", core);
            Settings.Set("gpu.mem", mem);
            Settings.Set("gpu.max", max);
            if (stock) Settings.Set(Pending, 0);
        }

        // Returns a message for the status line, or null
        public static string OnStart()
        {
            if (Settings.GetInt(Pending, 0) == 1)
            {
                Settings.Set("gpu.core", 0);
                Settings.Set("gpu.mem", 0);
                Settings.Set("gpu.boot", 0);
                Settings.Set(Pending, 0);
                return L.T("The last overclock did not finish its test, so it was removed.", "Son hız aşırtma denemeyi tamamlamadı, güvenlik için kaldırıldı.");
            }
            if (Nv.Ready && Settings.GetInt("gpu.boot", 0) == 1 && (Core != 0 || Mem != 0 || MaxClock != 0))
                Apply(Core, Mem, MaxClock);
            return null;
        }

        public static void Tick()
        {
            if (applied != DateTime.MinValue && (DateTime.UtcNow - applied).TotalSeconds > 60) Confirm();
        }

        public static void Confirm()
        {
            applied = DateTime.MinValue;
            Settings.Set(Pending, 0);
        }
    }

    // Notices that the fans fell well below the speed they had already reached. Called once a second.
    class FanHold
    {
        const int MaxRepeats = 30;
        int peak, slow, pause, repeats;

        public void Reset() { peak = slow = pause = repeats = 0; }

        public bool ShouldRepeat(int rpm)
        {
            peak = Math.Max(peak, rpm);
            if (pause > 0) { pause--; return false; }
            slow = rpm > 0 && rpm < peak * 0.88 ? slow + 1 : 0;
            if (slow < 3 || repeats >= MaxRepeats) return false;
            slow = 0;
            pause = 5; // time to speed up again
            repeats++;
            return true;
        }
    }
}
