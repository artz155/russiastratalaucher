// PolyStrata Launcher - live log page.
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

public class LogPage : UserControl
{
    private RichTextBox box;
    private TextBox findBox;
    private Label countLabel;
    private bool autoScroll = true;
    private int lines;

    public LogPage()
    {
        BackColor = Theme.Bg;
        Padding = new Padding(4, 8, 4, 4);

        Panel top = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Theme.Bg };
        Label title = new Label
        {
            Text = "Логи в реальном времени",
            Dock = DockStyle.Left,
            Width = 280,
            ForeColor = Theme.Text,
            Font = Theme.FB(11f),
            TextAlign = ContentAlignment.MiddleLeft
        };
        CheckBox auto = new CheckBox
        {
            Text = "Автопрокрутка",
            Checked = true,
            Dock = DockStyle.Right,
            Width = 130,
            ForeColor = Theme.Muted,
            TextAlign = ContentAlignment.MiddleLeft
        };
        auto.CheckedChanged += delegate { autoScroll = auto.Checked; };
        FlatButton open = new FlatButton { Text = "Открыть файл", Dock = DockStyle.Right, Width = 120 };
        open.Click += delegate
        {
            try { System.Diagnostics.Process.Start("notepad.exe", Paths.ServerLog); } catch { }
        };
        FlatButton openEngine = new FlatButton { Text = "Журнал движка", Dock = DockStyle.Right, Width = 130 };
        openEngine.Click += delegate
        {
            try { System.Diagnostics.Process.Start("notepad.exe", Paths.EngineLog); } catch { }
        };
        FlatButton clear = new FlatButton { Text = "Очистить", Dock = DockStyle.Right, Width = 100 };
        clear.Click += delegate { box.Clear(); lines = 0; UpdateCount(); };
        findBox = new TextBox
        {
            Width = 150,
            Dock = DockStyle.Right,
            BackColor = Theme.InputBg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = Theme.F(9f)
        };
        FlatButton find = new FlatButton { Text = "Найти", Dock = DockStyle.Right, Width = 74 };
        find.Click += delegate { FindNext(); };
        countLabel = new Label { Dock = DockStyle.Right, Width = 92, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleCenter, Text = "0 строк" };

        top.Controls.Add(title);
        top.Controls.Add(findBox);
        top.Controls.Add(find);
        top.Controls.Add(countLabel);
        top.Controls.Add(clear);
        top.Controls.Add(open);
        top.Controls.Add(openEngine);
        top.Controls.Add(auto);

        box = new RichTextBox
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.InputBg,
            ForeColor = Color.FromArgb(205, 214, 226),
            BorderStyle = BorderStyle.None,
            Font = Theme.Mono(8.7f),
            WordWrap = false,
            ScrollBars = RichTextBoxScrollBars.Both,
            DetectUrls = false,
            ReadOnly = true,
            HideSelection = false
        };
        Panel wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 6, 10, 10), BackColor = Theme.InputBg };
        wrap.Controls.Add(box);

        Controls.Add(wrap);
        Controls.Add(top);
    }

    public void Append(string text)
    {
        if (IsDisposed || box.IsDisposed) return;
        if (text == null) return;
        box.SelectionStart = box.TextLength;
        box.SelectionLength = 0;
        box.SelectionColor = Color.FromArgb(205, 214, 226);
        box.AppendText(text + "\n");
        lines++;
        if (box.Lines.Length > 6000)
        {
            int cut = box.GetFirstCharIndexFromLine(1500);
            if (cut > 0) box.Select(0, cut);
            if (cut > 0) box.SelectedText = "";
        }
        if (autoScroll)
        {
            box.SelectionStart = box.TextLength;
            box.ScrollToCaret();
        }
        if (lines % 5 == 0) UpdateCount();
    }

    private void UpdateCount()
    {
        countLabel.Text = box.Lines.Length + " строк";
    }

    private void FindNext()
    {
        string q = findBox.Text;
        if (string.IsNullOrEmpty(q)) return;
        int start = box.SelectionStart + box.SelectionLength;
        int idx = box.Text.IndexOf(q, Math.Min(start, box.TextLength), StringComparison.CurrentCultureIgnoreCase);
        if (idx < 0) idx = box.Text.IndexOf(q, 0, StringComparison.CurrentCultureIgnoreCase);
        if (idx >= 0)
        {
            box.Select(idx, q.Length);
            box.ScrollToCaret();
            box.Focus();
        }
    }
}
