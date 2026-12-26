using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Real Seasons - ETS2")]
[assembly: AssemblyDescription("Season mod assistant for Euro Truck Simulator 2")]
[assembly: AssemblyCompany("AD-KOMTEL")]
[assembly: AssemblyProduct("Real Seasons - ETS2")]
[assembly: AssemblyCopyright("© 2026 Adam Konarzycki (AD-KOMTEL)")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

static class Res
{
    public static string Text(string name)
    { using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name), Encoding.UTF8)) return r.ReadToEnd(); }
    public static Image Picture(string name)
    { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) using (var t = new Bitmap(s)) return new Bitmap(t); }
}

static class Lang
{
    static readonly Dictionary<string, Dictionary<string, string>> All = new Dictionary<string, Dictionary<string, string>>();
    public static readonly List<string> Codes = new List<string>();
    public static string Current = "en";

    static void Table(string file, char sep, params string[] keys)
    {
        foreach (var line in Res.Text(file).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var v = line.Split(new[] { sep });
            if (!All.ContainsKey(v[0])) { All[v[0]] = new Dictionary<string, string>(); Codes.Add(v[0]); }
            for (int i = 0; i < keys.Length && i + 1 < v.Length; i++) All[v[0]][keys[i]] = v[i + 1];
        }
    }
    static Lang()
    {
        Table("lang.txt", ';', "name", "lang", "exe", "mod", "browse", "mode", "days_old", "season", "start", "play", "d", "e", "m", "ready", "todo", "running", "tipexe", "docs");
        Table("header.txt", '|', "author", "grimes");
        Table("help.txt", '|', "saves", "tipsaves", "tipmode_old", "diag", "tipdiag", "nosave");
        Table("adv.txt", '|', "advanced");
        Table("modes.txt", '|', "m0", "m1", "m2", "m3", "days", "terms", "agree", "accept", "leave");
        Table("seasons.txt", '|', "s0", "s1", "s2", "s3", "s4");
    }
    public static string System_()
    {
        var c = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
        if (c == "no" || c == "nn") c = "nb";
        return All.ContainsKey(c) ? c : "en";
    }
    public static string T(string key) { return All[Current][key]; }
    public static string Name(string code) { return All[code]["name"]; }
}

class Settings
{
    readonly string path;
    readonly Dictionary<string, string> data = new Dictionary<string, string>();
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RealSeasons");
    public Settings()
    {
        path = Path.Combine(Folder, "settings.txt");
        try { foreach (var l in File.ReadAllLines(path)) { int i = l.IndexOf('='); if (i > 0) data[l.Substring(0, i)] = l.Substring(i + 1); } }
        catch (IOException) { }
    }
    public string this[string key]
    { get { string v; return data.TryGetValue(key, out v) ? v : ""; } set { data[key] = value; } }
    public int Int(string key, int fallback) { int v; return int.TryParse(this[key], out v) ? v : fallback; }
    public void Save()
    { Directory.CreateDirectory(Folder); File.WriteAllLines(path, data.Select(p => p.Key + "=" + p.Value).ToArray()); }
}

// ---------- pory roku ----------
class Seasons
{
    public static readonly string[] Numbers = { "01", "02", "03", "004", "005" };
    public static readonly string[] English = { "Frosty Winter", "Spring", "New Summer", "Early Autumn", "Late Autumn" };
    static readonly Regex Name = new Regex(@"^([0-9]+(?:\.[0-9]+)?)(?:[ _.-]+(.*))?$");
    public readonly string Base;
    public Seasons(string baseDir) { Base = baseDir; }

