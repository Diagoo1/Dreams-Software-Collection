using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

namespace Dreams.Core
{
    /// <summary>What the copy with administrator rights can be asked to do. Nothing outside this list exists for it.</summary>
    public enum AdminTask { Hello, Install, InstallWithDesktop, Uninstall, StartupOn, StartupOff, TweakOn, TweakOff, TweakBack, CleanScan, Clean, DnsSet, DnsFlush, NetReset, RunSetup, CareBegin, CareLook }

    public sealed class AdminException : Exception { public AdminException(string message) : base(message) { } }

    /// <summary>
    /// The window runs as a normal user. The first task that needs an administrator starts a second, hidden copy of the same EXE,
    /// Windows asks once, and that copy stays until the window closes. They talk through a pipe that only these two processes can use.
    /// </summary>
    public sealed class AdminSession : IDisposable
    {
        private readonly SemaphoreSlim _one = new SemaphoreSlim(1, 1);
        private readonly string _exe;
        private readonly bool _elevate;
        private NamedPipeServerStream _pipe;
        private StreamReader _in;
        private StreamWriter _out;

        public AdminSession(string exe, bool elevate = true) => (_exe, _elevate) = (exe, elevate);

        public bool IsOpen => _pipe?.IsConnected == true;

        /// <summary>False if the user said no to Windows.</summary>
        public async Task<bool> Run(AdminTask task, string subject = "") => await Ask(task, subject).ConfigureAwait(false) != null;

        /// <summary>The answer of a task that has one; null if the user said no to Windows.</summary>
        public async Task<string> Ask(AdminTask task, string subject = "")
        {
            await _one.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!IsOpen && !await Task.Run(() => Open()).ConfigureAwait(false)) return null;
                string answer;
                try
                {
                    await _out.WriteLineAsync(task + " " + Uri.EscapeDataString(subject)).ConfigureAwait(false);
                    answer = await _in.ReadLineAsync().ConfigureAwait(false);
                }
                catch (IOException ex) { Close(); throw new AdminException(ex.Message); }
                if (answer == null) { Close(); throw new AdminException("The administrator copy closed."); }
                if (answer != "ok" && !answer.StartsWith("ok ")) throw new AdminException(answer);
                return answer.Length > 3 ? answer.Substring(3) : "";
            }
            finally { _one.Release(); }
        }

        private bool Open()
        {
            Close();
            string name = "Dreams-" + Guid.NewGuid().ToString("N");
            var rules = new PipeSecurity();
            // The administrator may be another account than the one that is signed in
            rules.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
            rules.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
            rules.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
            var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, rules);
            try
            {
                var start = new ProcessStartInfo(_exe, $"--worker {name} {Process.GetCurrentProcess().Id}") { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden };
                if (_elevate) start.Verb = "runas";
                Process worker;
                try { worker = Process.Start(start); }
                catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { pipe.Dispose(); return false; } // the user said no

                using (worker)
                {
                    if (!pipe.WaitForConnectionAsync().Wait(20000)) throw new AdminException("The administrator copy did not answer.");
                    if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out uint client) || client != worker.Id)
                        throw new AdminException("Another program tried to answer.");
                }
                (_pipe, _in, _out) = (pipe, new StreamReader(pipe), new StreamWriter(pipe) { AutoFlush = true });
                return true;
            }
            catch { pipe.Dispose(); throw; }
        }

        private void Close()
        {
            _pipe?.Dispose();
            (_pipe, _in, _out) = (null, null, null);
        }

        public void Dispose() => Close();

        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetNamedPipeClientProcessId(IntPtr pipe, out uint id);
    }

    /// <summary>The other side: the copy with rights.</summary>
    public static class AdminWorker
    {
        public static bool IsAdmin
        {
            get { using (var me = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator); }
        }

        public static int Run(string pipeName, int parent, string exe, string version)
        {
            using (var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.None, TokenImpersonationLevel.Anonymous))
            {
                pipe.Connect(10000);
                if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out uint server) || server != parent) return 2;
                var reader = new StreamReader(pipe);
                var writer = new StreamWriter(pipe) { AutoFlush = true };
                try
                {
                    for (string line; (line = reader.ReadLine()) != null;) writer.WriteLine(Do(line, exe, version));
                }
                catch (IOException) { } // the window closed
                Care.Real.Wait();
                return 0;
            }
        }

        private static string Do(string line, string exe, string version)
        {
            try
            {
                if (!IsAdmin) return "No administrator rights.";
                int space = line.IndexOf(' ');
                string subject = space < 0 ? "" : Uri.UnescapeDataString(line.Substring(space + 1));
                if (space >= 0) line = line.Substring(0, space);
                if (!Enum.TryParse(line, out AdminTask task) || !Enum.IsDefined(typeof(AdminTask), task)) return "Unknown task.";
                string answer = "";
                switch (task)
                {
                    case AdminTask.CleanScan: answer = Cleaner.Real.Scan(MachinePlace(subject)).Pack(); break;
                    case AdminTask.Clean: answer = Cleaner.Real.Clean(MachinePlace(subject)).Pack(); break;
                    case AdminTask.Install: Installer.Install(InstallPlace.Machine, exe, version, false); break;
                    case AdminTask.InstallWithDesktop: Installer.Install(InstallPlace.Machine, exe, version, true); break;
                    // Set takes only what is in the startup list of Windows at this moment
                    case AdminTask.StartupOn: Startup.Machine.Set(subject, true); break;
                    case AdminTask.StartupOff: Startup.Machine.Set(subject, false); break;
                    case AdminTask.TweakOn: Machine(subject); Tweaks.Real.Set(subject, true); break;
                    case AdminTask.TweakOff: Machine(subject); Tweaks.Real.Set(subject, false); break;
                    case AdminTask.TweakBack:
                        var parts = subject.Split(new[] { '\n' }, 2);
                        Machine(parts[0]);
                        Tweaks.Real.Restore(parts[0], parts[1]);
                        break;
                    // Set takes only a connection that is here now, and only addresses
                    case AdminTask.DnsSet:
                        var dns = subject.Split(new[] { '\n' }, 2);
                        Network.Real.Set(dns[0], dns[1]);
                        break;
                    case AdminTask.DnsFlush: if (!Network.Real.Flush()) throw new InvalidOperationException("Windows did not clear it."); break;
                    case AdminTask.NetReset: Network.Real.Reset(); break;
                    // Begin takes only the names of its own three jobs
                    case AdminTask.CareBegin: Care.Real.Begin(subject); break;
                    case AdminTask.CareLook: answer = Care.Real.Look(); break;
                    // One installer from the user's own folder, after the user has chosen it in the window
                    case AdminTask.RunSetup: answer = Offline.Run(subject).ToString(); break;
                    case AdminTask.Uninstall: Installer.Uninstall(InstallPlace.Machine); break;
                }
                return answer.Length == 0 ? "ok" : "ok " + answer;
            }
            catch (Exception ex)
            {
                Log.Error("Admin " + line, ex);
                return ex.Message.Replace('\r', ' ').Replace('\n', ' ');
            }
        }

        private static CleanJob MachinePlace(string id) { var job = Cleaner.Get(id); return job.Machine ? job : throw new InvalidOperationException("This place belongs to one user."); }

        // The administrator may be another person, whose own settings are not the ones to change
        private static void Machine(string id) { if (Array.Find(Tweaks.All, t => t.Id == id)?.Machine != true) throw new InvalidOperationException("This tweak belongs to one user."); }

        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetNamedPipeServerProcessId(IntPtr pipe, out uint id);
    }
}
