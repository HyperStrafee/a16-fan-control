// Processor settings of the active Windows power plan, including the ones Windows hides.
// Only the "plugged in" values are changed.
using System;
using System.Runtime.InteropServices;

namespace FanKontrol
{
    static class PowerPlan
    {
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

        static Guid processor = new Guid("54533251-82be-4824-96c1-47b60b740d00");

        // On hybrid processors the "1" variants belong to the performance cores
        public static readonly Guid
            Epp = new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6863"),
            EppP = new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6864"),
            Boost = new Guid("be337238-0d82-4146-a960-4f3749d470c7"),
            MinState = new Guid("893dee8e-2bef-41e0-89c6-b55d0929964c"),
            Parking = new Guid("0cc5b647-c1df-4637-891a-dec35c318583"),
            MaxFreqE = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e100"),
            MaxFreqP = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e101");

        static Guid Scheme()
        {
            IntPtr p;
            uint r = PowerGetActiveScheme(IntPtr.Zero, out p);
            if (r != 0) throw new InvalidOperationException("PowerGetActiveScheme " + r);
            try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); }
            finally { LocalFree(p); }
        }

        public static int Get(Guid setting)
        {
            Guid scheme = Scheme();
            uint v;
            uint r = PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref processor, ref setting, out v);
            if (r != 0) throw new InvalidOperationException("PowerReadACValueIndex " + r);
            return (int)v;
        }

        public static void Set(int value, params Guid[] settings)
        {
            Guid scheme = Scheme();
            for (int i = 0; i < settings.Length; i++)
            {
                uint r = PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref processor, ref settings[i], (uint)value);
                if (r != 0) throw new InvalidOperationException("PowerWriteACValueIndex " + r);
            }
            PowerSetActiveScheme(IntPtr.Zero, ref scheme); // makes the new values take effect
        }
    }
}
