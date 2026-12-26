// NVIDIA card through NVML, the management library installed with the driver (nvidia-smi uses the same one).
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace FanKontrol
{
    static class Nv
    {
        const string Dll = "nvml.dll";

        [StructLayout(LayoutKind.Sequential)]
        struct ClockOffset { public uint version; public uint type; public uint pstate; public int offset, min, max; }

        [DllImport(Dll)] static extern int nvmlInit_v2();
        [DllImport(Dll)] static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport(Dll)] static extern IntPtr nvmlErrorString(int result);
        [DllImport(Dll)] static extern int nvmlDeviceGetName(IntPtr d, StringBuilder name, uint length);
        [DllImport(Dll)] static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint milliwatts);
        [DllImport(Dll)] static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr d, out uint milliwatts);
        [DllImport(Dll)] static extern int nvmlDeviceGetPowerManagementLimitConstraints(IntPtr d, out uint min, out uint max);
        [DllImport(Dll)] static extern int nvmlDeviceSetPowerManagementLimit(IntPtr d, uint milliwatts);
        [DllImport(Dll)] static extern int nvmlDeviceGetClockInfo(IntPtr d, uint type, out uint mhz);
        [DllImport(Dll)] static extern int nvmlDeviceGetMaxClockInfo(IntPtr d, uint type, out uint mhz);
        [DllImport(Dll)] static extern int nvmlDeviceGetTemperature(IntPtr d, uint sensor, out uint celsius);
        [DllImport(Dll)] static extern int nvmlDeviceGetCurrentClocksThrottleReasons(IntPtr d, out ulong reasons);
        [DllImport(Dll)] static extern int nvmlDeviceSetGpuLockedClocks(IntPtr d, uint min, uint max);
        [DllImport(Dll)] static extern int nvmlDeviceResetGpuLockedClocks(IntPtr d);
        [DllImport(Dll)] static extern int nvmlDeviceGetClockOffsets(IntPtr d, ref ClockOffset info);
        [DllImport(Dll)] static extern int nvmlDeviceSetClockOffsets(IntPtr d, ref ClockOffset info);

        public const uint Graphics = 0, Memory = 2;

        static IntPtr dev;
        public static string Name = "", Error = "";
        public static bool Ready { get { return dev != IntPtr.Zero; } }

        public static bool Init()
        {
            if (Ready) return true;
            try
            {
                Check(nvmlInit_v2());
                IntPtr d;
                Check(nvmlDeviceGetHandleByIndex_v2(0, out d));
                var sb = new StringBuilder(96);
                nvmlDeviceGetName(d, sb, 96);
                Name = sb.ToString();
                dev = d;
                return true;
            }
            catch (Exception ex) { Error = ex.Message; return false; }
        }

        static void Check(int r)
        {
            if (r != 0) throw new InvalidOperationException("NVML: " + Marshal.PtrToStringAnsi(nvmlErrorString(r)));
        }

        public static double Power { get { uint v; return nvmlDeviceGetPowerUsage(dev, out v) == 0 ? v / 1000.0 : 0; } }
        public static double PowerLimit { get { uint v; return nvmlDeviceGetEnforcedPowerLimit(dev, out v) == 0 ? v / 1000.0 : 0; } }
        public static int Temp { get { uint v; return nvmlDeviceGetTemperature(dev, 0, out v) == 0 ? (int)v : 0; } }
        public static int Clock(uint type) { uint v; return nvmlDeviceGetClockInfo(dev, type, out v) == 0 ? (int)v : 0; }
        public static int MaxClock(uint type) { uint v; return nvmlDeviceGetMaxClockInfo(dev, type, out v) == 0 ? (int)v : 0; }
        public static ulong Reasons { get { ulong v; return nvmlDeviceGetCurrentClocksThrottleReasons(dev, out v) == 0 ? v : 0; } }

        public static void SetPowerLimit(double watts) { Check(nvmlDeviceSetPowerManagementLimit(dev, (uint)(watts * 1000))); }

        // 0 = no limit
        public static void SetMaxClock(int mhz)
        {
            if (mhz <= 0) Check(nvmlDeviceResetGpuLockedClocks(dev));
            else Check(nvmlDeviceSetGpuLockedClocks(dev, 210, (uint)mhz));
        }

        // Returns { current, min, max } in MHz for the top performance state
        public static int[] GetOffset(uint type)
        {
            var o = new ClockOffset { type = type, pstate = 0 };
            o.version = (uint)Marshal.SizeOf(o) | (1u << 24);
            Check(nvmlDeviceGetClockOffsets(dev, ref o));
            return new[] { o.offset, o.min, o.max };
        }

        public static void SetOffset(uint type, int mhz)
        {
            var o = new ClockOffset { type = type, pstate = 0, offset = mhz };
            o.version = (uint)Marshal.SizeOf(o) | (1u << 24);
            Check(nvmlDeviceSetClockOffsets(dev, ref o));
        }
    }
}
