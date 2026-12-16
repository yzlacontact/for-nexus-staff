// The external window. C# 5 only.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal class Item
{
    public string Id;
    public string Label;
    public override string ToString() { return Label; }
}

internal static class Theme
{
    public static readonly Color Back = Color.FromArgb(17, 17, 17);
    public static readonly Color Side = Color.FromArgb(10, 10, 10);
    public static readonly Color Box = Color.FromArgb(26, 26, 29);
    public static readonly Color Card = Color.FromArgb(40, 40, 44);
    public static readonly Color CardAlt = Color.FromArgb(47, 47, 52);
    public static readonly Color Hover = Color.FromArgb(66, 66, 72);
    public static readonly Color Line = Color.FromArgb(58, 58, 64);
    public static readonly Color Muted = Color.FromArgb(155, 155, 162);
    public static readonly Color Good = Color.FromArgb(120, 220, 140);
    public static readonly Color Warn = Color.FromArgb(240, 170, 90);
    public static readonly Color Danger = Color.FromArgb(150, 45, 45);

    // White is the default; pink is the optional "Vice" look.
    public static readonly Color White = Color.White;
    public static readonly Color Vice = Color.FromArgb(255, 92, 170);
    public static Color Accent = Color.White;
}

// A titled box that holds a group of options.
internal class GroupPanel : Panel
{
    private readonly string heading;

    public GroupPanel(string heading)
    {
        this.heading = heading.ToUpper();
        BackColor = Theme.Box;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (Pen line = new Pen(Theme.Line))
        {
            e.Graphics.DrawRectangle(line, 0, 0, Width - 1, Height - 1);
            e.Graphics.DrawLine(line, 12, 30, Width - 12, 30);
        }
        using (Brush accent = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(accent, 12, 29, 34, 2);
        using (Font font = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            TextRenderer.DrawText(e.Graphics, heading, font, new Point(9, 8), Color.White);
    }
}

// An on/off switch with its label on the left. Changed only fires on a click.
internal class Toggle : Control
{
    private bool on;
    public Action Changed;

    public Toggle()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    public bool Checked
    {
        get { return on; }
        set { on = value; Invalidate(); }
    }

    private void Flip()
    {
        Checked = !on;
        if (Changed != null) Changed();
    }

    protected override void OnClick(EventArgs e) { base.OnClick(e); Focus(); Flip(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Space) Flip();
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Box);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width - 50, Height),
            Enabled ? Color.White : Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        int x = Width - 44, y = (Height - 20) / 2;
        Color track = on && Enabled ? Theme.Accent : Theme.Card;
        using (Brush brush = new SolidBrush(track))
        {
            g.FillEllipse(brush, x, y, 20, 20);
            g.FillEllipse(brush, x + 22, y, 20, 20);
            g.FillRectangle(brush, x + 10, y, 22, 20);
        }
        using (Brush knob = new SolidBrush(on && Enabled ? Color.FromArgb(17, 17, 17) : Theme.Muted))
            g.FillEllipse(knob, on ? x + 25 : x + 3, y + 3, 14, 14);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
    }
}

