// Language selection and the model safety check.
using System;
using System.Globalization;
using System.Management;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("A16 Fan Control")]
[assembly: AssemblyProduct("A16 Fan Control")]
[assembly: AssemblyDescription("Unofficial fan, power and keyboard light control for the Gigabyte GAMING A16")]
[assembly: AssemblyCopyright("MIT License")]
[assembly: AssemblyVersion("2.1.0.0")]
[assembly: AssemblyFileVersion("2.1.0.0")]

namespace FanKontrol
{
    // Turkish on a Turkish Windows, English everywhere else.
    // Override with "lang=en" or "lang=tr" in %APPDATA%\FanKontrol\settings.txt
    static class L
    {
        public static bool Turkish = Detect();

        static bool Detect()
        {
            string s = Settings.GetString("lang", "");
            if (s == "tr") return true;
            if (s == "en") return false;
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";
        }

        public static string T(string en, string tr) { return Turkish ? tr : en; }

        public static string Upper(string s)
        {
            return s.ToUpper(Turkish ? CultureInfo.GetCultureInfo("tr-TR") : CultureInfo.InvariantCulture);
        }

        public static string AppName { get { return T("A16 Control", "A16 Kontrol"); } }
    }

    // Runs before anything is written to the BIOS.
    // Tested model: start. Other Gigabyte model: ask first, default "No". Other brand: refuse.
    static class ModelCheck
    {
        public enum Result { Tested, Untested, NotGigabyte }

        public const string TestedModel = "GAMING A16 CVH";
        const string AcceptedKey = "untested.model.accepted";

        public static string Manufacturer = "", Model = "";

        public static void Read()
        {
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\cimv2", "SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
                    foreach (ManagementObject o in s.Get())
                    {
                        Manufacturer = Convert.ToString(o["Manufacturer"]).Trim();
                        Model = Convert.ToString(o["Model"]).Trim();
                    }
            }
            catch { } // stays empty, which Classify treats as not Gigabyte
        }

        public static Result Classify(string manufacturer, string model)
        {
            if (manufacturer.IndexOf("GIGABYTE", StringComparison.OrdinalIgnoreCase) < 0) return Result.NotGigabyte;
            return model.EndsWith(TestedModel, StringComparison.OrdinalIgnoreCase) ? Result.Tested : Result.Untested;
        }

        public static bool IsTested { get { return Classify(Manufacturer, Model) == Result.Tested; } }

        // Intel versions of the GAMING A16 (CVH, CMH, CTH ...): same platform as the tested one, but not measured
        public static bool IsIntelA16 { get { return Model.IndexOf("GAMING A16 C", StringComparison.OrdinalIgnoreCase) >= 0; } }

        // The processor profile was only measured on one model. Asked once per model, default "No".
        public static bool ConfirmProcessorProfile()
        {
            const string Key = "untested.processor.accepted";
            if (IsTested || Settings.GetString(Key, "") == Model) return true;
            if (MessageBox.Show(
                L.T("The processor profile was only measured on the GAMING A16 CVH.\n\nYour laptop: " + Model +
                    "\n\nIt raises the processor power limit, runs the fans at 100%, slows the graphics card down when needed and closes Gigabyte Control Center. " +
                    "It may do nothing on your model, or the laptop may get hotter. Watch the temperatures at first.\n\nTurn it on at your own risk?",
                    "İşlemci profili yalnızca GAMING A16 CVH üzerinde ölçüldü.\n\nLaptopun: " + Model +
                    "\n\nİşlemcinin güç sınırını yükseltir, fanları %100 çalıştırır, gerekince ekran kartını yavaşlatır ve Gigabyte Control Center'ı kapatır. " +
                    "Senin modelinde işe yaramayabilir ya da laptop daha çok ısınabilir. İlk başta sıcaklıkları izle.\n\nSorumluluğu alıp açmak istiyor musun?"),
                L.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;
            Settings.Set(Key, Model);
            return true;
        }

        // True if the application may start
        public static bool Confirm()
        {
            Read();
            string name = (Manufacturer + " " + Model).Trim();
            if (name.Length == 0) name = "?";
            switch (Classify(Manufacturer, Model))
            {
                case Result.Tested:
                    return true;
                case Result.NotGigabyte:
                    MessageBox.Show(
                        L.T("This program only works on Gigabyte laptops.\n\nDetected: ",
                            "Bu program yalnızca Gigabyte laptoplarda çalışır.\n\nAlgılanan: ") + name,
                        L.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
            }
            if (Settings.GetString(AcceptedKey, "") == Model) return true;
            var answer = MessageBox.Show(
                L.T("This program has only been tested on the Gigabyte GAMING A16 CVH.\n\nYour laptop: " + name +
                    "\n\nOn other models the fan commands may do nothing, or may behave differently and cause overheating. " +
                    "If you continue, watch temperatures and fan speed (RPM), and close the program if a fan stops.\n\nContinue at your own risk?",
                    "Bu program yalnızca Gigabyte GAMING A16 CVH üzerinde denendi.\n\nLaptopun: " + name +
                    "\n\nBaşka modellerde fan komutları işe yaramayabilir veya farklı davranıp aşırı ısınmaya yol açabilir. " +
                    "Devam edersen sıcaklıkları ve fan devirlerini (RPM) izle, bir fan durursa programı kapat.\n\nSorumluluğu alıp devam etmek istiyor musun?"),
                L.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return false;
            Settings.Set(AcceptedKey, Model);
            return true;
        }
    }
}
