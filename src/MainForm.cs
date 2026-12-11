// PolyStrata Launcher - main window.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

public class MainForm : Form
{
    private enum RunState { Stopped, Starting, Running, Stopping, Failed }

    private LauncherSettings settings;
    private HardwareInfo hw;
    private ServerRunner runner = new ServerRunner();
    private RunState state = RunState.Stopped;
    private Thread pollThread;
    private volatile bool polling;
    private bool loading;
    private int activePort = 8080;

    private Panel contentHost;
    private NavTab[] navTabs;
    private Control settingsPage;
    private MonitorPage monitor;
    private LogPage logPage;
    private ApiPage apiPage;
    private Pill pill;
    private FlatButton btnStart, btnStop, btnRestart;
    private Label lblHeaderModel, lblStatusbarLeft, lblStatusbarRight;

    // settings controls
    private ComboBox comboModels, comboPle, comboKv, comboBasinIndex, comboBasinKv, comboProfiles, comboContextPreset;
    private TextBox textModel, textDisplay, textExpert, textExtra, textCommand;
    private NumericUpDown numContext, numThreads, numBatch, numParallel, numWindow, numPort,
        numBasinResident, numBasinCap, numRamExperts, numRamReserve, numVramReserve;
    private SwitchBox swBasin, swCold, swColdQ2, swRamAuto, swVramPool, swMtp, swApiMonitor,
        swKvResident, swVision;
    private TextBox textVisionMmproj;
    private ComboBox comboVisionDevice;
    private NumericUpDown numVisionMaxTokens;
    private Label lblThreadsHint, lblCtxHint, lblPleHint, lblBasinHint, lblRamHint, lblCmdWarn;
    private Label lblCpu, lblGpu, lblRamText, lblVramText, lblDisk;
    private MiniBar barRam, barVram;
    private ToolTip tips = new ToolTip();

    public MainForm()
    {
        bool created;
        string note;
        settings = LauncherSettings.LoadOrCreate(out created, out note);
        hw = HardwareInfo.Detect(true);

        Text = "PolyStrata — лаунчер";
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1120, 720);
        ClientSize = new Size(1320, 880);
        Font = Theme.F(9.5f);
        DoubleBuffered = true;
        KeyPreview = true;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        BuildHeader();
        BuildStatusbar();
        BuildTabs();
        LoadSettingsToUi();
        RefreshHardware();
        RefreshCommand();
        UpdateStateUi();

        runner.Line += OnRunnerLine;

        System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        timer.Interval = 3000;
        timer.Tick += delegate { RefreshHardware(); };
        timer.Start();

