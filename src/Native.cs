using System.Windows.Automation;
using System.Diagnostics;
using System.Text;
using System.Windows.Media.Effects;
namespace FloatTranslate;

static class Native
{
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(nint h, int id, uint modifiers, int key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern nint GetWindowLong(nint hwnd, int index);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out Box rect);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern nint GetClipboardOwner();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, StringBuilder name, int length);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int height, int flags);
    [DllImport("user32.dll")] static extern bool SetWindowCompositionAttribute(nint h, ref Composition data);
    [DllImport("gdi32.dll")] static extern nint CreateRoundRectRgn(int x, int y, int w, int h, int rx, int ry);
    [DllImport("user32.dll")] static extern int SetWindowRgn(nint h, nint region, bool draw);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint obj);
    [StructLayout(LayoutKind.Sequential)] struct Composition { public int Attribute; public nint Data; public int Length; }
    [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
    public static nint Handle(Window w) => new WindowInteropHelper(w).Handle;
    public static D.Rectangle Bounds(Window w)
    {
        GetWindowRect(Handle(w), out var a); return D.Rectangle.FromLTRB(a.L, a.T, a.R, a.B);
    }
    public static D.Rectangle Work(D.Point p) => Forms.Screen.FromPoint(p).WorkingArea;
    static int Clip(int x, int min, int max, bool snap) => x <= min + (snap ? 16 : 0) ? min : x >= max - (snap ? 16 : 0) ? Math.Max(min, max) : x;
    public static D.Point Fit(D.Rectangle area, int x, int y, int w, int h, bool snap = false) => new(Clip(x, area.Left, area.Right - w, snap), Clip(y, area.Top, area.Bottom - h, snap));
    public static void Move(Window w, D.Point p) => SetWindowPos(Handle(w), 0, p.X, p.Y, 0, 0, 0x15);
    public static D.Point Placement(D.Rectangle a, D.Rectangle work, int w, int h)
    {
        int x = a.Right + w <= work.Right || a.Left - w < work.Left ? a.Right : a.Left - w;
        return Fit(work, x, a.Top + (a.Height - h) / 2, w, h);
    }
    public static void Beside(Window anchor, Window card)
    {
        var a = Bounds(anchor); var work = Work(new(a.Left + a.Width / 2, a.Top + a.Height / 2));
        for (int i = 0; i < 2; i++)
        {
            card.UpdateLayout(); var b = Bounds(card); Move(card, Placement(a, work, b.Width, b.Height));
        }
    }
    public static void Glass(Window w)
    {
        // Use an accent blur where the compositor supports transparent windows.
        nint ptr = Marshal.AllocHGlobal(16);
        try
        {
            Marshal.Copy(new int[] { 3, 0, 0, 0 }, 0, ptr, 4);
            var data = new Composition { Attribute = 19, Data = ptr, Length = 16 };
            if (!SetWindowCompositionAttribute(Handle(w), ref data)) return;
            var b = Bounds(w); double k = VisualTreeHelper.GetDpi(w).DpiScaleX;
            int r = (int)(32 * k), pad = (int)(12 * k);
            nint region = CreateRoundRectRgn(pad, pad, b.Width - pad + 1, b.Height - pad + 1, r, r);
            if (SetWindowRgn(Handle(w), region, true) == 0) DeleteObject(region);
        }
        catch (EntryPointNotFoundException) { }
        finally { Marshal.FreeHGlobal(ptr); }
    }
    public static bool Own(nint h) { GetWindowThreadProcessId(h, out var pid); return pid == Environment.ProcessId; }
    public static bool Fullscreen()
    {
        var h = GetForegroundWindow(); if (h == 0 || Own(h) || !GetWindowRect(h, out var r)) return false;
        var name = new StringBuilder(128); GetClassName(h, name, 128);
        if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;
        // Maximized desktop windows usually extend past the work area by a sizing border.
        long style = GetWindowLong(h, -16);
        if ((style & 0x00C00000) == 0x00C00000 || (style & 0x00040000) != 0) return false;
        var b = Forms.Screen.FromHandle(h).Bounds;
        return Math.Abs(r.L - b.Left) <= 1 && Math.Abs(r.R - b.Right) <= 1 && Math.Abs(r.T - b.Top) <= 1 && Math.Abs(r.B - b.Bottom) <= 1;
    }
    public static bool Bind(nint h, string gesture)
    {
        try
        {
            var g = (KeyGesture)new KeyGestureConverter().ConvertFromInvariantString(gesture)!;
            if (g.Modifiers == 0 || g.Key == Key.None) return false;
            return RegisterHotKey(h, 71, (uint)g.Modifiers | 0x4000, KeyInterop.VirtualKeyFromKey(g.Key));
        }
        catch { return false; }
    }
    public static string Selection(nint target = 0)
    {
        try
        {
            var el = target == 0 ? AutomationElement.FocusedElement : AutomationElement.FromHandle(target);
            if (el == null || el.Current.IsPassword) return "";
            if (el.TryGetCurrentPattern(TextPattern.Pattern, out var obj))
                return string.Join("\n", ((TextPattern)obj).GetSelection().Select(r => r.GetText(-1))).Trim();
        }
        catch { }
        return "";
    }
    public static async Task<string> ReadSelected(nint h, bool fallback)
    {
        try
        {
            var value = await Task.Run(() => Selection()).WaitAsync(TimeSpan.FromMilliseconds(850));
            if (GetForegroundWindow() != h) return "";
            if (!string.IsNullOrWhiteSpace(value) || !fallback) return value;
        }
        catch { if (!fallback) return ""; }
        try
        {
            for (int i = 0; i < 35 && (GetAsyncKeyState(17) < 0 || GetAsyncKeyState(18) < 0 || GetAsyncKeyState(16) < 0 || GetAsyncKeyState(91) < 0); i++) await Task.Delay(30);
            if (GetForegroundWindow() != h || Own(h) || GetAsyncKeyState(18) < 0 || GetAsyncKeyState(16) < 0 || GetAsyncKeyState(91) < 0) return "";
            uint seq = GetClipboardSequenceNumber();
            Forms.SendKeys.SendWait("^c");
            for (int i = 0; i < 18; i++)
            {
                await Task.Delay(35);
                if (GetForegroundWindow() != h) return "";
                if (GetClipboardSequenceNumber() != seq && Clipboard.ContainsText())
                {
                    GetWindowThreadProcessId(GetClipboardOwner(), out var copiedBy);
                    GetWindowThreadProcessId(h, out var source);
                    if (copiedBy != 0 && copiedBy == source) return Clipboard.GetText();
                }
            }
        }
        catch { }
        return "";
    }
}