// Small line icons for the tabs, drawn in code on a 24 x 24 grid.
internal static class Icons
{
    public static void Draw(Graphics g, string name, int x, int y, int size, Color color)
    {
        GraphicsState saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(x, y);
        g.ScaleTransform(size / 24f, size / 24f);
        using (Pen p = new Pen(color, 2f))
        using (Brush b = new SolidBrush(color))
        {
            p.StartCap = p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            switch (name)
            {
                case "Self": // person
                    g.DrawEllipse(p, 8, 3, 8, 8);
                    g.DrawArc(p, 4, 14, 16, 14, 180, 180);
                    break;
                case "Vehicles": // car from the side
                    g.DrawLines(p, Points(3,17, 2,17, 2,12, 5,11, 8,6, 16,6, 19,11, 22,12, 22,17, 21,17));
                    g.DrawLine(p, 5, 11, 19, 11);
                    g.DrawLine(p, 10, 17, 14, 17);
                    g.DrawEllipse(p, 4, 15, 5, 5);
                    g.DrawEllipse(p, 15, 15, 5, 5);
                    break;
                case "Items": // box
                    g.DrawPolygon(p, Points(12,2, 21,7, 21,17, 12,22, 3,17, 3,7));
                    g.DrawLines(p, Points(3,7, 12,12, 21,7));
                    g.DrawLine(p, 12, 12, 12, 22);
                    break;
                case "Teleport": // map pin
                    g.DrawArc(p, 5, 2, 14, 14, 150, 240);
                    g.DrawLines(p, Points(6,13, 12,22, 18,13));
                    g.DrawEllipse(p, 9, 6, 6, 6);
                    break;
                case "Settings": // gear
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4;
                        g.DrawLine(p, 12 + 7 * (float)Math.Cos(a), 12 + 7 * (float)Math.Sin(a),
                            12 + 10 * (float)Math.Cos(a), 12 + 10 * (float)Math.Sin(a));
                    }
                    g.DrawEllipse(p, 5, 5, 14, 14);
                    g.DrawEllipse(p, 9, 9, 6, 6);
                    break;
                case "Money": // dollar sign
                    g.DrawBezier(p, 17, 6, 12, 3, 6, 6, 8, 10);
                    g.DrawBezier(p, 8, 10, 10, 13, 17, 12, 17, 16);
                    g.DrawBezier(p, 17, 16, 17, 20, 10, 21, 7, 18);
                    g.DrawLine(p, 12, 2, 12, 22);
                    break;
                case "Spawner": // plus in a circle
                    g.DrawEllipse(p, 3, 3, 18, 18);
                    g.DrawLine(p, 12, 8, 12, 16);
                    g.DrawLine(p, 8, 12, 16, 12);
                    break;
                case "Tools": // wrench
                    g.DrawArc(p, 11, 3, 10, 10, -10, 290);
                    using (Pen handle = new Pen(color, 4f))
                    {
                        handle.StartCap = handle.EndCap = LineCap.Round;
                        g.DrawLine(handle, 5, 19, 12, 12);
                    }
                    break;
                case "Paint": // drop of paint
                    g.DrawArc(p, 5, 9, 14, 13, -20, 220);
                    g.DrawLines(p, Points(5,13, 12,2, 19,13));
                    break;
                case "Parts": // hex nut
                    g.DrawPolygon(p, Points(7,3, 17,3, 22,12, 17,21, 7,21, 2,12));
                    g.DrawEllipse(p, 8, 8, 8, 8);
                    break;
                case "Engines": // engine block
                    g.DrawPolygon(p, Points(6,9, 16,9, 19,12, 21,12, 21,18, 17,18, 16,20, 8,20, 6,17, 6,9));
                    g.DrawLine(p, 8, 5, 15, 5);
                    g.DrawLine(p, 11.5f, 5, 11.5f, 9);
                    g.DrawLine(p, 2, 11, 2, 17);
                    g.DrawLine(p, 2, 14, 6, 14);
                    break;
                case "Spots": // flag
                    g.DrawLine(p, 5, 3, 5, 22);
                    g.DrawPolygon(p, Points(5,4, 20,4, 16,9, 20,14, 5,14));
                    break;
                case "Menu": // sliders
                    for (int row = 0; row < 3; row++) g.DrawLine(p, 3, 5 + row * 7, 21, 5 + row * 7);
                    g.FillEllipse(b, 13, 2, 6, 6);
                    g.FillEllipse(b, 5, 9, 6, 6);
                    g.FillEllipse(b, 11, 16, 6, 6);
                    break;
                case "Reports": // page of text
                    g.DrawPolygon(p, Points(5,2, 15,2, 19,6, 19,22, 5,22));
                    g.DrawLine(p, 8, 10, 16, 10);
                    g.DrawLine(p, 8, 14, 16, 14);
                    g.DrawLine(p, 8, 18, 13, 18);
                    break;
                case "Credits": // star
                    g.DrawPolygon(p, Points(12,2, 15,9, 22,9, 17,14, 19,21, 12,17, 5,21, 7,14, 2,9, 9,9));
                    break;
            }
        }
        g.Restore(saved);
    }

    private static PointF[] Points(params int[] v)
    {
        PointF[] points = new PointF[v.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = new PointF(v[i * 2], v[i * 2 + 1]);
        return points;
    }
}

public class MenuApp : Form
{
    private class Category
    {
        public string Name;
        public Button Button;
        public readonly List<Button> Tabs = new List<Button>();
        public readonly List<Panel> Pages = new List<Panel>();
        public readonly List<string> Notes = new List<string>();
        public readonly List<string> Names = new List<string>();
        public int Current;
    }

    private static ToolTip Tips;

    private readonly string folder = Path.Combine(Path.GetTempPath(), "GarageModMenu");
    private readonly string settingsFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GarageModMenu" + Path.DirectorySeparatorChar + "window.txt");
    private readonly Label title = new Label();
    private readonly Label subtitle = new Label();
    private readonly Label connection = new Label();
    private readonly Label money = new Label();
    private readonly Label status = new Label();
    private readonly List<Category> categories = new List<Category>();
    private readonly List<Panel> gamePages = new List<Panel>(); // greyed out until the game connects
    private readonly List<Button> primaries = new List<Button>();
    private readonly List<Action> listLoaders = new List<Action>();
    private readonly Timer timer = new Timer();
    private int shownCategory;
    private bool connected;
    private int sent;
    private string lastReply = "";

    // Paint page state.
    private Color chosen = Color.FromArgb(200, 30, 30);
    private TextBox hexBox;
    private Button swatch;
    private bool settingHex;
    private const string Version = "v2.11";

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

