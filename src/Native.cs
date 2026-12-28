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
    public static D.Point Placement(D.Rectangle a,D.Rectangle work,int w,int h,int gap=0,int direction=0,int alignment=1)
    {
        int y=alignment switch{0=>a.Top,2=>a.Bottom-h,_=>a.Top+(a.Height-h)/2};
        var choices=new[]{
            new D.Point(a.Right+gap,y),new D.Point(a.Left-gap-w,y),
            new D.Point(a.Left+(a.Width-w)/2,a.Bottom+gap),new D.Point(a.Left+(a.Width-w)/2,a.Top-h-gap)};
        var order=direction switch{2=>new[]{1,0,2,3},3=>new[]{2,3,0,1},4=>new[]{3,2,0,1},_=>new[]{0,1,2,3}};
        var avoid=D.Rectangle.Inflate(a,gap,gap);
        D.Point best=default;long area=long.MaxValue;
        foreach(int i in order){
            var p=Fit(work,choices[i].X,choices[i].Y,w,h);
            var overlap=D.Rectangle.Intersect(avoid,new D.Rectangle(p.X,p.Y,w,h));
            long score=(long)overlap.Width*overlap.Height;
            if(score==0)return p;
            if(score<area){area=score;best=p;}
        }
        return best;
    }
    public static void Beside(Window anchor,Card card)=>card.Follow(anchor);
    // No compositor attribute or clip region is applied to a normal transparent card.
    public static void Glass(Window window,bool enabled,double radius)
    {
        nint hwnd=Handle(window);
        if(hwnd==0)return;
        nint ptr=Marshal.AllocHGlobal(16);
        try{
            Marshal.Copy(new[]{enabled?3:0,0,0,0},0,ptr,4);
            var data=new Composition{Attribute=19,Data=ptr,Length=16};
            if(!enabled){SetWindowCompositionAttribute(hwnd,ref data);SetWindowRgn(hwnd,0,true);return;}
            var b=Bounds(window);
            int r=(int)Math.Round(2*radius*VisualTreeHelper.GetDpi(window).DpiScaleX);
            var region=CreateRoundRectRgn(0,0,b.Width+1,b.Height+1,r,r);
            if(region==0)return;
            if(SetWindowRgn(hwnd,region,true)==0){DeleteObject(region);return;}
            if(!SetWindowCompositionAttribute(hwnd,ref data))SetWindowRgn(hwnd,0,true);
        }catch(EntryPointNotFoundException){SetWindowRgn(hwnd,0,true);}
        finally{Marshal.FreeHGlobal(ptr);}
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
            using var guard=new ClipboardGuard();
            if(!guard.Capture()||guard.Sequence!=GetClipboardSequenceNumber()||GetForegroundWindow()!=h)return "";
            uint seq=guard.Sequence;
            Forms.SendKeys.SendWait("^c");
            for (int i = 0; i < 18; i++)
            {
                await Task.Delay(35);
                uint copy=GetClipboardSequenceNumber();
                if(copy==seq)continue;
                GetWindowThreadProcessId(GetClipboardOwner(),out var copiedBy);
                GetWindowThreadProcessId(h,out var source);
                if(copiedBy==0||copiedBy!=source||GetAsyncKeyState(0x43)<0)return "";
                string text="";
                try{if(GetForegroundWindow()==h&&Clipboard.ContainsText())text=Clipboard.GetText();}
                finally{
                    for(int retry=0;retry<4&&copy==GetClipboardSequenceNumber();retry++){
                        if(guard.Restore(copy,Handle(Application.Current.MainWindow)))break;
                        await Task.Delay(15);
                    }
                }
                return text;
            }
        }
        catch { }
        return "";
    }
}