    static double Number(string id) { return double.Parse(Name.Match(id).Groups[1].Value, CultureInfo.InvariantCulture); }
    static double Weight(string id) { return id.StartsWith("00") ? 0.5 : 1; }
    public static string Display(string id)
    {
        var title = Name.Match(id).Groups[2].Value;
        int i = Array.IndexOf(English, title);
        return i >= 0 ? Lang.T("s" + i) : (title.Length > 0 ? title : id);
    }
    public string Folder(string id) { return Path.Combine(Base, id); }
    public string Extras(string id) { return Path.Combine(Folder(id), "addons-fix"); }
    public static List<FileInfo> Scs(string dir)
    {
        if (!Directory.Exists(dir)) return new List<FileInfo>();
        return new DirectoryInfo(dir).GetFiles("*.scs").OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
    IEnumerable<string> Folders()
    { return Directory.Exists(Base) ? Directory.GetDirectories(Base).Select(p => Path.GetFileName(p)).Where(n => Name.IsMatch(n)) : new string[0]; }
    public List<string> List()
    { return Folders().Where(n => Scs(Folder(n)).Count > 0).OrderBy(Number).ThenBy(n => n).ToList(); }
    public void Create()
    {
        var names = Numbers.Select((n, i) => n + " " + English[i]).ToList();
        foreach (var n in Folders()) if (!names.Contains(n)) names.Add(n);
        // nie duplikuje pory, która ma już folder o tym numerze
        foreach (var n in names.Where(n => Directory.Exists(Folder(n)) || !Folders().Any(f => Number(f) == Number(n))))
            Directory.CreateDirectory(Extras(n));
    }
    static string At(List<string> files, double position)
    {
        double total = 0;
        foreach (var f in files) { total += Weight(f); if (position < total) return f; }
        return files[files.Count - 1];
    }
    public static string ByCalendar(List<string> files, DateTime today)
    {
        if (files.Count == 0) return null;
        var first = new DateTime(today.Month == 12 ? today.Year : today.Year - 1, 12, 1);
        double position = (today.Date - first).Days;
        double[] marks = { 0, 0, 90, 182, 274, 319, 365 };
        Func<string, double> begin = id => {
            double n = Number(id); int low = (int)n;
            if (low >= 5) return 319 + (n > 5 ? 46 * (1 - 1 / (n - 4)) : 0);
            double a = marks[low], b = marks[low + 1];
            return n == low ? a : a + (b - a) * (0.5 + (n - low) / 2); };
        var started = files.Where(f => begin(f) <= position).OrderByDescending(begin).FirstOrDefault();
        return started ?? files[files.Count - 1];
    }
    public static string Cycle(List<string> files, string chosen, double elapsed)
    {
        double total = files.Sum(f => Weight(f)), offset = files.TakeWhile(f => f != chosen).Sum(f => Weight(f));
        return At(files, (offset + elapsed) % total);
    }
}

// ---------- natywne okno wyboru Windows ----------
[ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellItem
{
    void BindToHandler(IntPtr a, ref Guid b, ref Guid c, out IntPtr d);
    void GetParent(out IShellItem p);
    void GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name);
}
[ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IFileDialog
{
    [PreserveSig] int Show(IntPtr owner);
    void SetFileTypes(uint c, IntPtr t); void SetFileTypeIndex(uint i); void GetFileTypeIndex(out uint i);
    void Advise(IntPtr e, out uint c); void Unadvise(uint c); void SetOptions(uint o); void GetOptions(out uint o);
    void SetDefaultFolder(IShellItem i); void SetFolder(IShellItem i); void GetFolder(out IShellItem i);
    void GetCurrentSelection(out IShellItem i); void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string n);
    void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string n); void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string t);
    void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string t); void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string t);
    void GetResult(out IShellItem i);
}

