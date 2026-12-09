// PolyStrata Launcher - dark theme primitives.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Theme
{
    public static readonly Color Bg = Color.FromArgb(13, 15, 19);
    public static readonly Color Surface = Color.FromArgb(21, 25, 32);
    public static readonly Color Surface2 = Color.FromArgb(28, 34, 43);
    public static readonly Color InputBg = Color.FromArgb(16, 20, 26);
    public static readonly Color Border = Color.FromArgb(40, 48, 60);
    public static readonly Color BorderSoft = Color.FromArgb(31, 38, 48);
    public static readonly Color Text = Color.FromArgb(232, 236, 242);
    public static readonly Color Muted = Color.FromArgb(138, 148, 166);
    public static readonly Color Accent = Color.FromArgb(79, 140, 255);
    public static readonly Color AccentHover = Color.FromArgb(104, 160, 255);
    public static readonly Color Green = Color.FromArgb(61, 214, 140);
    public static readonly Color GreenDim = Color.FromArgb(28, 70, 54);
    public static readonly Color Red = Color.FromArgb(240, 106, 106);
    public static readonly Color RedDim = Color.FromArgb(76, 34, 38);
    public static readonly Color Yellow = Color.FromArgb(242, 201, 76);
    public static readonly Color Purple = Color.FromArgb(167, 139, 250);

    public static Font F(float size)
    {
        return new Font("Segoe UI", size, FontStyle.Regular, GraphicsUnit.Point);
    }

    public static Font FB(float size)
    {
        return new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Point);
    }

    public static Font Mono(float size)
    {
        return new Font("Consolas", size, FontStyle.Regular, GraphicsUnit.Point);
    }

    public static GraphicsPath Round(Rectangle r, int radius)
    {
        GraphicsPath p = new GraphicsPath();
        int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void FillRound(Graphics g, Rectangle r, int radius, Color color)
    {
        using (GraphicsPath p = Round(r, radius))
        using (SolidBrush b = new SolidBrush(color))
            g.FillPath(b, p);
    }

    public static void DrawRound(Graphics g, Rectangle r, int radius, Color color, float width)
    {
        using (GraphicsPath p = Round(r, radius))
        using (Pen pen = new Pen(color, width))
            g.DrawPath(pen, p);
    }

    public static Color Mix(Color a, Color b, double t)
    {
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t),
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }

    public static string FormatMib(double mib)
    {
        if (double.IsNaN(mib) || mib < 0) return "—";
        if (mib >= 1024) return (mib / 1024.0).ToString("0.0") + " ГБ";
        return mib.ToString("0") + " МБ";
    }

    public static string FormatBytes(double bytes)
    {
        if (bytes >= 1024.0 * 1024 * 1024) return (bytes / (1024.0 * 1024 * 1024)).ToString("0.0") + " ГБ";
        if (bytes >= 1024 * 1024) return (bytes / (1024.0 * 1024)).ToString("0") + " МБ";
        return bytes.ToString("0") + " Б";
    }

    public static void DarkTitleBar(Form f)
    {
        try
        {
            int on = 1;
            if (DwmSetWindowAttribute(f.Handle, 20, ref on, sizeof(int)) != 0)
                DwmSetWindowAttribute(f.Handle, 19, ref on, sizeof(int));
        }
        catch { }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}

class FlatButton : Button
{
    public Color HoverColor = Theme.Surface2;
    public Color PressColor = Theme.InputBg;
    public Color BorderColor = Theme.Border;
    public Color TextColor = Theme.Text;
    public int Radius = 8;
    public bool Primary = false;
    private bool hover;
    private bool down;

    public FlatButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = Theme.F(9.5f);
        Cursor = Cursors.Hand;
        Height = 34;
        BackColor = Color.Transparent;
        UseVisualStyleBackColor = false;
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
        Color fill;
        if (!Enabled)
        {
            fill = Theme.Surface2;
        }
        else if (Primary)
        {
            fill = down ? Theme.Mix(Theme.Accent, Color.Black, 0.25) : hover ? Theme.AccentHover : Theme.Accent;
        }
        else
        {
            fill = down ? PressColor : hover ? HoverColor : Theme.Surface;
        }
        Theme.FillRound(g, r, Radius, fill);
        if (!Primary && BorderColor.A > 0)
            Theme.DrawRound(g, r, Radius, hover && Enabled ? Theme.Border : BorderColor, 1f);
        Color tc = !Enabled ? Theme.Muted : (Primary ? Color.White : TextColor);
        TextRenderer.DrawText(g, Text, Font, r, tc,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

class SwitchBox : CheckBox
{
    public SwitchBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        Size = new Size(44, 22);
        Cursor = Cursors.Hand;
        BackColor = Color.Transparent;
        Text = "";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle track = new Rectangle(1, 1, Width - 3, Height - 3);
        Color trackColor = Checked ? Theme.Accent : Theme.Border;
        if (!Enabled) trackColor = Theme.Mix(trackColor, Theme.Bg, 0.4);
        Theme.FillRound(g, track, track.Height / 2, trackColor);
        int knob = track.Height - 6;
        int x = Checked ? track.Right - knob - 3 : track.Left + 3;
        using (SolidBrush b = new SolidBrush(Checked ? Color.White : Theme.Muted))
            g.FillEllipse(b, x, track.Top + 3, knob, knob);
    }
}

class CardPanel : Panel
{
    public string Title = "";
    public string Subtitle = "";
    public Color AccentBar = Color.Empty;
    private int headerHeight = 46;

