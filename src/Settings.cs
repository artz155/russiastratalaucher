// PolyStrata Launcher - settings, model library, config and profile persistence.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

public static class Paths
{
    public static string AppDir
    {
        get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); }
    }
    public static string ConfigDir { get { return Path.Combine(AppDir, "config"); } }
    public static string ProfilesDir { get { return Path.Combine(AppDir, "profiles"); } }
    public static string LogsDir { get { return Path.Combine(AppDir, "logs"); } }
    public static string BackupsDir { get { return Path.Combine(ConfigDir, "backups"); } }
    public static string LauncherFile { get { return Path.Combine(ConfigDir, "launcher.json"); } }
    public static string ActiveConfig { get { return Path.Combine(ConfigDir, "active.json"); } }
    public static string ServerLog { get { return Path.Combine(LogsDir, "server.log"); } }
    public static string EngineLog { get { return Path.Combine(LogsDir, "engine.log"); } }
    public static string ModelsRoot { get { return @"C:\models"; } }
    public static string DefaultEngineDir { get { return @"C:\polystrat\stable\PolyStrata-0.2.20-poly.12\terminal"; } }
    public static string DefaultPackDir { get { return @"C:\polystrat\PolyStrata-main\PolyStrata-data\packs\qwen4-qwen4-35b-a3b-q4_k_m"; } }

    public static void Ensure()
    {
        Directory.CreateDirectory(ConfigDir);
        Directory.CreateDirectory(ProfilesDir);
        Directory.CreateDirectory(LogsDir);
        Directory.CreateDirectory(BackupsDir);
    }
}

public class LauncherSettings
{
    public int Version = 1;
    public string EngineDir = "";
    public string ModelPath = "";
    public string DisplayName = "";
    public int Context = 524288;
    public int Threads = 0;
    public string PleMode = "direct";          // auto | ram | direct
    public string KvQuant = "fp16";            // fp16 | q8_0 | q4_0 | nvfp4
    public bool KvResident = false;            // exact KV streaming from host RAM (--kv-resident 1)
    public bool BasinEnabled = false;
    public int BasinResident = 2048;
    public int BasinCap = 8;
    public string BasinIndex = "quest";        // quest | sphere
    public string BasinKvQuant = "int8";       // int8 | wht_int4
    public bool ColdLut = false;
    public bool ColdQ2Lut = false;
    public bool RamExpertsAuto = true;
    public int RamExpertsMib = -1;
    public bool VramPool = false;
    public int VramReserveMib = 0;
    public int RamReserveMib = 0;
    public string ExpertProfile = "";
    public bool VisionEnabled = true;
    public string VisionMmproj = "";
    public string VisionDevice = "cpu";        // cpu | gpu
    public int VisionMaxTokens = 0;            // 0 = default of the reader
    public bool Mtp = true;
    public int Window = 8;
    public int PromptBatch = 1024;
    public int Parallel = 1;
    public int Port = 8080;
    public bool ApiMonitor = true;
    public string ExtraArgs = "";
    public string LastProfile = "Стандартный";

    public static LauncherSettings LoadOrCreate(out bool created, out string note)
    {
        created = false;
        note = "";
        Paths.Ensure();
        if (File.Exists(Paths.LauncherFile))
        {
            try
            {
                string json = File.ReadAllText(Paths.LauncherFile, Encoding.UTF8);
                LauncherSettings s = Json.Deserialize<LauncherSettings>(json);
                if (s != null)
                {
                    s.Normalize();
                    if (ConfigStore.Profiles().Count == 0)
                    {
                        ConfigStore.SaveProfile("Стандартный", s);
                        s.LastProfile = "Стандартный";
                        s.Save();
                    }
                    return s;
                }
            }
            catch (Exception e)
            {
                note = "Файл настроек лаунчера повреждён, создан новый. " + e.Message;
                try { File.Copy(Paths.LauncherFile, Paths.LauncherFile + ".broken", true); } catch { }
            }
        }
        created = true;
        LauncherSettings fresh = CreateDefault(note);
        ConfigStore.SaveProfile("Стандартный", fresh);
        fresh.LastProfile = "Стандартный";
        fresh.Save();
        return fresh;
    }

