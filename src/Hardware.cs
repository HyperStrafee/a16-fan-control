// Low level access to the processor through PawnIO (https://pawnio.eu), a signed driver that
// works with Memory Integrity turned on. The signed IntelMSR / IntelMCHBAR modules only allow
// a fixed list of registers, so this program cannot reach anything outside that list.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace FanKontrol
{
    // One loaded PawnIO module
    sealed class PawnModule : IDisposable
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibrary(string path);
        [DllImport("PawnIOLib.dll")] static extern int pawnio_open(out IntPtr handle);
        [DllImport("PawnIOLib.dll")] static extern int pawnio_load(IntPtr handle, byte[] blob, IntPtr size);
        [DllImport("PawnIOLib.dll", CharSet = CharSet.Ansi)] static extern int pawnio_execute(IntPtr handle, string name, ulong[] input, IntPtr inSize, ulong[] output, IntPtr outSize, out IntPtr returned);
        [DllImport("PawnIOLib.dll")] static extern int pawnio_close(IntPtr handle);

        static bool libraryLoaded;
        IntPtr handle;
        readonly object sync = new object();

        public static string LibraryPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"PawnIO\PawnIOLib.dll"); }
        }

        public static bool Installed { get { return File.Exists(LibraryPath); } }

        public PawnModule(string resource)
        {
            if (!libraryLoaded)
            {
                if (LoadLibrary(LibraryPath) == IntPtr.Zero)
                    throw new InvalidOperationException(L.T("PawnIO is not installed", "PawnIO kurulu değil"));
                libraryLoaded = true;
            }
            byte[] blob;
            using (Stream s = typeof(PawnModule).Assembly.GetManifestResourceStream(resource))
            using (var m = new MemoryStream())
            {
                s.CopyTo(m);
                blob = m.ToArray();
            }
            Check(pawnio_open(out handle), "open");
            int hr = pawnio_load(handle, blob, new IntPtr(blob.Length));
            if (hr < 0)
            {
                pawnio_close(handle);
                handle = IntPtr.Zero;
                Check(hr, "load " + resource);
            }
        }

        static void Check(int hr, string what)
        {
            if (hr < 0) throw new InvalidOperationException("PawnIO " + what + ": 0x" + hr.ToString("X8"));
        }

        public ulong Read(string function, ulong address)
        {
            var output = new ulong[1];
            IntPtr n;
            lock (sync) Check(pawnio_execute(handle, function, new[] { address }, new IntPtr(1), output, new IntPtr(1), out n), function + " 0x" + address.ToString("X"));
            return output[0];
        }

        public void Write(string function, ulong address, ulong value)
        {
            IntPtr n;
            lock (sync) Check(pawnio_execute(handle, function, new[] { address, value }, new IntPtr(2), new ulong[0], IntPtr.Zero, out n), function + " 0x" + address.ToString("X"));
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero) pawnio_close(handle);
            handle = IntPtr.Zero;
        }
    }

    // PL1 / PL2 register, same layout in the MSR (0x610) and in the memory mapped copy (MCHBAR + 0x59A0).
    // The processor obeys the lower of the two.
    struct PowerLimit
    {
        public ulong Raw;
        public PowerLimit(ulong raw) { Raw = raw; }

        public double Pl1 { get { return (Raw & 0x7FFF) * Cpu.PowerUnit; } }
        public double Pl2 { get { return ((Raw >> 32) & 0x7FFF) * Cpu.PowerUnit; } }
        public bool Locked { get { return (Raw >> 63) != 0; } }

        // Seconds: 2^Y * (1 + Z/4) * time unit
        public double Tau
        {
            get
            {
                int y = (int)((Raw >> 17) & 0x1F), z = (int)((Raw >> 22) & 3);
                return Math.Pow(2, y) * (1 + z / 4.0) * Cpu.TimeUnit;
            }
        }

        // Changes only the watt fields and tau; both limits enabled, all other bits kept
        public PowerLimit With(double pl1, double pl2, double tau)
        {
            ulong v = Raw & ~0x7FFFUL & ~(0x7FFFUL << 32) & ~(0x7FUL << 17);
            v |= (ulong)Math.Round(pl1 / Cpu.PowerUnit) & 0x7FFF;
            v |= ((ulong)Math.Round(pl2 / Cpu.PowerUnit) & 0x7FFF) << 32;
            v |= EncodeTau(tau) << 17;
            v |= (1UL << 15) | (1UL << 47);
            return new PowerLimit(v);
        }

        static ulong EncodeTau(double seconds)
        {
            ulong best = 0;
            double bestError = double.MaxValue;
            for (int y = 0; y < 32; y++)
                for (int z = 0; z < 4; z++)
                {
                    double error = Math.Abs(Math.Pow(2, y) * (1 + z / 4.0) * Cpu.TimeUnit - seconds);
                    if (error < bestError) { bestError = error; best = (ulong)(y | (z << 5)); }
                }
            return best;
        }

        public override string ToString()
        {
            return Pl1.ToString("0.#") + " / " + Pl2.ToString("0.#") + " W, " + Tau.ToString("0.#") + " s" + (Locked ? " LOCKED" : "");
        }
    }

    static class Cpu
    {
        const uint PlatformInfo = 0xCE, ThermStatus = 0x1B1, TemperatureTarget = 0x1A2, TurboP = 0x1AD, TurboE = 0x650,
                   PowerUnits = 0x606, PkgPowerLimit = 0x610, PkgEnergy = 0x611, LimitReasons = 0x64F, OcMailbox = 0x150,
                   Mperf = 0xE7, Aperf = 0xE8;
        const ulong MmioPowerLimit = 0x59A0;

        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")] static extern UIntPtr SetThreadAffinityMask(IntPtr thread, UIntPtr mask);

        static PawnModule msr, mchbar;
        public static double PowerUnit = 0.125, EnergyUnit = 1 / 16384.0, TimeUnit = 1 / 1024.0;
        public static int BaseRatio, TjMax = 100;
        public static string Error = "";

        public static bool Ready { get { return msr != null; } }

        public static bool Init()
        {
            if (msr != null) return true;
            try
            {
                var m = new PawnModule("IntelMSR.bin");
                ulong u = m.Read("ioctl_read_msr", PowerUnits);
                PowerUnit = Math.Pow(0.5, u & 0xF);
                EnergyUnit = Math.Pow(0.5, (u >> 8) & 0x1F);
                TimeUnit = Math.Pow(0.5, (u >> 16) & 0xF);
                BaseRatio = (int)((m.Read("ioctl_read_msr", PlatformInfo) >> 8) & 0xFF);
                TjMax = (int)((m.Read("ioctl_read_msr", TemperatureTarget) >> 16) & 0xFF);
                msr = m;
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                return false;
            }
            try { mchbar = new PawnModule("IntelMCHBAR.bin"); } catch { } // optional, read only
            return true;
        }

        public static ulong Rd(uint register) { return msr.Read("ioctl_read_msr", register); }
        static void Wr(uint register, ulong value) { msr.Write("ioctl_write_msr", register, value); }

        // ---------- power limits ----------

        public static PowerLimit Limits
        {
            get { return new PowerLimit(Rd(PkgPowerLimit)); }
            set { Wr(PkgPowerLimit, value.Raw); }
        }

        public static PowerLimit? MmioLimits
        {
            get
            {
                if (mchbar == null) return null;
                try { return new PowerLimit(mchbar.Read("ioctl_read_qword", MmioPowerLimit)); }
                catch { return null; }
            }
        }

        // ---------- temperature limit ----------

        // Degrees below TjMax at which the processor starts to slow down (0 = Intel default)
        public static int TccOffset
        {
            get { return (int)((Rd(TemperatureTarget) >> 24) & 0x3F); }
            set
            {
                ulong v = Rd(TemperatureTarget);
                Wr(TemperatureTarget, (v & ~(0x3FUL << 24)) | ((ulong)Math.Max(0, Math.Min(63, value)) << 24));
            }
        }

        public static bool TccLocked { get { return ((Rd(TemperatureTarget) >> 31) & 1) != 0; } }

        // ---------- turbo ratios: one byte per number of active cores ----------

        public static ulong TurboRatiosP { get { return Rd(TurboP); } set { Wr(TurboP, value); } }
        public static ulong TurboRatiosE { get { return Rd(TurboE); } set { Wr(TurboE, value); } }

        // ---------- voltage offset (overclocking mailbox) ----------

        // plane 0 = cores, 2 = ring / cache. Millivolts.
        public static double ReadVoltageOffset(int plane)
        {
            Wr(OcMailbox, 0x8000001000000000UL | ((ulong)plane << 40));
            ulong r = Rd(OcMailbox);
            int raw = (int)((r >> 21) & 0x7FF);
            if (raw > 1023) raw -= 2048;
            return raw / 1.024;
        }

        public static void WriteVoltageOffset(int plane, double millivolts)
        {
            int raw = (int)Math.Round(millivolts * 1.024) & 0x7FF;
            Wr(OcMailbox, 0x8000001100000000UL | ((ulong)plane << 40) | ((ulong)raw << 21));
        }

        // ---------- readings ----------

        static uint lastEnergy;
        static DateTime lastEnergyTime;

        // Average package power since the previous call
        public static double PackagePower()
        {
            uint e = (uint)Rd(PkgEnergy);
            DateTime now = DateTime.UtcNow;
            double seconds = (now - lastEnergyTime).TotalSeconds, watts = 0;
            if (lastEnergyTime != DateTime.MinValue && seconds > 0.05) watts = unchecked(e - lastEnergy) * EnergyUnit / seconds;
            lastEnergy = e;
            lastEnergyTime = now;
            return watts;
        }

        public static int PackageTemp()
        {
            return TjMax - (int)((Rd(ThermStatus) >> 16) & 0x7F);
        }

        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        static long lastIdle, lastTotal;

        // Processor load in percent since the previous call (kernel time includes idle time)
        public static double Load()
        {
            long idle, kernel, user;
            if (!GetSystemTimes(out idle, out kernel, out user)) return 0;
            long total = kernel + user, dt = total - lastTotal, di = idle - lastIdle;
            bool first = lastTotal == 0;
            lastTotal = total;
            lastIdle = idle;
            return first || dt <= 0 ? 0 : 100.0 * (dt - di) / dt;
        }

        public static uint Reasons() { return (uint)Rd(LimitReasons); }

        static ulong lastA, lastM;

        // Effective clock of the first performance core since the previous call, in MHz
        public static double EffectiveClock()
        {
            UIntPtr old = SetThreadAffinityMask(GetCurrentThread(), new UIntPtr(1));
            ulong a, m;
            try { a = Rd(Aperf); m = Rd(Mperf); }
            finally { if (old != UIntPtr.Zero) SetThreadAffinityMask(GetCurrentThread(), old); }
            double mhz = lastM != 0 && m != lastM ? BaseRatio * 99.77 * (a - lastA) / (double)(m - lastM) : 0;
            lastA = a;
            lastM = m;
            return mhz;
        }
    }

    // Reads single bytes from the embedded controller through the standard ACPI ports. Never writes to its memory.
    static class EmbeddedController
    {
        const ulong Data = 0x62, Command = 0x66;
        const byte BoardSensor = 0xB3; // main board temperature on the A16 CVH, found by comparing recordings

        static PawnModule module;
        static Mutex mutex; // shared with other hardware monitors
        static bool failed;

        static bool WaitFor(int mask, int value)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 20)
                if (((int)module.Read("ioctl_pio_read", Command) & mask) == value) return true;
            return false;
        }

        static int ReadByte(byte address)
        {
            if (!WaitFor(2, 0)) return -1;
            module.Write("ioctl_pio_write", Command, 0x80);
            if (!WaitFor(2, 0)) return -1;
            module.Write("ioctl_pio_write", Data, address);
            return WaitFor(1, 1) ? (int)module.Read("ioctl_pio_read", Data) : -1;
        }

        // Degrees, or 0 if it cannot be read. Windows uses the same ports, so a value only counts if two readings agree.
        public static int BoardTemp()
        {
            if (failed || !ModelCheck.IsTested) return 0;
            bool owned = false;
            try
            {
                if (module == null)
                {
                    module = new PawnModule("LpcACPIEC.bin");
                    mutex = new Mutex(false, @"Global\Access_EC");
                }
                try { owned = mutex.WaitOne(50); } catch (AbandonedMutexException) { owned = true; }
                if (!owned) return 0;
                int a = ReadByte(BoardSensor), b = ReadByte(BoardSensor);
                return a >= 15 && a <= 110 && Math.Abs(a - b) <= 1 ? a : 0;
            }
            catch { failed = true; return 0; }
            finally { if (owned) mutex.ReleaseMutex(); }
        }
    }
}
