// ghost.ggCHECKER — однофайловый лаунчер: распаковка комплекта в %LOCALAPPDATA%\ghost.ggCHECKER и запуск приложения.

using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

static class Launcher
{
    const string Build = "9C4E2A7F1B6D8053";
    const string Title = "ghost.ggCHECKER";
    const string Engine = "ghost.ggCHECKER.exe";

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 2 && args[0] == "--verify-extract")
            {
                string target = Path.GetFullPath(args[1]);
                if (Directory.Exists(target)) throw new IOException("Choose a new verification directory.");
                Extract(target);
                return Complete(target) ? 0 : 2;
            }

            string parent = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Title);
            string folder = Path.Combine(parent, Build);
            using (var gate = new Mutex(false, @"Local\ghost.ggCHECKER-" + Build))
            {
                bool locked;
                try { locked = gate.WaitOne(TimeSpan.FromSeconds(90)); }
                catch (AbandonedMutexException) { locked = true; }
                if (!locked) throw new IOException("Другой экземпляр ещё распаковывает чекер.");
                try
                {
                    if (!Complete(folder))
                    {
                        string staging = folder + "-" + Guid.NewGuid().ToString("N");
                        try
                        {
                            Extract(staging);
                            if (!Complete(staging)) throw new IOException("Встроенный комплект неполный.");
                            if (Directory.Exists(folder))
                                folder = folder + "-" + Guid.NewGuid().ToString("N");
                            Directory.Move(staging, folder);
                        }
                        finally
                        {
                            if (Directory.Exists(staging)) Directory.Delete(staging, true);
                        }
                    }
                    Process.Start(new ProcessStartInfo(Path.Combine(folder, Engine))
                    {
                        WorkingDirectory = folder,
                        UseShellExecute = true
                    });
                }
                finally { gate.ReleaseMutex(); }
            }
            return 0;
        }
        catch (Exception error)
        {
            if (args.Length == 0) MessageBox.Show(error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    static bool Complete(string folder)
    {
        return File.Exists(Path.Combine(folder, Engine))
            && File.Exists(Path.Combine(folder, @"data\database.json"))
            && File.Exists(Path.Combine(folder, @"Apps\EasyCheatDetector.exe"))
            && File.Exists(Path.Combine(folder, ".ghost-build"));
    }

    static void Extract(string folder)
    {
        Directory.CreateDirectory(folder);
        string extractor = Path.Combine(Environment.SystemDirectory, "tar.exe");
        if (!File.Exists(extractor))
            throw new FileNotFoundException("Для распаковки нужен штатный tar.exe из Windows 10 или 11.", extractor);
        var options = new ProcessStartInfo(extractor, "-xJf -")
        {
            WorkingDirectory = folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true
        };
        using (var archive = Assembly.GetExecutingAssembly().GetManifestResourceStream("checker.payload"))
        using (var process = Process.Start(options))
        {
            var errors = process.StandardError.ReadToEndAsync();
            try
            {
                using (var input = process.StandardInput.BaseStream) archive.CopyTo(input);
                process.WaitForExit();
                if (process.ExitCode != 0) throw new InvalidDataException(errors.Result);
            }
            finally
            {
                if (!process.HasExited) { process.Kill(); process.WaitForExit(); }
            }
        }
        File.WriteAllText(Path.Combine(folder, ".ghost-build"), Build);
    }
}
