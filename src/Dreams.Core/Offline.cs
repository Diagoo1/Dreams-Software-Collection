using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Dreams.Core
{
    /// <summary>What made an installer; that decides how it is told to be silent.</summary>
    public enum SetupKind { Unknown, Msi, Inno, Nsis, Burn, Own }

    public sealed class Setup
    {
        public string Name, Category, File, Arguments = "";
        public SetupKind Kind;
        public long Bytes;
        public string Id => File;
    }

    /// <summary>
    /// The user's own installers, in a folder for each kind of program. Needs no internet. In a category, every EXE or MSI is one program,
    /// and every folder is one program too: its setup.exe or install.exe, or else the first EXE or MSI in it.
    /// </summary>
    public sealed class Offline
    {
        public static readonly string[] Categories = { "Compression", "Design", "Drivers", "Gaming", "Internet", "Media", "Office", "PDF", "Security", "System", "Tools", "Utilities" };
        private const string ReadMe = "README.txt";

        /// <summary>A test runs the installers as they are.</summary>
        public static bool NeedsAdmin = true;

        public string Root;
        public Offline(string root) => Root = root;

        public bool IsHere => Directory.Exists(Root);

        public void Create()
        {
            foreach (string c in Categories) Directory.CreateDirectory(Path.Combine(Root, c));
            string file = Path.Combine(Root, ReadMe);
            if (!File.Exists(file)) File.WriteAllText(file, string.Join(Environment.NewLine,
                "ضع ملف التثبيت (exe أو msi) داخل مجلد القسم المناسب، أو ضع مجلد البرنامج كاملا إن كان له أكثر من ملف.",
                "يتعرف Dreams على أشهر أنواع ملفات التثبيت ويشغلها بصمت. الملفات الصامتة من نفسها تعمل كما هي.",
                "لكتابة أوامر خاصة ببرنامج: أنشئ بجانبه ملفا بالاسم نفسه ينتهي بـ .args.txt واكتب الأوامر فيه، مثل /S",
                "",
                "Put an installer (exe or msi) into the folder of its category, or the whole folder of a program that has several files.",
                "Dreams knows the most common kinds of installers and runs them silently. Files that are silent by themselves run as they are.",
                "To give a program its own switches, put a file with the same name ending in .args.txt beside it and write them there, such as /S",
                ""), Encoding.UTF8);
        }

        /// <summary>Folders the user has added are categories too.</summary>
        public List<Setup> Read()
        {
            var all = new List<Setup>();
            if (!IsHere) return all;
            foreach (string folder in Directory.GetDirectories(Root).OrderBy(x => { int i = Array.IndexOf(Categories, Path.GetFileName(x)); return i < 0 ? 99 : i; }).ThenBy(x => x, StringComparer.CurrentCultureIgnoreCase))
            {
                try
                {
                    foreach (string file in Setups(folder)) all.Add(Of(file, Path.GetFileNameWithoutExtension(file), folder));
                    foreach (string own in Directory.GetDirectories(folder))
                    {
                        var files = Setups(own).ToList();
                        string first = files.Find(f => Is(f, "setup")) ?? files.Find(f => Is(f, "install")) ?? files.FirstOrDefault();
                        if (first != null) all.Add(Of(first, Path.GetFileName(own), folder));
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Log.Error("Offline " + Path.GetFileName(folder), ex); }
            }
            return all;
        }

        private static bool Is(string file, string name) => Path.GetFileNameWithoutExtension(file).Equals(name, StringComparison.OrdinalIgnoreCase);
        private static bool IsSetup(string file) { string e = Path.GetExtension(file); return e.Equals(".exe", StringComparison.OrdinalIgnoreCase) || e.Equals(".msi", StringComparison.OrdinalIgnoreCase); }
        private static IEnumerable<string> Setups(string folder) => Directory.GetFiles(folder).Where(IsSetup).OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase);

        private static Setup Of(string file, string name, string folder)
        {
            var setup = new Setup { File = file, Name = name, Category = Path.GetFileName(folder), Bytes = new FileInfo(file).Length };
            (setup.Kind, setup.Arguments) = Look(file);
            return setup;
        }

        private static (SetupKind, string) Look(string file)
        {
            string own = Path.ChangeExtension(file, ".args.txt");
            if (File.Exists(own)) return (SetupKind.Own, (File.ReadLines(own).FirstOrDefault() ?? "").Trim());
            if (Path.GetExtension(file).Equals(".msi", StringComparison.OrdinalIgnoreCase)) return (SetupKind.Msi, "/qn /norestart");
            // The maker leaves its name in the small program at the front of the file
            var head = new byte[Math.Min(3 << 20, new FileInfo(file).Length)];
            int read = 0;
            using (var stream = File.OpenRead(file)) for (int n; read < head.Length && (n = stream.Read(head, read, head.Length - read)) > 0;) read += n;
            string text = Encoding.GetEncoding(28591).GetString(head, 0, read);
            string Wide(string s) => string.Concat(s.Select(c => c + "\0"));
            if (text.IndexOf(".wixburn", 0, Math.Min(2048, text.Length), StringComparison.Ordinal) >= 0) return (SetupKind.Burn, "/quiet /norestart");
            if (text.IndexOf("Inno Setup", StringComparison.Ordinal) >= 0 || text.IndexOf(Wide("Inno Setup"), StringComparison.Ordinal) >= 0) return (SetupKind.Inno, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-");
            if (text.IndexOf("Nullsoft", StringComparison.Ordinal) >= 0) return (SetupKind.Nsis, "/S");
            return (SetupKind.Unknown, "");
        }

        /// <summary>Runs one installer to its end and returns its code. The file is held meanwhile, so that nothing can take its place.</summary>
        public static int Run(string file)
        {
            if (!Path.IsPathRooted(file) || file.IndexOf('"') >= 0 || !IsSetup(file)) throw new InvalidOperationException("Not an installer.");
            using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var (kind, arguments) = Look(file);
                var start = kind == SetupKind.Msi || Path.GetExtension(file).Equals(".msi", StringComparison.OrdinalIgnoreCase)
                    ? new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "msiexec.exe"), "/i \"" + file + "\" " + arguments)
                    : new ProcessStartInfo(file, arguments);
                start.UseShellExecute = false;
                start.WorkingDirectory = Path.GetDirectoryName(file);
                using (var p = Process.Start(start)) { p.WaitForExit(); return p.ExitCode; }
            }
        }

        /// <summary>The codes that Windows Installer uses, and most others with it.</summary>
        public static InstallResult Read(int code)
        {
            switch (code)
            {
                case 0: return InstallResult.Done;
                case 3010: case 1641: return InstallResult.Restart;
                case 1602: case 1223: return InstallResult.Cancelled;
                case 1618: return InstallResult.InUse;
                case 112: return InstallResult.DiskFull;
                case 1633: case 216: return InstallResult.NotForThisPc;
                case 1638: return InstallResult.Already;
                default: return InstallResult.Failed;
            }
        }
    }
}
