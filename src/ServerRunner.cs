// PolyStrata Launcher - server process, log tailing and HTTP helpers.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

public class LogLineEventArgs : EventArgs
{
    public string Text;
    public bool Engine;
    public LogLineEventArgs(string text, bool engine) { Text = text; Engine = engine; }
}

public class ServerRunner
{
    private Process proc;
    private Thread engineTail;
    private volatile bool tailing;
    private FileStream tailStream;
    private long tailPos;
    private readonly object writeLock = new object();
    public int Port = 8080;
    public string LastError = "";
    public event EventHandler<LogLineEventArgs> Line;

    public bool Running
    {
        get
        {
            try { return proc != null && !proc.HasExited; }
            catch { return false; }
        }
    }

    public int Pid
    {
        get
        {
            try { return proc != null && !proc.HasExited ? proc.Id : 0; }
            catch { return 0; }
        }
    }

    public int ExitCode
    {
        get
        {
            try { return proc != null && proc.HasExited ? proc.ExitCode : -9999; }
            catch { return -9999; }
        }
    }

    public string BaseUrl { get { return "http://127.0.0.1:" + Port; } }

    public void Start(string python, string serverScript, string configPath, int port, string workDir)
    {
        Stop();
        Port = port;
        LastError = "";
        try
        {
            if (!File.Exists(python)) throw new FileNotFoundException("Не найден Python окружения: " + python);
            if (!File.Exists(serverScript)) throw new FileNotFoundException("Не найден server.py: " + serverScript);
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = python;
            psi.Arguments = ArgBuilder.Quote(serverScript) + " --engine strata --config " +
                            ArgBuilder.Quote(configPath) + " --port " + port;
            psi.WorkingDirectory = workDir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.RedirectStandardInput = false;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            psi.EnvironmentVariables["PYTHONUTF8"] = "1";

            proc = new Process();
            proc.StartInfo = psi;
            proc.EnableRaisingEvents = true;
            proc.OutputDataReceived += delegate (object s, DataReceivedEventArgs e)
            {
                if (e.Data != null) Emit(e.Data, false);
            };
            proc.ErrorDataReceived += delegate (object s, DataReceivedEventArgs e)
            {
                if (e.Data != null) Emit(e.Data, false);
            };
            proc.Exited += delegate
            {
                Emit("[лаунчер] процесс сервера завершился, код " + SafeExitCode(), false);
            };
            AppendLog("");
            AppendLog("=== Запуск " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===");
            if (!proc.Start()) throw new InvalidOperationException("Не удалось запустить процесс.");
            WinJob.Assign(proc.Handle);
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            StartEngineTail();
        }
        catch (Exception e)
        {
            LastError = e.Message;
            Emit("[лаунчер] ОШИБКА запуска: " + e.Message, false);
        }
    }

    private int SafeExitCode()
    {
        try { return proc != null && proc.HasExited ? proc.ExitCode : -1; }
        catch { return -1; }
    }

    private void Emit(string text, bool engine)
    {
        AppendLog(text);
        EventHandler<LogLineEventArgs> h = Line;
        if (h != null)
        {
            try { h(this, new LogLineEventArgs(text, engine)); } catch { }
        }
    }

    private void AppendLog(string text)
    {
        try
        {
            lock (writeLock)
            {
                using (StreamWriter w = new StreamWriter(Paths.ServerLog, true, new UTF8Encoding(false)))
                    w.WriteLine(text);
            }
        }
        catch { }
    }

    private void StartEngineTail()
    {
        StopEngineTail();
        try
        {
            if (File.Exists(Paths.EngineLog))
            {
                tailStream = new FileStream(Paths.EngineLog, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                tailPos = tailStream.Length;
            }
            else
            {
                tailPos = 0;
            }
        }
        catch { tailStream = null; }
        tailing = true;
        engineTail = new Thread(TailLoop);
        engineTail.IsBackground = true;
        engineTail.Name = "engine-log-tail";
        engineTail.Start();
    }

    private void TailLoop()
    {
        Decoder dec = Encoding.UTF8.GetDecoder();
        char[] buf = new char[8192];
        byte[] bytes = new byte[16384];
        StringBuilder partial = new StringBuilder();
        while (tailing)
        {
            try
            {
                if (tailStream == null)
                {
                    if (File.Exists(Paths.EngineLog))
                    {
                        tailStream = new FileStream(Paths.EngineLog, FileMode.Open, FileAccess.Read,
                            FileShare.ReadWrite | FileShare.Delete);
                        tailPos = 0;
                    }
                }
                if (tailStream != null)
                {
                    if (tailStream.Length < tailPos) tailPos = 0;
                    if (tailStream.Length > tailPos)
                    {
                        tailStream.Seek(tailPos, SeekOrigin.Begin);
                        int n = tailStream.Read(bytes, 0, bytes.Length);
                        if (n > 0)
                        {
                            tailPos += n;
                            int chars = dec.GetChars(bytes, 0, n, buf, 0, false);
                            partial.Append(buf, 0, chars);
                            string all = partial.ToString();
                            int lastNl = all.LastIndexOf('\n');
                            if (lastNl >= 0)
                            {
                                string complete = all.Substring(0, lastNl);
                                partial.Length = 0;
                                partial.Append(all.Substring(lastNl + 1));
                                foreach (string line in complete.Split('\n'))
                                {
                                    string clean = line.TrimEnd('\r');
                                    if (clean.Length > 0) Emit(clean, true);
                                }
                            }
                            if (partial.Length > 32768) partial.Length = 0;
                        }
                    }
                }
            }
            catch { }
            Thread.Sleep(400);
        }
    }

    private void StopEngineTail()
    {
        tailing = false;
        if (engineTail != null)
        {
            try { engineTail.Join(1200); } catch { }
            engineTail = null;
        }
        try { if (tailStream != null) tailStream.Dispose(); } catch { }
        tailStream = null;
    }

    public void Stop()
    {
        StopEngineTail();
        if (proc == null) return;
        try
        {
            if (!proc.HasExited)
            {
                Emit("[лаунчер] остановка сервера и движка…", false);
                KillTree(proc.Id, false);
                if (!proc.WaitForExit(8000))
                {
                    KillTree(proc.Id, true);
                    try { proc.WaitForExit(4000); } catch { }
                }
            }
        }
        catch { }
        try { proc.Dispose(); } catch { }
        proc = null;
    }

    public static void KillTree(int pid, bool force)
    {
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo("taskkill",
                "/PID " + pid + " /T" + (force ? " /F" : ""));
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            using (Process p = Process.Start(psi))
            {
                p.StandardOutput.ReadToEnd();
                p.WaitForExit(6000);
            }
        }
        catch { }
    }

    public static void KillStrayEngine()
    {
        try
        {
            foreach (Process p in Process.GetProcessesByName("strata-poly"))
            {
                try
                {
                    string path = p.MainModule.FileName;
                    if (path != null && path.IndexOf(@"\polystrat\", StringComparison.OrdinalIgnoreCase) >= 0)
                        KillTree(p.Id, true);
                }
                catch { }
            }
        }
        catch { }
    }

    public static bool PortInUse(int port)
    {
        try
        {
            using (System.Net.Sockets.TcpClient c = new System.Net.Sockets.TcpClient())
            {
                IAsyncResult ar = c.BeginConnect("127.0.0.1", port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(300)) return false;
                c.EndConnect(ar);
                return true;
            }
        }
        catch { return false; }
    }
}

internal static class WinJob
{
    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string lpName);

    [DllImport("kernel32.dll")]
    private static extern bool SetInformationJobObject(IntPtr hJob, int infoClass,
        ref JOBOBJECT_EXTENDED_LIMIT_INFORMATION info, uint infoLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

    private const int JobObjectExtendedLimitInformation = 9;
    private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;
    private static IntPtr job = IntPtr.Zero;

    public static void Assign(IntPtr processHandle)
    {
        try
        {
            if (job == IntPtr.Zero)
            {
                job = CreateJobObject(IntPtr.Zero, null);
                if (job == IntPtr.Zero) return;
                JOBOBJECT_EXTENDED_LIMIT_INFORMATION info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
                info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
                SetInformationJobObject(job, JobObjectExtendedLimitInformation, ref info,
                    (uint)Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION)));
            }
            AssignProcessToJobObject(job, processHandle);
        }
        catch { }
    }
}

public static class Http
{
    public static string Get(string url, int timeoutMs)
    {
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
        req.Timeout = timeoutMs;
        req.ReadWriteTimeout = timeoutMs;
        req.Proxy = null;
        req.KeepAlive = false;
        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
        using (Stream s = resp.GetResponseStream())
        using (StreamReader r = new StreamReader(s, Encoding.UTF8))
            return r.ReadToEnd();
    }

    public static string PostJson(string url, string body, int timeoutMs)
    {
        byte[] data = Encoding.UTF8.GetBytes(body);
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
        req.Method = "POST";
        req.ContentType = "application/json; charset=utf-8";
        req.ContentLength = data.Length;
        req.Timeout = timeoutMs;
        req.ReadWriteTimeout = timeoutMs;
        req.Proxy = null;
        req.KeepAlive = false;
        using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
        using (Stream s = resp.GetResponseStream())
        using (StreamReader r = new StreamReader(s, Encoding.UTF8))
            return r.ReadToEnd();
    }

    public static string TryGet(string url, int timeoutMs)
    {
        try { return Get(url, timeoutMs); }
        catch { return null; }
    }
}