    // Used to drag the window, since it has no Windows title bar.
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendDrag(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    public MenuApp()
    {
        Text = "Kronzie for My Garage";
        ClientSize = new Size(880, 560);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Back;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10f);
        Directory.CreateDirectory(folder);
        DoubleBuffered = true;
        BackgroundImage = BuildBackground();
        BackgroundImageLayout = ImageLayout.None;
        // Use the icon built into the exe for the title bar and taskbar too.
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        MouseDown += Drag;

        Tips = new ToolTip();
        Tips.InitialDelay = 400;
        LoadSettings();

        BuildHeader();

        Category self = AddCategory("Self");
        Category vehicles = AddCategory("Vehicles");
        Category items = AddCategory("Items");
        Category teleport = AddCategory("Teleport");
        Category settings = AddCategory("Settings");

        BuildMoney(AddPage(self, "Money", "Add, set or freeze your cash.", true));
        BuildList(AddPage(vehicles, "Spawner", "Spawn any car in front of you.", true),
            "cars.txt", "car", false, "Search cars...", null);
        BuildTools(AddPage(vehicles, "Tools", "Works on the car you're in, or the nearest one.", true));
        BuildPaint(AddPage(vehicles, "Paint", "Colors for the car you're in, or the nearest one.", true));
        BuildList(AddPage(items, "Parts", "Spawn parts right in front of you.", true),
            "parts.txt", "part", true, "Search parts...", null);
        BuildList(AddPage(items, "Engines", "Buys every part for a full engine, ready to fit.", true),
            "engines.txt", "engine", false, "Search engines...", new string[] { "Buy stock parts", "Buy maxed parts" });
        BuildTeleport(AddPage(teleport, "Spots", "Save up to three spots and jump back to them.", true));
        BuildOptions(AddPage(settings, "Menu", "How the menu window looks and behaves.", false));
        BuildReports(AddPage(settings, "Reports", "For when something won't recolor.", true));
        BuildCredits(AddPage(settings, "Credits", "Who made this menu.", false));

        status.SetBounds(186, 522, 600, 28);
        status.BackColor = Theme.Box;
        status.ForeColor = Theme.Muted;
        status.Font = new Font("Segoe UI", 9.5f);
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.Padding = new Padding(10, 0, 0, 0);
        status.AutoEllipsis = true;
        Controls.Add(status);
        Label version = MakeNote(this, Version, 794, 522, 70, 28);
        version.BackColor = Theme.Box;
        version.TextAlign = ContentAlignment.MiddleCenter;
        SetStatus("Start the game and load your save.", 0);

        ShowCategory(0);

        timer.Interval = 300;
        timer.Tick += delegate { Poll(); };
        timer.Start();
        Poll();
    }

