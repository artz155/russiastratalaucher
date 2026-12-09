// PolyStrata Launcher - hardware detection (no fixed 32 GB assumptions).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

public class HardwareInfo
{
    public string CpuName = "неизвестно";
    public int Cores;
    public int Logical;
    public long RamTotalMib;
    public long RamFreeMib;
    public string GpuName = "не обнаружена";
    public double VramTotalMib;
    public double VramUsedMib;
    public string Driver = "";
    public long DiskFreeMib;
    public string DiskLabel = "C:";
    public string OsName = "";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private class MEMORYSTATUSEX
    {
        public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

    private static HardwareInfo cached;

    public static HardwareInfo Detect(bool force)
    {
        if (cached != null && !force) { cached.Refresh(); return cached; }
        HardwareInfo h = new HardwareInfo();
        try
        {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                "SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
            {
                foreach (ManagementObject o in s.Get())
                {
                    h.CpuName = Convert.ToString(o["Name"]).Trim();
                    h.Cores = Convert.ToInt32(o["NumberOfCores"]);
                    h.Logical = Convert.ToInt32(o["NumberOfLogicalProcessors"]);
                    break;
                }
            }
        }
        catch { }
        if (h.Logical <= 0) h.Logical = Environment.ProcessorCount;
        if (h.Cores <= 0) h.Cores = Math.Max(1, h.Logical / 2);
        h.ReadRam();
        h.ReadGpu();
        try { h.OsName = Environment.OSVersion.VersionString; } catch { }
        h.ReadDisk();
        cached = h;
        return h;
    }

    public void Refresh()
    {
        ReadRam();
        ReadDisk();
    }

    private void ReadRam()
    {
        try
        {
            MEMORYSTATUSEX m = new MEMORYSTATUSEX();
            if (GlobalMemoryStatusEx(m))
            {
                RamTotalMib = (long)(m.ullTotalPhys / (1024UL * 1024UL));
                RamFreeMib = (long)(m.ullAvailPhys / (1024UL * 1024UL));
            }
        }
        catch { }
        if (RamTotalMib <= 0)
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "SELECT TotalPhysicalMemory FROM Win32_ComputerSystem"))
                    foreach (ManagementObject o in s.Get())
                        RamTotalMib = (long)(Convert.ToUInt64(o["TotalPhysicalMemory"]) / (1024UL * 1024UL));
            }
            catch { }
        }
    }

    private void ReadGpu()
    {
        try
        {
            string smi = FindNvidiaSmi();
            if (smi != null)
            {
                ProcessStartInfo psi = new ProcessStartInfo(smi,
                    "--query-gpu=name,memory.total,memory.used,driver_version --format=csv,noheader,nounits");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string line = p.StandardOutput.ReadLine();
                    p.WaitForExit(4000);
                    if (!string.IsNullOrEmpty(line))
                    {
                        string[] parts = line.Split(',');
                        if (parts.Length >= 3)
                        {
                            GpuName = parts[0].Trim();
                            double.TryParse(parts[1].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out VramTotalMib);
                            double.TryParse(parts[2].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out VramUsedMib);
                            if (parts.Length >= 4) Driver = parts[3].Trim();
                            if (VramTotalMib > 0) return;
                        }
                    }
                }
            }
        }
        catch { }
        try
        {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                "SELECT Name, AdapterRAM FROM Win32_VideoController"))
            {
                foreach (ManagementObject o in s.Get())
                {
                    string name = Convert.ToString(o["Name"]);
                    if (name.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    GpuName = name.Trim();
                    try { VramTotalMib = Convert.ToDouble(o["AdapterRAM"]) / (1024.0 * 1024.0); } catch { }
                    break;
                }
            }
        }
        catch { }
    }

    private void ReadDisk()
    {
        try
        {
            string root = Path.GetPathRoot(Paths.ModelsRoot);
            if (string.IsNullOrEmpty(root)) root = "C:\\";
            DriveInfo d = new DriveInfo(root);
            DiskLabel = d.Name.TrimEnd('\\');
            DiskFreeMib = d.AvailableFreeSpace / (1024L * 1024L);
        }
        catch { }
    }

    private static string FindNvidiaSmi()
    {
        string windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string p = Path.Combine(windir, "System32", "nvidia-smi.exe");
        if (File.Exists(p)) return p;
        foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            try
            {
                if (dir.Trim() == "") continue;
                string q = Path.Combine(dir.Trim(), "nvidia-smi.exe");
                if (File.Exists(q)) return q;
            }
            catch { }
        }
        return null;
    }

    public bool IsNvidia
    {
        get { return GpuName.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0; }
    }

    public string Summary
    {
        get
        {
            return string.Format("{0} · {1} ядер / {2} потоков · RAM {3} · {4} {5}",
                CpuName, Cores, Logical, Theme.FormatMib(RamTotalMib), GpuName,
                VramTotalMib > 0 ? Theme.FormatMib(VramTotalMib) : "");
        }
    }
}