    public static LauncherSettings CreateDefault(string note)
    {
        LauncherSettings s = new LauncherSettings();
        s.EngineDir = Paths.DefaultEngineDir;
        s.ModelPath = ModelLibrary.FindPreferred();
        s.DisplayName = ModelLibrary.DisplayNameOf(s.ModelPath);
        s.VisionMmproj = ModelLibrary.FindMmproj(s.ModelPath);
        s.VisionEnabled = !string.IsNullOrEmpty(s.VisionMmproj);
        s.VisionDevice = "cpu";
        s.KvResident = false;
        s.BasinEnabled = true;
        s.BasinResident = 2048;
        s.BasinCap = 8;
        s.BasinIndex = "quest";
        s.BasinKvQuant = "int8";
        s.ExpertProfile = Path.Combine(Paths.DefaultPackDir, "expert-profile.txt");
        if (!File.Exists(s.ExpertProfile)) s.ExpertProfile = "";

        // Import the working command line that reached 31.7 tok/s (backup-31tps.json),
        // then change only what the task asks for.
        try
        {
            string backup = Path.Combine(s.EngineDir, "backup-31tps.json");
            if (File.Exists(backup))
            {
                Dictionary<string, object> cfg = Json.Deserialize<Dictionary<string, object>>(
                    File.ReadAllText(backup, Encoding.UTF8));
                object argsObj;
                if (cfg != null && cfg.TryGetValue("args", out argsObj))
                {
                    List<string> args = new List<string>();
                    object[] arr = argsObj as object[];
                    if (arr != null) foreach (object o in arr) if (o != null) args.Add(Convert.ToString(o));
                    for (int i = 0; i < args.Count; i++)
                    {
                        string a = args[i];
                        string v = i + 1 < args.Count ? args[i + 1] : "";
                        if (a == "--threads") { s.Threads = ParseInt(v, 0); i++; }
                        else if (a == "--expert-profile") { s.ExpertProfile = v; i++; }
                        else if (a == "--ple-direct") { s.PleMode = "direct"; }
                        else if (a == "--cold-lut") { s.ColdLut = true; }
                        else if (a == "--cold-q2-lut") { s.ColdLut = true; s.ColdQ2Lut = true; }
                        else if (a == "--kv") { s.KvQuant = v; i++; }
                        else if (a == "--window") { s.Window = ParseInt(v, 8); i++; }
                        else if (a == "--prompt-batch") { s.PromptBatch = ParseInt(v, 1024); i++; }
                        else if (a == "--ram-experts-mib") { s.RamExpertsAuto = false; s.RamExpertsMib = ParseInt(v, -1); i++; }
                        else if (a == "--vram-reserve-mib") { s.VramReserveMib = ParseInt(v, 0); i++; }
                        else if (a == "--vram-pool") { s.VramPool = true; }
                        else if (a == "--basinkv") { s.BasinEnabled = true; }
                    }
                }
            }
        }
        catch { }

        // Required changes: new model, 512K context, PLE direct, API monitor, port 8080, one parallel request.
        s.Context = 524288;
        s.PleMode = "direct";
        s.ApiMonitor = true;
        s.Port = 8080;
        s.Parallel = 1;
        s.ModelPath = ModelLibrary.FindPreferred();
        s.DisplayName = ModelLibrary.DisplayNameOf(s.ModelPath);
        s.VisionMmproj = ModelLibrary.FindMmproj(s.ModelPath);
        s.VisionEnabled = !string.IsNullOrEmpty(s.VisionMmproj);
        s.Normalize();
        return s;
    }

    private static int ParseInt(string s, int def)
    {
        int v;
        if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
        return def;
    }