    public int HeaderHeight
    {
        get { return headerHeight; }
        set { headerHeight = value; Padding = new Padding(16, value, 16, 14); Invalidate(); }
    }

    public CardPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        Padding = new Padding(16, 46, 16, 14);
        Font = Theme.F(9f);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
        Theme.FillRound(g, r, 10, Theme.Surface);
        Theme.DrawRound(g, r, 10, Theme.BorderSoft, 1f);
        if (Title != "")
        {
            using (Font tf = Theme.FB(10.5f))
                TextRenderer.DrawText(g, Title, tf, new Rectangle(16, 12, Width - 32, 22), Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Subtitle != "")
            {
                using (Font sf = Theme.F(8.5f))
                    TextRenderer.DrawText(g, Subtitle, sf, new Rectangle(16, 30, Width - 32, 16), Theme.Muted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
        base.OnPaint(e);
    }
}

class StatCard : Panel
{
    public string Caption = "";
    public string Value = "—";
    public string Sub = "";
    public Color ValueColor = Theme.Text;
    public double Progress = -1;          // 0..1, <0 hides the bar
    public Color ProgressColor = Theme.Accent;

    public StatCard()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Surface;
        Height = 104;
    }

    public void Update(string value, string sub, double progress, Color color)
    {
        Value = value; Sub = sub; Progress = progress; ValueColor = color;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
        Theme.FillRound(g, r, 10, Theme.Surface);
        Theme.DrawRound(g, r, 10, Theme.BorderSoft, 1f);
        using (Font cf = Theme.F(8.5f))
        using (Font vf = Theme.FB(19f))
        using (Font sf = Theme.F(8.5f))
        {
            TextRenderer.DrawText(g, Caption.ToUpperInvariant(), cf, new Rectangle(14, 10, Width - 28, 16), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, Value, vf, new Rectangle(14, 28, Width - 28, 34), ValueColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            int suby = Height - 30;
            if (Progress >= 0)
            {
                Rectangle bar = new Rectangle(14, Height - 20, Width - 28, 5);
                Theme.FillRound(g, bar, 3, Theme.InputBg);
                int w = (int)Math.Round(bar.Width * Math.Max(0, Math.Min(1, Progress)));
                if (w > 0) Theme.FillRound(g, new Rectangle(bar.X, bar.Y, w, bar.Height), 3, ProgressColor);
                suby = Height - 38;
            }
            TextRenderer.DrawText(g, Sub, sf, new Rectangle(14, suby, Width - 28, 16), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}

class Sparkline : Panel
{
    private double[] values = new double[0];
    public Color LineColor = Theme.Green;
    public string Caption = "";

    public Sparkline()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Surface;
    }

    public void SetValues(double[] v)
    {
        values = v ?? new double[0];
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
        Theme.FillRound(g, r, 10, Theme.Surface);
        Theme.DrawRound(g, r, 10, Theme.BorderSoft, 1f);
        using (Font cf = Theme.F(8.5f))
            TextRenderer.DrawText(g, Caption, cf, new Rectangle(14, 8, Width - 28, 16), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        Rectangle plot = new Rectangle(14, 30, Math.Max(10, Width - 28), Math.Max(10, Height - 44));
        using (Pen grid = new Pen(Theme.BorderSoft))
        {
            for (int i = 0; i <= 3; i++)
            {
                int y = plot.Top + plot.Height * i / 3;
                g.DrawLine(grid, plot.Left, y, plot.Right, y);
            }
        }
        if (values.Length < 2) return;
        double max = 0;
        bool any = false;
        for (int i = 0; i < values.Length; i++) { if (values[i] > 0) any = true; if (values[i] > max) max = values[i]; }
        if (!any) return;
        max *= 1.15;
        PointF[] pts = new PointF[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            float x = plot.Left + (float)plot.Width * i / (values.Length - 1);
            float y = plot.Bottom - (float)(plot.Height * Math.Max(0, values[i]) / max);
            pts[i] = new PointF(x, y);
        }
        using (GraphicsPath path = new GraphicsPath())
        {
            path.AddLines(pts);
            path.AddLine(pts[pts.Length - 1].X, pts[pts.Length - 1].Y, plot.Right, plot.Bottom);
            path.AddLine(plot.Right, plot.Bottom, plot.Left, plot.Bottom);
            path.CloseFigure();
            using (LinearGradientBrush b = new LinearGradientBrush(plot,
                Color.FromArgb(70, LineColor), Color.FromArgb(6, LineColor), LinearGradientMode.Vertical))
                g.FillPath(b, path);
        }
        using (Pen pen = new Pen(LineColor, 1.8f))
            g.DrawLines(pen, pts);
        using (Font vf = Theme.F(8f))
            TextRenderer.DrawText(g, max.ToString("0.0") + "/с", vf,
                new Rectangle(plot.Right - 60, plot.Top - 2, 60, 14), Theme.Muted, TextFormatFlags.Right);
    }
}

class DarkCombo : ComboBox
{
    public DarkCombo()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        FlatStyle = FlatStyle.Flat;
        BackColor = Theme.InputBg;
        ForeColor = Theme.Text;
        DropDownStyle = ComboBoxStyle.DropDownList;
        ItemHeight = 22;
        Font = Theme.F(9.5f);
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) { e.DrawBackground(); return; }
        bool sel = (e.State & DrawItemState.Selected) != 0;
        using (SolidBrush b = new SolidBrush(sel ? Theme.Surface2 : Theme.InputBg))
            e.Graphics.FillRectangle(b, e.Bounds);
        string text = Items[e.Index].ToString();
        TextRenderer.DrawText(e.Graphics, text, Font, e.Bounds, sel ? Theme.Text : Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

class Pill : Control
{
    public Color FillColor = Theme.GreenDim;
    public Color TextColor = Theme.Green;
    public Color DotColor = Theme.Green;
    public bool ShowDot = true;

    public Pill()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = Theme.F(9f);
        Height = 28;
    }

    public void Set(string text, Color fill, Color textColor, Color dot)
    {
        Text = text; FillColor = fill; TextColor = textColor; DotColor = dot;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
        Theme.FillRound(g, r, Height / 2, FillColor);
        int textLeft = 12;
        if (ShowDot)
        {
            using (SolidBrush b = new SolidBrush(DotColor))
                g.FillEllipse(b, 11, Height / 2 - 3, 7, 7);
            textLeft = 24;
        }
        TextRenderer.DrawText(g, Text, Font, new Rectangle(textLeft, 0, Width - textLeft - 12, Height), TextColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

class DarkTabControl : TabControl
{
    public DarkTabControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        DrawMode = TabDrawMode.OwnerDrawFixed;
        SizeMode = TabSizeMode.Fixed;
        ItemSize = new Size(140, 38);
        Padding = new Point(16, 6);
        Font = Theme.F(9.5f);
        BackColor = Theme.Bg;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        Rectangle r = GetTabRect(e.Index);
        bool sel = e.Index == SelectedIndex;
        using (SolidBrush b = new SolidBrush(Theme.Bg))
            e.Graphics.FillRectangle(b, r);
        if (sel)
        {
            using (SolidBrush b = new SolidBrush(Theme.Surface))
                e.Graphics.FillRectangle(b, new Rectangle(r.X + 4, r.Y + 4, r.Width - 8, r.Height - 4));
            using (SolidBrush b = new SolidBrush(Theme.Accent))
                e.Graphics.FillRectangle(b, new Rectangle(r.X + 14, r.Bottom - 3, r.Width - 28, 2));
        }
        Color tc = sel ? Theme.Text : Theme.Muted;
        TextRenderer.DrawText(e.Graphics, TabPages[e.Index].Text, Font,
            new Rectangle(r.X, r.Y + 2, r.Width, r.Height - 4), tc,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using (SolidBrush b = new SolidBrush(Theme.Bg))
            e.Graphics.FillRectangle(b, ClientRectangle);
        base.OnPaint(e);
    }
}

class NavTab : Button
{
    public bool Active;
    private bool hover;

    public NavTab()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = Theme.F(9.8f);
        Cursor = Cursors.Hand;
        Height = 46;
        Width = 138;
        BackColor = Theme.Bg;
        UseVisualStyleBackColor = false;
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Rectangle r = new Rectangle(0, 0, Width, Height);
        Color bg = Active ? Theme.Surface : (hover ? Theme.Surface2 : Theme.Bg);
        using (SolidBrush b = new SolidBrush(bg)) g.FillRectangle(b, r);
        TextRenderer.DrawText(g, Text, Font, r, Active ? Theme.Text : (hover ? Theme.Text : Theme.Muted),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (Active)
        {
            using (SolidBrush b = new SolidBrush(Theme.Accent))
                g.FillRectangle(b, new Rectangle(18, Height - 3, Width - 36, 3));
        }
    }
}
