// PolyStrata Launcher - entry point and headless self-test.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [STAThread]
    static int Main(string[] args)
    {
        try { SetProcessDPIAware(); } catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += delegate (object s, System.Threading.ThreadExceptionEventArgs e) { LogCrash(e.Exception); };

        bool selftest = false;
        foreach (string a in args) if (a == "--selftest") selftest = true;
        if (selftest) return SelfTest.Run();

        bool first = false;
        using (Mutex mutex = new Mutex(true, "PolyStrataLauncherSingleInstance", out first))
        {
            if (!first)
            {
                MessageBox.Show("Лаунчер PolyStrata уже запущен.", "PolyStrata", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception e)
            {
                LogCrash(e);
                MessageBox.Show("Критическая ошибка лаунчера:\n" + e.Message + "\n\nПодробности: " + Path.Combine(Paths.LogsDir, "launcher-error.log"),
                    "PolyStrata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            GC.KeepAlive(mutex);
        }
        return 0;
    }

    private static void LogCrash(Exception e)
    {
        try
        {
            Paths.Ensure();
            File.AppendAllText(Path.Combine(Paths.LogsDir, "launcher-error.log"),
                "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + e + "\r\n\r\n", Encoding.UTF8);
        }
        catch { }
    }
}

static class SelfTest
{
    public static int Run()
    {
        Paths.Ensure();
        StringBuilder report = new StringBuilder();
        report.AppendLine("PolyStrata Launcher — самотест");
        report.AppendLine("Время: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        report.AppendLine(new string('=', 70));
        int exit = 1;
        ServerRunner runner = null;
        try
        {
            bool created;
            string note;
            LauncherSettings s = LauncherSettings.LoadOrCreate(out created, out note);
            report.AppendLine("Настройки: " + (created ? "созданы из оригинала" : "загружены") + " " + Paths.LauncherFile);
            if (note != "") report.AppendLine("Примечание: " + note);
            HardwareInfo hw = HardwareInfo.Detect(true);
            report.AppendLine("CPU: " + hw.CpuName + " (" + hw.Cores + "/" + hw.Logical + ")");
            report.AppendLine("RAM: " + hw.RamTotalMib + " МБ всего, " + hw.RamFreeMib + " МБ свободно");
            report.AppendLine("GPU: " + hw.GpuName + " " + hw.VramTotalMib + " МБ");
            report.AppendLine("Модель: " + s.ModelPath);
            report.AppendLine("Контекст: " + s.Context + ", PLE: " + s.PleMode + ", порт: " + s.Port + ", параллельно: " + s.Parallel);

            BuildResult b = ArgBuilder.Build(s, hw);
            report.AppendLine("Аргументы: " + string.Join(" ", b.Args.ToArray()));
            foreach (string w in b.Warnings) report.AppendLine("ПРЕДУПРЕЖДЕНИЕ: " + w);
            if (!File.Exists(b.EngineExe) || !File.Exists(b.PythonPath) || !File.Exists(b.ServerScript) || !File.Exists(s.ModelPath))
            {
                report.AppendLine("ОШИБКА: не найдены обязательные файлы.");
                return Finish(report, 1);
            }
            ConfigStore.WriteActive(b);
            report.AppendLine("Конфигурация записана: " + Paths.ActiveConfig);
            report.AppendLine("Команда: " + ArgBuilder.CommandLine(s));

            runner = new ServerRunner();
            runner.Line += delegate (object sender, LogLineEventArgs e)
            {
                if (report.Length < 400000)
                    report.AppendLine("  [" + (e.Engine ? "движок" : "сервер") + "] " + e.Text);
            };
            Stopwatch sw = Stopwatch.StartNew();
            runner.Start(b.PythonPath, b.ServerScript, b.ConfigPath, s.Port, s.EngineDir);
            if (runner.LastError != "")
            {
                report.AppendLine("ОШИБКА запуска: " + runner.LastError);
                return Finish(report, 1);
            }
            report.AppendLine("Процесс запущен, ожидание загрузки модели (до 20 минут)…");

            string baseUrl = "http://127.0.0.1:" + s.Port;
            bool loaded = false;
            int lastReport = 0;
            while (sw.Elapsed.TotalSeconds < 900)
            {
                if (!runner.Running)
                {
                    report.AppendLine("ОШИБКА: сервер завершился, код " + runner.ExitCode);
                    return Finish(report, 1);
                }
                string health = Http.TryGet(baseUrl + "/health", 1000);
                if (health != null)
                {
                    object h = null;
                    try { h = Json.Deserialize<object>(health); } catch { }
                    if (Json.Bool(h, "loaded", false))
                    {
                        loaded = true;
                        break;
                    }
                    int sec = (int)sw.Elapsed.TotalSeconds;
                    if (sec - lastReport >= 15)
                    {
                        lastReport = sec;
                        report.AppendLine("  … загрузка идёт (" + sec + " с)");
                    }
                }
                Thread.Sleep(1000);
            }
            if (!loaded)
            {
                report.AppendLine("ОШИБКА: модель не загрузилась за отведённое время.");
                return Finish(report, 1);
            }
            report.AppendLine("Модель загружена за " + sw.Elapsed.TotalSeconds.ToString("0") + " с. API доступен: " + baseUrl + "/v1");

            string models = Http.TryGet(baseUrl + "/v1/models", 5000);
            report.AppendLine("/v1/models: " + Trim(models, 600));

            Dictionary<string, object> body = new Dictionary<string, object>();
            List<object> messages = new List<object>();
            Dictionary<string, object> msg = new Dictionary<string, object>();
            msg["role"] = "user";
            msg["content"] = "Ответь одним коротким предложением по-русски: что такое языковая модель?";
            messages.Add(msg);
            body["messages"] = messages.ToArray();
            body["max_tokens"] = 96;
            body["temperature"] = 0.2;
            body["stream"] = false;

            Stopwatch gen = Stopwatch.StartNew();
            string answer = Http.PostJson(baseUrl + "/v1/chat/completions", Json.Serialize(body), 900000);
            gen.Stop();
            report.AppendLine("Ответ за " + gen.Elapsed.TotalSeconds.ToString("0.0") + " с:");
            object root = null;
            try { root = Json.Deserialize<object>(answer); } catch { }
            object[] choices = Json.GetPath(root, "choices") as object[];
            string content = "";
            string reasoning = "";
            if (choices != null && choices.Length > 0)
            {
                content = Json.Text(choices[0], "message.content", "");
                reasoning = Json.Text(choices[0], "message.reasoning_content", "");
            }
            if (content != "") report.AppendLine(content);
            else if (reasoning != "") report.AppendLine("[рассуждение] " + reasoning);
            else report.AppendLine(Trim(answer, 1200));
            double completion = Json.Num(root, "usage.completion_tokens", 0);
            double prompt = Json.Num(root, "usage.prompt_tokens", 0);
            double decodeTps = Json.Num(root, "timings.predicted_per_second", 0);
            report.AppendLine("Токенов: промпт " + prompt + ", выход " + completion +
                " · скорость декодирования " + decodeTps.ToString("0.0") + " ток/с");
            if (content == "" && reasoning == "")
            {
                report.AppendLine("ОШИБКА: пустой ответ модели.");
                return Finish(report, 1);
            }
            if (completion <= 0)
            {
                report.AppendLine("ОШИБКА: сервер не сообщил usage.completion_tokens.");
                return Finish(report, 1);
            }

            string metrics = Http.TryGet(baseUrl + "/metrics", 8000);
            report.AppendLine("/metrics: " + Trim(metrics, 1500));
            string api = Http.TryGet(baseUrl + "/api/requests", 5000);
            report.AppendLine("/api/requests: " + Trim(api, 800));
            report.AppendLine(new string('=', 70));
            report.AppendLine("РЕЗУЛЬТАТ: УСПЕХ — модель загружена, API отвечает, генерация выполнена.");
            exit = 0;
        }
        catch (Exception e)
        {
            report.AppendLine("ИСКЛЮЧЕНИЕ: " + e);
            exit = 1;
        }
        finally
        {
            if (runner != null)
            {
                int pid = runner.Pid;
                Thread stopper = new Thread(delegate () { try { runner.Stop(); } catch { } });
                stopper.IsBackground = true;
                stopper.Start();
                if (!stopper.Join(15000) && pid > 0)
                {
                    report.AppendLine("Остановка не завершилась за 15 с — принудительное завершение.");
                    ServerRunner.KillTree(pid, true);
                }
            }
            Thread.Sleep(1500);
            ServerRunner.KillStrayEngine();
        }
        return Finish(report, exit);
    }

    private static string Trim(string s, int max)
    {
        if (s == null) return "(нет ответа)";
        s = s.Replace("\r", " ").Replace("\n", " ");
        return s.Length <= max ? s : s.Substring(0, max) + "…";
    }

    private static int Finish(StringBuilder report, int exit)
    {
        report.AppendLine();
        report.AppendLine(exit == 0 ? "ИТОГ: OK" : "ИТОГ: ОШИБКА");
        try
        {
            File.WriteAllText(Path.Combine(Paths.LogsDir, "selftest.txt"), report.ToString(), new UTF8Encoding(false));
        }
        catch { }
        return exit;
    }
}
