// PolyStrata Launcher - monitoring page and metrics snapshot.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

public class MetricsSnapshot
{
    public bool ServerUp;
    public bool Loaded;
    public string StateText = "Сервер не запущен";
    public string ModelName = "";
    public double TokS;
    public double TokMean;
    public double Prefill;
    public double MtpPct = -1;
    public long PromptTokens;
    public long Generated;
    public long MaxContext;
    public double RamUsedMib;
    public double RamTotalMib;
    public double VramUsedMib;
    public double VramTotalMib;
    public double GpuUtil;
    public double CpuLoad;
    public double DiskReadMbs;
    public double DiskWriteMbs;
    public long TotalRequests;
    public long DraftsOffered;
    public long DraftsAccepted;
    public double[] TokHistory = new double[0];
    public string LastInfo = "";
    public string QueueInfo = "";
    public bool ApiMonitor;
    public double LastDecodeTps;
    public double LastPromptTps;
    public long LastPromptTokens;
    public long LastOutputTokens;

    public static MetricsSnapshot Offline(string text)
    {
        MetricsSnapshot s = new MetricsSnapshot();
        s.StateText = text;
        return s;
    }

    public static MetricsSnapshot Parse(string healthJson, string metricsJson)
    {
        MetricsSnapshot s = new MetricsSnapshot();
        s.ServerUp = healthJson != null;
        object health = null;
        try { health = Json.Deserialize<object>(healthJson); } catch { }
        if (health != null)
        {
            s.Loaded = Json.Bool(health, "loaded", false);
            s.ModelName = Json.Text(health, "model", "");
            s.MaxContext = (long)Json.Num(health, "max_context", 0);
            s.ApiMonitor = Json.Bool(health, "api_monitor", false);
        }
        object m = null;
        if (metricsJson != null)
        {
            try { m = Json.Deserialize<object>(metricsJson); } catch { }
        }
        if (m == null)
        {
            s.StateText = s.Loaded ? "Готова" : "Загрузка модели…";
            return s;
        }
        string state = Json.Text(m, "live.state", "idle");
        if (state == "generating") s.StateText = "Генерация";
        else if (state == "reading") s.StateText = "Чтение промпта";
        else if (state == "unloaded") s.StateText = "Модель выгружена";
        else s.StateText = "Готова";

        s.TokS = Json.Num(m, "live.tok_s", 0);
        s.TokMean = Json.Num(m, "live.tok_s_mean", 0);
        s.Prefill = Json.Num(m, "live.prefill_tok_s_mean", 0);
        s.PromptTokens = (long)Json.Num(m, "live.prompt_tokens", 0);
        s.Generated = (long)Json.Num(m, "live.generated", 0);
        if (s.MaxContext <= 0) s.MaxContext = (long)Json.Num(m, "engine.max_context", 0);
        if (string.IsNullOrEmpty(s.ModelName)) s.ModelName = Json.Text(m, "engine.model", "");

        s.RamUsedMib = Json.Num(m, "hardware.ram_used", 0) / (1024.0 * 1024.0);
        s.RamTotalMib = Json.Num(m, "hardware.ram_total", 0) / (1024.0 * 1024.0);
        s.VramUsedMib = Json.Num(m, "hardware.gpu_mem_used", 0) / (1024.0 * 1024.0);
        s.VramTotalMib = Json.Num(m, "hardware.gpu_mem_total", 0) / (1024.0 * 1024.0);
        s.GpuUtil = Json.Num(m, "hardware.gpu_util", 0);
        s.CpuLoad = Json.Num(m, "hardware.cpu", 0);
        s.DiskReadMbs = Json.Num(m, "hardware.disk_read_mb", 0);
        s.DiskWriteMbs = Json.Num(m, "hardware.disk_write_mb", 0);

        s.TotalRequests = (long)Json.Num(m, "totals.requests", 0);
        s.DraftsOffered = (long)Json.Num(m, "totals.drafts_offered", 0);
        s.DraftsAccepted = (long)Json.Num(m, "totals.drafts_accepted", 0);
        if (s.DraftsOffered > 0) s.MtpPct = 100.0 * s.DraftsAccepted / s.DraftsOffered;

        int queued = (int)Json.Num(m, "live.queued", 0);
        s.QueueInfo = queued > 0 ? ("в очереди: " + queued) : "очередь пуста";

        object hist = Json.GetPath(m, "history.tok_s");
        object[] arr = hist as object[];
        if (arr != null)
        {
            List<double> vals = new List<double>();
            foreach (object o in arr)
            {
                try { vals.Add(Convert.ToDouble(o, CultureInfo.InvariantCulture)); } catch { vals.Add(0); }
            }
            if (vals.Count > 60) vals.RemoveRange(0, vals.Count - 60);
            s.TokHistory = vals.ToArray();
        }

        object reqs = Json.GetPath(m, "requests");
        object[] ra = reqs as object[];
        if (ra != null && ra.Length > 0)
        {
            object r0 = ra[0];
            s.LastPromptTokens = (long)Json.Num(r0, "prompt_tokens", 0);
            s.LastOutputTokens = (long)Json.Num(r0, "output_tokens", 0);
            s.LastDecodeTps = Json.Num(r0, "decode_tok_s", Json.Num(r0, "predicted_per_second", 0));
            double promptMs = Json.Num(r0, "prompt_ms", 0);
            s.LastPromptTps = promptMs > 0 ? s.LastPromptTokens * 1000.0 / promptMs : 0;
            double dur = Json.Num(r0, "duration_s", Json.Num(r0, "wallclock_s", 0));
            s.LastInfo = string.Format("промпт {0} · выход {1} · {2:0.0} с · {3:0.0} ток/с",
                s.LastPromptTokens, s.LastOutputTokens, dur, s.LastDecodeTps);
        }
        else s.LastInfo = "запросов ещё не было";
        return s;
    }
}

