// PolyStrata Launcher - API Monitor page (/api/requests).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;

public class ApiRow
{
    public string Id = "";
    public string Time = "";
    public string Path = "";
    public string Model = "";
    public string State = "";
    public string Stream = "";
    public string Prompts = "";
    public string Outputs = "";
    public string Speed = "";
    public string Queue = "";
    public string First = "";
    public string Wall = "";
}

public class ApiPage : UserControl
{
    private DataGridView grid;
    private RichTextBox detail;
    private Label note;
    private List<ApiRow> rows = new List<ApiRow>();
    private string baseUrl = "";
    private bool apiEnabled = true;
    private string loadingId = "";
    private int refreshTick;

    public ApiPage()
    {
        BackColor = Theme.Bg;
        Padding = new Padding(4, 8, 4, 4);

        Panel top = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Theme.Bg };
        Label title = new Label
        {
            Text = "API Monitor",
            Dock = DockStyle.Left,
            Width = 240,
            ForeColor = Theme.Text,
            Font = Theme.FB(11f),
            TextAlign = ContentAlignment.MiddleLeft
        };
        note = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Theme.Muted,
            Font = Theme.F(9f),
            TextAlign = ContentAlignment.MiddleRight,
            Padding = new Padding(0, 0, 8, 0),
            Text = "ожидание данных…"
        };
        top.Controls.Add(title);
        top.Controls.Add(note);

        SplitContainer split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 360,
            BackColor = Theme.Bg,
            SplitterWidth = 6,
            Panel1MinSize = 160,
            Panel2MinSize = 140
        };
        split.Panel1.BackColor = Theme.Bg;
        split.Panel2.BackColor = Theme.Bg;

        grid = NewGrid();
        split.Panel1.Controls.Add(grid);

        Panel detailWrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.InputBg, Padding = new Padding(10) };
        detail = new RichTextBox
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.InputBg,
            ForeColor = Color.FromArgb(205, 214, 226),
            BorderStyle = BorderStyle.None,
            Font = Theme.Mono(8.7f),
            ReadOnly = true,
            WordWrap = false,
            ScrollBars = RichTextBoxScrollBars.Both
        };
        detailWrap.Controls.Add(detail);
        split.Panel2.Controls.Add(detailWrap);

        Controls.Add(split);
        Controls.Add(top);

        grid.SelectionChanged += delegate { LoadDetail(); };
        split.Resize += delegate
        {
            try
            {
                if (split.Height > 260 && split.SplitterDistance > split.Height - 160)
                    split.SplitterDistance = Math.Max(160, split.Height - 170);
            }
            catch { }
        };
    }

    private DataGridView NewGrid()
    {
        DataGridView g = new DataGridView();
        g.Dock = DockStyle.Fill;
        g.BackgroundColor = Theme.Surface;
        g.BorderStyle = BorderStyle.None;
        g.GridColor = Theme.BorderSoft;
        g.RowHeadersVisible = false;
        g.AllowUserToAddRows = false;
        g.AllowUserToDeleteRows = false;
        g.AllowUserToResizeRows = false;
        g.ReadOnly = true;
        g.MultiSelect = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersHeight = 32;
        g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Surface2;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Surface2;
        g.ColumnHeadersDefaultCellStyle.Font = Theme.FB(8.5f);
        g.DefaultCellStyle.BackColor = Theme.Surface;
        g.DefaultCellStyle.ForeColor = Theme.Text;
        g.DefaultCellStyle.SelectionBackColor = Theme.Surface2;
        g.DefaultCellStyle.SelectionForeColor = Theme.Text;
        g.DefaultCellStyle.Font = Theme.F(9f);
        g.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
        g.RowTemplate.Height = 28;
        string[] cols = new string[] { "Время", "Путь", "Модель", "Состояние", "Промпт", "Выход", "Скорость", "Всего, с" };
        foreach (string c in cols) g.Columns.Add(c, c);
        g.Columns[0].FillWeight = 9;
        g.Columns[1].FillWeight = 20;
        g.Columns[2].FillWeight = 22;
        g.Columns[3].FillWeight = 11;
        g.Columns[4].FillWeight = 8;
        g.Columns[5].FillWeight = 8;
        g.Columns[6].FillWeight = 11;
        g.Columns[7].FillWeight = 11;
        return g;
    }

    public void SetContext(string baseUrl, bool apiEnabled)
    {
        this.baseUrl = baseUrl;
        this.apiEnabled = apiEnabled;
    }

    public void UpdateRows(string json)
    {
        rows.Clear();
        object[] arr = null;
        if (json != null)
        {
            try
            {
                object root = Json.Deserialize<object>(json);
                arr = root as object[];
                if (arr == null) arr = Json.GetPath(root, "requests") as object[];
            }
            catch { }
        }
        if (arr != null)
        {
            foreach (object o in arr)
            {
                double ts = Json.Num(o, "started_at", 0);
                string when = ts > 0 ? DateTimeOffset.FromUnixTimeMilliseconds((long)(ts * 1000)).LocalDateTime.ToString("HH:mm:ss") : "—";
                ApiRow r = new ApiRow();
                r.Id = Json.Text(o, "id", "");
                r.Time = when;
                r.Path = Json.Text(o, "path", "");
                r.Model = Json.Text(o, "model", "");
                r.State = Translate(Json.Text(o, "state", ""));
                r.Stream = Json.Bool(o, "stream", false) ? "да" : "нет";
                r.Prompts = Json.Num(o, "usage.prompt_tokens", 0).ToString("0");
                r.Outputs = Json.Num(o, "usage.completion_tokens", 0).ToString("0");
                double speed = Json.Num(o, "timings.predicted_per_second", 0);
                r.Speed = speed > 0 ? speed.ToString("0.0") : "—";
                r.Queue = Json.Num(o, "queue_s", 0).ToString("0.00");
                r.First = Json.Num(o, "first_token_s", 0).ToString("0.00");
                r.Wall = Json.Num(o, "wallclock_s", 0).ToString("0.0");
                rows.Add(r);
            }
        }

        int selected = grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Index : -1;
        grid.Rows.Clear();
        foreach (ApiRow r in rows)
            grid.Rows.Add(r.Time, r.Path, r.Model, r.State, r.Prompts, r.Outputs, r.Speed, r.Wall);
        if (grid.Rows.Count > 0)
        {
            int idx = selected >= 0 && selected < grid.Rows.Count ? selected : 0;
            grid.Rows[idx].Selected = true;
        }
        else
        {
            detail.Text = apiEnabled
                ? "Запросов пока не было. Отправьте запрос на /v1/chat/completions — он появится здесь."
                : "API Monitor выключен. Включите его в настройках (порт и API) и перезапустите модель.";
        }
        note.Text = apiEnabled
            ? ("записей: " + rows.Count + " · /api/requests")
            : "API Monitor выключен в настройках";
        refreshTick++;
        if (apiEnabled && rows.Count > 0 && refreshTick % 5 == 0)
        {
            loadingId = "";
            LoadDetail();
        }
    }

    private static string Translate(string state)
    {
        switch (state)
        {
            case "queued": return "в очереди";
            case "running": return "выполняется";
            case "generating": return "генерация";
            case "prefill": return "чтение промпта";
            case "loading": return "загрузка";
            case "done": return "готово";
            case "completed": return "завершён";
            case "error": return "ошибка";
            case "failed": return "ошибка";
            case "cancelled": return "отменён";
            default: return state;
        }
    }

    private void LoadDetail()
    {
        if (!apiEnabled) return;
        if (baseUrl == "") return;
        if (grid.SelectedRows.Count == 0) return;
        int idx = grid.SelectedRows[0].Index;
        if (idx < 0 || idx >= rows.Count) return;
        ApiRow r = rows[idx];
        if (r.Id == "" || r.Id == loadingId) return;
        loadingId = r.Id;
        string url = baseUrl + "/api/requests?id=" + r.Id;
        Thread t = new Thread(delegate ()
        {
            string body = Http.TryGet(url, 3000);
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (IsDisposed) return;
                    ShowDetail(body, r);
                });
            }
            catch { }
        });
        t.IsBackground = true;
        t.Start();
    }

    private void ShowDetail(string json, ApiRow r)
    {
        if (json == null)
        {
            detail.Text = "Не удалось получить запись " + r.Id;
            return;
        }
        object o = null;
        try { o = Json.Deserialize<object>(json); } catch { }
        if (o == null)
        {
            detail.Text = json;
            return;
        }
        string input = Json.Text(o, "input", "");
        string output = Json.Text(o, "output", "");
        string reasoning = Json.Text(o, "reasoning", "");
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("ID: " + r.Id + "    " + r.Path + "    " + r.State);
        sb.AppendLine("Модель: " + Json.Text(o, "model", r.Model) + "    Поток: " + r.Stream +
                      "    Очередь: " + r.Queue + " с    Первый токен: " + r.First + " с    Всего: " + r.Wall + " с");
        sb.AppendLine(new string('-', 100));
        sb.AppendLine("ЗАПРОС:");
        sb.AppendLine(input);
        if (reasoning != "")
        {
            sb.AppendLine(new string('-', 100));
            sb.AppendLine("РАССУЖДЕНИЕ:");
            sb.AppendLine(reasoning);
        }
        sb.AppendLine(new string('-', 100));
        sb.AppendLine("ОТВЕТ:");
        sb.AppendLine(output);
        detail.Text = sb.ToString();
        detail.SelectionStart = 0;
        detail.ScrollToCaret();
    }
}
