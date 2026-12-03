// Installer EqWin + Equalizer APO. Jalankan dengan /uninstall untuk mencopot.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EqWin
{
    static class Setup
    {
        const string ApoExe = "EqualizerAPO-x64-1.4.2.exe";
        const string ApoSha256 = "7403be7427bbe1936a40dded082829b6e217fc4f5990fee5cba501f0ae055afa";
        const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\EqWin";
        const string Title = "Setup EqWin";

        static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "EqWin");
        static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "EqWin.lnk");

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            try
            {
                if (!Environment.Is64BitOperatingSystem ||
                    Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE", EnvironmentVariableTarget.Machine) != "AMD64")
                    throw new InvalidOperationException("Installer ini hanya untuk Windows 64-bit (x64).");
                if (Process.GetProcessesByName("EqWin").Length > 0)
                    throw new InvalidOperationException("Tutup EqWin dulu, lalu jalankan lagi.");
                if (args.Length > 0 && args[0] == "/uninstall") Uninstall();
                else Install();
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        static RegistryKey Hklm() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); }

        static string ApoValue(string name)
        {
            using (var hklm = Hklm())
            using (var key = hklm.OpenSubKey(@"SOFTWARE\EqualizerAPO"))
                return key == null ? null : key.GetValue(name) as string;
        }

        static void Install()
        {
            bool hasApo = ApoConfig.EngineInstalled(ApoValue("InstallPath"));
            var plan = "Yang akan dipasang:\n\n- EqWin di " + Dir + " (dengan pintasan di Start Menu)\n" +
                (hasApo ? "- Equalizer APO sudah ada, dilewati\n"
                        : "- Equalizer APO 1.4.2 (GPL, oleh Jonas Thedering)\n\n" +
                          "Equalizer APO memasang komponen ke mesin audio Windows, mematikan proteksi audio " +
                          "(DisableProtectedAudioDG), dan perlu restart. Di jendela pemilih perangkat, " +
                          "centang speaker/headphone yang Anda pakai.\n") +
                "\nLanjutkan?";
            if (MessageBox.Show(plan, Title, MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;

            Directory.CreateDirectory(Dir);
            foreach (var name in new[] { "EqWin.exe", "README.md", "NOTICE.txt", "EqualizerAPO-License.txt" })
                Extract(name, Path.Combine(Dir, name));
            var uninstaller = Path.Combine(Dir, "uninstall.exe");
            File.Copy(Application.ExecutablePath, uninstaller, true);
            CreateShortcut(Path.Combine(Dir, "EqWin.exe"));

            using (var hklm = Hklm())
            using (var key = hklm.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", "EqWin");
                key.SetValue("DisplayVersion", Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
                key.SetValue("DisplayIcon", Path.Combine(Dir, "EqWin.exe"));
                key.SetValue("Publisher", "hanafiafan");
                key.SetValue("InstallLocation", Dir);
                key.SetValue("UninstallString", "\"" + uninstaller + "\" /uninstall");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }

            // Dijalankan terakhir karena installer APO bisa langsung me-restart komputer.
            if (!hasApo)
            {
                // Diekstrak ke Program Files (hanya admin yang bisa menulis), bukan ke %TEMP%.
                var apo = Path.Combine(Dir, ApoExe);
                Extract(ApoExe, apo);
                using (var sha = SHA256.Create())
                using (var stream = File.OpenRead(apo))
                    if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() != ApoSha256)
                        throw new InvalidOperationException("File installer Equalizer APO tidak cocok. Dibatalkan.");
                using (var process = Process.Start(apo)) process.WaitForExit();
                File.Delete(apo);
                if (!ApoConfig.EngineInstalled(ApoValue("InstallPath")))
                    throw new InvalidOperationException("EqWin terpasang, tetapi Equalizer APO belum. Jalankan setup ini lagi.");
            }

            MessageBox.Show("Selesai.\n\n" + (hasApo ? "" : "Restart komputer jika belum. Setelah itu ") +
                "buka EqWin dari Start Menu, lalu klik Hubungkan.", Title);
        }

        static void Uninstall()
        {
            if (MessageBox.Show("Copot EqWin?\n\nEqualizer APO tidak ikut dicopot; copot terpisah lewat Settings > Apps.",
                    Title, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            var config = ApoValue("ConfigPath");
            if (config != null && Directory.Exists(config)) ApoConfig.Disconnect(config);
            File.Delete(Shortcut);
            using (var run = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                if (run != null) run.DeleteValue("EqWin", false);
            using (var hklm = Hklm()) hklm.DeleteSubKeyTree(UninstallKey, false);

            // Hanya file milik EqWin yang dihapus; uninstaller menghapus dirinya setelah keluar.
            foreach (var name in new[] { "EqWin.exe", "README.md", "NOTICE.txt", "EqualizerAPO-License.txt", ApoExe })
                File.Delete(Path.Combine(Dir, name));
            MessageBox.Show("EqWin sudah dicopot. Preset Anda masih ada di %APPDATA%\\EqWin.", Title);
            var cmd = "/c ping -n 3 127.0.0.1 >nul & del \"" + Path.Combine(Dir, "uninstall.exe") + "\" & rmdir \"" + Dir + "\"";
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), cmd)
                { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Environment.SystemDirectory });
        }

        static void Extract(string name, string path)
        {
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var target = File.Create(path))
                source.CopyTo(target);
        }

        static void CreateShortcut(string target)
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            var shell = Activator.CreateInstance(type);
            var link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { Shortcut });
            var linkType = link.GetType();
            linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { target });
            linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Dir });
            linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
        }
    }
}