public class MonitorPage : UserControl
{
    private StatCard cSpeed, cPrefill, cMtp, cSsd, cRam, cVram, cCtx, cReq;
    private Label lblStatus, lblModel, lblLast, lblQueue, lblPrompt, lblGen, lblElapsed;
    private Sparkline spark;
    public event EventHandler TestRequested;
    public event EventHandler RefreshRequested;

    public MonitorPage()
    {
        BackColor = Theme.Bg;
        Padding = new Padding(4, 8, 4, 4);

        Panel top = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Theme.Bg };
        Label title = new Label
        {
            Text = "Мониторинг в реальном времени",
            Dock = DockStyle.Left,
            Width = 340,
            ForeColor = Theme.Text,
            Font = Theme.FB(11f),
            TextAlign = ContentAlignment.MiddleLeft
        };
        FlatButton test = new FlatButton { Text = "Тест генерации", Dock = DockStyle.Right, Width = 150, Primary = true, Margin = new Padding(0) };
        test.Click += delegate { if (TestRequested != null) TestRequested(this, EventArgs.Empty); };
        FlatButton refresh = new FlatButton { Text = "Обновить", Dock = DockStyle.Right, Width = 110, Margin = new Padding(0) };
        refresh.Click += delegate { if (RefreshRequested != null) RefreshRequested(this, EventArgs.Empty); };
        top.Controls.Add(title);
        top.Controls.Add(refresh);
        top.Controls.Add(test);