static class Ui
{
    public static bool Dark
    {
        get
        {
            var v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            return v is int && (int)v == 0;
        }
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
    public static void Paint(Form form)
    {
        bool dark = Dark;
        form.BackColor = dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(246, 245, 244);
        form.ForeColor = dark ? Color.White : Color.Black;
        PaintChildren(form, dark ? Color.FromArgb(52, 52, 52) : Color.White, form.ForeColor, dark);
        try { int on = dark ? 1 : 0; DwmSetWindowAttribute(form.Handle, 20, ref on, 4); } catch { }
    }
    static void PaintChildren(Control parent, Color field, Color text, bool dark)
    {
        foreach (Control c in parent.Controls)
        {
            if (c.Name == "link") c.ForeColor = dark ? Color.FromArgb(110, 170, 255) : Color.FromArgb(25, 100, 220);
            else if (c is TextBox || c is ComboBox || c is NumericUpDown) { c.BackColor = field; c.ForeColor = text; }
            var button = c as Button;
            if (button != null && button.Name != "play") { button.FlatStyle = FlatStyle.Flat; button.BackColor = field; }
            PaintChildren(c, field, text, dark);
        }
    }
    public static string Pick(IWin32Window owner, bool folder)
    {
        var d = (IFileDialog)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")));
        uint o; d.GetOptions(out o); d.SetOptions(o | 0x40u | (folder ? 0x20u : 0x1000u));
        if (d.Show(owner.Handle) != 0) return null;
        IShellItem item; d.GetResult(out item); string path; item.GetDisplayName(0x80058000u, out path);
        return path;
    }
}

class TermsForm : Form
{
    string lang = Lang.Current == "pl" ? "pl" : "en";
    public TermsForm()
    {
        Text = "Real Seasons – " + Lang.T("terms"); Font = new Font("Segoe UI", 10.5F);
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(700, 540); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen; Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var other = new Button { Bounds = new Rectangle(12, 10, 676, 34) };
        var box = new RichTextBox { Bounds = new Rectangle(12, 52, 676, 385), ReadOnly = true };
        var check = new CheckBox { Bounds = new Rectangle(12, 445, 676, 34), Text = Lang.T("agree"), Enabled = false };
        var ok = new Button { Bounds = new Rectangle(528, 488, 160, 40), Text = Lang.T("accept"), Enabled = false, DialogResult = DialogResult.OK };
        var no = new Button { Bounds = new Rectangle(358, 488, 160, 40), Text = Lang.T("leave"), DialogResult = DialogResult.Cancel };
        Action load = () => { box.Text = Res.Text("terms_" + lang + ".txt"); other.Text = lang == "pl" ? "English" : "Polski"; };
        other.Click += delegate { lang = lang == "pl" ? "en" : "pl"; load(); };
        // trzeba przewinąć do końca
        Action read = () => {
            if (IsDisposed || Disposing || box.IsDisposed) return;
            var p = box.GetPositionFromCharIndex(Math.Max(0, box.TextLength - 1));
            if (box.IsHandleCreated && p.Y < box.ClientSize.Height) check.Enabled = true; };
        box.VScroll += delegate { read(); }; box.KeyUp += delegate { read(); }; box.MouseWheel += delegate { read(); };
        check.CheckedChanged += delegate { ok.Enabled = check.Checked; };
        Controls.AddRange(new Control[] { other, box, check, ok, no });
        CancelButton = no; load();
        Shown += delegate { read(); };
        var timer = new Timer { Interval = 300 }; timer.Tick += delegate { read(); }; timer.Start();
        // licznik musi stanąć razem z oknem, inaczej sięga po usunięte pole tekstowe
        FormClosing += delegate { timer.Stop(); };
        Disposed += delegate { timer.Dispose(); };
        Ui.Paint(this);
    }
}

class Main : Form
{
    const string Blog = "https://fairmods.blogspot.com", Grimes = "https://grimesmods.wordpress.com/category/ets2-mods/",
                 GitHub = "https://github.com/adkomtel-web?tab=repositories";
    const string Notice = "© 2026 Real Seasons. All rights reserved.\nCopying, modifying, redistributing or sharing this software and its files on other websites without the author's permission is strictly prohibited.";
    readonly Settings cfg;
    readonly ToolTip tips = new ToolTip { AutoPopDelay = 30000 };
    readonly List<Action> texts = new List<Action>();
    Panel simple, advanced;
    TextBox tExe, tMod, tSaves; ComboBox cLang, cMode, cSeason, cStart; NumericUpDown nDays;
    Label info, infoSmall; Button play, playSmall;
    Seasons seasons; bool busy = true;
    readonly Dictionary<string, long?> saveCache = new Dictionary<string, long?>();
    readonly List<string> errors = new List<string>();

    public Main(Settings settings)
    {
        cfg = settings;
        Text = "Real Seasons – ETS2"; Font = new Font("Segoe UI", 10.5F);
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(760, 660); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen; Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        seasons = new Seasons(SeasonsDir());
        BuildSimple(); BuildAdvanced();
        advanced.Visible = false;

        tExe.Text = cfg["exe"]; tMod.Text = cfg["mod"]; tSaves.Text = cfg["saves"];
        cLang.Items.Add("Auto – " + Lang.Name(Lang.System_()));
        foreach (var c in Lang.Codes) cLang.Items.Add(Lang.Name(c));
        cLang.SelectedIndex = Lang.Codes.IndexOf(cfg["language"]) + 1;
        nDays.Value = Math.Max(1, Math.Min(365, cfg.Int("days", 7)));
        Translate();

        cLang.SelectedIndexChanged += delegate {
            if (busy) return;
            cfg["language"] = cLang.SelectedIndex > 0 ? Lang.Codes[cLang.SelectedIndex - 1] : "auto";
            Lang.Current = cLang.SelectedIndex > 0 ? cfg["language"] : Lang.System_(); Translate(); };
        EventHandler restart = delegate {
            if (busy) return;
            if (cSeason.SelectedIndex >= 0) cfg["season"] = SelectedSeason();
            cfg["start"] = DateTime.Today.ToString("yyyy-MM-dd"); cfg["mode"] = cMode.SelectedIndex.ToString();
            var day = GameDay(); cfg["gamebase"] = day > 0 ? day.ToString() : "-1";
            Refresh_(); };
        cMode.SelectedIndexChanged += restart; cSeason.SelectedIndexChanged += restart; nDays.ValueChanged += restart;
        EventHandler changed = delegate { if (!busy) Refresh_(); };
        tExe.TextChanged += changed; tMod.TextChanged += changed; tSaves.TextChanged += changed; cStart.SelectedIndexChanged += changed;
        Activated += changed;
        Shown += delegate { Try(Startup); };
        FormClosing += delegate { Try(Store); };
        SystemEvents.UserPreferenceChanged += OnSystem;
        FormClosed += delegate { SystemEvents.UserPreferenceChanged -= OnSystem; };
        Ui.Paint(this);
    }
    void OnSystem(object s, UserPreferenceChangedEventArgs e) { if (IsHandleCreated) BeginInvoke((MethodInvoker)delegate { Ui.Paint(this); Refresh_(); }); }

