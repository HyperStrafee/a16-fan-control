// Fan control for the Gigabyte GAMING A16.
// Calls the GB_WMIACPI_Get / GB_WMIACPI_Set classes that the BIOS exposes under root\WMI,
// in the same order as Gigabyte Control Center. The classes are served by the wmiacpi
// driver built into Windows, so no Gigabyte software is needed.
// Needs administrator rights (requested by app.manifest).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Security;
using System.Text;
using System.Windows.Forms;

namespace FanKontrol
{
    enum FanMode { Quiet, Normal, Gaming, Max }

    static class Gb
    {
        static ManagementObject getObj, setObj;

        static ManagementObject Find(string cls)
        {
            using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM " + cls))
                foreach (ManagementObject o in s.Get())
                    return o;
            throw new InvalidOperationException(cls + L.T(" not found", " bulunamadı"));
        }

        public static bool Ready { get { return getObj != null && setObj != null; } }

        public static void Init()
        {
            getObj = Find("GB_WMIACPI_Get");
            setObj = Find("GB_WMIACPI_Set");
        }

        public static int Get(string method)
        {
            ManagementBaseObject r = getObj.InvokeMethod(method, null, null);
            return Convert.ToInt32(r["Data"]);
        }

        static void Set(string method, int value)
        {
            ManagementBaseObject p = setObj.GetMethodParameters(method);
            p["Data"] = (byte)value;
            setObj.InvokeMethod(method, p, null);
        }

        // Battery charge limit in percent. Policy 4 = stop at the given level, 0 = always charge to 100
        // (same values as the gigabyte-laptop-wmi Linux driver).
        public static int ChargeLimit
        {
            get { return Get("GetChargePolicy") == 0 ? 100 : Get("GetChargeStop"); }
            set
            {
                Set("SetChargePolicy", value >= 100 ? 0 : 4);
                Set("SetChargeStop", Math.Max(60, Math.Min(100, value)));
            }
        }

        // SetFanModeNotify tells the BIOS the performance mode, which sets the GPU power limit
        // (measured on the A16 CVH with RTX 5060: 2 -> ~75-85 W, 0/1/3/5 -> ~50 W).
        const int PfmGaming = 2;

        // Quiet / Normal / Gaming: the BIOS follows temperature, only more or less aggressively.
        static void Profile(int notify, bool auto, bool quiet)
        {
            Set("SetFanModeNotify", notify);
            Set("SetFixedFanStatus", 0);
            Set("SetStepFanStatus", 0);
            Set("SetAutoFanStatus", auto ? 1 : 0);
            Set("SetNvThermalTarget", quiet ? 1 : 0);
        }

        // Maximum: step mode and fixed mode have to be enabled together.
        // On this model the fans go to 100% whatever duty value is written, so there are no
        // intermediate speeds. Control Center notifies mode 3 here, which drops the GPU to 50 W.
        // Do not use SetFanAdjustStatus (method 0x70): on a related A16 a 100% target stopped both fans.
        static void Turbo()
        {
            Set("SetFanModeNotify", PfmGaming);
            Set("SetAutoFanStatus", 0);
            Set("SetNvThermalTarget", 0);
            Set("SetFixedFanSpeed", 229);
            Set("SetGPUFanDuty", 229);
            Set("SetStepFanStatus", 1);
            Set("SetFixedFanStatus", 1);
        }

        // Asks for full speed again without touching the performance mode
        public static void RepeatFullSpeed()
        {
            Set("SetAutoFanStatus", 0);
            Set("SetFixedFanSpeed", 229);
            Set("SetGPUFanDuty", 229);
            Set("SetStepFanStatus", 1);
            Set("SetFixedFanStatus", 1);
        }

        public static void Apply(FanMode mode)
        {
            switch (mode)
            {
                case FanMode.Quiet: Profile(0, false, true); break;
                case FanMode.Normal: Profile(1, false, false); break;
                case FanMode.Gaming: Profile(PfmGaming, true, false); break;
                case FanMode.Max: Turbo(); break;
            }
        }
    }

    // Some Windows installs (for example stripped-down Windows 10) do not import the BIOS class
    // definitions into the WMI repository and fail with "Invalid class" although the ACPI device
    // works. In that case the embedded gb_wmiacpi.mof is registered once with mofcomp.
    static class ClassRegistrar
    {
        // Returns null on success, otherwise the error text
        public static string Register(string resource = "gb_wmiacpi.mof")
        {
            string tmp = Path.Combine(Path.GetTempPath(), "FanKontrol_" + resource);
            try
            {
                using (Stream res = typeof(ClassRegistrar).Assembly.GetManifestResourceStream(resource))
                using (FileStream f = File.Create(tmp))
                    res.CopyTo(f);

                string mofcomp = Path.Combine(Environment.SystemDirectory, @"wbem\mofcomp.exe");
                var psi = new ProcessStartInfo(mofcomp, "\"" + tmp + "\"")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(30000);
                    return p.ExitCode == 0 ? null : "mofcomp exit code " + p.ExitCode + ": " + output.Trim();
                }
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
            finally
            {
                try { File.Delete(tmp); } catch { }
            }
        }

