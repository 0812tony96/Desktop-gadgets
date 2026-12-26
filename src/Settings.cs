using Microsoft.Win32;
using System.Text.Json;
using static FloatTranslate.Ui;
namespace FloatTranslate;

partial class SettingsWindow : Window
{
    readonly FloatWindow host;
    readonly TranslatorViewModel vm;
    readonly Options o;
    readonly StackPanel page = new(), nav = new();
    readonly TextBlock title = Label("", 24, "Ink", true), status = Label("變更會自動儲存", 12, "Muted");
    readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly string[] labels = ["一般設定", "個人化造型中心", "翻譯設定", "語音設定", "歷史紀錄","系統與資料"];
    readonly string[] icons = ["gear", "image", "text", "sound", "clock","folder"];
    readonly Mascot preview = new();
    readonly Border showcase = new() { Height = 148, CornerRadius = new(12), Margin = new(0, 0, 0, 12) };
    int section, slot;
    bool importing;
    public SettingsWindow(FloatWindow window)
    {
        host = window; vm = host.VM; o = vm.O; BaseWindow(this, "FloatTranslate  ·  設定");
        Width = Math.Min(1160,SystemParameters.WorkArea.Width-20); Height = Math.Min(800, SystemParameters.WorkArea.Height - 34); MinWidth = 980; MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var logo = new Image { Source = Artwork.Theme(7).Images[0], Width = 37, Height = 37, Margin = new(0, 0, 8, 0) };
        var brand = Row(logo, Stack(Label("漂浮翻譯", 16, "Ink", true), Label("FloatTranslate", 11, "Muted"))); brand.Margin = new(8, 8, 0, 26);
        var side = new Border { Width = 178, Padding = new(13, 20, 13, 14), Child = Stack(brand, nav) }.Res(Border.BackgroundProperty, "Panel");
        var top = Line(title, status); top.Margin = new(24, 22, 26, 14);
        page.Margin = new(24, 0, 24, 24); scroll.Content = page;
        DockPanel.SetDock(top, Dock.Top); DockPanel.SetDock(side, Dock.Left);
        DockPanel.SetDock(rail,Dock.Right);
        Content = new DockPanel { Children = { side,rail, new DockPanel { Children = { top, scroll } } } };
        SetupPreview();
        AllowDrop = true;
        PreviewDragOver += (_, e) => {if(e.Data.GetDataPresent("FloatSkin"))return; e.Effects = section == 1 && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        PreviewDrop += (_, e) => {if(e.Data.GetDataPresent("FloatSkin"))return; e.Handled = true; if (section == 1 && e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0) Import(files[0]); };
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized && o.ToTray) Hide(); };
        Closed += (_, _) => { if (!host.Card.IsVisible) vm.Voice.Stop(); vm.Voice.Changed -= Feedback;vm.Saved-=Saved; };
        vm.Voice.Changed += Feedback;vm.Saved+=Saved;
    }
    void Saved(bool ok){if(section!=4)status.Text=ok?"已自動儲存":"無法儲存設定";}
    void Feedback(string msg) { if (section == 3) status.Text = msg != "" ? "請檢查語音包與音訊裝置" : vm.Voice.Active ? "播放中" : "變更會自動儲存"; }
    public void Navigate(int n, bool retain = false)
    {
        var y = scroll.VerticalOffset;section=n;rail.ShowIf(n==1);
        if(!retain&&o.Motion)page.BeginAnimation(OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.25,1,TimeSpan.FromMilliseconds(180))); title.Text = labels[n]; nav.Children.Clear(); page.Children.Clear();
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            var b = Btn(labels[i], () => Navigate(index), icons[i]); b.Margin = new(0, 2, 0, 2); b.Padding = new(14, 12, 12, 12); b.HorizontalContentAlignment = HorizontalAlignment.Left;
            if (n != i) b.Background = Brushes.Transparent;
            else b.Content = Row(Glyph(icons[i], "Accent"), Label("  " + labels[i], 14, "Accent", true));
            nav.Children.Add(b);
        }
        status.Text = "變更會自動儲存";
        switch (n) { case 0: General(); break; case 1: Appearance(); break; case 2: TranslationPage(); break; case 3: Speech(); break; case 4: History(); break;case 5:SystemPage();break; }
        scroll.ScrollToVerticalOffset(retain ? y : 0);
    }
    void Save()
    {
        vm.Apply(); status.Text = "儲存中…";
        if (section == 1){Track();Preview();}
    }
    void Group(string name, params FrameworkElement[] elements)
    {
        var s = Stack(Label(name, 15, "Ink", true));
        foreach (var e in elements) { e.Margin = new(0, 11, 0, 0); s.Children.Add(e); }
        var b = Ui.Panel(s, 16); b.Margin = new(0, 0, 0, 12); page.Children.Add(b);
    }
    static TextBlock Help(string s) => Label(s, 12, "Muted");
    CheckBox Toggle(string name, bool value, Action<bool> change)
    {
        var check = new CheckBox { IsChecked = value, Content = Label(name), VerticalContentAlignment = VerticalAlignment.Center };
        check.Click += (_, _) => { change(check.IsChecked == true); Save(); }; return check;
    }
    DockPanel Scale(string text, double v, double min, double max, double tick, Action<double> action, string suffix = "")
    {
        var value = Label(v.ToString("0.##") + suffix, 13, "Accent", true); value.Width = 68; value.TextAlignment = TextAlignment.Right;
        var slider = new Slider { Minimum = min, Maximum = max, TickFrequency = tick, IsSnapToTickEnabled = true, Value = v, VerticalAlignment = VerticalAlignment.Center };
        slider.ValueChanged += (_, _) => { double x = Math.Round(slider.Value, 3); value.Text = x.ToString("0.##") + suffix; action(x); Save(); };
        var label = Label(text, 13); label.Width = 125;
        var d = new DockPanel(); DockPanel.SetDock(value, Dock.Right); d.Children.Add(value); d.Children.Add(label); d.Children.Add(slider); return d;
    }
    DockPanel Choose(string name, string[] items, int selected, Action<int> change)
    {
        var box = new ComboBox { ItemsSource = items, SelectedIndex = selected, Width = 228, Padding = new(8, 6, 6, 6), Foreground = Brushes.Black, FontSize = 13 };
        box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0) { change(box.SelectedIndex); Save(); } };
        return Line(Label(name), box);
    }
    DockPanel LanguageChoice(bool from)
    {
        var keys = Languages.All.Keys.Skip(from ? 0 : 1).ToArray();
        return Choose(from ? "原文語言" : "目標語言", keys.Select(Languages.Label).ToArray(), Array.IndexOf(keys, from ? o.From : o.To), i =>
        {
            if (from) o.From = vm.From = keys[i]; else o.To = vm.To = keys[i]; vm.Invalidate();
        });
    }
    void General()
    {
        var hot = Box(o.Hotkey); hot.IsReadOnly = true; hot.Width = 195;
        var info = Help(host.Bound ? "點選欄位，再按下新的組合鍵。" : "快捷鍵已被占用，請改用其他組合。");
        hot.PreviewKeyDown += (_, e) =>
        {
            e.Handled = true; var k = e.Key == Key.System ? e.SystemKey : e.Key;
            if (k is Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LWin or Key.RWin) return;
            try
            {
                var key = new KeyGestureConverter().ConvertToInvariantString(new KeyGesture(k, Keyboard.Modifiers))!;
                info.Text = host.Rebind(key) ? "快捷鍵已更新。" : "快捷鍵無效或已被使用。"; hot.Text = o.Hotkey;
            }
            catch { info.Text = "請使用 Ctrl、Alt 或 Windows 鍵搭配其他按鍵。"; }
        };
        Group("啟動翻譯", Line(Label("全域快捷鍵"), hot), info, Toggle("反白後在滑鼠旁顯示翻譯按鈕", o.Popup, x => o.Popup = x),
              Help("浮動按鈕使用 Windows 協助工具讀取選取範圍，點擊才送出。快捷鍵必要時會模擬 Ctrl+C，並在剪貼簿未被更動時還原。"));
        Group("桌面行為", Toggle("永遠置頂", o.Topmost, x => o.Topmost = x), Toggle("鎖定圖示位置", o.Locked, x => o.Locked = x), Toggle("靠近螢幕邊緣時吸附", o.Snap, x => o.Snap = x),
              Toggle("閒置時降低透明度", o.Idle, x => o.Idle = x), Toggle("全螢幕程式執行時隱藏", o.Fullscreen, x => o.Fullscreen = x), Toggle("最小化至系統匣", o.ToTray, x => o.ToTray = x));
        Group("語言", Help("介面使用繁體中文（台灣）。"), LanguageChoice(true), LanguageChoice(false));
    }
    void CardOptions(){
        var fonts=Fonts.SystemFontFamilies.Select(f=>f.Source).OrderBy(x=>x).ToArray();
        Group("顯示方式",Choose("卡片模式",["極簡模式","標準模式","學習模式"],o.Mode,x=>o.Mode=x),
            Toggle("角色對話泡泡",o.Bubble,x=>o.Bubble=x),Toggle("毛玻璃背景",o.Glass,x=>o.Glass=x),
            Choose("字型",fonts,Array.IndexOf(fonts,o.FontName),i=>o.FontName=fonts[i]),
            Scale("圓角",o.Radius,0,36,1,x=>o.Radius=x," px"),
            Scale("背景不透明度",o.CardOpacity,10,100,1,x=>o.CardOpacity=x,"%"),
            Toggle("使用自訂顏色",o.CustomColors,x=>o.CustomColors=x),
            TextField("背景色碼",o.Background,x=>o.Background=x,true),TextField("文字色碼",o.TextColor,x=>o.TextColor=x,true),
            Scale("顯示時間",o.Seconds,0,120,1,x=>o.Seconds=x," 秒"),
            Btn("預覽翻譯卡片",()=>host.Card.Open(host,false),"text"));
        Group("翻譯卡片", Choose("顯示模式", ["跟隨系統", "淺色", "深色"], o.Theme, i => o.Theme = i), Choose("主題色", ["鳶尾紫", "潮汐綠", "莓果紅", "湖水藍"], o.Accent, i => o.Accent = i),
              Scale("文字大小", o.Font, 12, 28, 1, x => o.Font = x, " px"), Scale("卡片寬度", o.Width, 350, 680, 2, x => o.Width = x, " px"), Toggle("釘選卡片", o.Pin, x => o.Pin = x));
    }
    void SelectFile(bool add)
    {
        var d = new OpenFileDialog { Filter = "圖片|*.png;*.jpg;*.jpeg;*.gif;*.webp;*.svg" };
        if (d.ShowDialog(this) == true) Import(d.FileName, add);
    }
    bool CommitFiles(Action edit){
        var index=o.Selected;
        var old=o.Custom.ToList();
        var refs=old.Select(x=>new Dictionary<int,string>(x.Files)).ToArray();
        try{
            edit();
            if(!vm.Flush())throw new IOException();
        }catch{
            o.Custom=old;o.Selected=index;
            for(int i=0;i<old.Count;i++)old[i].Files=refs[i];
            status.Text="儲存失敗，原造型已保留";return false;
        }
        foreach(string f in refs.SelectMany(x=>x.Values).Distinct())Artwork.Release(o,f);
        ResetTrack();Save();Navigate(1,true);return true;
    }
    async void Import(string path, bool add = false)
    {
        if(path.EndsWith(".ftskin",StringComparison.OrdinalIgnoreCase)){OpenPack(path);return;}
        if (importing) return;
        importing = true; IsEnabled = false;
        try
        {
            var name = await Task.Run(() => Artwork.Import(path));
            if(!CommitFiles(()=>{
                if(add||o.Selected<16){o.Custom.Add(new(){Name=Path.GetFileNameWithoutExtension(path)});o.Selected=15+o.Custom.Count;slot=0;}
                o.Skin.Files[slot]=name;
            }))Artwork.Release(o,name);
        }
        catch { MessageBox.Show(this, "無法匯入。請確認檔案格式與大小，SVG 僅允許安全的向量圖形。", "圖片匯入"); }
        finally { IsEnabled = true; importing = false; }
    }
    void Delete(Skin s)
    {
        if (MessageBox.Show(this, "確定刪除這組造型及本機副本？", "刪除造型", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        CommitFiles(()=>{o.Custom.Remove(s);o.Selected=0;slot=0;});
    }
    void TranslationPage()
    {
        Group("翻譯服務", Choose("服務提供者", ["Google 網頁翻譯（免金鑰，非官方）", "Azure Translator（需金鑰，可能付費）"], o.Engine, i => {vm.Invalidate();o.Engine = i;o.AllowFallback=false;Navigate(2);}),
            Help("只會在你主動翻譯時，將原文傳給所選服務。Google 使用非官方端點，可能限流或中斷。請勿傳送機敏文字。Azure 依訂閱方案計費。"));
        Group("連線與隱私",Scale("每次逾時",o.TimeoutSeconds,3,40,1,x=>o.TimeoutSeconds=(int)x," 秒"),
            Toggle("在記憶體快取相同翻譯 10 分鐘",o.UseCache,x=>{o.UseCache=x;Translation.Clear();}),
            Choose("備用服務",["停用","Google 網頁翻譯","Azure Translator"],o.Fallback,i=>{vm.Invalidate();o.Fallback=i;o.AllowFallback=false;Navigate(2);}),
            Toggle("同意失敗後將文字傳給選定的備用服務",o.AllowFallback,x=>{vm.Invalidate();o.AllowFallback=x;}),
            Help("暫時性錯誤最多重試兩次。備用服務須與主要服務不同，Azure 可能收費。更換服務後需重新同意。"));
        var pw = new PasswordBox { Padding = new(6), Width = 270 }; var region = Box(o.Region); region.Width = 270;
        try { pw.Password = o.Secret(); } catch { status.Text = "請重新輸入金鑰"; }
        pw.PasswordChanged += (_, _) => { o.Encrypt(pw.Password.Trim()); Save(); };
        region.TextChanged += (_, _) => { o.Region = region.Text.Trim(); Save(); };
        Group("Azure Translator", Line(Label("API 金鑰"), pw), Line(Label("資源區域"), region), Help("例如 eastasia。全域資源可留空。金鑰使用 Windows DPAPI 加密，僅限目前帳戶。"));
        Group("語言與卡片", LanguageChoice(true), LanguageChoice(false), Scale("顯示時間", o.Seconds, 0, 120, 1, x => o.Seconds = x, " 秒"), Help("0 秒代表不定時收合。釘選時保持顯示。"));
    }
    string locale="zh-TW";
    void Speech(){
        var keys=new[]{"zh-TW","en-US","en-GB"}.Concat(Languages.All.Keys.Skip(3)).ToArray();
        string LanguageName(string k)=>k=="en-US"?"美式英文":k=="en-GB"?"英式英文":Languages.Label(k);
        var voices=OfflineVoice.Voices.Where(v=>locale.Contains('-')?v.Language==locale:v.Language.StartsWith(locale+"-")).ToArray();
        var v=o.Profile(locale);
        var options=new[]{"自動選擇"}.Concat(voices.Select(OfflineVoice.Caption)).ToArray();
        var sample=Box(locale switch{"zh-TW"=>"今天想翻譯什麼呢？","zh-CN"=>"你好","ja"=>"こんにちは","ko"=>"안녕하세요","fr"=>"Bonjour","de"=>"Guten Tag","es"=>"Hola","it"=>"Ciao","pt"=>"Bom dia","ru"=>"Привет","th"=>"สวัสดี","vi"=>"Xin chào","id"=>"Halo","ar"=>"مرحبا","hi"=>"नमस्ते","nl"=>"Hallo",_=>"How are you today?"});
        Group("Windows 離線語音",Choose("編輯語言",keys.Select(LanguageName).ToArray(),Array.IndexOf(keys,locale),i=>{locale=keys[i];Navigate(3,true);}),
            Choose("偏好聲音",options,Array.FindIndex(voices,x=>x.Id==v.Voice)+1,i=>v.Voice=i==0?"":voices[i-1].Id),
            Help(voices.Length>0?"設定會按語言分別記住，語音完全在本機合成。":"尚未安裝此語音。請到 Windows 設定 → 時間與語言 → 語音 → 新增語音，安裝後重啟。"),
            Scale("速度",v.Rate,.5,2,.05,x=>v.Rate=x,"×"),Scale("音量",v.Volume,0,100,1,x=>v.Volume=x,"%"),sample,
            Wrap(Btn("試聽",()=>_=vm.Voice.Say(sample.Text,locale),"play",true),Btn("暫停／繼續",vm.Voice.Pause,"pause"),Btn("停止",vm.Voice.Stop,"stop")));
        Group("播放順序",Choose("英文口音",["美式英文","英式英文"],o.British?1:0,i=>o.British=i==1),
            Choose("翻譯後朗讀",["關閉","只朗讀原文","只朗讀譯文","原文 → 譯文","原文 → 譯文 → 原文"],o.AutoRead,i=>o.AutoRead=i),
            Scale("播放次數",o.Cycles,1,10,1,x=>o.Cycles=(int)x," 次"),Toggle("無限循環（優先於指定次數）",o.Repeat,x=>o.Repeat=x),
            Scale("每輪間隔",o.Interval,0,10,.5,x=>o.Interval=x," 秒"),Help("卡片中的三角形按鈕可慢速朗讀反白單字。喇叭按鈕會逐句播放並標示當前句子。"));
    }
    void History()
    {
        var query = Box(); var stars = new CheckBox { Content = Label("只看收藏"), VerticalContentAlignment = VerticalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new(12, 0, 0, 0) };
        var list = Stack(); int take = 40;
        void Refresh()
        {
            list.Children.Clear(); var rows = vm.Archive.Find(query.Text, stars.IsChecked == true);
            status.Text = rows.Count + " 筆結果";
            if (rows.Count == 0) list.Children.Add(Help("目前沒有符合的紀錄。"));
            foreach (var e in rows.Take(take))
            {
                var star = Btn("", () => { vm.Archive.Mark(e.Id, !e.Star); if (vm.Row == e.Id) { vm.Star = !e.Star; vm.Refresh(); } Refresh(); }, "star", false, "切換收藏");
                star.Content = Glyph("star", e.Star ? "Accent" : "Muted", e.Star);
                var header = Line(Help(e.Time + "    " + Languages.Label(e.From) + "  →  " + Languages.Label(e.To)), Row(star, Btn("開啟", () => { vm.Restore(e); host.Card.Open(host, false); })));
                var card = Ui.Panel(Stack(header, Label(e.Input, 13, "Muted"), Label(e.Output, 15, "Ink", true))); card.Margin = new(0, 0, 0, 9); list.Children.Add(card);
            }
            if (rows.Count > take) list.Children.Add(Btn("載入更多", () => { take += 40; Refresh(); }));
        }
        void Export()
        {
            var d = new SaveFileDialog { InitialDirectory = Paths.FileAt("data"), FileName = "翻譯紀錄.json", Filter = "JSON|*.json" };
            if (d.ShowDialog(this) != true) return;
            try { File.WriteAllText(d.FileName, JsonSerializer.Serialize(vm.Archive.Find(query.Text, stars.IsChecked == true), new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })); status.Text = "已匯出"; }
            catch { MessageBox.Show(this, "無法寫入指定檔案。"); }
        }
        void Clear(bool all)
        {
            if (MessageBox.Show(this, all ? "確定清除全部紀錄與收藏？" : "確定清除所有未收藏紀錄？", "清除紀錄", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            vm.Archive.Clear(all); if (all || !vm.Star) { vm.Row = 0; vm.Star = false; }
            vm.Apply(); Refresh();
        }
        query.TextChanged += (_, _) => Refresh(); stars.Click += (_, _) => Refresh();
        Group("搜尋原文或譯文", Line(query, stars), Toggle("將翻譯紀錄儲存在本機（關閉後仍可手動收藏）", o.History, x => o.History = x),
          Row(Btn("匯出結果", Export, "folder"), Btn("清除未收藏", () => Clear(false)), Btn("全部清除", () => Clear(true))));
        page.Children.Add(list); Refresh();
    }
}