    // ----- budowa okna -----
    static void Open(string url) { try { Process.Start(url); } catch (Exception e) { MessageBox.Show(url + "\n" + e.Message); } }
    Label Link(string url, Func<string> caption, float size, Rectangle r)
    {
        var l = new Label { Name = "link", Bounds = r, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", size), Cursor = Cursors.Hand };
        l.Click += delegate { Open(url); };
        tips.SetToolTip(l, url); texts.Add(() => l.Text = caption());
        return l;
    }
    Label NoticeLabel(float size, Rectangle r)
    { return new Label { Bounds = r, Text = Notice, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", size) }; }
    PictureBox Logo(Rectangle r)
    { return new PictureBox { Bounds = r, SizeMode = PictureBoxSizeMode.Zoom, Image = Res.Picture("icon.png") }; }
    Button Toggle(Rectangle r)
    {
        var b = new Button { Bounds = r, Font = new Font("Segoe UI", 12F) };
        b.Click += delegate { advanced.Visible = !advanced.Visible; simple.Visible = !advanced.Visible; };
        texts.Add(() => b.Text = "⚙ " + Lang.T("advanced"));
        return b;
    }
    Button PlayButton(Rectangle r, float size)
    {
        var b = new Button { Name = "play", Bounds = r, Font = new Font("Segoe UI", size, FontStyle.Bold), FlatStyle = FlatStyle.Flat };
        b.Click += delegate { Try(Play); };
        texts.Add(() => b.Text = Lang.T("play"));
        return b;
    }
    void BuildSimple()
    {
        simple = new Panel { Dock = DockStyle.Fill };
        info = new Label { Bounds = new Rectangle(10, 385, 740, 130), TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 20F, FontStyle.Bold) };
        play = PlayButton(new Rectangle(20, 520, 720, 80), 26F);
        simple.Controls.AddRange(new Control[] {
            Logo(new Rectangle(305, 15, 150, 150)),
            Link(Blog, () => Lang.T("author") + ": Adam Konarzycki (AD-KOMTEL)", 14F, new Rectangle(10, 180, 740, 32)),
            Link(Grimes, () => Lang.T("grimes") + " by Grimes", 14F, new Rectangle(10, 214, 740, 32)),
            NoticeLabel(11F, new Rectangle(40, 290, 680, 85)), info, play, Toggle(new Rectangle(180, 610, 400, 40)) });
        Controls.Add(simple);
    }
    Label Row(int y, string key, string tip)
    {
        var l = new Label { Bounds = new Rectangle(14, y, 205, 32), TextAlign = ContentAlignment.MiddleLeft };
        texts.Add(() => l.Text = Lang.T(key));
        advanced.Controls.Add(l);
        if (tip != null)
        {
            var i = new Button { Bounds = new Rectangle(222, y + 3, 28, 27), Text = "i", Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
            Func<string> help = () => tip == "tipexe" ? "Euro Truck Simulator 2\\bin\\win_x64\\eurotrucks2.exe\n" + Lang.T("tipexe")
                : tip == "tipmod" ? Lang.T("docs") + "\\Euro Truck Simulator 2\\mod"
                : tip == "tipmode" ? string.Join("\n", new[] { Lang.T("m0"), Lang.T("m1"), Lang.T("m2"), Lang.T("m3") }) : Lang.T(tip);
            i.Click += delegate { MessageBox.Show(this, help(), Text); };
            texts.Add(() => tips.SetToolTip(i, help()));
            advanced.Controls.Add(i);
        }
        return l;
    }
    ComboBox Combo(int y)
    { var c = new ComboBox { Bounds = new Rectangle(260, y + 2, 486, 28), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat }; advanced.Controls.Add(c); return c; }
    TextBox PathBox(int y, bool folder)
    {
        var t = new TextBox { Bounds = new Rectangle(260, y + 4, 360, 27), AllowDrop = true };
        var b = new Button { Bounds = new Rectangle(628, y + 1, 118, 31) };
        b.Click += delegate { Try(() => { var p = Ui.Pick(this, folder); if (p != null) t.Text = p; }); };
        t.DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        t.DragDrop += (s, e) => t.Text = ((string[])e.Data.GetData(DataFormats.FileDrop))[0];
        texts.Add(() => b.Text = Lang.T("browse"));
        advanced.Controls.Add(t); advanced.Controls.Add(b); return t;
    }
    void BuildAdvanced()
    {
        advanced = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        advanced.Controls.AddRange(new Control[] {
            Logo(new Rectangle(30, 20, 80, 80)),
            Link(Blog, () => Lang.T("author") + ": Adam Konarzycki (AD-KOMTEL)", 9.5F, new Rectangle(130, 4, 616, 22)),
            Link(Grimes, () => Lang.T("grimes") + " by Grimes", 9.5F, new Rectangle(130, 26, 616, 22)),
            Link(GitHub, () => "GitHub: adkomtel-web", 9.5F, new Rectangle(130, 48, 616, 22)),
            NoticeLabel(8.5F, new Rectangle(130, 70, 616, 52)) });
        int y = 128;
        Row(y, "lang", null); cLang = Combo(y);
        Row(y += 37, "exe", "tipexe"); tExe = PathBox(y, false);
        Row(y += 37, "mod", "tipmod"); tMod = PathBox(y, true);
        Row(y += 37, "saves", "tipsaves"); tSaves = PathBox(y, true);
        Row(y += 37, "mode", "tipmode"); cMode = Combo(y);
        Row(y += 37, "days", null); nDays = new NumericUpDown { Bounds = new Rectangle(260, y + 4, 100, 27), Minimum = 1, Maximum = 365 }; advanced.Controls.Add(nDays);
        Row(y += 37, "season", null); cSeason = Combo(y);
        Row(y += 37, "start", null); cStart = Combo(y);
        cStart.Items.AddRange(new object[] { "Auto", "Steam", "eurotrucks2.exe" });
        cStart.SelectedIndex = Math.Max(0, Math.Min(2, cfg.Int("start_with", 0)));
        infoSmall = new Label { Bounds = new Rectangle(14, y += 37, 732, 44), TextAlign = ContentAlignment.MiddleLeft };
        playSmall = PlayButton(new Rectangle(14, y += 46, 732, 42), 14F);
        var diag = new Button { Bounds = new Rectangle(260, y += 48, 486, 32) };
        diag.Click += delegate { Try(Diagnose); };
        texts.Add(() => { diag.Text = Lang.T("diag"); tips.SetToolTip(diag, Lang.T("tipdiag")); });
        advanced.Controls.AddRange(new Control[] { infoSmall, playSmall, diag, Toggle(new Rectangle(14, y + 38, 732, 34)) });
        Controls.Add(advanced);
    }

    // ----- logika -----
    void Try(Action a)
    {
        try { a(); }
        catch (Exception e) { errors.Add(e.ToString()); MessageBox.Show(this, "⚠ " + e.Message, "Real Seasons – ETS2"); }
    }
    string SeasonsDir()
    {
        var app = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
        // gra traktuje każdy podfolder "mod" jako modyfikację, więc wtedy folder obok
        if (Path.GetFileName(app).Equals("mod", StringComparison.OrdinalIgnoreCase)) app = Path.GetDirectoryName(app);
        return Path.Combine(app, "seasons");
    }
    void Translate()
    {
        busy = true;
        foreach (var t in texts) t();
        int mode = Math.Max(0, Math.Min(3, cfg.Int("mode", 0)));
        cMode.Items.Clear(); cMode.Items.AddRange(new object[] { Lang.T("m0"), Lang.T("m1"), Lang.T("m2"), Lang.T("m3") });
        cMode.SelectedIndex = mode;
        busy = false; Refresh_();
    }
    List<string> shown = new List<string>();
    string SelectedSeason() { return cSeason.SelectedIndex >= 0 && cSeason.SelectedIndex < shown.Count ? shown[cSeason.SelectedIndex] : ""; }

    string Current()
    {
        var files = seasons.List();
        if (files.Count == 0) return null;
        int mode = cMode.SelectedIndex;
        if (mode == 0) return Seasons.ByCalendar(files, DateTime.Today);
        var chosen = files.Contains(cfg["season"]) ? cfg["season"] : files[0];
        if (mode == 3) return chosen;
        double days = (double)nDays.Value;
        if (mode == 1)
        {
            DateTime start;
            if (!DateTime.TryParse(cfg["start"], out start)) start = DateTime.Today;
            return Seasons.Cycle(files, chosen, Math.Max(0, (DateTime.Today - start).Days) / days);
        }
        int day = GameDay(), from = cfg.Int("gamebase", -1);
        if (from < 0 && day > 0) { from = day; cfg["gamebase"] = day.ToString(); }
        return Seasons.Cycle(files, chosen, from >= 0 ? Math.Max(0, day - from) / days : 0);
    }
    bool Ready(out string missing)
    {
        missing = !File.Exists(tExe.Text) ? Lang.T("exe") : !Directory.Exists(tMod.Text) ? Lang.T("mod")
                : seasons.List().Count == 0 ? "seasons\\01 Frosty Winter\\*.scs" : null;
        return missing == null;
    }
    void Refresh_()
    {
        if (busy) return;
        busy = true;
        try
        {
            seasons.Create();
            var files = seasons.List();
            var current = Current();
            int mode = cMode.SelectedIndex;
            var names = files.Select(f => Seasons.Display(f)).ToArray();
            shown = files;
            cSeason.Items.Clear(); cSeason.Items.AddRange(names);
            var select = mode == 0 ? current : (files.Contains(cfg["season"]) ? cfg["season"] : files.FirstOrDefault());
            cSeason.SelectedIndex = select == null ? -1 : files.IndexOf(select);
            nDays.Enabled = mode == 1 || mode == 2; cSeason.Enabled = mode != 0;
            string missing; bool ready = Ready(out missing);
            var text = ready ? Lang.T("ready") + ": " + Seasons.Display(current) : Lang.T("todo") + ": " + missing.TrimEnd(':', '：');
            if (ready && mode == 2 && GameDay() == 0) text += "\n⚠ " + Lang.T("nosave");
            info.Text = infoSmall.Text = text;
            info.Font = new Font("Segoe UI", text.Length > 45 ? 14F : 20F, FontStyle.Bold);
            foreach (var b in new[] { play, playSmall })
            { b.Enabled = ready; b.BackColor = ready ? Color.LimeGreen : Color.Gray; b.ForeColor = Color.Black; }
        }
        catch (Exception e) { errors.Add(e.ToString()); info.Text = infoSmall.Text = "⚠ " + e.Message; }
        finally { busy = false; }
    }
    void Store()
    {
        cfg["exe"] = tExe.Text; cfg["mod"] = tMod.Text; cfg["saves"] = tSaves.Text;
        cfg["mode"] = cMode.SelectedIndex.ToString(); cfg["days"] = ((int)nDays.Value).ToString();
        cfg["start_with"] = cStart.SelectedIndex.ToString(); cfg.Save();
    }

    // ----- wykrywanie -----
    static string Reg(string key, string value) { try { return Registry.GetValue(key, value, null) as string; } catch { return null; } }
    static string SteamDir()
    {
        return Reg(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath")
            ?? Reg(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
    }
    static List<string> FindGames()
    {
        var folders = new List<string>();
        var steam = SteamDir();
        if (steam != null)
        {
            folders.Add(Path.Combine(steam, @"steamapps\common\Euro Truck Simulator 2"));
            var vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    folders.Add(Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), @"steamapps\common\Euro Truck Simulator 2"));
        }
        // wersja pudełkowa i inne sklepy: lista zainstalowanych programów
        foreach (var root in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
            foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
                try
                {
                    using (var k = hive.OpenSubKey(root))
                        if (k != null) foreach (var n in k.GetSubKeyNames())
                            using (var sub = k.OpenSubKey(n))
                                if (("" + sub.GetValue("DisplayName")).Contains("Euro Truck Simulator 2"))
                                    folders.Add("" + sub.GetValue("InstallLocation"));
                }
                catch { }
        // typowe miejsca na wszystkich dyskach
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            foreach (var parent in new[] { "", "Games", "Gry", "Program Files", "Program Files (x86)", "SteamLibrary\\steamapps\\common", "GOG Games", "Epic Games" })
                folders.Add(Path.Combine(drive.Name, parent, "Euro Truck Simulator 2"));
        return folders.Where(f => f.Length > 0).Select(f => Path.Combine(f.Trim('"'), "bin", "win_x64", "eurotrucks2.exe"))
            .Where(File.Exists).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
    string Choose(string title, string[] items)
    {
        using (var f = new Form { Text = title, ClientSize = new Size(640, 100), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, Font = Font })
        {
            var c = new ComboBox { Bounds = new Rectangle(12, 14, 616, 28), DropDownStyle = ComboBoxStyle.DropDownList };
            c.Items.AddRange(items); c.SelectedIndex = 0;
            var ok = new Button { Text = "OK", Bounds = new Rectangle(508, 56, 120, 32), DialogResult = DialogResult.OK };
            f.Controls.Add(c); f.Controls.Add(ok); f.AcceptButton = ok; Ui.Paint(f);
            return f.ShowDialog(this) == DialogResult.OK ? (string)c.SelectedItem : null;
        }
    }
    // skrót na pulpicie z ikoną programu (standardowy mechanizm Windows)
    void CreateShortcut()
    {
        var shell = Type.GetTypeFromProgID("WScript.Shell");
        if (shell == null) return;
        var link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Real Seasons - ETS2.lnk");
        var o = Activator.CreateInstance(shell);
        var s = shell.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, o, new object[] { link });
        Action<string, string> set = (name, value) => s.GetType().InvokeMember(name, BindingFlags.SetProperty, null, s, new object[] { value });
        set("TargetPath", Application.ExecutablePath);
        set("WorkingDirectory", Path.GetDirectoryName(Application.ExecutablePath));
        set("IconLocation", Application.ExecutablePath + ",0");
        s.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, s, null);
    }
    void Startup()
    {
        Try(CreateShortcut);
        if (!File.Exists(tExe.Text))
        {
            var games = FindGames();
            var pick = games.Count > 1 ? Choose(Lang.T("exe"), games.ToArray()) : games.FirstOrDefault();
            if (pick != null) tExe.Text = pick;
        }
        if (!Directory.Exists(tMod.Text))
        {
            var docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Euro Truck Simulator 2");
            if (Directory.Exists(docs)) { Directory.CreateDirectory(Path.Combine(docs, "mod")); tMod.Text = Path.Combine(docs, "mod"); }
        }
        if (Process.GetProcessesByName("eurotrucks2").Length == 0) RemovePlugin();
        Refresh_();
        if (!File.Exists(tExe.Text) || !Directory.Exists(tMod.Text)) { advanced.Visible = true; simple.Visible = false; }
    }
    void RemovePlugin()
    {
        if (!File.Exists(tExe.Text)) return;   // dawna wtyczka wywalała grę
        var f = Path.Combine(Path.GetDirectoryName(tExe.Text), "plugins", "realseasons_time.dll");
        if (File.Exists(f)) File.Delete(f);
    }

    // ----- zapisy -----
    List<FileInfo> Saves()
    {
        var found = new List<FileInfo>();
        var roots = new List<string>();
        if (Directory.Exists(tSaves.Text)) roots.Add(tSaves.Text);
        else if (Directory.Exists(tMod.Text))
        {
            var docs = Path.GetDirectoryName(tMod.Text);
            roots.Add(Path.Combine(docs, "profiles")); roots.Add(Path.Combine(docs, "steam_profiles"));
            var steam = SteamDir();
            var userdata = steam == null ? null : Path.Combine(steam, "userdata");
            if (userdata != null && Directory.Exists(userdata))
                foreach (var u in Directory.GetDirectories(userdata)) roots.Add(Path.Combine(u, @"227300\remote\profiles"));
        }
        foreach (var r in roots.Where(Directory.Exists)) Walk(new DirectoryInfo(r), 0, found);
        return found.OrderByDescending(f => f.LastWriteTimeUtc).ToList();
    }
    static void Walk(DirectoryInfo dir, int depth, List<FileInfo> found)
    {
        try
        {
            found.AddRange(dir.GetFiles("game.sii"));
            if (depth < 4) foreach (var d in dir.GetDirectories()) Walk(d, depth + 1, found);
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }
    int? SaveDay(FileInfo f)
    {
        var key = f.FullName + f.LastWriteTimeUtc.Ticks;
        if (!saveCache.ContainsKey(key))
        {
            try { saveCache[key] = SaveFile.Minutes(File.ReadAllBytes(f.FullName)) / 1440; }
            catch (Exception e) { errors.Add(f.Directory.Name + ": " + e.Message); saveCache[key] = null; }
        }
        return (int?)saveCache[key];
    }
    int GameDay()
    {
        foreach (var f in Saves().Take(5)) { var d = SaveDay(f); if (d != null) return d.Value; }
        return 0;
    }

    // ----- uruchomienie gry -----
    static void EmptyMod(string path, string label)
    {
        using (var zip = new ZipArchive(File.Create(path), ZipArchiveMode.Create))
        using (var w = new StreamWriter(zip.CreateEntry("manifest.sii").Open(), new UTF8Encoding(false)))
            w.Write("SiiNunit\n{\nmod_package : .package_name\n{\n package_version: \"1.0\"\n display_name: \"" + label + "\"\n author: \"Real Seasons\"\n}\n}\n");
    }
    void SyncExtras(string current)
    {
        var mod = tMod.Text;
        var managed = cfg["managed"].Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        int count = Math.Max(managed.Count, seasons.List().Select(s => Seasons.Scs(seasons.Extras(s)).Count).DefaultIfEmpty(0).Max());
        var slots = Enumerable.Range(1, count).Select(i => "RS Extra " + i.ToString("00") + ".scs").ToList();
        foreach (var n in slots) if (!managed.Contains(n) && File.Exists(Path.Combine(mod, n))) throw new IOException("mod\\" + n + " !");
        cfg["managed"] = string.Join("|", slots.ToArray()); cfg.Save();
        var extras = Seasons.Scs(seasons.Extras(current));
        for (int i = 0; i < slots.Count; i++)
        {
            var target = Path.Combine(mod, slots[i]);
            if (i < extras.Count) File.Copy(extras[i].FullName, target, true);
            else EmptyMod(target, Path.GetFileNameWithoutExtension(slots[i]) + " (-)");
        }
    }
    void Play()
    {
        if (Process.GetProcessesByName("eurotrucks2").Length > 0) { MessageBox.Show(this, Lang.T("running"), Text); return; }
        var current = Current(); string missing;
        if (current == null || !Ready(out missing)) return;
        var files = Seasons.Scs(seasons.Folder(current));
        var main = files.Count == 1 ? files[0] : files.FirstOrDefault(f => f.Name == cfg["main_" + current]);
        if (main == null)
        {
            var pick = Choose(current, files.Select(f => f.Name).ToArray());
            if (pick == null) return;
            cfg["main_" + current] = pick; main = files.First(f => f.Name == pick);
        }
        File.Copy(main.FullName, Path.Combine(tMod.Text, "Real Seasons - ETS2.scs"), true);
        SyncExtras(current); RemovePlugin(); Store();
        bool steam = cStart.SelectedIndex == 1 || (cStart.SelectedIndex == 0 && tExe.Text.IndexOf("steamapps", StringComparison.OrdinalIgnoreCase) >= 0);
        if (steam) Process.Start("steam://rungameid/227300");
        else Process.Start(new ProcessStartInfo(tExe.Text) { WorkingDirectory = Path.GetDirectoryName(tExe.Text) });
        Close();
    }
    void Diagnose()
    {
        var b = new StringBuilder("Real Seasons diagnostic (Windows) " + DateTime.Now + "\r\n");
        Action<string, Func<object>> add = (label, get) => {
            try { b.AppendLine(label + ": " + get()); } catch (Exception e) { b.AppendLine(label + ": ERROR " + e.Message); } };
        add("system", () => Environment.OSVersion);
        add("exe", () => tExe.Text + " " + File.Exists(tExe.Text));
        add("mod", () => tMod.Text + " " + Directory.Exists(tMod.Text));
        add("mode/days", () => cMode.SelectedIndex + "/" + nDays.Value);
        add("seasons", () => seasons.Base + " | " + string.Join(", ", seasons.List().ToArray()));
        add("saves", () => string.Join("; ", Saves().Take(10).Select(f => f.FullName + " day " + SaveDay(f)).ToArray()));
        add("errors", () => string.Join("\r\n", errors.ToArray()));
        var target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "RealSeasons-diagnostic.txt");
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var report = b.ToString();
        if (profile.Length > 1) report = report.Replace(profile, "~");
        File.WriteAllText(target, report);
        MessageBox.Show(this, target, Text);
    }
}

static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread]
    static void Main()
    {
        try
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            var cfg = new Settings();
            Lang.Current = Lang.Codes.Contains(cfg["language"]) ? cfg["language"] : Lang.System_();
            if (cfg["accepted"] != "1")
            {
                using (var terms = new TermsForm()) if (terms.ShowDialog() != DialogResult.OK) return;
                cfg["accepted"] = "1"; cfg.Save();
            }
            Application.Run(new Main(cfg));
        }
        catch (Exception e) { MessageBox.Show(e.ToString(), "Real Seasons – ETS2"); }
    }
}