    // Lets the taskbar button minimize the borderless window.
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams p = base.CreateParams;
            p.Style |= 0x20000; // WS_MINIMIZEBOX
            return p;
        }
    }

    private void Drag(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendDrag(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // as if the title bar was grabbed
    }

    // background.png is 720x520 with the Kronzie logo top left; stretch its smoke to fit the larger window.
    private static Bitmap BuildBackground()
    {
        Bitmap result = new Bitmap(880, 560);
        using (Bitmap art = new Bitmap(typeof(MenuApp).Assembly.GetManifestResourceStream("background.png")))
        using (Graphics g = Graphics.FromImage(result))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(art, new Rectangle(170, 0, 710, 560), new Rectangle(172, 0, 548, 520), GraphicsUnit.Pixel);
            g.DrawImage(art, new Rectangle(0, 0, 170, 110), new Rectangle(0, 0, 170, 110), GraphicsUnit.Pixel);
            using (Bitmap smoke = art.Clone(new Rectangle(0, 110, 170, 410), art.PixelFormat))
                g.DrawImage(smoke, new Rectangle(0, 110, 170, 450));
            // Solid black across the top, fading into the smoke underneath.
            g.FillRectangle(Brushes.Black, 0, 0, 880, 100);
            for (int y = 0; y < 40; y++)
                using (Pen shade = new Pen(Color.FromArgb(255 - y * 255 / 40, Color.Black)))
                    g.DrawLine(shade, 0, 100 + y, 880, 100 + y);
            g.DrawImage(art, new Rectangle(0, 0, 170, 100), new Rectangle(0, 0, 170, 100), GraphicsUnit.Pixel);
            using (Pen line = new Pen(Theme.Line)) g.DrawLine(line, 170, 0, 170, 560);
        }
        return result;
    }

    // ---------- small building blocks ----------

    private static Label MakeLabel(Control parent, string text, int x, int y, int width, int height)
    {
        Label label = new Label();
        label.Text = text;
        label.SetBounds(x, y, width, height);
        label.BackColor = Color.Transparent;
        parent.Controls.Add(label);
        return label;
    }

    // Small gray caption text.
    private static Label MakeNote(Control parent, string text, int x, int y, int width, int height)
    {
        Label label = MakeLabel(parent, text, x, y, width, height);
        label.ForeColor = Theme.Muted;
        label.Font = new Font("Segoe UI", 9f);
        return label;
    }

    private static GroupPanel MakeGroup(Control parent, string heading, int x, int y, int width, int height)
    {
        GroupPanel group = new GroupPanel(heading);
        group.SetBounds(x, y, width, height);
        parent.Controls.Add(group);
        return group;
    }

    private static Button MakeButton(Control parent, string text, int x, int y, int width, Action click)
    {
        Button button = new Button();
        button.Text = text;
        button.SetBounds(x, y, width, 36);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Theme.Hover;
        button.FlatAppearance.MouseDownBackColor = Color.FromArgb(90, 90, 95);
        button.BackColor = Theme.Card;
        button.ForeColor = Color.White;
        button.Cursor = Cursors.Hand;
        button.Click += delegate { click(); };
        parent.Controls.Add(button);
        return button;
    }

    // Accent-colored button for the main action in a box.
    private Button MakePrimary(Control parent, string text, int x, int y, int width, Action click)
    {
        Button button = MakeButton(parent, text, x, y, width, click);
        button.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        primaries.Add(button);
        StylePrimary(button);
        return button;
    }

    private static void StylePrimary(Button button)
    {
        button.BackColor = Theme.Accent;
        button.ForeColor = Color.Black;
        button.FlatAppearance.MouseOverBackColor = ControlPaint.Light(Theme.Accent, 0.2f) == Color.White
            ? Color.FromArgb(215, 215, 215) : ControlPaint.Light(Theme.Accent, 0.2f);
        button.FlatAppearance.MouseDownBackColor = Color.FromArgb(180, 180, 180);
    }

    private static TextBox MakeBox(Control parent, string text, int x, int y, int width)
    {
        TextBox box = new TextBox();
        box.Text = text;
        box.BackColor = Theme.Card;
        box.ForeColor = Color.White;
        box.BorderStyle = BorderStyle.FixedSingle;
        box.Font = new Font("Segoe UI", 12f);
        box.SetBounds(x, y, width, 30);
        parent.Controls.Add(box);
        return box;
    }

    // Gray hint text inside an empty box.
    private static void SetCue(TextBox box, string cue)
    {
        if (box.IsHandleCreated) SendMessage(box.Handle, 0x1501, (IntPtr)1, cue);
        else box.HandleCreated += delegate { SendMessage(box.Handle, 0x1501, (IntPtr)1, cue); };
    }

    private static void Tip(Control control, string text)
    {
        Tips.SetToolTip(control, text);
    }

    private static void OnEnter(TextBox box, Action action)
    {
        box.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            action();
        };
    }

    // ---------- header, sidebar and sub-tabs ----------

    private void BuildHeader()
    {
        title.SetBounds(186, 8, 300, 30);
        title.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
        title.BackColor = Color.Transparent;
        title.MouseDown += Drag;
        Controls.Add(title);
        subtitle.SetBounds(188, 38, 330, 18);
        subtitle.Font = new Font("Segoe UI", 8.5f);
        subtitle.ForeColor = Theme.Muted;
        subtitle.BackColor = Color.Transparent;
        subtitle.MouseDown += Drag;
        Controls.Add(subtitle);

        money.SetBounds(520, 8, 260, 30);
        money.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
        money.TextAlign = ContentAlignment.MiddleRight;
        money.Text = "$ --";
        money.BackColor = Color.Transparent;
        money.MouseDown += Drag;
        Controls.Add(money);
        connection.SetBounds(520, 38, 260, 18);
        connection.Font = new Font("Segoe UI", 8.5f);
        connection.TextAlign = ContentAlignment.MiddleRight;
        connection.BackColor = Color.Transparent;
        connection.MouseDown += Drag;
        Controls.Add(connection);

        Button minimize = MakeButton(this, "–", 798, 12, 32, delegate { WindowState = FormWindowState.Minimized; });
        Button close = MakeButton(this, "X", 834, 12, 32, delegate { Close(); });
        minimize.Height = close.Height = 30;
        close.FlatAppearance.MouseOverBackColor = Theme.Danger;
        minimize.TabStop = close.TabStop = false;
    }

    private Category AddCategory(string name)
    {
        Category category = new Category();
        category.Name = name;
        int index = categories.Count;
        category.Button = MakeButton(this, "", 0, 130 + index * 46, 170, delegate { ShowCategory(index); });
        category.Button.Height = 42;
        category.Button.AccessibleName = name;
        Tip(category.Button, name);
        category.Button.Paint += delegate(object sender, PaintEventArgs e)
        {
            bool on = shownCategory == index;
            Icons.Draw(e.Graphics, name, 72, 8, 26, on ? Theme.Accent : Theme.Muted);
            if (on) using (Brush brush = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(brush, 0, 0, 4, 42);
        };
        categories.Add(category);
        return category;
    }

    private Panel AddPage(Category category, string name, string note, bool needsGame)
    {
        int index = category.Pages.Count;
        Panel page = new Panel();
        page.SetBounds(186, 104, 678, 408);
        page.BackColor = Color.Transparent;
        page.Visible = false;
        page.MouseDown += Drag;
        Controls.Add(page);
        if (needsGame)
        {
            page.Enabled = false;
            gamePages.Add(page);
        }

        Button tab = MakeButton(this, "", 186 + index * 60, 62, 56, delegate
        {
            category.Current = index;
            ShowCategory(categories.IndexOf(category));
        });
        tab.Height = 34;
        tab.AccessibleName = name;
        Tip(tab, name);
        tab.Visible = false;
        tab.Paint += delegate(object sender, PaintEventArgs e)
        {
            bool on = category.Current == index;
            Icons.Draw(e.Graphics, name, 17, 5, 22, on ? Theme.Accent : Theme.Muted);
            if (on) using (Brush brush = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(brush, 0, 31, 56, 3);
        };

        category.Tabs.Add(tab);
        category.Pages.Add(page);
        category.Notes.Add(note);
        category.Names.Add(name);
        return page;
    }

    private void ShowCategory(int index)
    {
        shownCategory = index;
        for (int c = 0; c < categories.Count; c++)
        {
            Category category = categories[c];
            bool on = c == index;
            category.Button.BackColor = on ? Theme.Card : Color.Transparent;
            category.Button.Invalidate();
            for (int i = 0; i < category.Pages.Count; i++)
            {
                bool shown = on && i == category.Current;
                category.Pages[i].Visible = shown;
                category.Tabs[i].Visible = on;
                category.Tabs[i].BackColor = shown ? Theme.Card : Theme.Box;
                category.Tabs[i].Invalidate();
            }
        }
        Category current = categories[index];
        title.Text = current.Name + "  >  " + current.Names[current.Current];
        subtitle.Text = current.Notes[current.Current];
    }

    // kind: 0 plain, 1 success, 2 problem
    private void SetStatus(string text, int kind)
    {
        status.Text = text;
        status.ForeColor = kind == 1 ? Theme.Good : kind == 2 ? Theme.Warn : Theme.Muted;
    }

    private static bool IsProblem(string reply)
    {
        string[] starts = { "Failed", "No car", "Get out", "Not found", "Bad color", "Unknown", "Spot ", "V8 block" };
        foreach (string s in starts)
            if (reply.StartsWith(s, StringComparison.OrdinalIgnoreCase)) return true;
        return reply.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // ---------- Money ----------

    private void BuildMoney(Panel page)
    {
        GroupPanel quick = MakeGroup(page, "Quick add", 0, 0, 333, 140);
        int[] amounts = { 1000, 10000, 100000, 1000000 };
        for (int i = 0; i < amounts.Length; i++)
        {
            int amount = amounts[i];
            MakeButton(quick, "+" + amount.ToString("N0"), 12 + (i % 2) * 158, 42 + (i / 2) * 44, 151,
                delegate { Send("add\t" + amount); });
        }

        GroupPanel custom = MakeGroup(page, "Custom amount", 345, 0, 333, 172);
        TextBox box = MakeBox(custom, "50000", 12, 42, 309);
        SetCue(box, "Type an amount");
        MakePrimary(custom, "Add", 12, 82, 151, delegate { SendAmount("add", box.Text); });
        MakeButton(custom, "Set to", 170, 82, 151, delegate { SendAmount("set", box.Text); });
        OnEnter(box, delegate { SendAmount("add", box.Text); });
        MakeNote(custom, "Press Enter to add. \"Set to\" replaces your money with this amount.", 9, 126, 315, 40);

        GroupPanel options = MakeGroup(page, "Options", 0, 152, 333, 116);
        Toggle freeze = new Toggle();
        freeze.Text = "Freeze money";
        freeze.SetBounds(12, 40, 309, 30);
        freeze.Changed = delegate
        {
            if (!Send("freeze\t" + (freeze.Checked ? "1" : "0"))) freeze.Checked = !freeze.Checked;
        };
        options.Controls.Add(freeze);
        MakeNote(options, "Spending won't lower your money while this is on.", 9, 74, 315, 36);
        // A new game session starts unfrozen.
        listLoaders.Add(delegate { freeze.Checked = false; });
    }

    private void SendAmount(string command, string text)
    {
        float value;
        if (float.TryParse(text.Replace(",", "").Replace("$", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && value >= 0 && value <= 1000000000f)
            Send(command + "\t" + value.ToString(CultureInfo.InvariantCulture));
        else SetStatus("Type a number from 0 to 1,000,000,000.", 2);
    }

    // ---------- Cars, parts and engines ----------

    private void BuildList(Panel page, string file, string command, bool hasQuantity, string cue, string[] modes)
    {
        GroupPanel browse = MakeGroup(page, "Browse", 0, 0, 450, 408);
        GroupPanel actions = MakeGroup(page, "Actions", 462, 0, 216, 408);
        TextBox search = MakeBox(browse, "", 12, 40, 426);
        SetCue(search, cue);

        ListBox list = new ListBox();
        list.SetBounds(12, 76, 426, 298);
        list.BackColor = Theme.Card;
        list.ForeColor = Color.White;
        list.BorderStyle = BorderStyle.None;
        list.IntegralHeight = false;
        list.DrawMode = DrawMode.OwnerDrawFixed;
        list.ItemHeight = 26;
        list.DrawItem += delegate(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            Color fill = selected ? Theme.Accent : (e.Index % 2 == 0 ? Theme.Card : Theme.CardAlt);
            using (Brush brush = new SolidBrush(fill)) e.Graphics.FillRectangle(brush, e.Bounds);
            Rectangle area = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), list.Font, area,
                selected ? Color.Black : Color.White,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        };
        browse.Controls.Add(list);

        Label count = MakeNote(browse, "", 9, 380, 432, 20);

        List<Item> all = new List<Item>();
        Action filter = delegate
        {
            string[] words = search.Text.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            list.BeginUpdate();
            list.Items.Clear();
            foreach (Item item in all)
            {
                bool match = true;
                foreach (string word in words)
                    if (item.Label.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) { match = false; break; }
                if (match) list.Items.Add(item);
            }
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            list.EndUpdate();
            count.Text = all.Count == 0
                ? "The list fills in once you load your save in the game."
                : list.Items.Count == all.Count
                    ? all.Count + " in the list"
                    : list.Items.Count + " of " + all.Count + " match";
        };
        search.TextChanged += delegate { filter(); };
        search.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down) { list.Focus(); e.Handled = true; }
        };

        int[] amount = { 1 };
        Label amountText = null;
        if (hasQuantity)
        {
            MakeLabel(actions, "Amount", 9, 42, 190, 22);
            amountText = MakeLabel(actions, "1", 58, 68, 100, 36);
            amountText.TextAlign = ContentAlignment.MiddleCenter;
            amountText.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            Label shown = amountText;
            MakeButton(actions, "-", 12, 68, 44, delegate
            {
                if (amount[0] > 1) amount[0]--;
                shown.Text = amount[0].ToString();
            });
            MakeButton(actions, "+", 160, 68, 44, delegate
            {
                if (amount[0] < 10) amount[0]++;
                shown.Text = amount[0].ToString();
            });
        }

        // extra is "\t0" (stock) or "\t1" (maxed) for engines, empty otherwise.
        Action<string> spawnWith = delegate(string extra)
        {
            Item item = list.SelectedItem as Item;
            if (item == null) { SetStatus("Pick something from the list first.", 2); return; }
            Send(command + "\t" + item.Id + (hasQuantity ? "\t" + amount[0] : "") + extra);
        };
        Action spawn = delegate { spawnWith(modes != null ? "\t0" : ""); };
        list.DoubleClick += delegate { spawn(); };
        list.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            spawn();
        };
        OnEnter(search, spawn);
        if (modes == null)
        {
            int top = hasQuantity ? 116 : 42;
            MakePrimary(actions, hasQuantity ? "Spawn parts" : "Spawn car", 12, top, 192, spawn);
            MakeNote(actions, "Double-click a name, or press Enter, to spawn it.", 9, top + 46, 198, 40);
        }
        else
        {
            Button stock = MakeButton(actions, modes[0], 12, 42, 192, delegate { spawnWith("\t0"); });
            Button maxed = MakePrimary(actions, modes[1], 12, 86, 192, delegate { spawnWith("\t1"); });
            Tip(stock, "Stand in an open space. Spawns the block and the cheapest buyable part for every slot.");
            Tip(maxed, "Stand in an open space. Spawns the block and the best buyable part for every slot.");
            MakeNote(actions, "Stand in an open space first. Double-click or Enter buys stock parts.", 9, 132, 198, 56);
        }

        listLoaders.Add(delegate
        {
            all.Clear();
            string path = Path.Combine(folder, file);
            if (File.Exists(path))
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] fields = line.Split('\t');
                    if (fields.Length < 2) continue;
                    Item item = new Item();
                    item.Id = fields[0];
                    item.Label = fields[1];
                    all.Add(item);
                }
            }
            filter();
        });
        filter();
    }

    // ---------- Car tools ----------

    private void BuildTools(Panel page)
    {
        GroupPanel repair = MakeGroup(page, "Repair", 0, 0, 333, 132);
        MakeButton(repair, "Restore part condition", 12, 42, 309, delegate { Send("restore"); });
        MakeButton(repair, "Tighten all bolts and welds", 12, 84, 309, delegate { Send("tighten"); });

        GroupPanel position = MakeGroup(page, "Position", 345, 0, 333, 164);
        MakeButton(position, "Flip upright", 12, 42, 309, delegate { Send("flip"); });
        MakeButton(position, "Bring to me", 12, 84, 309, delegate { Send("bring"); });
        MakeNote(position, "Get out of the car first to flip or move it.", 9, 128, 315, 24);

        GroupPanel danger = MakeGroup(page, "Danger zone", 345, 176, 333, 90);
        Button delete = MakeButton(danger, "Delete car", 12, 42, 309, delegate
        {
            if (MessageBox.Show("Delete the nearest car? This can't be undone.", "Delete car",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                Send("delete");
        });
        delete.BackColor = Theme.Danger;
        delete.FlatAppearance.MouseOverBackColor = Color.FromArgb(185, 60, 60);
        Tip(delete, "Deletes the car you're nearest to. You'll be asked to confirm.");
    }

    // ---------- Teleport ----------

    private void BuildTeleport(Panel page)
    {
        for (int i = 0; i < 3; i++)
        {
            int slot = i;
            GroupPanel spot = MakeGroup(page, "Spot " + (i + 1), 0, i * 102, 333, 90);
            MakeButton(spot, "Save here", 12, 42, 151, delegate { Send("save\t" + slot); });
            MakePrimary(spot, "Go", 170, 42, 151, delegate { Send("go\t" + slot); });
        }
        GroupPanel help = MakeGroup(page, "How it works", 345, 0, 333, 112);
        MakeNote(help, "Stand where you want and press Save here. Spots last until you leave the save. Get out of the car first.",
            9, 42, 315, 62);
    }

    // ---------- Settings ----------

    private void BuildOptions(Panel page)
    {
        GroupPanel look = MakeGroup(page, "Window", 0, 0, 333, 124);
        Toggle pink = new Toggle();
        pink.Text = "Vice pink accent";
        pink.SetBounds(12, 40, 309, 30);
        pink.Checked = Theme.Accent == Theme.Vice;
        look.Controls.Add(pink);
        Toggle top = new Toggle();
        top.Text = "Keep on top of the game";
        top.SetBounds(12, 78, 309, 30);
        top.Checked = TopMost;
        look.Controls.Add(top);

        pink.Changed = delegate
        {
            Theme.Accent = pink.Checked ? Theme.Vice : Theme.White;
            foreach (Button button in primaries) StylePrimary(button);
            Invalidate(true);
            SaveSettings();
        };
        top.Changed = delegate
        {
            TopMost = top.Checked;
            SaveSettings();
        };

        GroupPanel help = MakeGroup(page, "Tips", 345, 0, 333, 112);
        MakeNote(help, "Drag the top of the window to move it. Keep on top works when the game runs windowed or borderless.",
            9, 42, 315, 62);
    }

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(settingsFile)) return;
            string text = File.ReadAllText(settingsFile);
            Theme.Accent = text.Contains("vice") ? Theme.Vice : Theme.White;
            TopMost = text.Contains("ontop");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
            File.WriteAllText(settingsFile, (Theme.Accent == Theme.Vice ? "vice " : "") + (TopMost ? "ontop" : ""));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void BuildReports(Panel page)
    {
        GroupPanel reports = MakeGroup(page, "Troubleshooting", 0, 0, 333, 180);
        MakeButton(reports, "Save car report", 12, 42, 309, delegate { Send("report"); });
        MakeButton(reports, "Save factory fields report", 12, 84, 309, delegate { Send("factory_report"); });
        MakeNote(reports, "Use these if something won't recolor. The file is saved to your Desktop.", 9, 128, 315, 44);
    }

    // ---------- Credits ----------

    private void BuildCredits(Panel page)
    {
        GroupPanel about = MakeGroup(page, "Credits", 0, 0, 678, 140);
        Label credit = MakeLabel(about, "Menu created and developed by @g59_Mason on discord", 9, 50, 660, 36);
        credit.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
        MakeNote(about, "Kronzie for My Garage " + Version, 9, 102, 400, 20);
    }

    // ---------- Paint ----------

    private void BuildPaint(Panel page)
    {
        GroupPanel pick = MakeGroup(page, "Color", 0, 0, 333, 172);
        swatch = MakeButton(pick, "", 12, 42, 60, delegate { PickColor(); });
        Tip(swatch, "Click to open the color picker.");
        MakeLabel(pick, "#", 82, 47, 20, 26).Font = new Font("Segoe UI", 12f, FontStyle.Bold);
        hexBox = MakeBox(pick, ToHex(chosen), 104, 46, 217);
        hexBox.MaxLength = 7;
        SetCue(hexBox, "Hex code");
        hexBox.TextChanged += delegate
        {
            if (settingHex) return;
            Color parsed;
            if (TryHex(hexBox.Text, out parsed)) { chosen = parsed; Tint(swatch, chosen); }
        };
        MakeButton(pick, "Pick color...", 12, 86, 309, delegate { PickColor(); });
        MakeNote(pick, "Type a hex code like C81E1E, or pick a color.", 9, 132, 315, 24);
        Tint(swatch, chosen);

        GroupPanel presetBox = MakeGroup(page, "Presets", 0, 184, 333, 126);
        Color[] presets =
        {
            Color.FromArgb(200, 30, 30), Color.FromArgb(235, 120, 30), Color.FromArgb(240, 200, 40),
            Color.FromArgb(60, 160, 70), Color.FromArgb(30, 150, 150), Color.FromArgb(40, 110, 210),
            Color.FromArgb(25, 40, 110), Color.FromArgb(130, 60, 180), Color.FromArgb(230, 100, 160),
            Color.FromArgb(240, 240, 240), Color.FromArgb(120, 120, 125), Color.FromArgb(15, 15, 15)
        };
        for (int i = 0; i < presets.Length; i++)
        {
            Color preset = presets[i];
            Button b = MakeButton(presetBox, "", 12 + (i % 6) * 52, 42 + (i / 6) * 38, 47, delegate { SetChosen(preset); });
            b.Height = 30;
            b.BackColor = preset;
            b.FlatAppearance.MouseOverBackColor = preset;
            Tip(b, "#" + ToHex(preset));
        }

        GroupPanel apply = MakeGroup(page, "Apply to", 345, 0, 333, 236);
        AddApply(apply, 42, "Paint car", "Repaints the body panels.", "paint_ext");
        AddApply(apply, 134, "Factory color", "Changes the original paint code only.", "paint_factory");
    }

    private void AddApply(Control box, int y, string text, string note, string command)
    {
        Button apply = MakePrimary(box, text, 12, y, 309, delegate
        {
            Color color;
            if (!TryHex(hexBox.Text, out color)) { SetStatus("Type a 6 digit hex code, like C81E1E.", 2); return; }
            Send(command + "\t" + ToHex(color));
        });
        apply.Height = 44;
        MakeNote(box, note, 9, y + 49, 315, 24);
    }

    private void PickColor()
    {
        using (ColorDialog dialog = new ColorDialog())
        {
            dialog.FullOpen = true;
            dialog.Color = chosen;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            SetChosen(dialog.Color);
        }
    }

    private void SetChosen(Color color)
    {
        chosen = color;
        settingHex = true;
        hexBox.Text = ToHex(color);
        settingHex = false;
        Tint(swatch, color);
    }

    private static string ToHex(Color color)
    {
        return color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2");
    }

    // Accepts "C81E1E", "#C81E1E" and short codes like "F00".
    private static bool TryHex(string text, out Color color)
    {
        color = Color.Black;
        string hex = text.Trim().TrimStart('#');
        if (hex.Length == 3)
            hex = "" + hex[0] + hex[0] + hex[1] + hex[1] + hex[2] + hex[2];
        int value;
        if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value))
            return false;
        color = Color.FromArgb((value >> 16) & 255, (value >> 8) & 255, value & 255);
        return true;
    }

    private static void Tint(Button button, Color color)
    {
        button.BackColor = color;
        button.FlatAppearance.MouseOverBackColor = color;
        button.ForeColor = color.GetBrightness() > 0.55f ? Color.Black : Color.White;
    }

    // ---------- talking to the game ----------

    private bool Send(string command)
    {
        if (!connected) { SetStatus("Not connected. Load your save in the game.", 2); return false; }
        try
        {
            string name = DateTime.UtcNow.Ticks.ToString("D19") + "_" + (sent++);
            string temp = Path.Combine(folder, name + ".tmp");
            File.WriteAllText(temp, command);
            File.Move(temp, Path.Combine(folder, name + ".cmd"));
            return true;
        }
        catch (IOException ex) { SetStatus(ex.Message, 2); return false; }
    }

    private void Poll()
    {
        try
        {
            string path = Path.Combine(folder, "state.txt");
            bool alive = File.Exists(path) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalSeconds < 3;
            if (alive)
            {
                string[] lines = File.ReadAllLines(path);
                if (lines.Length < 3) return;
                double value;
                if (double.TryParse(lines[0], NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                    money.Text = "$ " + value.ToString("N0");

                if (!connected)
                {
                    foreach (Action load in listLoaders) load();
                    SetStatus("Connected. You're good to go.", 1);
                    lastReply = lines[1];
                }
                else if (lines[1] != lastReply)
                {
                    lastReply = lines[1];
                    SetStatus(lines[2], IsProblem(lines[2]) ? 2 : 1);
                }
            }
            else money.Text = "$ --";

            if (alive != connected)
            {
                foreach (Panel page in gamePages) page.Enabled = alive;
                if (!alive) SetStatus("Lost the game. Start it and load your save.", 0);
            }
            connected = alive;
            connection.Text = alive ? "● Connected" : "● Waiting for game";
            connection.ForeColor = alive ? Color.LimeGreen : Theme.Muted;
        }
        catch (IOException) { } // the game was writing; try again next tick
    }

    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new MenuApp());
    }
}