        public static bool IsInvalidClass(Exception ex)
        {
            var mex = ex as ManagementException;
            return mex != null && mex.ErrorCode == ManagementStatus.InvalidClass;
        }
    }

    // NVIDIA Dynamic Boost switch of the BIOS (WMI method 0xE7).
    // With Dynamic Boost on, the NVIDIA driver shares 100 W between both chips and leaves the processor about
    // 25 W under load; it also writes that number to the embedded controller (ACPI: NPCF function 9 -> EC0.DBPL).
    // Off: the graphics card stays at 70 W instead of 85 W and the processor is no longer held back by it.
    // SetFanModeNotify switches it on again, so the engine checks it regularly.
    static class DynamicBoost
    {
        static ManagementObject getObj, setObj;
        static bool failed;

        static ManagementObject Find(string cls)
        {
            using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM " + cls))
                foreach (ManagementObject o in s.Get())
                    return o;
            throw new InvalidOperationException(cls);
        }

        static void Connect()
        {
            if (setObj != null) return;
            try { getObj = Find("A16_Boost_Get"); setObj = Find("A16_Boost_Set"); }
            catch
            {
                getObj = setObj = null;
                string error = ClassRegistrar.Register("boost.mof");
                if (error != null) throw new InvalidOperationException(error);
                getObj = Find("A16_Boost_Get");
                setObj = Find("A16_Boost_Set");
            }
        }

        // False if the BIOS did not take the value
        public static bool Set(bool on)
        {
            if (failed || !ModelCheck.IsIntelA16) return false; // the method number may mean something else elsewhere
            try
            {
                Connect();
                if (IsOn() == on) return true;
                ManagementBaseObject p = setObj.GetMethodParameters("SetBoostOn");
                p["Data"] = (byte)(on ? 1 : 0);
                setObj.InvokeMethod("SetBoostOn", p, null);
                return IsOn() == on;
            }
            catch { failed = true; return false; }
        }

        static bool IsOn()
        {
            return Convert.ToInt32(getObj.InvokeMethod("GetBoostOff", null, null)["Data"]) == 0;
        }
    }

    // Read-only report for finding out why the BIOS interface is not available.
    static class Diagnostics
    {
        public const string ReportPath = @"C:\A16FanControl_report.txt";

        public static string Write(string initError)
        {
            var sb = new StringBuilder();
            sb.AppendLine("A16 Fan Control report  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Laptop: " + ModelCheck.Manufacturer + " / " + ModelCheck.Model);
            sb.AppendLine("Windows: " + Environment.OSVersion + "  64-bit process: " + Environment.Is64BitProcess);
            sb.AppendLine("First error: " + initError);
            sb.AppendLine();

            Section(sb, "WMI service (Winmgmt)", delegate
            {
                foreach (ManagementObject s in Query(@"root\cimv2", "SELECT Name, State, StartMode FROM Win32_Service WHERE Name='Winmgmt' OR Name='WmiApSrv'"))
                    sb.AppendLine("  " + s["Name"] + "  state=" + s["State"] + "  start=" + s["StartMode"]);
            });
            Section(sb, "ACPI WMI devices (PNP0C14)", delegate
            {
                foreach (ManagementObject d in Query(@"root\cimv2", "SELECT DeviceID, Status, ConfigManagerErrorCode, Service FROM Win32_PnPEntity WHERE DeviceID LIKE 'ACPI\\\\PNP0C14%'"))
                    sb.AppendLine("  " + d["DeviceID"] + "  status=" + d["Status"] + "  error code=" + d["ConfigManagerErrorCode"] + "  service=" + d["Service"]);
            });
            Section(sb, "GB_ classes in root\\WMI", delegate
            {
                foreach (ManagementBaseObject c in Query(@"root\WMI", "SELECT * FROM meta_class WHERE __CLASS LIKE 'GB_%'"))
                    sb.AppendLine("  " + c["__CLASS"]);
            });
            foreach (string cls in new[] { "GB_WMIACPI_Get", "GB_WMIACPI_Set" })
            {
                string name = cls;
                Section(sb, name + " instances", delegate
                {
                    foreach (ManagementObject o in Query(@"root\WMI", "SELECT * FROM " + name))
                        sb.AppendLine("  InstanceName=" + o["InstanceName"] + "  Active=" + o["Active"]);
                });
            }
            Section(sb, "Number of classes in root\\WMI", delegate
            {
                int n = 0;
                foreach (ManagementBaseObject c in Query(@"root\WMI", "SELECT * FROM meta_class")) n++;
                sb.AppendLine("  " + n);
            });
            Section(sb, "Keyboard (HID 0414:8105)", delegate
            {
                sb.AppendLine("  " + (Kb.Open() ? "found" : "not found"));
            });

            Section(sb, "Fans and BIOS state", delegate
            {
                Gb.Init();
                foreach (string m in new[] { "getRpm1", "getRpm2", "getCpuTemp", "getGpuTemp1", "GetCPUFanDuty", "GetGPUFanDuty", "GetFixedFanStatus",
                    "GetFixedFanSpeed", "GetStepFanStatus", "GetAutoFanStatus", "GetFanAdjustStatus", "GetChargePolicy", "GetChargeStop" })
                    try { sb.AppendLine("  " + m + " = " + Gb.Get(m)); }
                    catch (Exception ex) { sb.AppendLine("  " + m + " ! " + ex.Message.Trim()); }
            });
            Section(sb, "Processor (PawnIO)", delegate
            {
                if (!Cpu.Init()) { sb.AppendLine("  " + Cpu.Error); return; }
                sb.AppendLine("  limits: " + Cpu.Limits);
                PowerLimit? copy = Cpu.MmioLimits;
                sb.AppendLine("  chipset copy: " + (copy.HasValue ? copy.Value.ToString() : "-"));
                sb.AppendLine("  heat brake: " + (Cpu.TjMax - Cpu.TccOffset) + " C, now " + Cpu.PackageTemp() + " C, reasons 0x" + Cpu.Reasons().ToString("X8"));
            });
            Section(sb, "Graphics card", delegate
            {
                sb.AppendLine(Nv.Init() ? "  " + Nv.Name + ", " + Nv.Power.ToString("0") + " / " + Nv.PowerLimit.ToString("0") + " W, " + Nv.Temp + " C" : "  " + Nv.Error);
            });

            try { File.WriteAllText(ReportPath, sb.ToString(), Encoding.UTF8); }
            catch (Exception ex) { return L.T("Could not write the report: ", "Rapor yazılamadı: ") + ex.Message; }
            return L.T("Report saved to ", "Tanı raporu yazıldı: ") + ReportPath;
        }

