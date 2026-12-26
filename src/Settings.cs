using Microsoft.Win32;
using System.Text.Json;
using static FloatTranslate.Ui;
namespace FloatTranslate;

class SettingsWindow : Window
{
    readonly FloatWindow host;
    readonly TranslatorViewModel vm;
    readonly Options o;
    readonly StackPanel page = new(), nav = new();
    readonly TextBlock title = Label("", 24, "Ink", true), status = Label("變更會自動儲存", 12, "Muted");
    readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly string[] labels = ["一般設定", "外觀設定", "翻譯設定", "語音設定", "歷史紀錄"];
    readonly string[] icons = ["gear", "image", "text", "sound", "clock"];
    readonly Mascot preview = new();
    readonly Border showcase = new() { Height = 148, CornerRadius = new(12), Margin = new(0, 0, 0, 12) };
    int section, slot;
    bool importing;
    public SettingsWindow(FloatWindow window)
    {
        host = window; vm = host.VM; o = vm.O; BaseWindow(this, "FloatTranslate  ·  設定");
        Width = 830; Height = Math.Min(720, SystemParameters.WorkArea.Height - 34); MinWidth = 710; MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var logo = new Image { Source = Artwork.Theme(7).Images[0], Width = 37, Height = 37, Margin = new(0, 0, 8, 0) };
        var brand = Row(logo, Stack(Label("漂浮翻譯", 16, "Ink", true), Label("FloatTranslate", 11, "Muted"))); brand.Margin = new(8, 8, 0, 26);
        var side = new Border { Width = 182, Padding = new(13, 20, 13, 14), Child = Stack(brand, nav) }.Res(Border.BackgroundProperty, "Panel");
        var top = Line(title, status); top.Margin = new(24, 22, 26, 14);
        page.Margin = new(24, 0, 24, 24); scroll.Content = page;
        DockPanel.SetDock(top, Dock.Top); DockPanel.SetDock(side, Dock.Left);
        Content = new DockPanel { Children = { side, new DockPanel { Children = { top, scroll } } } };
        showcase.Child = preview; showcase.Res(Border.BackgroundProperty, "Tint");
        AllowDrop = true;
        PreviewDragOver += (_, e) => { e.Effects = section == 1 && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        PreviewDrop += (_, e) => { e.Handled = true; if (section == 1 && e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0) Import(files[0]); };
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized && o.ToTray) Hide(); };
        Closed += (_, _) => { if (!host.Card.IsVisible) vm.Voice.Stop(); vm.Voice.Changed -= Feedback; };
        vm.Voice.Changed += Feedback;
    }
    void Feedback(string msg) { if (section == 3) status.Text = msg != "" ? "請檢查語音包與音訊裝置" : vm.Voice.Active ? "播放中" : "變更會自動儲存"; }
    public void Navigate(int n, bool retain = false)
    {
        var y = scroll.VerticalOffset; section = n; title.Text = labels[n]; nav.Children.Clear(); page.Children.Clear();
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            var b = Btn(labels[i], () => Navigate(index), icons[i]); b.Margin = new(0, 2, 0, 2); b.Padding = new(14, 12, 12, 12); b.HorizontalContentAlignment = HorizontalAlignment.Left;
            if (n != i) b.Background = Brushes.Transparent;
            else b.Content = Row(Glyph(icons[i], "Accent"), Label("  " + labels[i], 14, "Accent", true));
            nav.Children.Add(b);
        }
        status.Text = "變更會自動儲存";
        switch (n) { case 0: General(); break; case 1: Appearance(); break; case 2: TranslationPage(); break; case 3: Speech(); break; case 4: History(); break; }
        scroll.ScrollToVerticalOffset(retain ? y : 0);
    }
    void Save()
    {
        vm.Apply(); status.Text = vm.Notice.StartsWith("無法儲存") ? vm.Notice : "已自動儲存";
        if (section == 1) Preview();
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
        var box = new ComboBox { ItemsSource = items, SelectedIndex = selected, Width = 282, Padding = new(8, 6, 6, 6), Foreground = Brushes.Black, FontSize = 13 };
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
              Help("浮動按鈕使用 Windows 協助工具讀取選取範圍，點擊才送出。快捷鍵必要時會模擬 Ctrl+C，並更新剪貼簿。"));
        Group("桌面行為", Toggle("永遠置頂", o.Topmost, x => o.Topmost = x), Toggle("鎖定圖示位置", o.Locked, x => o.Locked = x), Toggle("靠近螢幕邊緣時吸附", o.Snap, x => o.Snap = x),
              Toggle("閒置時降低透明度", o.Idle, x => o.Idle = x), Toggle("全螢幕程式執行時隱藏", o.Fullscreen, x => o.Fullscreen = x), Toggle("最小化至系統匣", o.ToTray, x => o.ToTray = x));
        Group("語言", Help("介面使用繁體中文（台灣）。"), LanguageChoice(true), LanguageChoice(false));
    }
    void Preview()
    {
        preview.Set(o, (Mood)slot, Math.Min(106, o.Size)); preview.Opacity = o.Alpha / 100;
        if (preview.Missing) status.Text = "找不到素材，暫用白貓";
    }
    void Appearance()
    {
        Preview(); page.Children.Add(showcase);
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
        for (int i = 0; i < 8; i++)
        {
            var index = i; var b = Btn("", () => { o.Selected = index; slot = 0; Save(); Navigate(1); });
            var pic = new Image { Source = Artwork.Theme(i).Images[0], Width = 53, Height = 53, Margin = new(0, 0, 0, 4) };
            var label = Label(Artwork.Names[i], 12, o.Selected == i ? "Accent" : "Ink", o.Selected == i); label.HorizontalAlignment = HorizontalAlignment.Center;
            b.Content = Stack(pic, label); b.Margin = new(2); if (o.Selected == i) b.Res(Control.BackgroundProperty, "Tint");
            grid.Children.Add(b);
        }
        Group("內建造型", grid, Line(Help("點選造型立即套用"), Btn("恢復預設", () => { o.Selected = 0; o.Basic = new(); slot = 0; Save(); Navigate(1); }, "reload")));
        var custom = new List<FrameworkElement>();
        if (o.Custom.Count > 0)
        {
            custom.Add(Choose("已儲存的造型", o.Custom.Select(s => s.Name).ToArray(), o.Selected - 8 < 0 ? -1 : o.Selected - 8, i => { o.Selected = 8 + i; slot = 0; Navigate(1, true); }));
        }
        custom.Add(Line(Help("支援 PNG、JPEG、GIF、WebP 與安全 SVG"), Btn("新增造型", () => SelectFile(true), "plus", true)));
        custom.Add(Help("也可將圖片拖入本頁。已選取自訂造型時，拖入會替換目前狀態。"));
        var skin = o.Skin;
        if (o.Selected >= 8)
        {
            var rename = Box(skin.Name);
            rename.TextChanged += (_, _) => { if (!string.IsNullOrWhiteSpace(rename.Text)) { skin.Name = rename.Text.Trim(); Save(); } };
            rename.LostKeyboardFocus += (_, _) => { if (custom[0] is DockPanel d && d.Children[0] is ComboBox c && c.ItemsSource is string[] arr) { var idx = o.Custom.IndexOf(skin); if (idx >= 0 && idx < arr.Length) { arr[idx] = skin.Name; c.Items.Refresh(); } } };
            custom.Add(Line(rename, Btn("刪除造型", () => Delete(skin))));
            custom.Add(Choose("預覽及編輯狀態", Artwork.States, slot, i => { slot = i; Navigate(1, true); }));
            var actions = Row(Btn("指定圖片", () => SelectFile(false), "image"));
            if (slot != 0 && skin.Files.ContainsKey(slot)) actions.Children.Add(Btn("改用待機圖", () => { Remove(skin.Files[slot]); skin.Files.Remove(slot); Save(); Navigate(1, true); }));
            custom.Add(Line(Help(skin.Files.ContainsKey(slot) ? "此狀態已指定圖片" : "沿用待機圖片與動畫"), actions));
        }
        Group("自訂圖片", custom.ToArray());
        if (o.Selected >= 8)
        {
            Group("裁切與位置", Help("拖動四邊滑桿裁切，預覽和桌面同步更新。所有狀態共用此造型的裁切。"),
                Scale("左側裁切", skin.Left, 0, .98, .01, x => skin.Left = Math.Min(x, .98 - skin.Right)), Scale("右側裁切", skin.Right, 0, .98, .01, x => skin.Right = Math.Min(x, .98 - skin.Left)),
                Scale("頂部裁切", skin.Top, 0, .98, .01, x => skin.Top = Math.Min(x, .98 - skin.Bottom)), Scale("底部裁切", skin.Bottom, 0, .98, .01, x => skin.Bottom = Math.Min(x, .98 - skin.Top)),
                Scale("縮放比例", skin.Zoom, .25, 4, .05, x => skin.Zoom = x, "×"), Scale("水平位置", skin.X, -1, 1, .01, x => skin.X = x), Scale("垂直位置", skin.Y, -1, 1, .01, x => skin.Y = x),
                Btn("重設裁切", () => { skin.Left = skin.Right = skin.Top = skin.Bottom = skin.X = skin.Y = 0; skin.Zoom = 1; Save(); Navigate(1, true); }));
        }
        var color = Box(skin.Outline); color.Width = 130; color.MaxLength = 7;
        color.TextChanged += (_, _) => { if (System.Text.RegularExpressions.Regex.IsMatch(color.Text, "^#[0-9a-fA-F]{6}$")) { skin.Outline = color.Text; Save(); } };
        Group("圖示與效果", Scale("圖示大小", o.Size, 32, 200, 1, x => o.Size = x, " px"), Scale("不透明度", o.Alpha, 10, 100, 1, x => o.Alpha = x, "%"),
             Choose("輪廓", ["原始輪廓", "圓形", "圓角方形"], skin.Shape, i => skin.Shape = i), Scale("外框粗細", skin.Thickness, 0, 8, .5, x => skin.Thickness = x, " px"),
             Line(Label("外框色碼（#RRGGBB）"), color), Toggle("柔和陰影", skin.Shadow, x => skin.Shadow = x), Toggle("發光效果", skin.Glow, x => skin.Glow = x), Toggle("動畫與 GIF 播放", o.Motion, x => o.Motion = x));
        Group("翻譯卡片", Choose("顯示模式", ["跟隨系統", "淺色", "深色"], o.Theme, i => o.Theme = i), Choose("主題色", ["鳶尾紫", "潮汐綠", "莓果紅", "湖水藍"], o.Accent, i => o.Accent = i),
              Scale("文字大小", o.Font, 12, 28, 1, x => o.Font = x, " px"), Scale("卡片寬度", o.Width, 350, 680, 2, x => o.Width = x, " px"), Toggle("釘選卡片", o.Pin, x => o.Pin = x));
    }
    void SelectFile(bool add)
    {
        var d = new OpenFileDialog { Filter = "圖片|*.png;*.jpg;*.jpeg;*.gif;*.webp;*.svg" };
        if (d.ShowDialog(this) == true) Import(d.FileName, add);
    }
    static void Remove(string name)
    {
        if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _)) try { File.Delete(Artwork.Local(name)); } catch { }
    }
    async void Import(string path, bool add = false)
    {
        if (importing) return;
        importing = true; IsEnabled = false;
        try
        {
            var name = await Task.Run(() => Artwork.Import(path));
            if (add || o.Selected < 8) { o.Custom.Add(new() { Name = Path.GetFileNameWithoutExtension(path) }); o.Selected = 7 + o.Custom.Count; slot = 0; }
            if (o.Skin.Files.TryGetValue(slot, out var prev)) Remove(prev);
            o.Skin.Files[slot] = name; Save(); Navigate(1);
        }
        catch { MessageBox.Show(this, "無法匯入。請確認檔案格式與大小，SVG 僅允許安全的向量圖形。", "圖片匯入"); }
        finally { IsEnabled = true; importing = false; }
    }
    void Delete(Skin s)
    {
        if (MessageBox.Show(this, "確定刪除這組造型及本機副本？", "刪除造型", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        foreach (string f in s.Files.Values) Remove(f); o.Custom.Remove(s); o.Selected = 0; slot = 0; Save(); Navigate(1);
    }
    void TranslationPage()
    {
        Group("翻譯服務", Choose("服務提供者", ["Google 網頁翻譯（免金鑰，非官方）", "Azure Translator（需金鑰，可能付費）"], o.Engine, i => o.Engine = i),
            Help("只會在你主動翻譯時，將原文傳給所選服務。Google 使用非官方端點，可能限流或中斷。請勿傳送機敏文字。Azure 依訂閱方案計費。"));
        var pw = new PasswordBox { Padding = new(6), Width = 270 }; var region = Box(o.Region); region.Width = 270;
        try { pw.Password = o.Secret(); } catch { status.Text = "請重新輸入金鑰"; }
        pw.PasswordChanged += (_, _) => { o.Encrypt(pw.Password.Trim()); Save(); };
        region.TextChanged += (_, _) => { o.Region = region.Text.Trim(); Save(); };
        Group("Azure Translator", Line(Label("API 金鑰"), pw), Line(Label("資源區域"), region), Help("例如 eastasia。全域資源可留空。金鑰使用 Windows DPAPI 加密，僅限目前帳戶。"));
        Group("語言與卡片", LanguageChoice(true), LanguageChoice(false), Scale("顯示時間", o.Seconds, 0, 120, 1, x => o.Seconds = x, " 秒"), Help("0 秒代表不定時收合。釘選時保持顯示。"));
    }
    void Speech()
    {
        var voices = OfflineVoice.Voices.ToArray();
        var names = new[] { "自動依語言選擇" }.Concat(voices.Select(OfflineVoice.Caption)).ToArray();
        Group("語音引擎", Choose("引擎", ["Windows 離線語音"], 0, _ => { }),
            Choose("偏好聲音", names, Array.FindIndex(voices, v => v.Id == o.Voice) + 1, i => o.Voice = i == 0 ? "" : voices[i - 1].Id),
            Help("偏好聲音只用於相同語言。其他語言自動配對已安裝的語音包。"),
            Scale("朗讀速度", o.Rate, .5, 2, .05, x => o.Rate = x, "×"), Scale("音量", o.Volume, 0, 100, 1, x => o.Volume = x, "%"),
            Toggle("重複播放", o.Repeat, x => o.Repeat = x), Choose("翻譯後朗讀", ["關閉", "朗讀原文", "朗讀譯文"], o.AutoRead, i => o.AutoRead = i));
        var sample = Box("今天想翻譯什麼呢？");
        var sampleLang = new[] { "zh-TW", "en", "ja", "ko", "fr", "de", "es" }; var index = 0;
        Group("語音試聽", Choose("試聽語言", sampleLang.Select(Languages.Label).ToArray(), 0, i => { index = i; sample.Text = new[] { "今天想翻譯什麼呢？", "How are you today?", "こんにちは", "안녕하세요", "Bonjour", "Guten Tag", "Hola" }[i]; }), sample,
            Row(Btn("試聽", () => { if (OfflineVoice.Choose(sampleLang[index], o.Voice) == null) MessageBox.Show("請至 Windows 設定 → 時間與語言 → 語音，安裝對應語音包。"); else _ = vm.Voice.Say(sample.Text, sampleLang[index]); }, "play", true), Btn("暫停／繼續", vm.Voice.Pause, "pause"), Btn("停止", vm.Voice.Stop, "stop")),
            Help("若清單缺少需要的語言或男女聲，請至 Windows 設定 → 時間與語言 → 語音 → 新增語音，安裝後重啟本程式。"));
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

