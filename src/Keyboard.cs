// Keyboard light: Gigabyte (VID 0414) PID 8105, ITE controller, single zone RGB (no per-key light).
// Same commands as Gigabyte Control Center: a 9 byte feature report to the usage page FF01
// interface, where the last byte is 255 - sum(1..7).
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace FanKontrol
{
    enum KbEffect { Static, Breathing, Wave, Off }

    class KbState
    {
        public KbEffect Effect = KbEffect.Static;
        public Color Color = Color.White;
        public int Brightness = 100; // %
        public int Speed = 50;       // %

        public KbState Clone() { return (KbState)MemberwiseClone(); }
    }

    static class Kb
    {
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out HIDP_CAPS c);
        [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] buf, int len);
        [DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, int f);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int size, out int req, IntPtr info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)] static extern SafeFileHandle CreateFile(string n, uint a, uint s, IntPtr sa, uint c, uint f, IntPtr t);

        [StructLayout(LayoutKind.Sequential)] struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid g; public int flags; public IntPtr r; }
        [StructLayout(LayoutKind.Sequential)] struct HIDD_ATTRIBUTES { public int Size; public ushort VendorID; public ushort ProductID; public ushort Version; }
        [StructLayout(LayoutKind.Sequential)] struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort a, b, c, d, e, f, g, h, i, j;
        }

        const ushort Vid = 0x0414, Pid = 0x8105, UsagePage = 0xFF01;
        const byte ColorCustom = 9; // "custom color slot" in the effect command

        static SafeFileHandle handle;
        static readonly object sync = new object();
        static readonly AutoResetEvent signal = new AutoResetEvent(false);
        static KbState pending;
        static Color? appliedColor;
        static Thread worker;

        public static bool Available { get { return handle != null; } }

        public static bool Open()
        {
            if (handle != null) return true;
            Guid g;
            HidD_GetHidGuid(out g);
            IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
            try
            {
                for (int i = 0; ; i++)
                {
                    var d = new SP_DEVICE_INTERFACE_DATA();
                    d.cbSize = Marshal.SizeOf(d);
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) return false;
                    int req;
                    SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    IntPtr buf = Marshal.AllocHGlobal(req);
                    string path;
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref d, buf, req, out req, IntPtr.Zero)) continue;
                        path = Marshal.PtrToStringAuto(new IntPtr(buf.ToInt64() + 4));
                    }
                    finally { Marshal.FreeHGlobal(buf); }

                    SafeFileHandle h = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                    if (h.IsInvalid) continue;
                    if (IsLightingInterface(h))
                    {
                        handle = h;
                        return true;
                    }
                    h.Dispose();
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }

        static bool IsLightingInterface(SafeFileHandle h)
        {
            var a = new HIDD_ATTRIBUTES();
            a.Size = Marshal.SizeOf(a);
            if (!HidD_GetAttributes(h, ref a) || a.VendorID != Vid || a.ProductID != Pid) return false;
            IntPtr p;
            if (!HidD_GetPreparsedData(h, out p)) return false;
            HIDP_CAPS c;
            HidP_GetCaps(p, out c);
            HidD_FreePreparsedData(p);
            return c.UsagePage == UsagePage && c.FeatureReportByteLength == 9;
        }

        // Commands are sent in the background and only the latest request is kept
        // (a color change needs a 500 ms wait, which must not freeze the window).
        public static void Apply(KbState s)
        {
            if (!Available) return;
            lock (sync)
            {
                pending = s.Clone();
                if (worker == null)
                {
                    worker = new Thread(Worker) { IsBackground = true, Name = "Kb" };
                    worker.Start();
                }
            }
            signal.Set();
        }

        static void Worker()
        {
            while (true)
            {
                signal.WaitOne();
                KbState s;
                lock (sync)
                {
                    s = pending;
                    pending = null;
                }
                if (s == null) continue;
                try { Send(s); } catch { }
            }
        }

        static void Send(KbState s)
        {
            // Scales: speed 0..100% -> 11..1, brightness 0..100% -> 0..50
            byte speed = (byte)(10 - s.Speed / 10 + 1);
            byte bright = (byte)(Math.Max(0, Math.Min(100, s.Brightness)) / 2);
            switch (s.Effect)
            {
                case KbEffect.Off:
                    Effect(1, speed, 0, ColorCustom);
                    break;
                case KbEffect.Wave:
                    Effect(3, speed, bright, 0);
                    break;
                default:
                    if (appliedColor != s.Color)
                    {
                        Feature(0x14, 0, 0, s.Color.R, s.Color.G, s.Color.B, 0);
                        Thread.Sleep(500);
                        appliedColor = s.Color;
                    }
                    Effect((byte)(s.Effect == KbEffect.Static ? 1 : 2), speed, bright, ColorCustom);
                    break;
            }
        }

        // [00, 08, 00, type, speed, brightness, color, direction, checksum]
        static void Effect(byte type, byte speed, byte brightness, byte color)
        {
            Feature(0x08, 0, type, speed, brightness, color, 1);
        }

        static void Feature(byte b1, byte b2, byte b3, byte b4, byte b5, byte b6, byte b7)
        {
            var b = new byte[] { 0, b1, b2, b3, b4, b5, b6, b7, 0 };
            int sum = 0;
            for (int i = 1; i <= 7; i++) sum += b[i];
            b[8] = (byte)(255 - (sum & 0xFF));
            HidD_SetFeature(handle, b, 9);
            Thread.Sleep(65);
        }
    }
}