        Shown += delegate
        {
            Theme.DarkTitleBar(this);
            logPage.Append("[лаунчер] PolyStrata Launcher запущен. Движок: " + settings.EngineDir);
            if (created) logPage.Append("[лаунчер] Импортирован рабочий профиль (31,7 ток/с) с требуемыми изменениями.");
            if (!string.IsNullOrEmpty(note)) logPage.Append("[лаунчер] " + note);
        };
        FormClosing += OnClosing;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { Theme.DarkTitleBar(this); } catch { }
    }

    // ------------------------------------------------------------------ header
    private void BuildHeader()
    {
        Panel header = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = Theme.Surface };
        header.Paint += delegate (object s, PaintEventArgs e)
        {
            using (Pen p = new Pen(Theme.BorderSoft))
                e.Graphics.DrawLine(p, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        Panel logo = new Panel { Left = 22, Top = 17, Width = 44, Height = 44, BackColor = Theme.Surface };
        logo.Paint += delegate (object s, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, 43, 43);
            using (LinearGradientBrush b = new LinearGradientBrush(r, Theme.Accent, Color.FromArgb(124, 92, 246), 45f))
            using (GraphicsPath p = Theme.Round(r, 11))
                e.Graphics.FillPath(b, p);
            using (Font f = Theme.FB(15f))
                TextRenderer.DrawText(e.Graphics, "PS", f, r, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        Label title = new Label
        {
            Text = "PolyStrata",
            Left = 80,
            Top = 14,
            Width = 320,
            Height = 30,
            ForeColor = Theme.Text,
            Font = Theme.FB(17f),
            TextAlign = ContentAlignment.MiddleLeft
        };
        Label sub = new Label
        {
            Text = "Графический лаунчер · Qwen4-35B-A3B · CUDA",
            Left = 82,
            Top = 43,
            Width = 460,
            Height = 20,
            ForeColor = Theme.Muted,
            Font = Theme.F(9f)
        };
        lblHeaderModel = new Label
        {
            Text = "",
            Left = 82,
            Top = 60,
            Width = 520,
            Height = 16,
            ForeColor = Color.FromArgb(100, 110, 126),
            Font = Theme.F(8.3f)
        };

        Panel actions = new Panel { Dock = DockStyle.Right, Width = 600, BackColor = Theme.Surface };
        pill = new Pill { Left = 12, Top = 24, Width = 186, Height = 30 };
        btnStart = new FlatButton { Text = "Запустить", Left = 210, Top = 21, Width = 118, Height = 36, Primary = true };
        btnStop = new FlatButton { Text = "Остановить", Left = 336, Top = 21, Width = 118, Height = 36, TextColor = Theme.Red, BorderColor = Theme.RedDim };
        btnRestart = new FlatButton { Text = "Перезапустить", Left = 462, Top = 21, Width = 126, Height = 36 };
        btnStart.Click += delegate { StartServer(); };
        btnStop.Click += delegate { StopServerAsync(); };
        btnRestart.Click += delegate { RestartServer(); };
        actions.Controls.Add(pill);
        actions.Controls.Add(btnStart);
        actions.Controls.Add(btnStop);
        actions.Controls.Add(btnRestart);

        header.Controls.Add(logo);
        header.Controls.Add(title);
        header.Controls.Add(sub);
        header.Controls.Add(lblHeaderModel);
        header.Controls.Add(actions);
        Controls.Add(header);
    }

    private void BuildStatusbar()
    {
        Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Theme.Surface };
        bar.Paint += delegate (object s, PaintEventArgs e)
        {
            using (Pen p = new Pen(Theme.BorderSoft))
                e.Graphics.DrawLine(p, 0, 0, bar.Width, 0);
        };
        lblStatusbarLeft = new Label
        {
            Dock = DockStyle.Left,
            Width = 660,
            ForeColor = Theme.Muted,
            Font = Theme.F(8.7f),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(22, 0, 0, 0)
        };
        lblStatusbarRight = new Label
        {
            Dock = DockStyle.Right,
            Width = 520,
            ForeColor = Theme.Muted,
            Font = Theme.F(8.7f),
            TextAlign = ContentAlignment.MiddleRight,
            Padding = new Padding(0, 0, 22, 0)
        };
        bar.Controls.Add(lblStatusbarLeft);
        bar.Controls.Add(lblStatusbarRight);
        Controls.Add(bar);
    }

    private void BuildTabs()
    {
        Panel host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        Panel bar = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Bg };
        contentHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(18, 0, 18, 8) };
        host.Controls.Add(contentHost);
        host.Controls.Add(bar);

        settingsPage = BuildSettingsPage();
        settingsPage.Dock = DockStyle.Fill;
        monitor = new MonitorPage { Dock = DockStyle.Fill };
        monitor.TestRequested += delegate
        {
            using (TestGenerationDialog d = new TestGenerationDialog(runner.BaseUrl))
                d.ShowDialog(this);
        };
        monitor.RefreshRequested += delegate { RefreshHardware(); };
        logPage = new LogPage { Dock = DockStyle.Fill };
        apiPage = new ApiPage { Dock = DockStyle.Fill };

        contentHost.Controls.Add(settingsPage);
        contentHost.Controls.Add(monitor);
        contentHost.Controls.Add(logPage);
        contentHost.Controls.Add(apiPage);

        string[] names = new string[] { "Настройки", "Мониторинг", "Логи", "API Monitor" };
        navTabs = new NavTab[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            NavTab b = new NavTab { Text = names[i], Left = 6 + i * 142, Top = 0, Tag = i };
            b.Click += delegate (object s, EventArgs e) { SwitchTab((int)((NavTab)s).Tag); };
            navTabs[i] = b;
            bar.Controls.Add(b);
        }
        SwitchTab(0);

        Controls.Add(host);
        host.BringToFront();
    }

    private void SwitchTab(int index)
    {
        if (navTabs == null) return;
        for (int i = 0; i < navTabs.Length; i++) navTabs[i].Active = i == index;
        settingsPage.Visible = index == 0;
        monitor.Visible = index == 1;
        logPage.Visible = index == 2;
        apiPage.Visible = index == 3;
        foreach (NavTab b in navTabs) b.Invalidate();
    }

    // ------------------------------------------------------------------ settings page
    private Control BuildSettingsPage()
    {
        Panel page = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(18, 10, 18, 12) };

        Panel right = new Panel { Dock = DockStyle.Right, Width = 404, BackColor = Theme.Bg, Padding = new Padding(0, 4, 0, 0) };
        FlowLayoutPanel flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Theme.Bg,
            Padding = new Padding(0, 4, 10, 4)
        };
        flow.Resize += delegate
        {
            int w = Math.Max(420, flow.ClientSize.Width - 24);
            foreach (Control c in flow.Controls)
                if (c.Tag == null || (string)c.Tag != "fixed") c.Width = w;
        };

        page.Controls.Add(flow);
        page.Controls.Add(right);
        BuildRightColumn(right);

        // ----- profiles
        AddSection(flow, "Профили настроек");
        comboProfiles = new DarkCombo { Width = 260, Height = 26 };
        FlatButton apply = new FlatButton { Text = "Загрузить", Width = 96, Height = 26 };
        FlatButton save = new FlatButton { Text = "Сохранить", Width = 96, Height = 26 };
        FlatButton saveAs = new FlatButton { Text = "Сохранить как…", Width = 126, Height = 26 };
        FlatButton del = new FlatButton { Text = "Удалить", Width = 84, Height = 26, TextColor = Theme.Muted };
        FlatButton import = new FlatButton { Text = "Импорт оригинала", Width = 146, Height = 26 };
        AddRowPair(flow, "Активный профиль", comboProfiles, apply);
        AddButtonsRow(flow, save, saveAs, del, import);
        AddHint(flow, "Профили хранятся в папке profiles. Кнопка «Импорт оригинала» восстанавливает рабочий конфиг 31,7 ток/с с новыми моделью, контекстом 524288, PLE Direct SSD, портом 8080 и API Monitor.");

        // ----- model
        AddSection(flow, "Модель");
        comboModels = new DarkCombo { Height = 26 };
        FlatButton refreshModels = new FlatButton { Text = "Обновить", Width = 96, Height = 26 };
        AddRowPair(flow, "Модель из библиотеки", comboModels, refreshModels);
        textModel = Input();
        FlatButton browseModel = new FlatButton { Text = "Обзор…", Width = 96, Height = 26 };
        AddRowPair(flow, "Файл модели (GGUF)", textModel, browseModel);
        textDisplay = Input();
        AddRow(flow, "Отображаемое имя", textDisplay);
        AddHint(flow, "Первый шард разбитой модели выбирается автоматически: …-00001-of-00002.gguf. Второй шард подхватывается движком из той же папки.");

        // ----- context
        AddSection(flow, "Контекст и производительность");
        numContext = Num(4096, 1048576, 4096, 524288);
        numContext.Increment = 4096;
        comboContextPreset = new DarkCombo { Width = 116, Height = 26 };
        comboContextPreset.Items.AddRange(new object[] { "4K", "8K", "16K", "32K", "64K", "128K", "256K", "512K", "768K", "1M" });
        AddRowPair(flow, "Контекст, токенов", numContext, comboContextPreset);
        lblCtxHint = AddHint(flow, "От 4 096 до 1 048 576 токенов. 512K соответствует рабочему профилю.");
        numThreads = Num(0, 128, 1, 0);
        AddRow(flow, "Потоки CPU (0 = авто)", numThreads);
        lblThreadsHint = AddHint(flow, "0 — движок берёт 70% доступных потоков. На этом ПК: " + hw.Logical + " логических потоков.");
        numBatch = Num(0, 16384, 128, 1024);
        AddRow(flow, "Размер батча промпта", numBatch);
        numParallel = Num(1, 16, 1, 1);
        AddRow(flow, "Параллельные запросы", numParallel);
        AddHint(flow, "Размер батча — сколько токенов промпта читается за раз (0 = авто движка). Параллельные запросы — количество одновременных ответов (--parallel сервера → --batch движка).");

        // ----- memory
        AddSection(flow, "Память и PLE");
        comboPle = new DarkCombo { Height = 26 };
        comboPle.Items.AddRange(new object[] {
            "Автоматически (по свободной RAM)",
            "Хранить в оперативной памяти (RAM)",
            "Прямое чтение с SSD (--ple-direct)" });
        AddRow(flow, "PLE-таблица", comboPle);
        lblPleHint = AddHint(flow, "Прямое чтение (--ple-direct) читает строки PLE из GGUF на основном SSD C: без загрузки всей таблицы в RAM. Рабочий профиль использует этот режим.");
        comboKv = new DarkCombo { Height = 26 };
        comboKv.Items.AddRange(new object[] {
            "fp16 — без сжатия (по умолчанию)",
            "q8_0 — 8 бит",
            "q4_0 — 4 бита",
            "nvfp4 — 4 бита NVIDIA (Qwen4, CUDA)" });
        AddRow(flow, "Квантизация KV-кэша", comboKv);
        swBasin = new SwitchBox();
        AddCheckRow(flow, "BasinKV (разреженный KV-кэш)", swBasin);
        numBasinResident = Num(256, 262144, 256, 2048);
        AddRow(flow, "BasinKV: hot-slab, токенов", numBasinResident);
        numBasinCap = Num(1, 64, 1, 8);
        AddRow(flow, "BasinKV: холодных блоков за шаг", numBasinCap);
        comboBasinIndex = new DarkCombo { Height = 26 };
        comboBasinIndex.Items.AddRange(new object[] { "quest — INT8 (по умолчанию)", "sphere — INT4 WHT" });
        AddRow(flow, "BasinKV: индекс блоков", comboBasinIndex);
        comboBasinKv = new DarkCombo { Height = 26 };
        comboBasinKv.Items.AddRange(new object[] { "int8 — 8 бит", "wht_int4 — 4 бита" });
        AddRow(flow, "BasinKV: формат KV в RAM", comboBasinKv);
        lblBasinHint = AddHint(flow, "BasinKV несовместим с --kv и --kv-resident: при включении BasinKV квантизация KV-кэша отключается.");
        swCold = new SwitchBox();
        AddCheckRow(flow, "Cold LUT (--cold-lut)", swCold);
        swColdQ2 = new SwitchBox();
        AddCheckRow(flow, "Cold LUT 2-бит (--cold-q2-lut)", swColdQ2);
        swRamAuto = new SwitchBox();
        numRamExperts = Num(-1, 1048576, 256, -1);
        AddPairRow(flow, "Кэш экспертов в RAM, МБ", swRamAuto, "Авто", numRamExperts);
        lblRamHint = AddHint(flow, "Авто = свободная RAM минус резерв. -1 = все эксперты в RAM. Значение 0 не передаётся.");
        swVramPool = new SwitchBox();
        AddCheckRow(flow, "Динамический пул VRAM (--vram-pool)", swVramPool);
        numRamReserve = Num(0, 262144, 256, 0);
        AddRow(flow, "Резерв RAM, МБ", numRamReserve);
        numVramReserve = Num(0, 4096, 64, 0);
        AddRow(flow, "Резерв VRAM, МБ (0 = авто)", numVramReserve);
        AddHint(flow, "Резерв RAM вычитается из свободной памяти при автоматическом кэше экспертов. Резерв VRAM передаётся движку как --vram-reserve-mib.");
        textExpert = Input();
        FlatButton browseExpert = new FlatButton { Text = "Обзор…", Width = 96, Height = 26 };
        AddRowPair(flow, "Профиль экспертов", textExpert, browseExpert);
        FlatButton defaultExpert = new FlatButton { Text = "Профиль из комплекта", Width = 176, Height = 26 };
        AddButtonRow(flow, defaultExpert);

        // ----- context in RAM, vision, tools
        AddSection(flow, "Контекст в RAM, зрение и инструменты");
        swKvResident = new SwitchBox();
        AddCheckRow(flow, "Контекст в оперативной памяти (--kv-resident)", swKvResident);
        AddHint(flow, "KV-кэш почти целиком живёт в RAM и стримится по PCIe, освобождая VRAM под экспертов. Медленнее на длинном контексте; для 8 ГБ это разумный размен. Несовместимо с BasinKV.");
        swVision = new SwitchBox();
        AddCheckRow(flow, "Модель видит картинки (mmproj)", swVision);
        textVisionMmproj = Input();
        FlatButton browseVision = new FlatButton { Text = "Обзор…", Width = 96, Height = 26 };
        AddRowPair(flow, "Файл mmproj", textVisionMmproj, browseVision);
        comboVisionDevice = new DarkCombo { Height = 26 };
        comboVisionDevice.Items.AddRange(new object[] { "CPU — экономит VRAM (рекомендуется для 8 ГБ)", "GPU — быстрее, занимает VRAM" });
        AddRow(flow, "Энкодер зрения", comboVisionDevice);
        numVisionMaxTokens = Num(0, 16384, 64, 0);
        AddRow(flow, "Лимит токенов картинки (0 = авто)", numVisionMaxTokens);
        AddHint(flow, "Зрение включает strata-vision и секцию vision в active.json. CPU-энкодер стартует с первой картинкой и освобождает RAM после простоя; GPU-энкодер быстрее, но на 8 ГБ отнимает VRAM. Вызов инструментов (tools) поддерживается API всегда — проверьте кнопкой «Тест инструментов» на вкладке «Мониторинг».");

        // ----- mtp & api
        AddSection(flow, "MTP и API");
        swMtp = new SwitchBox();
        AddCheckRow(flow, "MTP (встроенный черновик)", swMtp);
        numWindow = Num(1, 64, 1, 8);
        AddRow(flow, "MTP: размер окна", numWindow);
        AddHint(flow, "Окно — сколько токенов проходит через модель за один шаг при спекулятивной генерации. По умолчанию 8.");
        numPort = Num(1024, 65535, 1, 8080);
        AddRow(flow, "Порт API", numPort);
        swApiMonitor = new SwitchBox();
        AddCheckRow(flow, "API Monitor (/api-monitor)", swApiMonitor);
        AddHint(flow, "API Monitor сохраняет последние 100 запросов (промпты и ответы) в памяти и включает вкладку API Monitor.");
        textExtra = new TextBox
        {
            Multiline = true,
            Height = 72,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Theme.InputBg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = Theme.Mono(9f)
        };
        AddMultiline(flow, "Дополнительные аргументы движка", textExtra);

        // events
        comboModels.SelectedIndexChanged += delegate
        {
            if (loading) return;
            ModelEntry e = comboModels.SelectedItem as ModelEntry;
            if (e != null)
            {
                textModel.Text = e.Path;
                textDisplay.Text = ModelLibrary.DisplayNameOf(e.Path);
                RefreshCommand();
            }
        };
        refreshModels.Click += delegate { PopulateModels(); };
        browseModel.Click += delegate
        {
            using (OpenFileDialog d = new OpenFileDialog { Filter = "GGUF (*.gguf)|*.gguf", Title = "Выберите первый шард модели" })
            {
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    textModel.Text = d.FileName;
                    textDisplay.Text = ModelLibrary.DisplayNameOf(d.FileName);
                    RefreshCommand();
                }
            }
        };
        textModel.TextChanged += delegate { RefreshCommand(); };
        textDisplay.TextChanged += delegate { RefreshCommand(); };
        comboContextPreset.SelectedIndexChanged += delegate
        {
            int[] vals = new int[] { 4096, 8192, 16384, 32768, 65536, 131072, 262144, 524288, 786432, 1048576 };
            if (comboContextPreset.SelectedIndex >= 0)
                SetNum(numContext, vals[comboContextPreset.SelectedIndex]);
            RefreshCommand();
        };
        numContext.ValueChanged += delegate { RefreshCommand(); };
        numThreads.ValueChanged += delegate { RefreshCommand(); };
        numBatch.ValueChanged += delegate { RefreshCommand(); };
        numParallel.ValueChanged += delegate { RefreshCommand(); };
        comboPle.SelectedIndexChanged += delegate { RefreshCommand(); };
        comboKv.SelectedIndexChanged += delegate { RefreshCommand(); };
        swBasin.CheckedChanged += delegate { BasinToggled(); RefreshCommand(); };
        numBasinResident.ValueChanged += delegate { RefreshCommand(); };
        numBasinCap.ValueChanged += delegate { RefreshCommand(); };
        comboBasinIndex.SelectedIndexChanged += delegate { RefreshCommand(); };
        comboBasinKv.SelectedIndexChanged += delegate { RefreshCommand(); };
        swCold.CheckedChanged += delegate
        {
            if (swCold.Checked) swColdQ2.Checked = false;
            RefreshCommand();
        };
        swColdQ2.CheckedChanged += delegate
        {
            if (swColdQ2.Checked) swCold.Checked = false;
            RefreshCommand();
        };
        swRamAuto.CheckedChanged += delegate { numRamExperts.Enabled = !swRamAuto.Checked; RefreshCommand(); };
        numRamExperts.ValueChanged += delegate { RefreshCommand(); };
        swVramPool.CheckedChanged += delegate { RefreshCommand(); };
        numRamReserve.ValueChanged += delegate { RefreshCommand(); };
        numVramReserve.ValueChanged += delegate { RefreshCommand(); };
        textExpert.TextChanged += delegate { RefreshCommand(); };
        browseExpert.Click += delegate
        {
            using (OpenFileDialog d = new OpenFileDialog { Filter = "Текстовый профиль (*.txt)|*.txt|Все файлы (*.*)|*.*", Title = "Профиль экспертов" })
                if (d.ShowDialog(this) == DialogResult.OK) { textExpert.Text = d.FileName; RefreshCommand(); }
        };
        defaultExpert.Click += delegate
        {
            textExpert.Text = Path.Combine(Paths.DefaultPackDir, "expert-profile.txt");
            RefreshCommand();
        };
        swKvResident.CheckedChanged += delegate
        {
            if (swKvResident.Checked) swBasin.Checked = false;
            RefreshCommand();
        };
        swVision.CheckedChanged += delegate { VisionToggled(); RefreshCommand(); };
        textVisionMmproj.TextChanged += delegate { RefreshCommand(); };
        browseVision.Click += delegate
        {
            using (OpenFileDialog d = new OpenFileDialog { Filter = "mmproj (*.gguf)|*.gguf|Все файлы (*.*)|*.*", Title = "Энкодер зрения (mmproj)" })
                if (d.ShowDialog(this) == DialogResult.OK) { textVisionMmproj.Text = d.FileName; RefreshCommand(); }
        };
        comboVisionDevice.SelectedIndexChanged += delegate { RefreshCommand(); };
        numVisionMaxTokens.ValueChanged += delegate { RefreshCommand(); };
        swMtp.CheckedChanged += delegate { RefreshCommand(); };
        numWindow.ValueChanged += delegate { RefreshCommand(); };
        numPort.ValueChanged += delegate { RefreshCommand(); };
        swApiMonitor.CheckedChanged += delegate { RefreshCommand(); };
        textExtra.TextChanged += delegate { RefreshCommand(); };

        // profiles events
        save.Click += delegate
        {
            UiToSettings();
            string name = comboProfiles.SelectedItem as string;
            if (string.IsNullOrEmpty(name)) name = "Стандартный";
            ConfigStore.SaveProfile(name, settings);
            settings.LastProfile = name;
            settings.Save();
            PopulateProfiles(name);
            logPage.Append("[лаунчер] Профиль сохранён: " + name);
        };
        saveAs.Click += delegate
        {
            using (InputDialog d = new InputDialog("Сохранить профиль", "Название профиля:", settings.LastProfile))
            {
                if (d.ShowDialog(this) == DialogResult.OK && d.Value != "")
                {
                    UiToSettings();
                    ConfigStore.SaveProfile(d.Value, settings);
                    settings.LastProfile = d.Value;
                    settings.Save();
                    PopulateProfiles(d.Value);
                    logPage.Append("[лаунчер] Профиль сохранён: " + d.Value);
                }
            }
        };
        apply.Click += delegate
        {
            string name = comboProfiles.SelectedItem as string;
            if (string.IsNullOrEmpty(name)) return;
            try
            {
                LauncherSettings s = ConfigStore.LoadProfile(name);
                if (s != null)
                {
                    settings = s;
                    settings.LastProfile = name;
                    LoadSettingsToUi();
                    settings.Save();
                    RefreshCommand();
                    logPage.Append("[лаунчер] Загружен профиль: " + name);
                }
            }
            catch (Exception e) { MessageBox.Show(this, "Не удалось загрузить профиль: " + e.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        };
        del.Click += delegate
        {
            string name = comboProfiles.SelectedItem as string;
            if (string.IsNullOrEmpty(name)) return;
            if (MessageBox.Show(this, "Удалить профиль «" + name + "»?", "Подтверждение",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            ConfigStore.DeleteProfile(name);
            PopulateProfiles("");
        };
        import.Click += delegate
        {
            if (MessageBox.Show(this, "Импортировать оригинальный рабочий конфиг (31,7 ток/с) с новыми моделью, контекстом 524288, PLE Direct SSD, портом 8080 и API Monitor?\n\nТекущие настройки будут заменены.",
                "Импорт оригинала", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            settings = LauncherSettings.CreateDefault("");
            settings.LastProfile = "Стандартный";
            ConfigStore.SaveProfile("Стандартный", settings);
            settings.Save();
            LoadSettingsToUi();
            RefreshCommand();
            logPage.Append("[лаунчер] Импортирован оригинальный профиль 31,7 ток/с.");
        };

        return page;
    }

    private void BuildRightColumn(Panel right)
    {
        // command card fills, hardware card on top
        CardPanel cmd = new CardPanel { Title = "Итоговая команда запуска", Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
        textCommand = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            Dock = DockStyle.Fill,
            BackColor = Theme.InputBg,
            ForeColor = Color.FromArgb(190, 203, 220),
            BorderStyle = BorderStyle.None,
            Font = Theme.Mono(8.2f)
        };
        Panel cmdBtns = new Panel { Dock = DockStyle.Bottom, Height = 78, BackColor = Theme.Surface };
        FlowLayoutPanel cmdFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, BackColor = Theme.Surface };
        FlatButton copy = new FlatButton { Text = "Копировать", Width = 112, Height = 30, Margin = new Padding(0, 0, 8, 8) };
        FlatButton openJson = new FlatButton { Text = "Открыть JSON", Width = 124, Height = 30, Margin = new Padding(0, 0, 8, 8) };
        FlatButton check = new FlatButton { Text = "Проверить пути", Width = 134, Height = 30, Margin = new Padding(0, 0, 8, 8) };
        FlatButton logs = new FlatButton { Text = "Папка логов", Width = 118, Height = 30, Margin = new Padding(0, 0, 8, 8) };
        cmdFlow.Controls.Add(copy);
        cmdFlow.Controls.Add(openJson);
        cmdFlow.Controls.Add(check);
        cmdFlow.Controls.Add(logs);
        cmdBtns.Controls.Add(cmdFlow);
        lblCmdWarn = new Label { Dock = DockStyle.Top, Height = 24, ForeColor = Theme.Yellow, Font = Theme.F(8.4f), Text = "", Visible = false };

        cmd.Controls.Add(textCommand);
        cmd.Controls.Add(lblCmdWarn);
        cmd.Controls.Add(cmdBtns);

        copy.Click += delegate
        {
            try { Clipboard.SetText(textCommand.Text); logPage.Append("[лаунчер] Команда скопирована в буфер обмена."); } catch { }
        };
        openJson.Click += delegate
        {
            UiToSettings();
            BuildResult b = ArgBuilder.Build(settings, hw);
            ConfigStore.WriteActive(b);
            try { Process.Start("notepad.exe", Paths.ActiveConfig); } catch (Exception e) { MessageBox.Show(this, e.Message); }
        };
        check.Click += delegate { CheckPaths(); };
        logs.Click += delegate { try { Process.Start("explorer.exe", Paths.LogsDir); } catch { } };

        CardPanel hard = new CardPanel { Title = "Оборудование", Dock = DockStyle.Top, Height = 236, Padding = new Padding(16, 48, 16, 14) };
        lblCpu = HardLabel(hard, 16, 54, 34);
        lblGpu = HardLabel(hard, 16, 90, 20);
        lblRamText = HardLabel(hard, 16, 120, 18);
        barRam = new MiniBar { Left = 16, Top = 142, Height = 6, Color = Theme.Accent, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
        lblVramText = HardLabel(hard, 16, 158, 18);
        barVram = new MiniBar { Left = 16, Top = 180, Height = 6, Color = Theme.Green, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
        lblDisk = HardLabel(hard, 16, 198, 20);
        hard.Controls.Add(lblCpu);
        hard.Controls.Add(lblGpu);
        hard.Controls.Add(lblRamText);
        hard.Controls.Add(barRam);
        hard.Controls.Add(lblVramText);
        hard.Controls.Add(barVram);
        hard.Controls.Add(lblDisk);
        hard.Resize += delegate
        {
            barRam.Width = hard.ClientSize.Width - 32;
            barVram.Width = hard.ClientSize.Width - 32;
            lblCpu.Width = lblGpu.Width = lblRamText.Width = lblVramText.Width = lblDisk.Width = hard.ClientSize.Width - 32;
        };

        right.Controls.Add(cmd);
        right.Controls.Add(hard);
    }

    private static Label HardLabel(Control parent, int x, int y, int height)
    {
        return new Label
        {
            Left = x,
            Top = y,
            Width = 320,
            Height = height,
            ForeColor = Theme.Muted,
            Font = Theme.F(8.8f),
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right
        };
    }

    // ------------------------------------------------------------------ row helpers
    private static Label SectionLabel(string text)
    {
        return new Label
        {
            Text = text.ToUpperInvariant(),
            Height = 34,
            ForeColor = Theme.Accent,
            Font = Theme.FB(8.6f),
            TextAlign = ContentAlignment.BottomLeft,
            Padding = new Padding(2, 0, 0, 6),
            Margin = new Padding(0, 8, 0, 2)
        };
    }

    private static void AddSection(FlowLayoutPanel flow, string text)
    {
        flow.Controls.Add(SectionLabel(text));
    }

    private static TextBox Input()
    {
        return new TextBox
        {
            BackColor = Theme.InputBg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = Theme.F(9.3f)
        };
    }

    private static NumericUpDown Num(int min, int max, int step, int value)
    {
        NumericUpDown n = new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Increment = step,
            BackColor = Theme.InputBg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = Theme.F(9.3f),
            Height = 26
        };
        decimal v = value;
        if (v < n.Minimum) v = n.Minimum;
        if (v > n.Maximum) v = n.Maximum;
        n.Value = v;
        return n;
    }

    private void AddRow(FlowLayoutPanel flow, string label, Control c)
    {
        flow.Controls.Add(Row(label, c));
    }

    private void AddRowPair(FlowLayoutPanel flow, string label, Control left, Control right)
    {
        Panel p = new Panel { Height = 40, BackColor = Color.Transparent, Margin = new Padding(0, 1, 0, 1) };
        Label l = new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            ForeColor = Theme.Text,
            Font = Theme.F(9.3f),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(2, 0, 8, 0)
        };
        Panel host = new Panel { Dock = DockStyle.Right, Width = 300, BackColor = Color.Transparent };
        Panel rightHost = new Panel { Dock = DockStyle.Right, Width = 104, BackColor = Color.Transparent };
        right.Dock = DockStyle.None;
        right.Left = 4;
        right.Top = 7;
        right.Width = 96;
        right.Height = 26;
        right.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        rightHost.Controls.Add(right);
        Panel leftHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        left.Dock = DockStyle.None;
        left.Left = 0;
        left.Top = 7;
        left.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        left.Width = 220;
        leftHost.Controls.Add(left);
        leftHost.Resize += delegate
        {
            try { left.Width = Math.Max(60, leftHost.ClientSize.Width); } catch { }
        };
        host.Controls.Add(leftHost);
        host.Controls.Add(rightHost);
        p.Controls.Add(l);
        p.Controls.Add(host);
        p.Resize += delegate
        {
            try { host.Width = Math.Max(220, (int)(p.ClientSize.Width * 0.46)); } catch { }
        };
        flow.Controls.Add(p);
    }

    private void AddPairRow(FlowLayoutPanel flow, string label, SwitchBox sw, string swText, NumericUpDown num)
    {
        Panel p = new Panel { Height = 40, BackColor = Color.Transparent, Margin = new Padding(0, 1, 0, 1) };
        Label l = new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            ForeColor = Theme.Text,
            Font = Theme.F(9.3f),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(2, 0, 8, 0)
        };
        Panel host = new Panel { Dock = DockStyle.Right, Width = 300, BackColor = Color.Transparent };
        Panel numHost = new Panel { Dock = DockStyle.Right, Width = 112, BackColor = Color.Transparent };
        num.Top = 7;
        num.Dock = DockStyle.None;
        num.Width = 112;
        numHost.Controls.Add(num);
        FlowLayoutPanel leftFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = Color.Transparent };
        sw.Margin = new Padding(0, 8, 0, 0);
        Label sl = new Label { Text = swText, Width = 42, Height = 26, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(8, 6, 0, 0) };
        leftFlow.Controls.Add(sw);
        leftFlow.Controls.Add(sl);
        host.Controls.Add(leftFlow);
        host.Controls.Add(numHost);
        p.Controls.Add(l);
        p.Controls.Add(host);
        p.Resize += delegate
        {
            try { host.Width = Math.Max(220, (int)(p.ClientSize.Width * 0.46)); } catch { }
        };
        flow.Controls.Add(p);
    }

    private void AddCheckRow(FlowLayoutPanel flow, string label, SwitchBox sw)
    {
        Panel host = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0), BackColor = Color.Transparent, Height = 34 };
        sw.Dock = DockStyle.Right;
        sw.Margin = new Padding(0);
        host.Controls.Add(sw);
        AddRow(flow, label, host);
    }

    private void AddButtonsRow(FlowLayoutPanel flow, params Control[] buttons)
    {
        FlowLayoutPanel f = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = true, BackColor = Color.Transparent, Margin = new Padding(0, 4, 0, 0), AutoSize = true };
        foreach (Control c in buttons) { c.Margin = new Padding(0, 0, 8, 0); f.Controls.Add(c); }
        flow.Controls.Add(f);
    }

    private void AddButtonRow(FlowLayoutPanel flow, Control button)
    {
        FlowLayoutPanel f = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, BackColor = Color.Transparent, Margin = new Padding(0, 4, 0, 0), AutoSize = true };
        f.Controls.Add(button);
        flow.Controls.Add(f);
    }

    private Label AddHint(FlowLayoutPanel flow, string text)
    {
        Label l = new Label
        {
            Text = text,
            Height = 36,
            ForeColor = Theme.Muted,
            Font = Theme.F(8.4f),
            Margin = new Padding(2, 0, 0, 4)
        };
        flow.Controls.Add(l);
        return l;
    }

    private void AddMultiline(FlowLayoutPanel flow, string label, TextBox box)
    {
        Panel p = new Panel { Height = 108, BackColor = Color.Transparent, Margin = new Padding(0, 4, 0, 4) };
        Label l = new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            ForeColor = Theme.Text,
            Font = Theme.F(9.3f),
            TextAlign = ContentAlignment.TopLeft,
            Padding = new Padding(2, 8, 8, 0)
        };
        Panel host = new Panel { Dock = DockStyle.Right, Width = 300, BackColor = Color.Transparent };
        box.Dock = DockStyle.Fill;
        host.Controls.Add(box);
        p.Controls.Add(l);
        p.Controls.Add(host);
        p.Resize += delegate
        {
            try { host.Width = Math.Max(160, (int)(p.ClientSize.Width * 0.46)); } catch { }
        };
        flow.Controls.Add(p);
    }

    private Panel Row(string label, Control control)
    {
        Panel p = new Panel { Height = 40, BackColor = Color.Transparent, Margin = new Padding(0, 1, 0, 1) };
        Label l = new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            ForeColor = Theme.Text,
            Font = Theme.F(9.3f),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(2, 0, 8, 0)
        };
        Panel host = new Panel { Dock = DockStyle.Right, Width = 260, BackColor = Color.Transparent };
        control.Dock = DockStyle.None;
        control.Left = 0;
        control.Top = Math.Max(0, (40 - control.Height) / 2);
        control.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        control.Width = 260;
        host.Controls.Add(control);
        p.Controls.Add(l);
        p.Controls.Add(host);
        p.Resize += delegate
        {
            try
            {
                host.Width = Math.Max(160, (int)(p.ClientSize.Width * 0.46));
                control.Width = Math.Max(60, host.ClientSize.Width);
            }
            catch { }
        };
        return p;
    }

    private static void SetNum(NumericUpDown n, int v)
    {
        decimal d = v;
        if (d < n.Minimum) d = n.Minimum;
        if (d > n.Maximum) d = n.Maximum;
        n.Value = d;
    }

    // ------------------------------------------------------------------ settings <-> ui
    private void PopulateProfiles(string select)
    {
        comboProfiles.Items.Clear();
        foreach (string p in ConfigStore.Profiles()) comboProfiles.Items.Add(p);
        if (comboProfiles.Items.Count == 0) return;
        int idx = -1;
        if (!string.IsNullOrEmpty(select))
            for (int i = 0; i < comboProfiles.Items.Count; i++)
                if (string.Equals((string)comboProfiles.Items[i], select, StringComparison.CurrentCultureIgnoreCase)) { idx = i; break; }
        if (idx < 0 && comboProfiles.Items.Count > 0) idx = 0;
        if (idx >= 0) comboProfiles.SelectedIndex = idx;
    }

    private void PopulateModels()
    {
        comboModels.Items.Clear();
        foreach (ModelEntry e in ModelLibrary.Scan()) comboModels.Items.Add(e);
        if (comboModels.Items.Count == 0)
        {
            logPage.Append("[лаунчер] В " + Paths.ModelsRoot + " не найдено GGUF-моделей.");
            return;
        }
        for (int i = 0; i < comboModels.Items.Count; i++)
        {
            ModelEntry e = (ModelEntry)comboModels.Items[i];
            if (string.Equals(e.Path, settings.ModelPath, StringComparison.OrdinalIgnoreCase))
            {
                comboModels.SelectedIndex = i;
                return;
            }
        }
        comboModels.SelectedIndex = 0;
    }

    private void LoadSettingsToUi()
    {
        loading = true;
        try
        {
            settings.Normalize();
            PopulateModels();
        textModel.Text = settings.ModelPath;
        textDisplay.Text = settings.DisplayName;
        SetNum(numContext, settings.Context);
        SyncContextPreset();
        SetNum(numThreads, settings.Threads);
        SetNum(numBatch, settings.PromptBatch);
        SetNum(numParallel, settings.Parallel);
        comboPle.SelectedIndex = settings.PleMode == "direct" ? 2 : settings.PleMode == "ram" ? 1 : 0;
        comboKv.SelectedIndex = settings.KvQuant == "q8_0" ? 1 : settings.KvQuant == "q4_0" ? 2 : settings.KvQuant == "nvfp4" ? 3 : 0;
        swBasin.Checked = settings.BasinEnabled;
        SetNum(numBasinResident, settings.BasinResident);
        SetNum(numBasinCap, settings.BasinCap);
        comboBasinIndex.SelectedIndex = settings.BasinIndex == "sphere" ? 1 : 0;
        comboBasinKv.SelectedIndex = settings.BasinKvQuant == "wht_int4" ? 1 : 0;
        swCold.Checked = settings.ColdLut;
        swColdQ2.Checked = settings.ColdQ2Lut;
        swRamAuto.Checked = settings.RamExpertsAuto;
        SetNum(numRamExperts, settings.RamExpertsMib);
        numRamExperts.Enabled = !settings.RamExpertsAuto;
        swVramPool.Checked = settings.VramPool;
        SetNum(numRamReserve, settings.RamReserveMib);
        SetNum(numVramReserve, settings.VramReserveMib);
        textExpert.Text = settings.ExpertProfile;
        swKvResident.Checked = settings.KvResident;
        swVision.Checked = settings.VisionEnabled;
        textVisionMmproj.Text = settings.VisionMmproj;
        comboVisionDevice.SelectedIndex = settings.VisionDevice == "gpu" ? 1 : 0;
        SetNum(numVisionMaxTokens, settings.VisionMaxTokens);
        VisionToggled();
        swMtp.Checked = settings.Mtp;
        SetNum(numWindow, settings.Window);
        SetNum(numPort, settings.Port);
        swApiMonitor.Checked = settings.ApiMonitor;
        textExtra.Text = settings.ExtraArgs;
        PopulateProfiles(settings.LastProfile);
        BasinToggled();
        lblThreadsHint.Text = "0 — движок берёт 70% доступных потоков. На этом ПК: " + hw.Logical + " логических потоков.";
        lblHeaderModel.Text = "Модель: " + (string.IsNullOrEmpty(settings.ModelPath) ? "не выбрана" : ModelLibrary.DisplayNameOf(settings.ModelPath));
        }
        finally { loading = false; }
        RefreshCommand();
    }

    private void SyncContextPreset()
    {
        int[] vals = new int[] { 4096, 8192, 16384, 32768, 65536, 131072, 262144, 524288, 786432, 1048576 };
        int idx = -1;
        for (int i = 0; i < vals.Length; i++) if (vals[i] == settings.Context) { idx = i; break; }
        if (idx >= 0) comboContextPreset.SelectedIndex = idx;
        else comboContextPreset.SelectedIndex = -1;
    }

    private void UiToSettings()
    {
        if (loading) return;
        settings.ModelPath = textModel.Text.Trim();
        settings.DisplayName = textDisplay.Text.Trim();
        if (settings.DisplayName == "") settings.DisplayName = ModelLibrary.DisplayNameOf(settings.ModelPath);
        settings.Context = (int)numContext.Value;
        settings.Threads = (int)numThreads.Value;
        settings.PromptBatch = (int)numBatch.Value;
        settings.Parallel = (int)numParallel.Value;
        settings.PleMode = comboPle.SelectedIndex == 2 ? "direct" : comboPle.SelectedIndex == 1 ? "ram" : "auto";
        string[] kv = new string[] { "fp16", "q8_0", "q4_0", "nvfp4" };
        settings.KvQuant = kv[Math.Max(0, comboKv.SelectedIndex)];
        settings.KvResident = swKvResident.Checked;
        settings.BasinEnabled = swBasin.Checked;
        settings.BasinResident = (int)numBasinResident.Value;
        settings.BasinCap = (int)numBasinCap.Value;
        settings.BasinIndex = comboBasinIndex.SelectedIndex == 1 ? "sphere" : "quest";
        settings.BasinKvQuant = comboBasinKv.SelectedIndex == 1 ? "wht_int4" : "int8";
        settings.ColdLut = swCold.Checked;
        settings.ColdQ2Lut = swColdQ2.Checked;
        settings.RamExpertsAuto = swRamAuto.Checked;
        settings.RamExpertsMib = (int)numRamExperts.Value;
        settings.VramPool = swVramPool.Checked;
        settings.RamReserveMib = (int)numRamReserve.Value;
        settings.VramReserveMib = (int)numVramReserve.Value;
        settings.ExpertProfile = textExpert.Text.Trim();
        settings.VisionEnabled = swVision.Checked;
        settings.VisionMmproj = textVisionMmproj.Text.Trim();
        settings.VisionDevice = comboVisionDevice.SelectedIndex == 1 ? "gpu" : "cpu";
        settings.VisionMaxTokens = (int)numVisionMaxTokens.Value;
        settings.Mtp = swMtp.Checked;
        settings.Window = (int)numWindow.Value;
        settings.Port = (int)numPort.Value;
        settings.ApiMonitor = swApiMonitor.Checked;
        settings.ExtraArgs = textExtra.Text.Trim();
        string profile = comboProfiles.SelectedItem as string;
        if (!string.IsNullOrEmpty(profile)) settings.LastProfile = profile;
        settings.Normalize();
    }

    private void BasinToggled()
    {
        bool on = swBasin.Checked;
        comboKv.Enabled = !on;
        numBasinResident.Enabled = on;
        numBasinCap.Enabled = on;
        comboBasinIndex.Enabled = on;
        comboBasinKv.Enabled = on;
        if (on)
        {
            comboKv.SelectedIndex = 0;
            swKvResident.Checked = false;
        }
        swKvResident.Enabled = !on;
    }

    private void VisionToggled()
    {
        bool on = swVision.Checked;
        textVisionMmproj.Enabled = on;
        comboVisionDevice.Enabled = on;
        numVisionMaxTokens.Enabled = on;
    }

    // ------------------------------------------------------------------ refresh
    private void RefreshHardware()
    {
        try
        {
            hw.Refresh();
            lblCpu.Text = hw.CpuName + "\n" + hw.Cores + " ядер · " + hw.Logical + " потоков · " + hw.OsName;
            lblGpu.Text = "GPU: " + hw.GpuName + (hw.Driver != "" ? " · драйвер " + hw.Driver : "");
            lblRamText.Text = "RAM: " + Theme.FormatMib(hw.RamFreeMib) + " свободно из " + Theme.FormatMib(hw.RamTotalMib);
            barRam.Value = hw.RamTotalMib > 0 ? (double)(hw.RamTotalMib - hw.RamFreeMib) / hw.RamTotalMib : 0;
            double vramTotal = hw.VramTotalMib;
            lblVramText.Text = "VRAM: " + (vramTotal > 0 ? Theme.FormatMib(vramTotal) + " всего" : "нет данных");
            lblDisk.Text = "Диск " + hw.DiskLabel + ": свободно " + Theme.FormatMib(hw.DiskFreeMib) + " (модель и PLE читаются с этого диска)";
            lblStatusbarRight.Text = "RAM " + Theme.FormatMib(hw.RamTotalMib) + " · " + hw.GpuName +
                                     (hw.VramTotalMib > 0 ? " " + Theme.FormatMib(hw.VramTotalMib) : "") +
                                     " · контекст " + MonitorPage.FormatTokens(settings.Context);
        }
        catch { }
    }

    private void RefreshCommand()
    {
        if (loading) return;
        try
        {
            UiToSettings();
        }
        catch { }
        BuildResult b = ArgBuilder.Build(settings, hw);
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Сервер API:");
        sb.AppendLine(ArgBuilder.CommandLine(settings));
        sb.AppendLine();
        sb.AppendLine("Аргументы движка (" + b.Args.Count + "):");
        sb.AppendLine(FormatArgs(b.Args));
        string ctxMode = settings.BasinEnabled ? "BasinKV (RAM)" : (settings.KvResident ? "RAM (--kv-resident 1)" : "VRAM");
        string visionMode = settings.VisionEnabled ? (settings.VisionDevice == "gpu" ? "GPU" : "CPU") : "выкл";
        sb.AppendLine();
        sb.AppendLine("Контекст: " + ctxMode + " · Зрение: " + visionMode + " · Инструменты: API (tools)");
        if (b.Warnings.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Предупреждения:");
            foreach (string w in b.Warnings) sb.AppendLine("• " + w);
        }
        textCommand.Text = sb.ToString();
        textCommand.SelectionStart = 0;
        textCommand.ScrollToCaret();
        lblCmdWarn.Visible = b.Warnings.Count > 0;
        lblCmdWarn.Text = b.Warnings.Count > 0 ? ("⚠ " + b.Warnings.Count + " предупреждений — см. текст команды") : "";
        lblHeaderModel.Text = "Модель: " + (string.IsNullOrEmpty(settings.ModelPath) ? "не выбрана" : ModelLibrary.DisplayNameOf(settings.ModelPath)) +
                              " · контекст " + MonitorPage.FormatTokens(settings.Context);
        lblStatusbarLeft.Text = "API: http://127.0.0.1:" + settings.Port + "/v1   ·   API Monitor: " + (settings.ApiMonitor ? "вкл" : "выкл") +
                                "   ·   PLE: " + (settings.PleMode == "direct" ? "SSD Direct" : settings.PleMode == "ram" ? "RAM" : "авто");
    }

    private static string FormatArgs(List<string> args)
    {
        StringBuilder sb = new StringBuilder();
        bool hasFlag = false;
        foreach (string a in args)
        {
            if (a.StartsWith("--"))
            {
                if (hasFlag) sb.AppendLine();
                if (sb.Length > 0 && sb[sb.Length - 1] != '\n') sb.AppendLine();
                sb.Append(a);
                hasFlag = true;
            }
            else
            {
                sb.Append(' ');
                sb.Append(a.IndexOf(' ') >= 0 ? "\"" + a + "\"" : a);
            }
        }
        return sb.ToString().TrimEnd();
    }

    // ------------------------------------------------------------------ actions
    private void CheckPaths()
    {
        UiToSettings();
        BuildResult b = ArgBuilder.Build(settings, hw);
        List<string> lines = new List<string>();
        lines.Add(Ok(File.Exists(b.EngineExe), "Движок: " + b.EngineExe));
        lines.Add(Ok(File.Exists(b.PythonPath), "Python окружения: " + b.PythonPath));
        lines.Add(Ok(File.Exists(b.ServerScript), "Сервер API: " + b.ServerScript));
        lines.Add(Ok(File.Exists(settings.ModelPath), "Модель: " + (settings.ModelPath == "" ? "не выбрана" : settings.ModelPath)));
        if (ModelLibrary.IsSplitFirstShard(settings.ModelPath))
        {
            string second = ModelLibrary.SiblingShard(settings.ModelPath, 2);
            lines.Add(Ok(second != null, "Второй шард: " + (second ?? "не найден")));
            lines.Add("   Размер модели: " + ArgBuilder.ModelSizeMib(settings.ModelPath) + " МБ");
        }
        lines.Add(Ok(!string.IsNullOrEmpty(settings.ExpertProfile) && File.Exists(settings.ExpertProfile),
            "Профиль экспертов: " + (settings.ExpertProfile == "" ? "не задан" : settings.ExpertProfile)));
        string tok = Path.Combine(Paths.DefaultPackDir, "tokenizer");
        lines.Add(Ok(File.Exists(Path.Combine(tok, "vocab.json")), "Токенизатор: " + tok));
        lines.Add(Ok(Directory.Exists(Paths.LogsDir), "Папка логов: " + Paths.LogsDir));
        lines.Add("");
        lines.Add("Свободно RAM: " + hw.RamFreeMib + " МБ из " + hw.RamTotalMib + " МБ");
        lines.Add("GPU: " + hw.GpuName + " · VRAM " + hw.VramTotalMib.ToString("0") + " МБ");
        if (b.Warnings.Count > 0)
        {
            lines.Add("");
            lines.Add("Предупреждения:");
            foreach (string w in b.Warnings) lines.Add("• " + w);
        }
        MessageBox.Show(this, string.Join("\n", lines.ToArray()), "Проверка путей и настроек",
            MessageBoxButtons.OK, b.Warnings.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    private static string Ok(bool ok, string text)
    {
        return (ok ? "✓ " : "✗ ") + text;
    }

    private void StartServer()
    {
        if (runner.Running) return;
        UiToSettings();
        BuildResult b = ArgBuilder.Build(settings, hw);
        if (!File.Exists(b.EngineExe) || !File.Exists(b.PythonPath) || !File.Exists(b.ServerScript))
        {
            MessageBox.Show(this, "Не найдены файлы движка или Python.\n\n" + string.Join("\n", b.Warnings.ToArray()),
                "Невозможно запустить", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (string.IsNullOrEmpty(settings.ModelPath) || !File.Exists(settings.ModelPath))
        {
            MessageBox.Show(this, "Файл модели не найден. Выберите модель из библиотеки.", "Невозможно запустить",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (ServerRunner.PortInUse(settings.Port))
        {
            MessageBox.Show(this, "Порт " + settings.Port + " уже занят. Остановите другой сервер или измените порт API.",
                "Порт занят", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (AnyStrayEngine())
        {
            if (MessageBox.Show(this, "Обнаружен работающий процесс strata-poly.exe (возможно, от прошлого запуска).\nЗавершить его, чтобы освободить RAM/VRAM?",
                "Найден старый движок", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                ServerRunner.KillStrayEngine();
            else return;
        }
        settings.Save();
        try
        {
            ConfigStore.WriteActive(b);
        }
        catch (Exception e)
        {
            MessageBox.Show(this, "Не удалось записать конфигурацию: " + e.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        apiPage.SetContext("http://127.0.0.1:" + settings.Port, settings.ApiMonitor);
        activePort = settings.Port;
        logPage.Append("");
        logPage.Append("=== Запуск модели: " + ModelLibrary.DisplayNameOf(settings.ModelPath) + " ===");
        logPage.Append("[лаунчер] Контекст " + settings.Context + ", порт " + settings.Port + ", параллельных запросов " + settings.Parallel);
        state = RunState.Starting;
        UpdateStateUi();
        runner.Start(b.PythonPath, b.ServerScript, b.ConfigPath, settings.Port, settings.EngineDir);
        if (runner.LastError != "")
        {
            state = RunState.Failed;
            UpdateStateUi();
            MessageBox.Show(this, runner.LastError, "Ошибка запуска", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        StartPolling();
    }

    private static bool AnyStrayEngine()
    {
        try { return Process.GetProcessesByName("strata-poly").Length > 0; }
        catch { return false; }
    }

    private void StopServerAsync()
    {
        if (!runner.Running && state == RunState.Stopped) return;
        state = RunState.Stopping;
        UpdateStateUi();
        polling = false;
        Thread t = new Thread(delegate ()
        {
            runner.Stop();
            ServerRunner.KillStrayEngine();
            try { BeginInvoke((MethodInvoker)delegate { OnStopped(); }); } catch { }
        });
        t.IsBackground = true;
        t.Start();
    }

    private void OnStopped()
    {
        state = RunState.Stopped;
        monitor.SetOffline("Сервер остановлен");
        UpdateStateUi();
        logPage.Append("[лаунчер] Сервер и движок остановлены.");
    }

    private void RestartServer()
    {
        if (!runner.Running)
        {
            StartServer();
            return;
        }
        state = RunState.Stopping;
        UpdateStateUi();
        polling = false;
        Thread t = new Thread(delegate ()
        {
            runner.Stop();
            ServerRunner.KillStrayEngine();
            Thread.Sleep(600);
            try { BeginInvoke((MethodInvoker)delegate { StartServer(); }); } catch { }
        });
        t.IsBackground = true;
        t.Start();
    }

    private void StartPolling()
    {
        if (polling) return;
        polling = true;
        pollThread = new Thread(PollLoop);
        pollThread.IsBackground = true;
        pollThread.Name = "metrics-poll";
        pollThread.Start();
    }

    private void PollLoop()
    {
        while (polling)
        {
            if (!runner.Running)
            {
                bool expected = state == RunState.Stopping;
                if (!expected)
                {
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (state == RunState.Starting || state == RunState.Running)
                            {
                                state = RunState.Failed;
                                UpdateStateUi();
                                logPage.Append("[лаунчер] Сервер завершился неожиданно (код " + runner.ExitCode + "). Смотрите лог выше.");
                            }
                        });
                    }
                    catch { }
                }
                break;
            }
            string baseUrl = "http://127.0.0.1:" + activePort;
            string health = Http.TryGet(baseUrl + "/health", 900);
            MetricsSnapshot snap;
            if (health != null)
            {
                string metrics = Http.TryGet(baseUrl + "/metrics", 1800);
                snap = MetricsSnapshot.Parse(health, metrics);
            }
            else
            {
                snap = MetricsSnapshot.Offline("Запуск сервера…");
            }
            string apiRows = null;
            if (settings.ApiMonitor && health != null)
                apiRows = Http.TryGet(baseUrl + "/api/requests", 1800);
            try
            {
                BeginInvoke((MethodInvoker)delegate { ApplySnapshot(snap, apiRows); });
            }
            catch { break; }
            Thread.Sleep(1000);
        }
    }

    private void ApplySnapshot(MetricsSnapshot s, string apiRows)
    {
        if (IsDisposed) return;
        if (!runner.Running) return;
        monitor.UpdateSnapshot(s);
        if (s.ServerUp && s.Loaded && state == RunState.Starting)
        {
            state = RunState.Running;
            UpdateStateUi();
            logPage.Append("[лаунчер] Модель загружена, API доступен: http://127.0.0.1:" + activePort + "/v1");
        }
        if (state == RunState.Starting)
        {
            pill.Set("Загрузка модели…", Color.FromArgb(60, 52, 24), Theme.Yellow, Theme.Yellow);
            lblStatusbarLeft.Text = "Модель загружается… " + (s.StateText == "Сервер не запущен" ? "" : s.StateText);
        }
        else if (state == RunState.Running)
        {
            lblStatusbarLeft.Text = "API: http://127.0.0.1:" + activePort + "/v1   ·   " + s.StateText +
                                    "   ·   API Monitor: " + (s.ApiMonitor ? "вкл" : "выкл");
        }
        if (s.RamTotalMib > 0)
        {
            lblRamText.Text = "RAM: " + Theme.FormatMib(s.RamUsedMib) + " занято из " + Theme.FormatMib(s.RamTotalMib);
            barRam.Value = s.RamUsedMib / s.RamTotalMib;
        }
        if (s.VramTotalMib > 0)
        {
            lblVramText.Text = "VRAM: " + Theme.FormatMib(s.VramUsedMib) + " занято из " + Theme.FormatMib(s.VramTotalMib) +
                               (s.GpuUtil > 0 ? " · GPU " + s.GpuUtil.ToString("0") + "%" : "");
            barVram.Value = s.VramUsedMib / s.VramTotalMib;
        }
        if (settings.ApiMonitor && apiRows != null) apiPage.UpdateRows(apiRows);
    }

    private void UpdateStateUi()
    {
        switch (state)
        {
            case RunState.Stopped:
                pill.Set("Остановлен", Theme.Surface2, Theme.Muted, Theme.Muted);
                btnStart.Enabled = true; btnStop.Enabled = false; btnRestart.Enabled = false;
                lblStatusbarLeft.Text = "Сервер остановлен · API: http://127.0.0.1:" + activePort + "/v1";
                break;
            case RunState.Starting:
                pill.Set("Загрузка модели…", Color.FromArgb(60, 52, 24), Theme.Yellow, Theme.Yellow);
                btnStart.Enabled = false; btnStop.Enabled = true; btnRestart.Enabled = false;
                break;
            case RunState.Running:
                pill.Set("Работает", Theme.GreenDim, Theme.Green, Theme.Green);
                btnStart.Enabled = false; btnStop.Enabled = true; btnRestart.Enabled = true;
                break;
            case RunState.Stopping:
                pill.Set("Остановка…", Theme.RedDim, Theme.Red, Theme.Red);
                btnStart.Enabled = false; btnStop.Enabled = false; btnRestart.Enabled = false;
                break;
            case RunState.Failed:
                pill.Set("Ошибка", Theme.RedDim, Theme.Red, Theme.Red);
                btnStart.Enabled = true; btnStop.Enabled = runner.Running; btnRestart.Enabled = false;
                lblStatusbarLeft.Text = "Ошибка запуска — откройте вкладку «Логи»";
                break;
        }
        if (state == RunState.Stopped) monitor.SetOffline("Сервер не запущен");
    }

    private void OnRunnerLine(object sender, LogLineEventArgs e)
    {
        try
        {
            string prefix = e.Engine ? "движок │ " : "";
            string text = DateTime.Now.ToString("HH:mm:ss") + "  " + prefix + e.Text;
            BeginInvoke((MethodInvoker)delegate { logPage.Append(text); });
        }
        catch { }
    }

    private void OnClosing(object sender, FormClosingEventArgs e)
    {
        if (runner.Running)
        {
            if (MessageBox.Show(this, "Модель работает. Остановить сервер и движок перед закрытием?",
                "Завершение работы", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }
            polling = false;
            runner.Stop();
            ServerRunner.KillStrayEngine();
        }
        try { UiToSettings(); settings.Save(); } catch { }
    }
}

public class MiniBar : Control
{
    private double value;
    public Color Color = Theme.Accent;

    public MiniBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        Height = 6;
        BackColor = Color.Transparent;
    }

    public double Value
    {
        get { return value; }
        set { this.value = Math.Max(0, Math.Min(1, value)); Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle r = new Rectangle(0, 0, Width, Height);
        Theme.FillRound(e.Graphics, r, Height / 2, Theme.InputBg);
        int w = (int)(Width * value);
        if (w > 2) Theme.FillRound(e.Graphics, new Rectangle(0, 0, w, Height), Height / 2, Color);
    }
}