class FloatWindow : Window
{
    public readonly TranslatorViewModel VM;
    public readonly Card Card;
    public readonly Mascot Art = new();
    public SettingsWindow? Preferences;
    readonly Forms.NotifyIcon tray = new();
    readonly DispatcherTimer monitor = new() { Interval = TimeSpan.FromMilliseconds(450) };
    readonly DispatcherTimer clicks = new() { Interval = TimeSpan.FromMilliseconds(95) };
    readonly Options o;
    readonly Window popup;
    D.Point start, origin, down;
    long activity = Environment.TickCount64;
    bool pressed, moving, over, near, hidden, autoHidden, held, reading;
    string picked = "";
    public bool Bound;
    bool firstLaunch = true;
    internal Func<Task<string>>? TestSelection;
    public FloatWindow(TranslatorViewModel model, bool test = false)
    {
        VM = model; o = model.O; Ui.Theme(o); Card = new(model) { Settings = Settings };
        Title = "FloatTranslate 漂浮翻譯"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false;
        Background = Ui.Brush("#01000000"); AllowsTransparency = true; Content = Art; Cursor = Cursors.Hand; AllowDrop = true;
        ToolTip = "拖入文字翻譯 · 左鍵輸入 · 右鍵設定";
        ContextMenu = Menu();
        MouseEnter += (_, _) => { over = true; Wake(); Paint(); };
        MouseLeave += (_, _) => { over = false; Wake(); Paint(); };
        MouseLeftButtonDown += (_, _) => { start = Forms.Cursor.Position; origin = Native.Bounds(this).Location; pressed = true; moving = false; CaptureMouse(); };
        MouseMove += (_, _) =>
        {
            if (!pressed || o.Locked) return; var p = Forms.Cursor.Position;
            int x = p.X - start.X, y = p.Y - start.Y; if (!moving && Math.Abs(x) + Math.Abs(y) < 5) return;
            moving = true; var b = Native.Bounds(this);
            Native.Move(this, Native.Fit(Native.Work(p), origin.X + x, origin.Y + y, b.Width, b.Height, o.Snap));
        };
        MouseLeftButtonUp += (_, _) =>
        {
            if (!pressed) return; pressed = false; ReleaseMouseCapture();
            if (moving) { Remember(); if (Card.IsVisible) Native.Beside(this, Card); } else Card.Open(this, true);
        };
        LostMouseCapture += (_, _) => pressed = false;
        DragEnter += Drag; DragOver += Drag; DragLeave += (_, _) => { near = false; Paint(); };
        Drop += (_, e) => { near = false; Paint(); e.Handled = true; e.Effects = Accept(e.Data) ? DragDropEffects.Copy : DragDropEffects.None; };
        var btn = Ui.Btn("翻譯", () => { popup!.Hide(); Submit(picked); picked = ""; }, "text", true);
        popup = new Window { AllowsTransparency = true, Background = Brushes.Transparent, ShowActivated = false, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, SizeToContent = SizeToContent.WidthAndHeight, Content = btn };
        clicks.Tick += Detect;
        monitor.Tick += (_, _) =>
        {
            if (firstLaunch && Environment.TickCount64 - activity > 2800) firstLaunch = false;
            bool full = !firstLaunch && o.Fullscreen && Native.Fullscreen();
            if (full != autoHidden) { autoHidden = full; if (full) { Hide(); Card.Hide(); popup.Hide(); } else if (!hidden) Show(); }
            if (o.Idle && !over && !near && VM.State == Mood.Idle && Environment.TickCount64 - activity > 6500) Opacity = Math.Max(.10, o.Alpha * .004);
        };
        VM.Render += Paint; VM.SettingsChanged += Apply;
        SourceInitialized += (_, _) =>
        {
            var handle = Native.Handle(this);
            HwndSource.FromHwnd(handle).AddHook(Hook);
            Bound = Native.Bind(handle, o.Hotkey);
        };
        Loaded += (_, _) =>
        {
            if (!IsVisible) return;
            RestoreLocation(); Wake();
            if (!test) { monitor.Start(); if (!Bound) Balloon("快捷鍵已被占用，請至一般設定重新指定。"); }
        };
        if (!test)
        {
            tray.Icon = D.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? D.SystemIcons.Application;
            tray.Text = "FloatTranslate 漂浮翻譯"; tray.Visible = true;
            tray.DoubleClick += (_, _) => Reveal();
            var cm = new Forms.ContextMenuStrip();
            cm.Items.Add("顯示懸浮圖示", null, (_, _) => Reveal()); cm.Items.Add("開啟翻譯", null, (_, _) => { Reveal(); Card.Open(this, true); });
            cm.Items.Add("設定", null, (_, _) => Settings(0)); cm.Items.Add("結束", null, (_, _) => Exit()); tray.ContextMenuStrip = cm;
        }
        Apply();
        Closing += (_, e) => { if (!App.Exiting) { e.Cancel = true; if (o.ToTray) Minimize(); else Dispatcher.InvokeAsync(Exit); } };
    }
    public void Reveal() { hidden = false; Show(); RestoreLocation(); Wake(); }
    void Minimize() { hidden = true; Hide(); Card.Hide(); }
    void Balloon(string msg) => tray.ShowBalloonTip(3000, "漂浮翻譯", msg, Forms.ToolTipIcon.Info);
    public void Finish()
    {
        monitor.Stop(); clicks.Stop(); tray.Visible = false; tray.Dispose(); Native.UnregisterHotKey(Native.Handle(this), 71); VM.Dispose();
    }
    public void Exit() { App.Exiting = true; Remember(); Finish(); Application.Current.Shutdown(); }
    void Remember()
    {
        if (IsVisible) { var b = Native.Bounds(this); o.X = b.Left; o.Y = b.Top; }
        try { o.Save(); } catch { Balloon("設定儲存失敗。"); }
    }
    void RestoreLocation()
    {
        var b = Native.Bounds(this); var area = Forms.Screen.PrimaryScreen!.WorkingArea;
        int x = o.X ?? area.Right - b.Width - 36, y = o.Y ?? area.Top + area.Height / 2;
        Native.Move(this, Native.Fit(Native.Work(new(x + b.Width / 2, y + b.Height / 2)), x, y, b.Width, b.Height));
    }
    public bool Rebind(string key)
    {
        var h = Native.Handle(this); Native.UnregisterHotKey(h, 71); Bound = Native.Bind(h, key);
        if (!Bound) { Bound = Native.Bind(h, o.Hotkey); return false; }
        o.Hotkey = key; VM.Apply(); return true;
    }
    nint Hook(nint h, int msg, nint w, nint l, ref bool handled)
    {
        if (msg == 0x312 && w == 71) { handled = true; Hotkey(); }
        if (msg == 0x7e) Dispatcher.InvokeAsync(RestoreLocation);
        return 0;
    }
    async void Hotkey()
    {
        if (reading) return; reading = true; var h = Native.GetForegroundWindow();
        string s = await (TestSelection?.Invoke() ?? Native.ReadSelected(h, true)); reading = false;
        if (!string.IsNullOrWhiteSpace(s)) Submit(s);
        else { VM.Notice = "讀不到反白文字，請改用拖曳或貼上。"; VM.SetMood(Mood.Error); Card.Open(this, true); }
    }
    async void Detect(object? sender, EventArgs e)
    {
        var p = Forms.Cursor.Position; bool left = Native.GetAsyncKeyState(1) < 0;
        if (left && !held) down = p;
        bool released = held && !left; held = left;
        if (popup.IsVisible && !popup.IsMouseOver && (left || Environment.TickCount64 - activity > 4500)) { popup.Hide(); picked = ""; }
        if (!released || reading || autoHidden || Math.Abs(p.X - down.X) + Math.Abs(p.Y - down.Y) < 6) return;
        var h = Native.GetForegroundWindow(); if (Native.Own(h)) return;
        reading = true; var s = await Native.ReadSelected(h, false); reading = false;
        if (s == "" || Native.GetForegroundWindow() != h || !o.Popup) return;
        picked = s; popup.Show(); var b = Native.Bounds(popup); Native.Move(popup, Native.Fit(Native.Work(p), p.X + 10, p.Y + 14, b.Width, b.Height)); Wake();
    }
    void Drag(object sender, DragEventArgs e)
    {
        bool ok = e.Data.GetDataPresent(DataFormats.UnicodeText) || e.Data.GetDataPresent(DataFormats.Text);
        if (near != ok) { near = ok; Wake(); Paint(); }
        e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true;
    }
    public bool Accept(IDataObject obj)
    {
        var s = (obj.GetData(DataFormats.UnicodeText) ?? obj.GetData(DataFormats.Text)) as string;
        if (string.IsNullOrWhiteSpace(s)) return false;
        Submit(s); return true;
    }
    public void Submit(string s)
    {
        VM.From = o.From; VM.To = o.To; VM.Input = s; Wake(); Card.Open(this, false); _ = VM.Translate();
    }
    void Wake() { activity = Environment.TickCount64; Opacity = o.Alpha / 100; }
    Mood last = (Mood)(-1);
    void Paint()
    {
        var state = near ? Mood.Drop : VM.State != Mood.Idle ? VM.State : over ? Mood.Hover : Mood.Idle;
        if (last == state) return; last = state; Wake(); Art.Set(o, state, o.Size);
    }
    void Apply()
    {
        Ui.Theme(o); Topmost = o.Topmost; Width = Height = Math.Ceiling(o.Size * 1.35);
        last = (Mood)(-1); Paint();
        if (o.Popup) clicks.Start(); else { clicks.Stop(); popup.Hide(); picked = ""; }
        if (IsVisible) Dispatcher.InvokeAsync(() => { RestoreLocation(); if (Card.IsVisible) Native.Beside(this, Card); });
    }
    ContextMenu Menu()
    {
        var m = new ContextMenu();
        void Item(string text, Action a) { var item = new MenuItem { Header = text }; item.Click += (_, _) => a(); m.Items.Add(item); }
        m.Opened += (_, _) =>
        {
            m.Items.Clear(); Item("開啟翻譯", () => Card.Open(this, true)); Item("設定與造型", () => Settings(1)); Item("歷史與收藏", () => Settings(4));
            Item(o.Locked ? "解除位置鎖定" : "鎖定位置", () => { o.Locked = !o.Locked; VM.Apply(); });
            Item(o.Topmost ? "取消置頂" : "永遠置頂", () => { o.Topmost = !o.Topmost; VM.Apply(); });
            if (o.ToTray) Item("隱藏至系統匣", Minimize);
            m.Items.Add(new Separator()); Item("結束漂浮翻譯", Exit);
        };
        m.Items.Add(new MenuItem { Header = "設定" }); return m;
    }
    public void Settings(int page)
    {
        if (Preferences == null)
        {
            Preferences = new(this); Preferences.Closed += (_, _) => Preferences = null;
        }
        Preferences.Navigate(page); Preferences.Show(); Preferences.WindowState = WindowState.Normal; Preferences.Activate();
    }
}