        TableLayoutPanel grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 236,
            ColumnCount = 4,
            RowCount = 2,
            BackColor = Theme.Bg,
            Padding = new Padding(0, 0, 0, 4)
        };
        for (int i = 0; i < 4; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

        cSpeed = NewStat("Скорость генерации", Theme.Green);
        cPrefill = NewStat("Prefill", Theme.Accent);
        cMtp = NewStat("MTP acceptance", Theme.Purple);
        cSsd = NewStat("Активность SSD", Theme.Yellow);
        cRam = NewStat("RAM", Theme.Accent);
        cVram = NewStat("VRAM", Theme.Green);
        cCtx = NewStat("Контекст", Theme.Yellow);
        cReq = NewStat("Запросов", Theme.Text);

        grid.Controls.Add(cSpeed, 0, 0);
        grid.Controls.Add(cPrefill, 1, 0);
        grid.Controls.Add(cMtp, 2, 0);
        grid.Controls.Add(cSsd, 3, 0);
        grid.Controls.Add(cRam, 0, 1);
        grid.Controls.Add(cVram, 1, 1);
        grid.Controls.Add(cCtx, 2, 1);
        grid.Controls.Add(cReq, 3, 1);

        TableLayoutPanel bottom = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Bg,
            Padding = new Padding(0, 8, 0, 0)
        };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56f));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44f));

        CardPanel info = new CardPanel { Title = "Состояние", Dock = DockStyle.Fill, Margin = new Padding(3, 0, 6, 0) };
        lblStatus = InfoLabel(info, 16, 52, 20);
        lblModel = InfoLabel(info, 16, 76, 20);
        lblLast = InfoLabel(info, 16, 100, 20);
        lblQueue = InfoLabel(info, 16, 124, 20);
        lblPrompt = InfoLabel(info, 16, 148, 20);
        lblGen = InfoLabel(info, 16, 172, 20);
        lblElapsed = InfoLabel(info, 16, 196, 20);
        Label[] infoLabels = new Label[] { lblStatus, lblModel, lblLast, lblQueue, lblPrompt, lblGen, lblElapsed };
        info.Resize += delegate
        {
            foreach (Label l in infoLabels) l.Width = Math.Max(100, info.ClientSize.Width - 32);
        };
        info.Controls.Add(lblStatus);
        info.Controls.Add(lblModel);
        info.Controls.Add(lblLast);
        info.Controls.Add(lblQueue);
        info.Controls.Add(lblPrompt);
        info.Controls.Add(lblGen);
        info.Controls.Add(lblElapsed);

        CardPanel dyn = new CardPanel { Title = "Динамика скорости", Dock = DockStyle.Fill, Margin = new Padding(6, 0, 3, 0) };
        spark = new Sparkline { Dock = DockStyle.Fill, Caption = "токенов/с за последнюю минуту", Margin = new Padding(0) };
        dyn.Controls.Add(spark);

        bottom.Controls.Add(info, 0, 0);
        bottom.Controls.Add(dyn, 1, 0);

        Controls.Add(bottom);
        Controls.Add(grid);
        Controls.Add(top);
        SetOffline("Сервер не запущен");
    }

    private static StatCard NewStat(string caption, Color color)
    {
        StatCard c = new StatCard { Caption = caption, Dock = DockStyle.Fill, Margin = new Padding(3, 3, 3, 3) };
        c.ProgressColor = color;
        c.ValueColor = color;
        return c;
    }

    private static Label InfoLabel(Control parent, int x, int y, int height)
    {
        Label l = new Label
        {
            Left = x,
            Top = y,
            Width = Math.Max(100, parent.Width - 32),
            Height = height,
            ForeColor = Theme.Muted,
            Font = Theme.F(9f),
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
            AutoEllipsis = true
        };
        return l;
    }

    public void SetOffline(string status)
    {
        cSpeed.Update("—", "нет соединения", -1, Theme.Muted);
        cPrefill.Update("—", "", -1, Theme.Muted);
        cMtp.Update("—", "", -1, Theme.Muted);
        cSsd.Update("—", "", -1, Theme.Muted);
        cRam.Update("—", "", -1, Theme.Muted);
        cVram.Update("—", "", -1, Theme.Muted);
        cCtx.Update("—", "", -1, Theme.Muted);
        cReq.Update("0", status, -1, Theme.Muted);
        lblStatus.Text = status;
        lblModel.Text = "";
        lblLast.Text = "";
        lblQueue.Text = "";
        lblPrompt.Text = "";
        lblGen.Text = "";
        lblElapsed.Text = "";
        spark.SetValues(new double[0]);
    }

    public void UpdateSnapshot(MetricsSnapshot s)
    {
        double speed = s.TokS > 0 ? s.TokS : (s.LastDecodeTps > 0 ? s.LastDecodeTps : s.TokMean);
        cSpeed.Update(speed > 0 ? speed.ToString("0.0") : "—",
            s.TokS > 0 ? "текущая скорость, ток/с" : (speed > 0 ? "последний запрос, ток/с" : "ожидание запроса"),
            -1, Theme.Green);
        double prefill = s.Prefill > 0 ? s.Prefill : s.LastPromptTps;
        cPrefill.Update(prefill > 0 ? prefill.ToString("0.0") : "—",
            s.Prefill > 0 ? "токенов/с при чтении промпта" : (prefill > 0 ? "последний запрос, ток/с" : "токенов/с при чтении промпта"),
            -1, Theme.Accent);
        cMtp.Update(s.MtpPct >= 0 ? s.MtpPct.ToString("0.0") + "%" : "—",
            s.DraftsOffered > 0 ? (s.DraftsAccepted + " из " + s.DraftsOffered + " принято") : "спекулятивных черновиков нет",
            -1, Theme.Purple);
        cSsd.Update((s.DiskReadMbs + s.DiskWriteMbs).ToString("0.0"),
            "чтение " + s.DiskReadMbs.ToString("0.0") + " · запись " + s.DiskWriteMbs.ToString("0.0") + " МБ/с",
            -1, Theme.Yellow);

        double ramPct = s.RamTotalMib > 0 ? s.RamUsedMib / s.RamTotalMib : 0;
        cRam.Update(s.RamTotalMib > 0 ? Theme.FormatMib(s.RamUsedMib) : "—",
            s.RamTotalMib > 0 ? ("из " + Theme.FormatMib(s.RamTotalMib) + " · CPU " + s.CpuLoad.ToString("0") + "%") : "",
            s.RamTotalMib > 0 ? ramPct : -1, ramPct > 0.9 ? Theme.Red : Theme.Accent);

        double vrPct = s.VramTotalMib > 0 ? s.VramUsedMib / s.VramTotalMib : 0;
        cVram.Update(s.VramTotalMib > 0 ? Theme.FormatMib(s.VramUsedMib) : "—",
            s.VramTotalMib > 0 ? ("из " + Theme.FormatMib(s.VramTotalMib) + " · GPU " + s.GpuUtil.ToString("0") + "%") : "",
            s.VramTotalMib > 0 ? vrPct : -1, vrPct > 0.92 ? Theme.Red : Theme.Green);

        long ctxUsed = Math.Max(s.PromptTokens, s.LastPromptTokens);
        double ctxPct = s.MaxContext > 0 ? (double)ctxUsed / s.MaxContext : 0;
        cCtx.Update(s.MaxContext > 0 ? FormatTokens(ctxUsed) : "—",
            s.MaxContext > 0 ? ("из " + FormatTokens(s.MaxContext)) : "", s.MaxContext > 0 ? ctxPct : -1, Theme.Yellow);

        cReq.Update(s.TotalRequests.ToString(), s.QueueInfo, -1, Theme.Text);

        long shownPrompt = s.PromptTokens > 0 ? s.PromptTokens : s.LastPromptTokens;
        long shownGenerated = s.Generated > 0 ? s.Generated : s.LastOutputTokens;
        double mean = s.TokMean > 0 ? s.TokMean : s.LastDecodeTps;
        lblStatus.Text = "Состояние: " + s.StateText;
        lblModel.Text = "Модель: " + (string.IsNullOrEmpty(s.ModelName) ? "—" : s.ModelName);
        lblLast.Text = "Последний запрос: " + (string.IsNullOrEmpty(s.LastInfo) ? "—" : s.LastInfo);
        lblQueue.Text = "Очередь: " + s.QueueInfo;
        lblPrompt.Text = "Токенов промпта: " + shownPrompt + " · сгенерировано: " + shownGenerated;
        lblGen.Text = "Средняя скорость: " + (mean > 0 ? mean.ToString("0.0") : "—") + " ток/с";
        lblElapsed.Text = "API Monitor: " + (s.ApiMonitor ? "включён" : "выключен") +
                          " · Профиль: " + (s.DraftsOffered > 0 ? "MTP активен" : "MTP не участвовал");
        spark.SetValues(s.TokHistory);
    }

    public static string FormatTokens(long n)
    {
        if (n >= 1048576) return (n / 1048576.0).ToString("0.0") + "M";
        if (n >= 1024) return (n / 1024.0).ToString("0.#") + "K";
        return n.ToString();
    }
}
