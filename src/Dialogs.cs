// PolyStrata Launcher - small dialogs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;

public class InputDialog : Form
{
    private TextBox box;
    public string Value { get { return box.Text.Trim(); } }

    public InputDialog(string title, string label, string initial)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        ClientSize = new Size(440, 160);
        Font = Theme.F(9.5f);
        try { Icon = null; } catch { }

        Label l = new Label { Text = label, Left = 18, Top = 18, Width = 400, Height = 22, ForeColor = Theme.Muted };
        box = new TextBox
        {
            Left = 18,
            Top = 46,
            Width = 404,
            BackColor = Theme.InputBg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Text = initial ?? ""
        };
        FlatButton ok = new FlatButton { Text = "Сохранить", Left = 246, Top = 96, Width = 176, Primary = true, DialogResult = DialogResult.OK };
        FlatButton cancel = new FlatButton { Text = "Отмена", Left = 130, Top = 96, Width = 106, DialogResult = DialogResult.Cancel };
        AcceptButton = ok;
        CancelButton = cancel;
        Controls.Add(l);
        Controls.Add(box);
        Controls.Add(ok);
        Controls.Add(cancel);
    }
}

public class TestGenerationDialog : Form
{
    private TextBox prompt;
    private NumericUpDown maxTokens;
    private RichTextBox output;
    private Label status;
    private FlatButton send;
    private string baseUrl;

    public TestGenerationDialog(string baseUrl)
    {
        this.baseUrl = baseUrl;
        Text = "Тест генерации";
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        ClientSize = new Size(760, 560);
        MinimumSize = new Size(600, 460);
        Font = Theme.F(9.5f);

        Label l1 = new Label { Text = "Запрос к модели (POST /v1/chat/completions)", Left = 18, Top = 14, Width = 600, ForeColor = Theme.Muted };
        prompt = new TextBox
        {
            Left = 18,
            Top = 40,
            Width = 724,
            Height = 70,
            Multiline = true,
            BackColor = Theme.InputBg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Text = "Напиши короткое приветствие по-русски и назови себя.",
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right
        };
        Label l2 = new Label { Text = "Максимум токенов", Left = 18, Top = 120, Width = 140, ForeColor = Theme.Muted };
        maxTokens = new NumericUpDown
        {
            Left = 164,
            Top = 118,
            Width = 90,
            Minimum = 1,
            Maximum = 2048,
            Value = 128,
            BackColor = Theme.InputBg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle
        };
        send = new FlatButton { Text = "Отправить запрос", Left = 590, Top = 114, Width = 152, Primary = true, Height = 32 };
        send.Click += delegate { Send(); };

        status = new Label { Left = 270, Top = 120, Width = 310, Height = 22, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleRight };
        output = new RichTextBox
        {
            Left = 18,
            Top = 160,
            Width = 724,
            Height = 380,
            BackColor = Theme.InputBg,
            ForeColor = Color.FromArgb(215, 224, 236),
            BorderStyle = BorderStyle.None,
            Font = Theme.Mono(9f),
            ReadOnly = true,
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom
        };
        Controls.Add(l1);
        Controls.Add(prompt);
        Controls.Add(l2);
        Controls.Add(maxTokens);
        Controls.Add(status);
        Controls.Add(send);
        Controls.Add(output);

        output.Text = "Здесь появится ответ модели, время генерации и скорость.";
        Shown += delegate
        {
            Theme.DarkTitleBar(this);
            prompt.Focus();
            prompt.SelectAll();
        };
        Resize += delegate
        {
            prompt.Width = ClientSize.Width - 36;
            output.Width = ClientSize.Width - 36;
            output.Height = ClientSize.Height - 178;
            send.Left = ClientSize.Width - 170;
            status.Width = send.Left - status.Left - 10;
        };
    }

    private void Send()
    {
        if (baseUrl == "") { output.Text = "Сервер не запущен."; return; }
        send.Enabled = false;
        status.Text = "Запрос выполняется…";
        output.Text = "Ожидание ответа модели…";
        string text = prompt.Text;
        int max = (int)maxTokens.Value;

        Dictionary<string, object> body = new Dictionary<string, object>();
        List<object> messages = new List<object>();
        Dictionary<string, object> msg = new Dictionary<string, object>();
        msg["role"] = "user";
        msg["content"] = text;
        messages.Add(msg);
        body["messages"] = messages.ToArray();
        body["max_tokens"] = max;
        body["temperature"] = 0.3;
        body["stream"] = false;
        string json = Json.Serialize(body);

        Stopwatch sw = Stopwatch.StartNew();
        Thread t = new Thread(delegate ()
        {
            string result = null;
            string error = null;
            try { result = Http.PostJson(baseUrl + "/v1/chat/completions", json, 900000); }
            catch (Exception e) { error = e.Message; }
            sw.Stop();
            try
            {
                BeginInvoke((MethodInvoker)delegate { Finish(result, error, sw.Elapsed.TotalSeconds, max); });
            }
            catch { }
        });
        t.IsBackground = true;
        t.Start();
    }

    private void Finish(string result, string error, double seconds, int max)
    {
        send.Enabled = true;
        if (error != null)
        {
            status.Text = "Ошибка";
            output.Text = "Ошибка запроса:\r\n" + error;
            return;
        }
        try
        {
            object root = Json.Deserialize<object>(result);
            object[] choices = Json.GetPath(root, "choices") as object[];
            string content = "";
            string reasoning = "";
            if (choices != null && choices.Length > 0)
            {
                content = Json.Text(choices[0], "message.content", "");
                reasoning = Json.Text(choices[0], "message.reasoning_content", "");
            }
            double completion = Json.Num(root, "usage.completion_tokens", 0);
            double promptTokens = Json.Num(root, "usage.prompt_tokens", 0);
            double tps = Json.Num(root, "timings.predicted_per_second", 0);
            if (tps <= 0 && seconds > 0 && completion > 0) tps = completion / seconds;
            status.Text = string.Format("готово за {0:0.0} с · {1:0.0} ток/с", seconds, tps);
            if (content != "")
            {
                output.Text = content;
            }
            else if (reasoning != "")
            {
                output.Text = "[Рассуждение модели — основной ответ не поместился в лимит токенов]\r\n\r\n" + reasoning;
            }
            else
            {
                output.Text = "Ответ получен, но текст пуст:\r\n" + result;
            }
            output.AppendText("\r\n\r\n" + new string('-', 60) + "\r\n");
            output.AppendText(string.Format("Промпт: {0} токенов · выход: {1} токенов · всего: {2:0.0} с · декодирование: {3:0.0} ток/с",
                promptTokens, completion, seconds, tps));
        }
        catch (Exception e)
        {
            status.Text = "Ответ получен";
            output.Text = "Не удалось разобрать JSON: " + e.Message + "\r\n\r\n" + result;
        }
    }
}