    public void Normalize()
    {
        if (Context < 4096) Context = 4096;
        if (Context > 1048576) Context = 1048576;
        if (Window < 1) Window = 1;
        if (Window > 64) Window = 64;
        if (Threads < 0) Threads = 0;
        if (Parallel < 1) Parallel = 1;
        if (Parallel > 16) Parallel = 16;
        if (Port < 1 || Port > 65535) Port = 8080;
        if (RamReserveMib < 0) RamReserveMib = 0;
        if (VramReserveMib < 0) VramReserveMib = 0;
        if (BasinResident < 256) BasinResident = 256;
        if (BasinCap < 1) BasinCap = 1;
        if (BasinCap > 64) BasinCap = 64;
        if (string.IsNullOrEmpty(PleMode)) PleMode = "direct";
        if (string.IsNullOrEmpty(KvQuant)) KvQuant = "fp16";
        if (string.IsNullOrEmpty(BasinIndex)) BasinIndex = "quest";
        if (string.IsNullOrEmpty(BasinKvQuant)) BasinKvQuant = "int8";
        if (string.IsNullOrEmpty(VisionDevice)) VisionDevice = "cpu";
        if (VisionDevice != "gpu") VisionDevice = "cpu";
        if (VisionMaxTokens < 0) VisionMaxTokens = 0;
        if (VisionMaxTokens > 16384) VisionMaxTokens = 16384;
        if (string.IsNullOrEmpty(VisionMmproj)) VisionMmproj = ModelLibrary.FindMmproj(ModelPath);
        if (BasinEnabled) KvResident = false;
        if (PromptBatch < 0) PromptBatch = 0;
        if (string.IsNullOrEmpty(EngineDir)) EngineDir = Paths.DefaultEngineDir;
    }

    public void Save()
    {
        Paths.Ensure();
        if (File.Exists(Paths.LauncherFile))
        {
            try { File.Copy(Paths.LauncherFile, Paths.LauncherFile + ".bak", true); } catch { }
        }
        File.WriteAllText(Paths.LauncherFile, Json.PrettyObject(this), new UTF8Encoding(false));
    }

    public LauncherSettings Clone()
    {
        return Json.Deserialize<LauncherSettings>(Json.Serialize(this));
    }
}

public class ModelEntry
{
    public string Path;
    public string Name;
    public long SizeBytes;
    public override string ToString() { return Name; }
}

