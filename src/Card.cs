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
        ["more"]="M3 12a1.25 1.25 0 1 0 2.5 0a1.25 1.25 0 1 0 -2.5 0 M10.75 12a1.25 1.25 0 1 0 2.5 0a1.25 1.25 0 1 0 -2.5 0 M18.5 12a1.25 1.25 0 1 0 2.5 0a1.25 1.25 0 1 0 -2.5 0",
        ["down"]="M6 9L12 15L18 9",["expand"]="M5 14V5H14 M5 5L11 11 M19 10V19H10 M19 19L13 13",
        ["translate"]="M4 12H20 M13 5L20 12L13 19",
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
    Options O=>vm.O;
    readonly TextBox input=Ui.Box("",true),output=Ui.Box("",true);
    readonly TextBlock example=Ui.Label("早安",16,"Ink"),prompt=Ui.Label("輸入或貼上文字",13,"Muted");
    readonly TextBlock note=Ui.Label("",12,"Muted");
    readonly Button from,to,pin,star,go,pause,loop,more,expand,preferences,close,swap;
    readonly StackPanel audio,source,result;
    readonly Border body,divider;
    readonly Grid grid=new(),middle=new(),root=new(),toolbar=new();
    readonly ScrollViewer scroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false};
    readonly DispatcherTimer timeout=new();
    readonly System.Windows.Shapes.Path tail=new(){Width=10,Height=18,Stretch=Stretch.Fill,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
    bool closing,manual,preview,wasVisible;
    Window? anchor;
    public Action<int> Settings=null!;
    static Button IconButton(string icon,string tip,Action action){
        var b=Ui.Btn("",action,icon,false,tip);
        b.Padding=new(3);b.Width=b.Height=27;b.Content=Ui.Glyph(icon,"Muted");
        b.MouseEnter+=(_,_)=>b.Res(BackgroundProperty,"Tint");
        b.MouseLeave+=(_,_)=>b.Background=Brushes.Transparent;
        return b;
    }
    public Card(TranslatorViewModel m)
    {
        vm=m;DataContext=m;Ui.BaseWindow(this,"漂浮翻譯");
        WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;
        ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;SizeToContent=SizeToContent.Manual;
        Width=O.Width;Height=180;UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        from=Lang(true);to=Lang(false);
        input.SetBinding(TextBox.TextProperty,new Binding("Input"){UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged});
        output.SetBinding(TextBox.TextProperty,new Binding("Output"){Mode=BindingMode.OneWay});output.IsReadOnly=true;
        foreach(var b in new[]{input,output}){
            b.VerticalContentAlignment=VerticalAlignment.Top;b.Padding=new(0,1,0,2);
            b.Margin=new(0,1,0,0);b.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
            b.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;
            b.TextChanged+=(_,_)=>RequestLayout();
            b.PreviewMouseWheel+=(_,e)=>{
                if(b.ExtentHeight<=b.ViewportHeight+.5 || e.Delta>0&&b.VerticalOffset<1 || e.Delta<0&&b.VerticalOffset>=b.ExtentHeight-b.ViewportHeight-1){
                    scroll.ScrollToVerticalOffset(scroll.VerticalOffset-e.Delta*.42);e.Handled=true;
                }
            };
        }
        input.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;_=m.Translate();}};
        prompt.Margin=new(3,3,0,0);prompt.VerticalAlignment=VerticalAlignment.Top;prompt.IsHitTestVisible=false;
        input.TextChanged+=(_,_)=>{timeout.Stop();prompt.ShowIf(input.Text.Length==0);};
        var editor=new Grid{Children={input,prompt}};
        swap=IconButton("swap","交換語言與文字",m.Swap);
        swap.HorizontalAlignment=HorizontalAlignment.Center;swap.VerticalAlignment=VerticalAlignment.Center;
        swap.Content=Ui.Glyph("swap","Accent");swap.Width=29;swap.Height=25;
        divider=new Border().Res(Border.BackgroundProperty,"Line");
        middle.Children.Add(divider);middle.Children.Add(swap);
        expand=IconButton("expand","展開原文",()=>{manual=true;Render();});
        source=Ui.Stack(Head(true),editor);
        example.IsHitTestVisible=false;example.VerticalAlignment=VerticalAlignment.Top;example.Margin=new(2,2,0,0);example.Visibility=Visibility.Collapsed;
        result=Ui.Stack(Head(false),new Grid{Children={output,example}});
        grid.Children.Add(source);grid.Children.Add(middle);grid.Children.Add(result);
        for(int i=0;i<3;i++){grid.ColumnDefinitions.Add(new());grid.RowDefinitions.Add(new(){Height=GridLength.Auto});}
        InitStudy();
        input.SelectionChanged+=(_,_)=>{if(O.Learning&&!vm.Voice.Active&&input.SelectionLength>0)wordBox.Text=Study.First(input.SelectedText);};
        output.MouseDoubleClick+=(_,_)=>{if(!source.IsVisible){manual=true;Render();}};
        star=IconButton("star","收藏或取消收藏",m.Favorite);
        pin=IconButton("pin","釘選或取消釘選",()=>{O.Pin=!O.Pin;m.Apply();});
        preferences=IconButton("gear","翻譯介面設定",()=>Settings(6));
        close=IconButton("close","關閉卡片（Esc）",Dismiss);
        more=IconButton("more","更多功能",More);
        go=Ui.Btn("翻譯",()=>_=m.Translate(),"",true,"翻譯（Ctrl + Enter）");
        go.Padding=new(4,2,4,2);go.Height=27;go.Width=52;go.VerticalAlignment=VerticalAlignment.Center;
        var left=Ui.Row(star,more);left.HorizontalAlignment=HorizontalAlignment.Left;
        var right=Ui.Row(preferences,pin,close);right.HorizontalAlignment=HorizontalAlignment.Right;
        toolbar.Children.Add(left);toolbar.Children.Add(right);toolbar.Children.Add(go);
        go.HorizontalAlignment=HorizontalAlignment.Center;
        toolbar.Margin=new(0,7,0,0);toolbar.Background=Brushes.Transparent;
        pause=IconButton("pause","暫停或繼續",m.Voice.Pause);
        loop=IconButton("reload","切換重複播放",()=>{O.Repeat=!O.Repeat;if(!O.Repeat)O.Cycles=1;m.Apply();});
        audio=Ui.Row(Ui.Label("朗讀",12,"Accent"),pause,IconButton("stop","停止朗讀",m.Voice.Stop),loop);
        note.Margin=new(2,4,2,0);
        scroll.Content=Ui.Stack(grid,note,lesson);
        DockPanel.SetDock(toolbar,Dock.Bottom);DockPanel.SetDock(audio,Dock.Bottom);
        body=new Border{Child=new DockPanel{Children={toolbar,audio,scroll}}};
        root.Children.Add(body);root.Children.Add(tail);Content=root;
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)Dismiss();};
        Deactivated+=(_,_)=>{
            if(!preview&&!O.Pin&&!m.Busy&&!m.Voice.Active&&!editing&&!MenuOpen())Dismiss();
        };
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
            var mark=highlighted.GetRectFromCharacterIndex(u.Start);
            if(!mark.IsEmpty)highlighted.BringIntoView(mark);
        };
        m.Render+=Render;
        m.Completed+=()=>{manual=false;Render();timeout.Stop();scroll.ScrollToTop();output.ScrollToHome();
            if(O.Seconds>0&&IsVisible){timeout.Interval=TimeSpan.FromSeconds(O.Seconds);timeout.Start();}};
        timeout.Tick+=(_,_)=>{if(!IsMouseOver&&!m.Voice.Active&&!O.Pin&&!m.Busy&&!preview&&!editing&&!MenuOpen())Dismiss();};
        Closing+=(_,e)=>{if(!App.Exiting){e.Cancel=true;Dismiss();}};
        HiddenCleanup();
        HookEdges();Render();
    }
    void HiddenCleanup(){
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)timeout.Stop();};
        DpiChanged+=(_,_)=>RequestLayout();
        SizeChanged+=(_,_)=>{if(!editing&&O.AutoHeight&&!reflowing)RequestLayout();};
    }
    bool MenuOpen()=>new FrameworkElement[]{from,to,more,input,output}.Any(b=>b.ContextMenu?.IsOpen==true);
    Button Lang(bool src)
    {
        var b=Ui.Btn("",()=>{},"",false,src?"選擇原文語言":"選擇目標語言");
        b.Padding=new(2,2,2,2);b.Height=27;b.HorizontalAlignment=HorizontalAlignment.Left;
        var menu=new ContextMenu{PlacementTarget=b,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
        b.ContextMenu=menu;
        b.Click+=(_,_)=>{
            menu.Items.Clear();
            foreach(var(code,name)in Languages.All){
                if(!src&&code=="auto")continue;
                var item=new MenuItem{Header=name,IsChecked=code==(src?vm.From:vm.To)};
                item.Click+=(_,_)=>{if(src)vm.From=code;else vm.To=code;vm.Invalidate();};
                menu.Items.Add(item);
            }
            menu.IsOpen=true;
        };
        return b;
    }
    void Copy(bool original){
        try{string s=original?vm.Input:vm.Output;if(s=="")return;Clipboard.SetText(s);vm.Notice="已複製"+(original?"原文":"譯文");}
        catch{vm.Notice="剪貼簿忙碌，請再試一次。";}Render();
    }
    void Slow(bool original){
        var b=original?input:output;
        var match=System.Text.RegularExpressions.Regex.Match(b.Text,@"[\p{L}\p{M}’'-]+");
        int start=b.SelectionLength>0?b.SelectionStart:match.Index;
        string word=b.SelectionLength>0?b.SelectedText:match.Value;
        _=vm.Voice.Play(new Utterance(word,original?(vm.Detected=="auto"?Languages.Guess(word):vm.Detected):vm.To,original,start,true));
    }
    DockPanel Head(bool original){
        var buttons=Ui.Row(IconButton("sound",original?"朗讀原文":"朗讀譯文",()=>_=vm.Speak(original)),
            IconButton("copy",original?"複製原文":"複製譯文",()=>Copy(original)));
        if(!original)buttons.Children.Insert(0,expand);
        var head=Ui.Line(original?from:to,buttons);head.Background=Brushes.Transparent;return head;
    }
    void More(){
        var menu=new ContextMenu{PlacementTarget=more,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
        more.ContextMenu=menu;
        void Cmd(string label,string icon,Action action){
            var item=new MenuItem{Header=label,Icon=Ui.Glyph(icon,"Accent")};
            item.Click+=(_,_)=>action();menu.Items.Add(item);
        }
        Cmd(vm.Output==""?"翻譯":"重新翻譯","reload",()=>_=vm.Translate());
        Cmd("翻譯紀錄與收藏","clock",()=>Settings(4));
        Cmd("慢速朗讀原文","play",()=>Slow(true));Cmd("慢速朗讀譯文","play",()=>Slow(false));
        Cmd("交換語言與文字","swap",vm.Swap);
        Cmd(O.Learning?"關閉學習模式":"開啟學習模式","text",()=>{O.Learning=!O.Learning;vm.Apply();});
        menu.Items.Add(new Separator());
        Cmd("自動適應高度","expand",AutoSizeCard);
        Cmd("恢復預設大小","reload",()=>{O.ResetSize();detached=null;vm.Apply();});
        Cmd(O.FixedCard?"跟隨桌面角色":"固定目前位置","pin",()=>{FixPosition(!O.FixedCard);vm.Apply();});
        menu.IsOpen=true;
    }
    void LanguageLabel(Button b,string code){
        var label=Ui.Label(Languages.Label(code),12,"Accent",true);
        var chevron=Ui.Glyph("down","Accent");chevron.Width=chevron.Height=13;chevron.Margin=new(3,0,0,0);
        b.Content=Ui.Row(label,chevron);
    }
    void Render(){
        Topmost=preview||O.Pin||O.Topmost;
        LanguageLabel(from,vm.From=="auto"?vm.Detected:vm.From);LanguageLabel(to,vm.To);
        note.Text=vm.Busy?"正在翻譯…":vm.Notice;note.ShowIf(note.Text!="");
        pin.Content=Ui.Glyph("pin",O.Pin?"Accent":"Muted",O.Pin);
        star.Content=Ui.Glyph("star",vm.Star?"Accent":"Muted",vm.Star);
        star.IsEnabled=vm.Output!="";
        pause.Content=Ui.Glyph(vm.Voice.Paused?"play":"pause");
        loop.Content=Ui.Glyph("reload",O.Repeat?"Accent":"Muted");
        go.IsEnabled=!vm.Busy;go.ToolTip=vm.Output==""?"翻譯（Ctrl + Enter）":"重新翻譯";
        audio.ShowIf(vm.Voice.Active);
        if(lastWordSource!=vm.Input){lastWordSource=vm.Input;wordBox.Text=Study.First(vm.Input);}
        RequestLayout();
    }
    public void Open(Window anchor,bool focus){
        preview=false;this.anchor=anchor;manual=focus;detached=null;
        bool fresh=!IsVisible||closing;closing=false;
        scroll.ScrollToTop();Render();if(!IsVisible){Opacity=0;Show();}
        Reflow();
        if(fresh){
            BeginAnimation(OpacityProperty,null);Opacity=1;
            if(O.Motion&&!O.Static)BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(130)));
        }
        Activate();if(focus)input.Focus();
    }
    public void ShowPreview(Window owner){
        if(!preview){wasVisible=IsVisible&&!closing;preview=true;}
        manual=false;closing=false;anchor=owner;detached=null;
        BeginAnimation(OpacityProperty,null);Opacity=1;
        if(!IsVisible){ShowActivated=false;Show();}
        Render();RequestLayout();
    }
    public void EndPreview(){
        if(!preview)return;preview=false;
        if(!wasVisible)Hide();Render();
    }
    public async void Dismiss(){
        preview=false;timeout.Stop();if(!IsVisible||closing)return;closing=true;
        if(O.Motion&&!O.Static){BeginAnimation(OpacityProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(100)));await Task.Delay(110);}
        if(closing){Hide();closing=false;}
    }
}