        static ManagementObjectCollection Query(string ns, string wql)
        {
            return new ManagementObjectSearcher(ns, wql).Get();
        }

        static void Section(StringBuilder sb, string title, Action body)
        {
            sb.AppendLine("[" + title + "]");
            int before = sb.Length;
            try { body(); }
            catch (Exception ex) { sb.AppendLine("  ERROR: " + ex.GetType().Name + ": " + ex.Message); }
            if (sb.Length == before) sb.AppendLine("  (empty)");
            sb.AppendLine();
        }
    }

    // key=value lines in %APPDATA%\FanKontrol\settings.txt
    static class Settings
    {
        static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FanKontrol");
        static readonly string FilePath = Path.Combine(Dir, "settings.txt");
        static Dictionary<string, string> values;

        static void Load()
        {
            if (values != null) return;
            values = new Dictionary<string, string>();
            try
            {
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
            catch { }
        }

        public static bool Has(string key)
        {
            Load();
            return values.ContainsKey(key);
        }

        public static string GetString(string key, string fallback)
        {
            Load();
            string s;
            return values.TryGetValue(key, out s) ? s : fallback;
        }

        public static int GetInt(string key, int fallback)
        {
            Load();
            string s; int v;
            return values.TryGetValue(key, out s) && int.TryParse(s, out v) ? v : fallback;
        }

        public static void Set(string key, object value)
        {
            Load();
            values[key] = Convert.ToString(value, CultureInfo.InvariantCulture);
            try
            {
                Directory.CreateDirectory(Dir);
                var sb = new StringBuilder();
                foreach (var kv in values) sb.AppendLine(kv.Key + "=" + kv.Value);
                File.WriteAllText(FilePath, sb.ToString());
            }
            catch { }
        }
    }

    // Scheduled task that starts the program elevated in the tray at logon.
    // Created from XML because schtasks switches cannot turn off "stop on battery" and the 72 hour limit.
    static class AutoStart
    {
        const string TaskName = "FanKontrol";

        public static int Schtasks(string args)
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args) { UseShellExecute = false, CreateNoWindow = true };
            using (var p = Process.Start(psi))
            {
                p.WaitForExit(10000);
                return p.ExitCode;
            }
        }

        public static bool IsEnabled()
        {
            // The task may belong to an older copy in another folder, so the path is checked too
            try
            {
                string task = File.ReadAllText(Path.Combine(Environment.SystemDirectory, @"Tasks\" + TaskName));
                return task.IndexOf(SecurityElement.Escape(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }

        public static void Enable()
        {
            string user = Environment.UserDomainName + "\\" + Environment.UserName;
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + SecurityElement.Escape(user) + "</UserId></LogonTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + SecurityElement.Escape(user) + "</UserId>" +
                "<LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <Priority>5</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(Application.ExecutablePath) + "</Command>" +
                "<Arguments>/tray</Arguments></Exec></Actions>\r\n" +
                "</Task>\r\n";
            string tmp = Path.Combine(Path.GetTempPath(), "FanKontrolTask.xml");
            File.WriteAllText(tmp, xml, Encoding.Unicode);
            try
            {
                if (Schtasks("/Create /F /TN " + TaskName + " /XML \"" + tmp + "\"") != 0)
                    throw new InvalidOperationException(L.T("The scheduled task could not be created.", "Zamanlanmış görev oluşturulamadı."));
            }
            finally { File.Delete(tmp); }
        }

        public static void Disable()
        {
            Schtasks("/Delete /F /TN " + TaskName);
        }
    }
}