partial class FloatWindow : Window
{
    public readonly TranslatorViewModel VM;
    Card? card;
    public Card Card=>card??=new Card(VM){Settings=Settings};
    public bool CardVisible=>card?.IsVisible==true;
    internal void EndPreview()=>card?.EndPreview();
    public readonly Mascot Art = new();
    public SettingsWindow? Preferences;
    readonly Forms.NotifyIcon tray = new();
    readonly DispatcherTimer monitor = new() { Interval = TimeSpan.FromMilliseconds(450) };
    readonly DispatcherTimer clicks = new() { Interval = TimeSpan.FromMilliseconds(95) };
    readonly Options o;
    readonly Window popup;
    D.Point start, origin, down;
    long activity = Environment.TickCount64;
    bool nearby;
    bool pressed, moving, over, near, hidden, autoHidden, held, reading;
    string picked = "";
    public bool Bound;
    static string LayoutId()=>string.Join("|",Forms.Screen.AllScreens.Select(s=>s.DeviceName+s.Bounds).OrderBy(s=>s));
    string layoutId=LayoutId();
    D.Point? beforePeek;
    void Unpeek(){
        if(beforePeek is D.Point pos){beforePeek=null;Native.Move(this,pos);}
    }
    void Edge(){
        if(!o.Peek||over||pressed||near||CardVisible||!IsVisible||VM.State!=Mood.Idle){Unpeek();return;}
        if(beforePeek!=null||Environment.TickCount64-activity<3500)return;
        var b=Native.Bounds(this);var a=Native.Work(new(b.Left+b.Width/2,b.Top+b.Height/2));
        int dx=b.Left==a.Left?-b.Width/2:b.Right==a.Right?b.Width/2:0;
        int dy=dx!=0?0:b.Top==a.Top?-b.Height/2:b.Bottom==a.Bottom?b.Height/2:0;
        if(dx==0&&dy==0)return;
        var target=new D.Rectangle(b.Left+dx,b.Top+dy,b.Width,b.Height);
        if(Forms.Screen.AllScreens.Any(s=>!s.WorkingArea.Equals(a)&&s.Bounds.IntersectsWith(target)))return;
        beforePeek=b.Location;Native.Move(this,target.Location);
    }
    long bounce;
    long rotated=Environment.TickCount64;
    bool firstLaunch = true;
    internal Func<Task<string>>? TestSelection;
    public FloatWindow(TranslatorViewModel model, bool test = false)
    {
        isolated=test;VM = model; o = model.O; Ui.Theme(o);
        Title = "FloatTranslate 漂浮翻譯"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false;
        // A per-pixel layered HWND rejects zero-alpha pixels before WPF handles input.
        // A transparent WPF drawing still gives OLE a routed drop target on the painted pixels.
        AllowsTransparency=true;
        Background=Brushes.Transparent;
        Content=new Border{Background=Brushes.Transparent,AllowDrop=true,Child=Art};
        Cursor=Cursors.Hand;AllowDrop=true;
        ToolTip = "拖入文字翻譯 · 左鍵輸入 · 右鍵設定";
        ContextMenu = Menu();
        MouseEnter += (_, _) => { over = true; Wake(); Paint(); };
        MouseLeave += (_, _) => { over = false; Wake(); Paint(); };
        SetupActions();
        MouseLeftButtonDown += (_, e) => { Press(e);start = Forms.Cursor.Position; origin = Native.Bounds(this).Location; pressed = true; moving = false; CaptureMouse(); };
        MouseMove += (_, _) =>
        {
            if (!pressed || o.Locked) return; var p = Forms.Cursor.Position;
            int x = p.X - start.X, y = p.Y - start.Y; if (!moving && Math.Abs(x) + Math.Abs(y) < 5) return;
            moving=true;Paint();var b = Native.Bounds(this);
            Native.Move(this, Native.Fit(Native.Work(p), origin.X + x, origin.Y + y, b.Width, b.Height, o.Snap));
            if(CardVisible)Card.OnPetMove(this);
        };
        MouseLeftButtonUp += (_, _) =>
        {
            if (!pressed) return; pressed = false; ReleaseMouseCapture();
            if(moving){moving=false;Remember();if(CardVisible)Card.OnPetMove(this);}
            else{bounce=Environment.TickCount64+(long)(310/o.Speed); ClickAction();Dispatcher.InvokeAsync(async()=>{await Task.Delay((int)(320/o.Speed));Paint();});}
            Wake();Paint();
        };
        LostMouseCapture+=(_,_)=>{if(pressed){pressed=moving=false;Paint();}};
        PreviewDragEnter += Drag;
        PreviewDragOver += Drag;
        PreviewDragLeave += (_, _) => Feedback(false);
        PreviewDrop += (_, e) =>
        {
            Feedback(false);
            e.Handled=true;
            bool ok=e.AllowedEffects.HasFlag(DragDropEffects.Copy)&&Accept(e.Data);
            e.Effects=ok?DragDropEffects.Copy:DragDropEffects.None;
            if(!ok)Dispatcher.InvokeAsync(()=>Problem("無法讀取拖入內容，請改用反白文字或貼上。"));
        };
        var btn = Ui.Btn("翻譯", () => { popup!.Hide(); Submit(picked); picked = ""; }, "text", true);
        popup = new Window { AllowsTransparency = true, Background = Brushes.Transparent, ShowActivated = false, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, SizeToContent = SizeToContent.WidthAndHeight, Content = btn };
        clicks.Tick += Detect;
        monitor.Tick += (_, _) =>
        {
            if(o.RotateMinutes>0&&IsVisible&&!pressed&&!near&&Preferences?.IsVisible!=true&&VM.State==Mood.Idle&&Environment.TickCount64-rotated>=60000*o.RotateMinutes){
                o.Randomize();VM.Apply();rotated=Environment.TickCount64;
            }
            if (firstLaunch && Environment.TickCount64 - activity > 2800) firstLaunch = false;
            if(selecting!=null)return;
            bool full = !firstLaunch && o.Fullscreen && Native.Fullscreen();
            if (full != autoHidden) { autoHidden = full; if (full) { Hide(); card?.Hide(); popup.Hide(); } else if (!hidden) Show(); }
            if(IsVisible){
                var box=Native.Bounds(this);
                box.Inflate(5,5);
                nearby=box.Contains(Forms.Cursor.Position);
                Paint();
            }Edge();
            if (IsVisible && o.Idle && !nearby && !over && !near && VM.State == Mood.Idle && Environment.TickCount64 - activity > 6500) Opacity = Math.Max(.10, o.Alpha * .004);
        };
        VM.Render += Paint; VM.SettingsChanged += Apply;
        SourceInitialized += (_, _) =>
        {
            var handle = Native.Handle(this);
            HwndSource.FromHwnd(handle).AddHook(Hook);
            BindAll();
        };
        Loaded += (_, _) =>
        {
            if (!IsVisible) return;
            RestoreLocation(); Wake();
            if (!test) { monitor.Start(); if(Enumerable.Range(0,6).Any(i=>o.EnabledKeys[i]&&registered[i]==0))Balloon("部分快捷鍵無法註冊，請至快捷鍵中心檢查。"); }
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
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized&&o.ToTray)Minimize();};
        Apply();
        Closing += (_, e) => { if (!App.Exiting) { e.Cancel = true; if (o.ToTray) Minimize(); else Dispatcher.InvokeAsync(Exit); } };
    }
    public void Reveal() { hidden = false; WindowState=WindowState.Normal; Show();tray.Visible=o.Resident; RestoreLocation(); Wake(); }
    public void Minimize() { Unpeek();hidden = true;tray.Visible=true; Hide(); card?.Hide(); }
    void Balloon(string msg) => tray.ShowBalloonTip(3000, "漂浮翻譯", msg, Forms.ToolTipIcon.Info);
    public void Finish()
    {
        CancelOcr();single.Stop();Feedback(false);monitor.Stop(); clicks.Stop(); tray.Visible = false; tray.ContextMenuStrip?.Dispose();tray.Icon?.Dispose();tray.Dispose();UnbindAll(); VM.Dispose();
    }
    public void Exit() { App.Exiting = true; Remember(); Finish(); Application.Current.Shutdown(); }
    void Remember()
    {
        Unpeek();if (IsVisible&&WindowState==WindowState.Normal) { var b = Native.Bounds(this); o.X = b.Left; o.Y = b.Top; o.Positions[layoutId]=[b.Left,b.Top]; }
        try { o.Save(); } catch { Balloon("設定儲存失敗。"); }
    }
    void RestoreLocation()
    {
        var b = Native.Bounds(this); var area = Forms.Screen.PrimaryScreen!.WorkingArea;
        Unpeek();layoutId=LayoutId();
        int x = o.X ?? area.Right - b.Width - 36, y = o.Y ?? area.Top + area.Height / 2;
        if(o.Positions.TryGetValue(layoutId,out var pos)&&pos.Length==2){x=pos[0];y=pos[1];}
        Native.Move(this, Native.Fit(Native.Work(new(x + b.Width / 2, y + b.Height / 2)), x, y, b.Width, b.Height));
    }
    public bool Rebind(string key)=>SetShortcut(0,key,true,out _);
    nint Hook(nint h, int msg, nint w, nint l, ref bool handled)
    {
        if(msg==0x312){handled=true;DispatchKey((int)w);}
        if (msg == 0x7e) Dispatcher.InvokeAsync(RestoreLocation);
        return 0;
    }
    async void Hotkey(int slot)
    {
        if (reading) return; reading = true; var h = Native.GetForegroundWindow();
        string s = await (TestSelection?.Invoke() ?? Native.ReadSelected(h, true)); reading = false;
        if (!string.IsNullOrWhiteSpace(s)){
            if(slot==5){await VM.Voice.Say(s,Languages.Guess(s));if(!VM.Voice.Active&&VM.Notice!="")Balloon(VM.Notice);return;}
            if(hidden)Reveal();
            Submit(s,slot is 2 or 3?o.Targets[slot-2]:null);
        }
        else { VM.Notice = "讀不到反白文字，請改用拖曳或貼上。"; VM.SetMood(Mood.Error); Card.Open(this, true); }
    }
    async void Detect(object? sender, EventArgs e)
    {
        if(selecting!=null)return;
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
        bool ok = false;
        try { ok = e.AllowedEffects.HasFlag(DragDropEffects.Copy) && TextFormats.Any(f => e.Data.GetDataPresent(f, false)); }
        catch (System.Runtime.InteropServices.COMException) { }
        Feedback(true,ok);
        e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true;
    }
    static readonly string[] TextFormats = [DataFormats.UnicodeText, DataFormats.StringFormat, "text/plain;charset=utf-8", "text/plain", DataFormats.Text, DataFormats.Html, "text/html"];
    internal static string? ReadDrop(IDataObject obj)
    {
        foreach (var format in TextFormats)
        {
            try
            {
                if (!obj.GetDataPresent(format, false)) continue;
                var value = obj.GetData(format, false);
                var text = value switch
                {
                    string str => str,
                    MemoryStream ms => Encoding.UTF8.GetString(ms.ToArray()),
                    byte[] bytes => Encoding.UTF8.GetString(bytes),
                    _ => null
                };
                if (string.IsNullOrWhiteSpace(text)) continue;
                text = text.TrimEnd('\0');
                if (format == DataFormats.Html || format=="text/html")
                {
                    const string start = "<!--StartFragment-->";
                    int i = text.IndexOf(start, StringComparison.OrdinalIgnoreCase);
                    string fragment=text;
                    if(i>=0){
                        i+=start.Length;
                        int j=text.IndexOf("<!--EndFragment-->",i,StringComparison.OrdinalIgnoreCase);
                        if(j<=i)continue;
                        fragment=text[i..j];
                    }else if(text.StartsWith("Version:",StringComparison.OrdinalIgnoreCase)){
                        var offsets=System.Text.RegularExpressions.Regex.Match(text,@"StartFragment:\s*(\d+)\s+EndFragment:\s*(\d+)");
                        var data=Encoding.UTF8.GetBytes(text);
                        if(!int.TryParse(offsets.Groups[1].Value,out int first)||!int.TryParse(offsets.Groups[2].Value,out int end)||first<0||end<=first||end>data.Length)continue;
                        fragment=Encoding.UTF8.GetString(data,first,end-first);
                    }
                    var visible = System.Text.RegularExpressions.Regex.Replace(fragment, @"<[^>]*>", " ",
                        System.Text.RegularExpressions.RegexOptions.NonBacktracking);
                    text = System.Net.WebUtility.HtmlDecode(visible).Trim();
                }
                if (!string.IsNullOrWhiteSpace(text)) return text;
            }
            catch (Exception ex) when (ex is COMException or IOException or ArgumentException or InvalidOperationException or NotSupportedException) { }
        }
        return null;
    }
    public bool Accept(IDataObject obj)
    {
        // Copy the payload before returning to OLE, then show the card after the drag loop.
        var text = ReadDrop(obj);
        if (text == null) return false;
        Dispatcher.InvokeAsync(() => Submit(text), System.Windows.Threading.DispatcherPriority.Normal);
        return true;
    }
    public void Submit(string s,string? target=null)
    {
        CancelOcr();VM.From = o.From; VM.To = target??o.To; VM.Input = s; Wake(); _ = VM.Translate(); Card.Open(this, false);
    }
    void Wake() { Unpeek();activity = Environment.TickCount64; Opacity = o.Alpha / 100; }
    Mood last = (Mood)(-1);
    void Paint()
    {
        var state=near?Mood.Drop:moving?Mood.Moving:Environment.TickCount64<bounce?Mood.Click:VM.State!=Mood.Idle?VM.State:(over||nearby)?Mood.Hover:o.SleepSeconds>0&&Environment.TickCount64-activity>=1000*o.SleepSeconds?Mood.Sleep:Mood.Idle;
        if (last == state) return; last = state;if(state!=Mood.Sleep)Wake();Art.Set(o, state, o.Size);
    }
    void Apply()
    {
        o.TrackSkin();
        ToolTip=(o.Skin.Character==""?o.Skin.Name:o.Skin.Character)+"  ·  拖入文字翻譯，右鍵設定";
        if(tray.Icon!=null)tray.Visible=o.Resident||hidden;
        ShowInTaskbar=o.Taskbar;Ui.Theme(o); Topmost = o.Topmost; Width = Height = Math.Ceiling(o.Size * 1.35);
        last = (Mood)(-1); Paint();
        if (o.Popup) clicks.Start(); else { clicks.Stop(); popup.Hide(); picked = ""; }
        if (IsVisible) Dispatcher.InvokeAsync(() => { RestoreLocation(); if (CardVisible) Card.RequestLayout(); });
    }
    ContextMenu Menu()
    {
        var m = new ContextMenu();
        void Item(string text, Action a) { var item = new MenuItem { Header = text }; item.Click += (_, _) => a(); m.Items.Add(item); }
        m.Opened += (_, _) =>
        {
            m.Items.Clear(); Item("開啟翻譯", () => Card.Open(this, true)); Item("設定與造型", () => Settings(1)); Item("歷史與收藏", () => Settings(4));Item("框選翻譯",StartOcr);
            m.Items.Add(new Separator());QuickSkins(m);m.Items.Add(new Separator());
            Item(o.Locked ? "解除位置鎖定" : "鎖定位置", () => { o.Locked = !o.Locked; VM.Apply(); });
            Item(o.Topmost ? "取消置頂" : "永遠置頂", () => { o.Topmost = !o.Topmost; VM.Apply(); });
            if (o.ToTray) Item("隱藏至系統匣", Minimize);
            m.Items.Add(new Separator()); Item("結束漂浮翻譯", Exit);
        };
        m.Closed+=(_,_)=>Dispatcher.InvokeAsync(()=>{if(!m.IsOpen){m.Items.Clear();m.Items.Add(new MenuItem{Header="設定"});}});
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
