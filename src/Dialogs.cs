// PolyStrata Launcher - small dialogs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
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
    private TextBox imagePath;
    private CheckBox toolsCheck;

    public TestGenerationDialog(string baseUrl)
    {
        this.baseUrl = baseUrl;
        Text = "Тест генерации";
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        ClientSize = new Size(820, 640);
        MinimumSize = new Size(680, 520);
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
            Value = 256,
            BackColor = Theme.InputBg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle
        };
        Label l3 = new Label { Text = "Картинка (необязательно)", Left = 18, Top = 156, Width = 140, ForeColor = Theme.Muted };
        imagePath = new TextBox
        {
            Left = 164,
            Top = 154,
            Width = 500,
            BackColor = Theme.InputBg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right
        };
        FlatButton pickImage = new FlatButton { Text = "Обзор…", Left = 674, Top = 152, Width = 86, Height = 26 };
        pickImage.Click += delegate
        {
            using (OpenFileDialog d = new OpenFileDialog { Filter = "Изображения (*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp|Все файлы (*.*)|*.*", Title = "Картинка для модели" })
                if (d.ShowDialog(this) == DialogResult.OK) imagePath.Text = d.FileName;
        };
        toolsCheck = new CheckBox
        {
            Text = "Проверить вызов инструмента (tools / function calling)",
            Left = 18,
            Top = 190,
            Width = 500,
            ForeColor = Theme.Text
        };
        send = new FlatButton { Text = "Отправить запрос", Left = 650, Top = 114, Width = 152, Primary = true, Height = 32 };
        send.Click += delegate { Send(); };
        FlatButton toolsBtn = new FlatButton { Text = "Тест инструментов", Left = 500, Top = 114, Width = 142, Height = 32 };
        toolsBtn.Click += delegate
        {
            prompt.Text = "What is the weather in Moscow? Use the get_weather tool.";
            toolsCheck.Checked = true;
            maxTokens.Value = 256;
            Send();
        };

        status = new Label { Left = 270, Top = 120, Width = 220, Height = 22, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleRight };
        output = new RichTextBox
        {
            Left = 18,
            Top = 226,
            Width = 784,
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
        Controls.Add(l3);
        Controls.Add(imagePath);
        Controls.Add(pickImage);
        Controls.Add(toolsCheck);
        Controls.Add(status);
        Controls.Add(send);
        Controls.Add(toolsBtn);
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
            imagePath.Width = Math.Max(200, ClientSize.Width - 320);
            pickImage.Left = imagePath.Right + 10;
            output.Width = ClientSize.Width - 36;
            output.Height = ClientSize.Height - 244;
            send.Left = ClientSize.Width - 170;
            status.Width = toolsBtn.Left - status.Left - 10;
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
        string img = imagePath.Text.Trim();
        if (img != "")
        {
            try
            {
                if (!File.Exists(img)) throw new FileNotFoundException("Файл не найден: " + img);
                FileInfo fi = new FileInfo(img);
                if (fi.Length > 25L * 1024 * 1024) throw new InvalidOperationException("Картинка больше 25 МБ.");
                string mime = MimeOf(img);
                string b64 = Convert.ToBase64String(File.ReadAllBytes(img));
                List<object> parts = new List<object>();
                Dictionary<string, object> tp = new Dictionary<string, object>();
                tp["type"] = "text"; tp["text"] = text;
                parts.Add(tp);
                Dictionary<string, object> ip = new Dictionary<string, object>();
                ip["type"] = "image_url";
                Dictionary<string, object> iu = new Dictionary<string, object>();
                iu["url"] = "data:" + mime + ";base64," + b64;
                ip["image_url"] = iu;
                parts.Add(ip);
                msg["content"] = parts.ToArray();
            }
            catch (Exception e)
            {
                send.Enabled = true;
                output.Text = "Ошибка картинки:\r\n" + e.Message;
                return;
            }
        }
        else
        {
            msg["content"] = text;
        }
        messages.Add(msg);
        body["messages"] = messages.ToArray();
        body["max_tokens"] = max;
        body["temperature"] = 0.3;
        body["stream"] = false;
        if (toolsCheck.Checked)
        {
            Dictionary<string, object> fn = new Dictionary<string, object>();
            fn["name"] = "get_weather";
            fn["description"] = "Get the current weather for a city";
            Dictionary<string, object> props = new Dictionary<string, object>();
            Dictionary<string, object> city = new Dictionary<string, object>();
            city["type"] = "string"; city["description"] = "City name";
            props["city"] = city;
            Dictionary<string, object> pars = new Dictionary<string, object>();
            pars["type"] = "object"; pars["properties"] = props;
            pars["required"] = new object[] { "city" };
            fn["parameters"] = pars;
            Dictionary<string, object> tool = new Dictionary<string, object>();
            tool["type"] = "function"; tool["function"] = fn;
            body["tools"] = new object[] { tool };
            body["tool_choice"] = "auto";
        }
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
            object[] toolCalls = null;
            if (choices != null && choices.Length > 0)
            {
                content = Json.Text(choices[0], "message.content", "");
                reasoning = Json.Text(choices[0], "message.reasoning_content", "");
                toolCalls = Json.GetPath(choices[0], "message.tool_calls") as object[];
            }
            double completion = Json.Num(root, "usage.completion_tokens", 0);
            double promptTokens = Json.Num(root, "usage.prompt_tokens", 0);
            double tps = Json.Num(root, "timings.predicted_per_second", 0);
            if (tps <= 0 && seconds > 0 && completion > 0) tps = completion / seconds;
            status.Text = string.Format("готово за {0:0.0} с · {1:0.0} ток/с", seconds, tps);
            if (toolCalls != null && toolCalls.Length > 0)
            {
                status.Text = "инструмент вызван · " + seconds.ToString("0.0") + " с";
                output.Text = "ВЫЗОВ ИНСТРУМЕНТА (tool_calls):\r\n" + Json.Pretty(toolCalls);
                if (reasoning != "") output.AppendText("\r\n\r\nРассуждение:\r\n" + reasoning);
            }
            else if (content != "")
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
            if (imagePath.Text.Trim() != "") output.AppendText("\r\nКартинка: " + imagePath.Text.Trim());
        }
        catch (Exception e)
        {
            status.Text = "Ответ получен";
            output.Text = "Не удалось разобрать JSON: " + e.Message + "\r\n\r\n" + result;
        }
    }

    private static string MimeOf(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".jpg" || ext == ".jpeg") return "image/jpeg";
        if (ext == ".webp") return "image/webp";
        if (ext == ".gif") return "image/gif";
        if (ext == ".bmp") return "image/bmp";
        return "image/png";
    }
}
