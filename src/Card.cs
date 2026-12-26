using System.Windows.Markup;
using System.Windows.Data;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Microsoft.Win32;
using Icon = System.Windows.Shapes.Path;
namespace FloatTranslate;

static class Ui
{
    public static SolidColorBrush Brush(string s) => new((Color)ColorConverter.ConvertFromString(s));
    public static SolidColorBrush Accent => Get("Accent");
    public static SolidColorBrush Get(string key) => (SolidColorBrush)Application.Current.Resources[key];
    public static string[] ColorsList = ["#5C52DB", "#087E83", "#BE426B", "#2B66C8"];
    public static bool Dark;
    public static void Theme(Options o)
    {
        Dark = o.Theme == 2 || o.Theme == 0 && (int?)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) == 0;
        var r = Application.Current.Resources;
        void Set(string key, string light, string dark) => r[key] = Brush(Dark ? dark : light);
        Set("Base", "#F6F7FC", "#1D1D29"); Set("Panel", "#FFFFFF", "#2B2B3B"); Set("Ink", "#202138", "#F4F4FF");
        Set("Muted", "#616780", "#B9BDD1"); Set("Line", "#E0E3EF", "#424257"); Set("Tint", "#115F55CC", "#226E74D8");
        Set("Glass", "#ECF8FAFF", "#EA20202F"); Set("Accent", ColorsList[o.Accent], new[] { "#B5ACFF", "#59D7D0", "#FFA0BA", "#8BBDFF" }[o.Accent]);
        Set("Solid", ColorsList[o.Accent], ColorsList[o.Accent]);
        if (r.Contains("pill")) return;
        r["pill"] = (ControlTemplate)XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
          <Border CornerRadius="8" Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}">
            <Grid><ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center"/></Grid>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter Property="Opacity" Value=".73"/><Setter Property="Effect"><Setter.Value><DropShadowEffect ShadowDepth="0" BlurRadius="6" Opacity=".22" Color="#826EFB"/></Setter.Value></Setter></Trigger>
            <Trigger Property="IsPressed" Value="True"><Setter Property="Opacity" Value=".52"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value=".42"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);
    }
    public static T Res<T>(this T c, DependencyProperty prop, string key) where T : FrameworkElement { c.SetResourceReference(prop, key); return c; }
    public static TextBlock Label(string s, double size = 14, string color = "Ink", bool bold = false) => new TextBlock { Text = s, FontSize = size, VerticalAlignment = VerticalAlignment.Center, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap }.Res(TextBlock.ForegroundProperty, color);
    public static StackPanel Stack(params UIElement[] elements) { var s = new StackPanel(); foreach (var e in elements) s.Children.Add(e); return s; }
    public static StackPanel Row(params UIElement[] elements) { var s = Stack(elements); s.Orientation = Orientation.Horizontal; return s; }
    public static DockPanel Line(UIElement left, UIElement right)
    {
        var d = new DockPanel(); DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); d.Children.Add(left); return d;
    }
    public static Border Panel(UIElement c, int p = 14) => new Border { Child = c, CornerRadius = new(12), Padding = new(p), BorderThickness = new(1) }.Res(Border.BackgroundProperty, "Panel").Res(Border.BorderBrushProperty, "Line");
    public static Dictionary<string, string> PathsMap = new()
    {
        ["pin"] = "M8 3H16M9 3V10L5 15H19L15 10V3M12 15V22",
        ["close"] = "M5 5L19 19M19 5L5 19",
        ["gear"] = "M9 3L10 1H14L15 4L18 5L21 5L23 9L20 12L22 16L19 20L15 19L13 23H10L8 19L4 19L2 16L4 12L1 9L4 5L7 5Z M16 12A4 4 0 1 1 8 12A4 4 0 1 1 16 12Z",
        ["copy"] = "M8 8H20V21H8ZM15 5V3H3V16H5",
        ["sound"] = "M3 9H7L12 5V19L7 15H3ZM16 8Q20 12 16 16M19 5Q25 12 19 19",
        ["swap"] = "M2 8H21L16 3M22 16H3L8 21",
        ["star"] = "M12 2L15 8L22 9L17 14L18 21L12 18L6 21L7 14L2 9L9 8Z",
        ["clock"] = "M4 6A10 10 0 1 1 2 13M2 2V8H8M12 6V12L16 14",
        ["reload"] = "M4 6A10 10 0 0 1 21 9M3 2V8H9M20 18A10 10 0 0 1 3 15M21 22V16H15",
        ["play"] = "M6 3L20 12L6 21Z",
        ["pause"] = "M8 4V20M16 4V20",
        ["stop"] = "M5 5H19V19H5Z",
        ["image"] = "M2 4H22V20H2ZM2 17L9 10L14 15L18 12L22 16M17 8A1 1 0 1 1 15 8A1 1 0 1 1 17 8Z",
        ["text"] = "M2 6H15M8 2V6M12 6Q10 15 3 18M5 10L11 16M12 22L17 10L22 22M14 18H20",
        ["plus"] = "M12 3V21M3 12H21",
        ["check"] = "M3 12L9 18L21 5",
        ["folder"] = "M2 6V4H10L12 7H22V20H2Z"
    };
    public static Viewbox Glyph(string name, string color = "Ink", bool fill = false)
    {
        var path = new Icon { Data = Geometry.Parse(PathsMap[name]), StrokeThickness = 1.85, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        if (color == "White") path.Stroke = Brushes.White; else path.Res(Icon.StrokeProperty, color);
        if (fill) path.Res(Icon.FillProperty, color);
        var canvas = new Canvas { Width = 24, Height = 24, Children = { path } };
        return new() { Width = 17, Height = 17, Child = canvas, VerticalAlignment = VerticalAlignment.Center };
    }
    public static Button Btn(string text, Action click, string icon = "", bool primary = false, string? tip = null)
    {
        var row = Row();
        if (icon != "") row.Children.Add(Glyph(icon, primary ? "White" : "Ink"));
        if (text != "") { var l = Label(text, 13); if (primary) l.Foreground = Brushes.White; if (icon != "") l.Margin = new(7, 0, 0, 0); row.Children.Add(l); }
        var b = new Button { Template = (ControlTemplate)Application.Current.Resources["pill"], Cursor = Cursors.Hand, Padding = new(text == "" ? 8 : 11, 8, text == "" ? 8 : 11, 8), Content = row, ToolTip = tip??text, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
        b.Res(Control.BackgroundProperty, primary ? "Solid" : "Tint");
        if (!primary && text == "") b.Background = Brushes.Transparent;
        System.Windows.Automation.AutomationProperties.SetName(b, tip ?? text);
        b.Click += (_, _) => click(); return b;
    }
    public static TextBox Box(string s = "", bool multi = false)
    {
        var b = new TextBox { Text = s, AcceptsReturn = multi, VerticalScrollBarVisibility = multi ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden, TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap, BorderThickness = new(multi ? 0 : 1), Background = Brushes.Transparent, Padding = new(5), VerticalContentAlignment = VerticalAlignment.Center, FontSize = 14 };
        b.Res(Control.ForegroundProperty, "Ink").Res(Control.BorderBrushProperty, "Line").Res(TextBox.CaretBrushProperty, "Accent"); return b;
    }
    public static void BaseWindow(Window w, string name)
    {
        w.Title = name; w.FontFamily = new FontFamily("Segoe UI, Microsoft JhengHei UI"); w.FontSize = 14;
        w.Res(Control.ForegroundProperty, "Ink").Res(Control.BackgroundProperty, "Base");
    }
    public static void ShowIf(this UIElement e, bool visible) => e.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
}

partial class Card : Window
{
    readonly TranslatorViewModel vm;
    readonly TextBox input = Ui.Box("", true), output = Ui.Box("", true);
    readonly TextBlock note = Ui.Label("", 13, "Muted");
    readonly Button from, to, pin, star, go, pause, loop;
    readonly StackPanel audio;
    readonly Border body;
    readonly Grid content = new();
    readonly DispatcherTimer timeout = new();
    bool closing;
    public Action<int> Settings = null!;
    public Card(TranslatorViewModel m)
    {
        vm = m; DataContext = m; Ui.BaseWindow(this, "漂浮翻譯");
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false;
        SizeToContent = SizeToContent.Height;
        pin = Ui.Btn("", () => { m.O.Pin = !m.O.Pin; m.Apply(); }, "pin", false, "釘選卡片");
        var heading = caption; heading.Margin = new(9, 0, 0, 0);
        var title = Ui.Line(Ui.Row(Ui.Glyph("text", "Accent"), heading), Ui.Row(pin, Ui.Btn("", () => Settings(0), "gear", false, "設定"), Ui.Btn("", Dismiss, "close", false, "關閉")));
        title.Margin = new(4, 0, 0, 10);
        title.MouseLeftButtonDown += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); };
        from = Lang(true); to = Lang(false);
        input.SetBinding(TextBox.TextProperty, new Binding("Input") { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        output.SetBinding(TextBox.TextProperty, new Binding("Output") { Mode = BindingMode.OneWay }); output.IsReadOnly = true; output.IsReadOnlyCaretVisible = true;
        input.VerticalContentAlignment = output.VerticalContentAlignment = VerticalAlignment.Top;
        input.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; _ = m.Translate(); } };
        var prompt = Ui.Label("輸入或貼上文字，按 Ctrl + Enter 翻譯", 14, "Muted"); prompt.Margin = new(6, 7, 0, 0); prompt.VerticalAlignment = VerticalAlignment.Top; prompt.IsHitTestVisible = false;
        input.TextChanged += (_, _) => prompt.ShowIf(input.Text.Length == 0);
        var editor = new Grid { Children = { input, prompt } };
        var swap = Ui.Btn("", m.Swap, "swap", false, "交換語言與文字");
        swap.HorizontalAlignment = HorizontalAlignment.Center; swap.Res(Control.BackgroundProperty, "Tint");
        var divider = new Border { Height = 1, Margin = new(4, 0, 4, 0) }.Res(Border.BackgroundProperty, "Line");
        var middle = new Grid { Margin = new(0, 3, 0, 3), Children = { divider, swap } };
        headingRow=title;mainFields.Children.Add(Head(true));mainFields.Children.Add(editor);mainFields.Children.Add(middle);
        resultHead=Head(false);
        InitStudy();
        input.SelectionChanged+=(_,_)=>{if(vm.O.Mode==2&&!vm.Voice.Active&&input.SelectionLength>0)wordBox.Text=Study.First(input.SelectedText);};
        mini=Ui.Btn("",()=>_=vm.Speak(false),"sound",false,"朗讀譯文");
        fields=Ui.Panel(Ui.Stack(mainFields,resultHead,Ui.Line(output,mini),lesson),12);
        output.MouseDoubleClick+=(_,_)=>{manual=true;Render();};
        star = Ui.Btn("收藏", m.Favorite, "star");
        go = Ui.Btn("翻譯", () => _ = m.Translate(), "reload", true);
        var footer = Ui.Line(Ui.Row(star, Ui.Btn("歷史", () => Settings(4), "clock")), go); bottom=footer;footer.Margin = new(0, 12, 0, 0);
        pause = Ui.Btn("", m.Voice.Pause, "pause", false, "暫停或繼續");
        loop = Ui.Btn("", () => { m.O.Repeat = !m.O.Repeat;if(!m.O.Repeat)m.O.Cycles=1; m.Apply(); }, "reload", false, "重複播放");
        audio = Ui.Row(Ui.Label("語音朗讀", 13, "Accent"), pause, Ui.Btn("", m.Voice.Stop, "stop", false, "停止"), loop);
        note.Margin = new(4, 8, 4, 0);
        body = new Border { CornerRadius = new(16), Padding = new(16), BorderThickness = new(1), Margin = new(13), Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 4, Opacity = .24, Color = Colors.Black }, Child = Ui.Stack(title, fields, audio, note, footer) };
        body.Res(Border.BackgroundProperty, "Glass").Res(Border.BorderBrushProperty, "Line");
        content.Children.Add(body);content.Children.Add(pointer); Content = content;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Dismiss(); };
        Deactivated += (_, _) => { if (!m.O.Pin && !m.Busy && !m.Voice.Active && !(from.ContextMenu?.IsOpen == true || to.ContextMenu?.IsOpen == true)) Dismiss(); };
        TextBox? highlighted=null;
        m.Voice.Highlight+=u=>{
            if(highlighted!=null){highlighted.Select(0,0);highlighted=null;}
            if(u?.Original==null)return;
            highlighted=u.Original.Value?input:output;
            highlighted.IsInactiveSelectionHighlightEnabled=true;
            highlighted.SelectionBrush=Ui.Brush("#998164FE");
            if(u.Start>=highlighted.Text.Length)return;
            highlighted.Select(u.Start,u.Text.Length);
            int line=highlighted.GetLineIndexFromCharacterIndex(u.Start);if(line>=0)highlighted.ScrollToLine(line);
        };
        m.Render += Render;
        m.Completed += () => { manual=false;Render();timeout.Stop(); if (m.O.Seconds > 0) { timeout.Interval = TimeSpan.FromSeconds(m.O.Seconds); timeout.Start(); } };
        timeout.Tick += (_, _) => { if (!IsMouseOver && !m.Voice.Active && !m.O.Pin && !m.Busy) Dismiss(); };
        input.TextChanged += (_, _) => timeout.Stop();
        Closing += (_, e) => { if (!App.Exiting) { e.Cancel = true; Dismiss(); } };
        SizeChanged += (_, _) => { if (IsVisible) Native.Glass(this,vm.O); };
        DpiChanged += (_, _) => Dispatcher.InvokeAsync(() => Native.Glass(this,vm.O));
        Render();
    }
    Button Lang(bool src)
    {
        var b = Ui.Btn("", () => { },"",false,src?"選擇原文語言":"選擇目標語言"); var menu = new ContextMenu { PlacementTarget = b, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom }; b.ContextMenu = menu;
        b.Click += (_, _) =>
        {
            menu.Items.Clear();
            foreach (var (code, name) in Languages.All)
            {
                if (!src && code == "auto") continue;
                var item = new MenuItem { Header = name, IsChecked = code == (src ? vm.From : vm.To) };
                item.Click += (_, _) => { if (src) vm.From = code; else vm.To = code; vm.Invalidate(); };
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        };
        return b;
    }
    DockPanel Head(bool original)
    {
        void Copy()
        {
            try { string s = original ? vm.Input : vm.Output; if (s == "") return; Clipboard.SetText(s); vm.Notice = "已複製" + (original ? "原文" : "譯文"); }
            catch { vm.Notice = "剪貼簿忙碌，請再試一次。"; }
            Render();
        }
        void Slow(){
            var b=original?input:output;
            var match=System.Text.RegularExpressions.Regex.Match(b.Text,@"[\p{L}\p{M}’'-]+");
            int start=b.SelectionLength>0?b.SelectionStart:match.Index;
            string word=b.SelectionLength>0?b.SelectedText:match.Value;
            _=vm.Voice.Play(new Utterance(word,original?(vm.Detected=="auto"?Languages.Guess(word):vm.Detected):vm.To,original,start,true));
        }
        return Ui.Line(original ? from : to, Ui.Row(Ui.Btn("",Slow,"play",false,"慢速朗讀反白單字或第一個詞"),Ui.Btn("", () => _ = vm.Speak(original), "sound", false, original ? "朗讀原文" : "朗讀譯文"), Ui.Btn("", Copy, "copy", false, original ? "複製原文" : "複製譯文")));
    }
    void Render()
    {
        var o = vm.O; Width = o.Width + 26; Topmost = o.Pin || o.Topmost;
        input.FontSize = output.FontSize = o.Font; input.Height = output.Height = Math.Max(80, o.Font * 3.8);
        from.Content = Ui.Label(Languages.Label(vm.From == "auto" ? vm.Detected : vm.From) + "  ▾", 13, "Accent", true);
        to.Content = Ui.Label(Languages.Label(vm.To) + "  ▾", 13, "Accent", true);
        note.Text = vm.Busy ? "正在翻譯…" : vm.Notice; note.ShowIf(note.Text != "");
        pin.Content = Ui.Glyph("pin", o.Pin ? "Accent" : "Muted", o.Pin);
        star.Content = Ui.Row(Ui.Glyph("star", vm.Star ? "Accent" : "Muted", vm.Star), Ui.Label(vm.Star ? "  已收藏" : "  收藏", 13));
        star.IsEnabled = vm.Output != "";
        pause.Content = Ui.Glyph(vm.Voice.Paused ? "play" : "pause");
        loop.Content = Ui.Glyph("reload", o.Repeat ? "Accent" : "Muted");
        go.IsEnabled = !vm.Busy; var l = Ui.Label(vm.Output == "" ? "翻譯" : "重新翻譯", 13); l.Foreground = Brushes.White;
        go.Content = Ui.Row(Ui.Glyph("reload", "White"), new Border { Margin = new(7, 0, 0, 0), Child = l });
        audio.ShowIf(vm.Voice.Active);LayoutMode();
    }
    public void Open(Window anchor, bool focus)
    {
        this.anchor=anchor;manual=focus;Render();bool fresh = !IsVisible || closing; closing = false;
        if (!IsVisible) { Opacity = 0; Show(); }
        UpdateLayout(); Native.Beside(anchor, this);Tail();
        if (fresh)
        {
            Native.Glass(this,vm.O);
            BeginAnimation(OpacityProperty, null); Opacity = 1;
            if (vm.O.Motion) BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(155)));
        }
        Activate(); if (focus) input.Focus();
    }
    public async void Dismiss()
    {
        timeout.Stop(); if (!IsVisible || closing) return; closing = true;
        if (vm.O.Motion) { BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(115))); await Task.Delay(125); }
        if (closing) { Hide(); closing = false; }
    }
}