public static class ModelLibrary
{
    public static List<ModelEntry> Scan()
    {
        List<ModelEntry> list = new List<ModelEntry>();
        string root = Paths.ModelsRoot;
        if (!Directory.Exists(root)) return list;
        try
        {
            foreach (string f in Directory.GetFiles(root, "*.gguf", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(f);
                if (name.StartsWith("mmproj", StringComparison.OrdinalIgnoreCase)) continue;
                int of = name.IndexOf("-of-", StringComparison.OrdinalIgnoreCase);
                if (of > 0)
                {
                    int dash = name.LastIndexOf('-', of - 1);
                    string part = dash > 0 ? name.Substring(dash + 1, of - dash - 1) : "";
                    if (part != "00001") continue;          // only the first shard is the entry point
                }
                FileInfo fi = new FileInfo(f);
                ModelEntry e = new ModelEntry();
                e.Path = f;
                e.SizeBytes = fi.Length;
                e.Name = DisplayNameOf(f) + "  ·  " + Theme.FormatBytes(fi.Length);
                list.Add(e);
            }
        }
        catch { }
        list.Sort(delegate (ModelEntry a, ModelEntry b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
        return list;
    }

    public static string FindPreferred()
    {
        foreach (ModelEntry e in Scan())
        {
            string n = Path.GetFileName(e.Path);
            if (n.IndexOf("UD-Q4_K_M-00001-of-00002.gguf", StringComparison.OrdinalIgnoreCase) >= 0)
                return e.Path;
            if (n.IndexOf("SC117", StringComparison.OrdinalIgnoreCase) >= 0 &&
                n.IndexOf("00001-of-", StringComparison.OrdinalIgnoreCase) >= 0)
                return e.Path;
        }
        List<ModelEntry> all = Scan();
        if (all.Count > 0) return all[0].Path;
        return "";
    }

    public static bool IsSplitFirstShard(string path)
    {
        return Path.GetFileName(path).IndexOf("00001-of-", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static string FindMmproj(string modelPath)
    {
        try
        {
            if (string.IsNullOrEmpty(modelPath)) return "";
            string dir = Path.GetDirectoryName(modelPath);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return "";
            string[] files = Directory.GetFiles(dir, "mmproj*.gguf");
            if (files.Length == 0) return "";
            foreach (string f in files)
                if (Path.GetFileName(f).IndexOf("BF16", StringComparison.OrdinalIgnoreCase) >= 0) return f;
            return files[0];
        }
        catch { return ""; }
    }

    public static string SiblingShard(string path, int index)
    {
        string dir = Path.GetDirectoryName(path);
        string name = Path.GetFileName(path);
        int of = name.IndexOf("-of-", StringComparison.OrdinalIgnoreCase);
        if (of < 0) return null;
        int dash = name.LastIndexOf('-', of - 1);
        if (dash < 0) return null;
        string prefix = name.Substring(0, dash + 1);
        string total = name.Substring(of + 4, 5);
        string candidate = prefix + index.ToString("00000") + "-of-" + total + ".gguf";
        string p = Path.Combine(dir, candidate);
        return File.Exists(p) ? p : null;
    }

    public static string DisplayNameOf(string path)
    {
        if (string.IsNullOrEmpty(path)) return "модель не выбрана";
        string name = Path.GetFileName(path);
        name = name.Replace(".gguf", "");
        int of = name.IndexOf("-00001-of-", StringComparison.OrdinalIgnoreCase);
        if (of > 0) name = name.Substring(0, of);
        return name;
    }
}

public class BuildResult
{
    public List<string> Args = new List<string>();
    public Dictionary<string, object> ServerConfig = new Dictionary<string, object>();
    public List<string> Warnings = new List<string>();
    public string ModelPath = "";
    public string ConfigPath = "";
    public string PythonPath = "";
    public string ServerScript = "";
    public string EngineExe = "";
    public string EngineDir = "";
}

public static class ArgBuilder
{
    public static readonly string[] KnownFlags = new string[] {
        "--model","--max-context","--threads","--vram-reserve-mib","--vram-pool","--layer-split","--expert-gpu",
        "--expert-gpu-reserve-mib","--expert-profile","--no-gpu-experts","--any-node","--pin-workers","--window",
        "--lookup","--no-draft","--draft-model","--dflash2","--draft-vocab","--draft-vocab-file","--draft-head-q4",
        "--no-graphs","--kv-whole","--kv-resident","--basinkv","--kv-sparse","--basinkv-resident","--basinkv-cap",
        "--basinkv-index","--basinkv-kv-quant","--basinkv-alpha","--basinkv-beta","--ple-direct","--kv","--expert-swaps",
        "--ram-experts-mib","--lock-experts","--cold-lut","--cold-q2-lut","--prompt-batch","--stage-mib","--stage-ahead",
        "--stage-ring","--stage-next","--stage-read-mib","--cpu-share","--prompt-cache","--prompt-cache-every",
        "--conversation-cache-mib","--conversation-cache-slots","--conversation-cache-min-tokens",
        "--conversation-cache-min-free-mib","--pinned-session","--pin-dir","--pin-cache-mib","--batch","--slots",
        "--batch-mtp","--check-batch","--check-stagger","--eos-ids","--temperature","--top-k","--top-p","--min-p",
        "--seed","--images","--image-pad","--dump-layers","--top-probs","--follow","--tail-skip","--defer-rank",
        "--route-top","--attn-requant","--loop-bf16","--no-loop-bf16","--loopcd-hidden","--loop-adapter","--loop-passes",
        "--loopcd-ref","--prompt-int8","--no-prompt-int8","--skip-weight","--cache-bias","--draft-costs"
    };

    public static BuildResult Build(LauncherSettings s, HardwareInfo hw)
    {
        BuildResult r = new BuildResult();
        s.Normalize();
        r.EngineDir = s.EngineDir;
        r.EngineExe = Path.Combine(s.EngineDir, "engine-poly", "strata-poly.exe");
        r.PythonPath = Path.Combine(s.EngineDir, ".venv", "Scripts", "python.exe");
        r.ServerScript = Path.Combine(s.EngineDir, "serve", "server.py");
        r.ModelPath = s.ModelPath;
        r.ConfigPath = Paths.ActiveConfig;

        if (!Directory.Exists(s.EngineDir)) r.Warnings.Add("Папка движка не найдена: " + s.EngineDir);
        if (!File.Exists(r.EngineExe)) r.Warnings.Add("Файл движка не найден: " + r.EngineExe);
        if (!File.Exists(r.PythonPath)) r.Warnings.Add("Python окружения не найден: " + r.PythonPath);
        if (!File.Exists(r.ServerScript)) r.Warnings.Add("Сервер API не найден: " + r.ServerScript);
        if (string.IsNullOrEmpty(s.ModelPath) || !File.Exists(s.ModelPath)) r.Warnings.Add("Файл модели не найден.");
        else if (ModelLibrary.IsSplitFirstShard(s.ModelPath) && ModelLibrary.SiblingShard(s.ModelPath, 2) == null)
            r.Warnings.Add("Не найден второй шард модели (…-00002-of-00002.gguf).");

        string tokenizer = Path.Combine(Paths.DefaultPackDir, "tokenizer");
        if (!File.Exists(Path.Combine(tokenizer, "vocab.json")))
        {
            tokenizer = Path.Combine(s.EngineDir, "pack", "full", "tokenizer");
            if (!File.Exists(Path.Combine(tokenizer, "vocab.json")))
                r.Warnings.Add("Токенизатор модели не найден: " + tokenizer);
        }

        List<string> a = r.Args;
        a.Add("--model"); a.Add(s.ModelPath);
        a.Add("--max-context"); a.Add(s.Context.ToString(CultureInfo.InvariantCulture));
        if (s.Threads > 0) { a.Add("--threads"); a.Add(s.Threads.ToString()); }

        if (!string.IsNullOrEmpty(s.ExpertProfile))
        {
            if (File.Exists(s.ExpertProfile)) { a.Add("--expert-profile"); a.Add(s.ExpertProfile); }
            else r.Warnings.Add("Профиль экспертов не найден: " + s.ExpertProfile);
        }

        bool pleDirect = false;
        if (s.PleMode == "direct") pleDirect = true;
        else if (s.PleMode == "auto" && hw != null)
        {
            long modelMib = ModelSizeMib(s.ModelPath);
            pleDirect = hw.RamFreeMib < (long)(modelMib * 1.2);
        }
        if (pleDirect) a.Add("--ple-direct");

        if (s.ColdQ2Lut) a.Add("--cold-q2-lut");
        else if (s.ColdLut) a.Add("--cold-lut");

        if (s.Window != 8) { a.Add("--window"); a.Add(s.Window.ToString()); }
        if (!s.Mtp) a.Add("--no-draft");
        if (s.PromptBatch > 0 && s.PromptBatch != 1024) { a.Add("--prompt-batch"); a.Add(s.PromptBatch.ToString()); }

        if (s.BasinEnabled)
        {
            a.Add("--basinkv");
            a.Add("--basinkv-resident"); a.Add(s.BasinResident.ToString());
            a.Add("--basinkv-cap"); a.Add(s.BasinCap.ToString());
            a.Add("--basinkv-index"); a.Add(s.BasinIndex);
            a.Add("--basinkv-kv-quant"); a.Add(s.BasinKvQuant);
            if (s.KvQuant != "fp16") r.Warnings.Add("BasinKV несовместим с --kv: квантизация KV-кэша пропущена.");
            if (s.KvResident) r.Warnings.Add("BasinKV уже держит историю в RAM; --kv-resident пропущен.");
        }
        else
        {
            if (s.KvResident) { a.Add("--kv-resident"); a.Add("1"); }
            if (s.KvQuant != "fp16") { a.Add("--kv"); a.Add(s.KvQuant); }
        }

        if (s.VramPool) a.Add("--vram-pool");
        if (s.VramReserveMib > 0) { a.Add("--vram-reserve-mib"); a.Add(s.VramReserveMib.ToString()); }

        long ramExperts = -2;
        if (!s.RamExpertsAuto) ramExperts = s.RamExpertsMib;
        else if (hw != null && s.RamReserveMib > 0)
        {
            long free = hw.RamFreeMib - s.RamReserveMib;
            if (free > 1024) ramExperts = free;
        }
        if (ramExperts == -1)
        {
            a.Add("--ram-experts-mib"); a.Add("-1");
        }
        else if (ramExperts > 0)
        {
            a.Add("--ram-experts-mib"); a.Add(ramExperts.ToString());
        }

        foreach (string extra in SplitArgs(s.ExtraArgs))
        {
            if (extra.StartsWith("--"))
            {
                bool known = false;
                foreach (string f in KnownFlags) if (f == extra) { known = true; break; }
                if (!known) r.Warnings.Add("Неизвестный аргумент движка (может быть отклонён): " + extra);
            }
            a.Add(extra);
        }

        if (s.BasinEnabled)
        {
            foreach (string bad in new string[] { "--kv", "--kv-resident", "--kv-whole" })
                if (a.Contains(bad)) r.Warnings.Add("BasinKV несовместим с " + bad + ".");
        }

        string modelName = ModelLibrary.DisplayNameOf(s.ModelPath);
        if (string.IsNullOrEmpty(modelName)) modelName = "qwen4-35b-a3b-q4_k_m";
        string displayName = string.IsNullOrEmpty(s.DisplayName) ? modelName : s.DisplayName;

        string libDir = Path.Combine(s.EngineDir, ".venv", "Lib", "site-packages", "nvidia", "cu13", "bin", "x86_64");
        Dictionary<string, object> cfg = r.ServerConfig;
        cfg["exe"] = r.EngineExe;
        cfg["args"] = a.ToArray();
        cfg["args_written"] = a.ToArray();
        cfg["cwd"] = s.EngineDir;
        cfg["tokenizer"] = tokenizer;
        cfg["model_name"] = modelName;
        cfg["display_name"] = displayName;
        cfg["arch"] = "qwen4exp";
        cfg["log"] = Paths.EngineLog;
        cfg["lib_dirs"] = Directory.Exists(libDir) ? new object[] { libDir } : new object[0];
        cfg["port"] = s.Port;
        cfg["gpu"] = 0;
        cfg["gpus_asked"] = true;
        cfg["api_monitor"] = s.ApiMonitor;
        cfg["mtp"] = s.Mtp;
        cfg["parallel"] = s.Parallel;
        cfg["open_browser"] = false;

        if (s.VisionEnabled)
        {
            string visionExe = Path.Combine(s.EngineDir, "engine-poly", "strata-vision.exe");
            if (!File.Exists(visionExe))
                r.Warnings.Add("Энкодер зрения не найден: " + visionExe);
            else if (string.IsNullOrEmpty(s.VisionMmproj) || !File.Exists(s.VisionMmproj))
                r.Warnings.Add("Файл mmproj для зрения не найден: " + s.VisionMmproj);
            else
            {
                Dictionary<string, object> v = new Dictionary<string, object>();
                v["exe"] = visionExe;
                v["mmproj"] = s.VisionMmproj;
                v["model"] = s.ModelPath;
                v["gpu"] = s.VisionDevice == "gpu";
                if (s.VisionMaxTokens > 0) v["max_tokens"] = s.VisionMaxTokens;
                cfg["vision"] = v;
                if (s.VisionDevice == "gpu")
                    r.Warnings.Add("Зрение на GPU занимает VRAM; на 8 ГБ лучше CPU.");
            }
        }
        return r;
    }

    public static long ModelSizeMib(string path)
    {
        long size = 0;
        try
        {
            if (File.Exists(path)) size += new FileInfo(path).Length;
            string second = ModelLibrary.SiblingShard(path, 2);
            if (second != null) size += new FileInfo(second).Length;
        }
        catch { }
        return size / (1024L * 1024L);
    }

    public static List<string> SplitArgs(string text)
    {
        List<string> list = new List<string>();
        if (string.IsNullOrEmpty(text)) return list;
        StringBuilder cur = new StringBuilder();
        bool quote = false;
        char q = '"';
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quote)
            {
                if (c == q) quote = false;
                else cur.Append(c);
            }
            else if (c == '"' || c == '\'')
            {
                quote = true; q = c;
            }
            else if (char.IsWhiteSpace(c))
            {
                if (cur.Length > 0) { list.Add(cur.ToString()); cur.Length = 0; }
            }
            else cur.Append(c);
        }
        if (cur.Length > 0) list.Add(cur.ToString());
        return list;
    }

    public static string CommandLine(LauncherSettings s)
    {
        string python = Path.Combine(s.EngineDir, ".venv", "Scripts", "python.exe");
        string server = Path.Combine(s.EngineDir, "serve", "server.py");
        return Quote(python) + " " + Quote(server) + " --engine strata --config " + Quote(Paths.ActiveConfig) +
               " --port " + s.Port;
    }

    public static string Quote(string v)
    {
        if (v == null) return "\"\"";
        if (v.IndexOf(' ') >= 0 || v.IndexOf('"') >= 0) return "\"" + v.Replace("\"", "\\\"") + "\"";
        return v;
    }
}

public static class Json
{
    public static T Deserialize<T>(string json)
    {
        JavaScriptSerializer ser = new JavaScriptSerializer();
        ser.MaxJsonLength = 512 * 1024 * 1024;
        return ser.Deserialize<T>(json);
    }

    public static string Serialize(object o)
    {
        JavaScriptSerializer ser = new JavaScriptSerializer();
        ser.MaxJsonLength = 512 * 1024 * 1024;
        return ser.Serialize(o);
    }

    public static string Pretty(object o)
    {
        return PrettyValue(o, 0);
    }

    public static string PrettyObject(object o)
    {
        try
        {
            object plain = Deserialize<object>(Serialize(o));
            return Pretty(plain);
        }
        catch
        {
            return "{ }";
        }
    }

    private static string PrettyValue(object o, int indent)
    {
        string pad = new string(' ', indent);
        string pad2 = new string(' ', indent + 4);
        if (o == null) return "null";
        if (o is string) return Escape((string)o);
        if (o is bool) return ((bool)o) ? "true" : "false";
        if (o is int || o is long) return Convert.ToString(o, CultureInfo.InvariantCulture);
        if (o is double || o is float || o is decimal)
        {
            double d = Convert.ToDouble(o, CultureInfo.InvariantCulture);
            if (d == Math.Floor(d) && Math.Abs(d) < 1e15) return ((long)d).ToString(CultureInfo.InvariantCulture);
            return d.ToString("R", CultureInfo.InvariantCulture);
        }
        Dictionary<string, object> dict = o as Dictionary<string, object>;
        if (dict != null)
        {
            if (dict.Count == 0) return "{}";
            StringBuilder sb = new StringBuilder();
            sb.Append("{\n");
            int i = 0;
            foreach (KeyValuePair<string, object> kv in dict)
            {
                sb.Append(pad2).Append(Escape(kv.Key)).Append(": ");
                sb.Append(PrettyValue(kv.Value, indent + 4));
                if (++i < dict.Count) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append(pad).Append('}');
            return sb.ToString();
        }
        System.Collections.IEnumerable en = o as System.Collections.IEnumerable;
        if (en != null)
        {
            List<object> items = new List<object>();
            foreach (object x in en) items.Add(x);
            if (items.Count == 0) return "[]";
            StringBuilder sb = new StringBuilder();
            sb.Append("[\n");
            for (int i = 0; i < items.Count; i++)
            {
                sb.Append(pad2).Append(PrettyValue(items[i], indent + 4));
                if (i + 1 < items.Count) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append(pad).Append(']');
            return sb.ToString();
        }
        return Escape(Convert.ToString(o, CultureInfo.InvariantCulture));
    }

    private static string Escape(string s)
    {
        if (s == null) return "null";
        StringBuilder sb = new StringBuilder("\"");
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    public static object GetPath(object root, string path)
    {
        object cur = root;
        foreach (string part in path.Split('.'))
        {
            Dictionary<string, object> d = cur as Dictionary<string, object>;
            if (d == null) return null;
            object next;
            if (!d.TryGetValue(part, out next)) return null;
            cur = next;
        }
        return cur;
    }

    public static double Num(object root, string path, double def)
    {
        object v = GetPath(root, path);
        if (v == null) return def;
        try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); }
        catch { return def; }
    }

    public static string Text(object root, string path, string def)
    {
        object v = GetPath(root, path);
        if (v == null) return def;
        return Convert.ToString(v, CultureInfo.InvariantCulture);
    }

    public static bool Bool(object root, string path, bool def)
    {
        object v = GetPath(root, path);
        if (v == null) return def;
        if (v is bool) return (bool)v;
        string s = Convert.ToString(v, CultureInfo.InvariantCulture);
        return s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1";
    }
}

public static class ConfigStore
{
    public static void BackupExisting(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            Directory.CreateDirectory(Paths.BackupsDir);
            string name = "active-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json";
            File.Copy(path, Path.Combine(Paths.BackupsDir, name), true);
            CleanupBackups(40);
        }
        catch { }
    }

    private static void CleanupBackups(int keep)
    {
        try
        {
            string[] files = Directory.GetFiles(Paths.BackupsDir, "active-*.json");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length - keep; i++) File.Delete(files[i]);
        }
        catch { }
    }

    public static void WriteActive(BuildResult b)
    {
        Paths.Ensure();
        BackupExisting(Paths.ActiveConfig);
        RotateEngineLog();
        File.WriteAllText(Paths.ActiveConfig, Json.Pretty(b.ServerConfig), new UTF8Encoding(false));
    }

    public static void RotateEngineLog()
    {
        try
        {
            if (!File.Exists(Paths.EngineLog)) return;
            FileInfo fi = new FileInfo(Paths.EngineLog);
            if (fi.Length > 24L * 1024 * 1024)
            {
                string old = Path.Combine(Paths.LogsDir, "engine-prev.log");
                if (File.Exists(old)) File.Delete(old);
                File.Move(Paths.EngineLog, old);
            }
        }
        catch { }
    }

    public static List<string> Profiles()
    {
        Paths.Ensure();
        List<string> names = new List<string>();
        try
        {
            foreach (string f in Directory.GetFiles(Paths.ProfilesDir, "*.json"))
                names.Add(Path.GetFileNameWithoutExtension(f));
        }
        catch { }
        names.Sort(StringComparer.CurrentCultureIgnoreCase);
        return names;
    }

    public static void SaveProfile(string name, LauncherSettings s)
    {
        Paths.Ensure();
        string safe = SafeName(name);
        string path = Path.Combine(Paths.ProfilesDir, safe + ".json");
        try
        {
            if (File.Exists(path))
                File.Copy(path, Path.Combine(Paths.BackupsDir,
                    "profile-" + safe + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json"), true);
        }
        catch { }
        LauncherSettings copy = s.Clone();
        copy.LastProfile = name;
        File.WriteAllText(path, Json.PrettyObject(copy), new UTF8Encoding(false));
    }

    public static LauncherSettings LoadProfile(string name)
    {
        string safe = SafeName(name);
        string path = Path.Combine(Paths.ProfilesDir, safe + ".json");
        LauncherSettings s = Json.Deserialize<LauncherSettings>(File.ReadAllText(path, Encoding.UTF8));
        if (s != null) s.Normalize();
        return s;
    }

    public static void DeleteProfile(string name)
    {
        string safe = SafeName(name);
        string path = Path.Combine(Paths.ProfilesDir, safe + ".json");
        if (File.Exists(path)) File.Delete(path);
    }

    public static string SafeName(string name)
    {
        StringBuilder sb = new StringBuilder();
        foreach (char c in (name ?? "").Trim())
        {
            if (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.') sb.Append(c);
            else sb.Append('_');
        }
        string s = sb.ToString().Trim();
        if (s == "") s = "профиль";
        return s;
    }
}
