using static FloatTranslate.Ui;
using System.Text.Json;
using System.Windows.Controls.Primitives;
namespace FloatTranslate;
partial class SettingsWindow{
    readonly StackPanel inspector=Stack();
    readonly ScrollViewer rail=new(){Width=300,Padding=new(12,20,15,12),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    readonly TextBlock character=Label("",18,"Ink",true),stateInfo=Label("",12,"Muted");
    readonly UniformGrid states=new(){Columns=2};
    readonly StackPanel tools=Stack();
    int tab;
    string search="";
    bool starred;
    Skin? active,prior;
    readonly List<Skin> undo=new(),redo=new();
    long lastEdit;
    void ResetTrack(){active=o.Skin;prior=active.Clone();undo.Clear();redo.Clear();lastEdit=0;}
    void Track(){
        if(active!=o.Skin||prior==null){ResetTrack();return;}
        if(JsonSerializer.Serialize(prior)==JsonSerializer.Serialize(active))return;
        if(Environment.TickCount64-lastEdit>330||undo.Count==0){undo.Add(prior);if(undo.Count>50)undo.RemoveAt(0);}
        lastEdit=Environment.TickCount64;redo.Clear();prior=active.Clone();
    }
    void Change(bool back){
        var a=back?undo:redo;var b=back?redo:undo;
        if(a.Count==0){status.Text=back?"沒有可復原的編輯":"沒有可重做的編輯";return;}
        b.Add(o.Skin.Clone());o.Skin.Style(a[^1]);a.RemoveAt(a.Count-1);
        lastEdit=0;prior=o.Skin.Clone();Save();Navigate(1,true);
    }
    static WrapPanel Wrap(params UIElement[] children){
        var panel=new WrapPanel();
        foreach(var c in children){if(c is FrameworkElement f)f.Margin=new(0,0,5,5);panel.Children.Add(c);}
        return panel;
    }
    void SetupPreview(){
        rail.Content=inspector;rail.Res(BackgroundProperty,"Panel");
        var frame=new Border{Width=170,Height=170,BorderThickness=new(1),BorderBrush=Brush("#557478BC"),IsHitTestVisible=false};
        showcase.Height=244;showcase.Margin=new(0,12,0,10);showcase.Child=new Grid{Children={preview,frame}};
        showcase.Res(Border.BackgroundProperty,"Tint");showcase.Cursor=Cursors.SizeAll;
        showcase.MouseWheel+=(_,e)=>{e.Handled=true;o.Skin.Zoom=Math.Clamp(o.Skin.Zoom*Math.Pow(1.1,e.Delta/120d),.25,4);Save();if(tab==1)Navigate(1,true);};
        Point p=default;double x=0,y=0;
        showcase.MouseLeftButtonDown+=(_,e)=>{p=e.GetPosition(showcase);x=o.Skin.X;y=o.Skin.Y;showcase.CaptureMouse();lastEdit=0;};
        showcase.MouseMove+=(_,e)=>{
            if(!showcase.IsMouseCaptured)return;
            var d=e.GetPosition(showcase)-p;
            var delta=new RotateTransform(-o.Skin.Angle).Transform(new Point(d.X,d.Y));
            o.Skin.X=Math.Clamp(x+delta.X/(o.Skin.MirrorX?-170:170),-1,1);o.Skin.Y=Math.Clamp(y+delta.Y/(o.Skin.MirrorY?-170:170),-1,1);Save();
        };
        showcase.MouseLeftButtonUp+=(_,_)=>{showcase.ReleaseMouseCapture();if(tab==1)Navigate(1,true);};
        inspector.Children.Add(Line(Label("即時預覽",16,"Ink",true),Help("拖移位置 · 滾輪縮放")));
        inspector.Children.Add(showcase);
        inspector.Children.Add(Line(character,Btn("隨機",()=>{o.Randomize();Select(o.Selected);},"reload")));
        stateInfo.Margin=new(0,6,0,10);inspector.Children.Add(stateInfo);inspector.Children.Add(states);inspector.Children.Add(tools);
    }
    void Preview(){
        preview.Set(o,(Mood)slot,170);preview.Opacity=o.Alpha/100;
        character.Text=o.Skin.Character==""?o.Skin.Name:o.Skin.Character;
        stateInfo.Text=Artwork.States[slot]+"  ·  "+(o.Selected<16?"內建造型":o.Skin.Files.ContainsKey(slot)?"獨立圖片":"沿用待機圖片");
        if(preview.Missing)status.Text="找不到素材，已回到可用造型";
    }
    void StateButtons(){
        states.Children.Clear();tools.Children.Clear();
        for(int i=0;i<Artwork.States.Length;i++){
            int index=i;
            var b=Btn(Artwork.States[i],()=>{slot=index;StateButtons();Preview();},"",i==slot,"預覽"+Artwork.States[i]);
            b.Margin=new(2);states.Children.Add(b);
        }
        if(o.Selected>=16){
            var row=Wrap(Btn("指定圖片",()=>SelectFile(false),"image",true));
            if(slot>0&&o.Skin.Files.ContainsKey(slot))row.Children.Add(Btn("沿用待機",()=>CommitFiles(()=>o.Skin.Files.Remove(slot))));
            row.Margin=new(0,10,0,0);tools.Children.Add(row);
        }
        tools.Children.Add(Wrap(Btn("復原",()=>Change(true)),Btn("重做",()=>Change(false)),Btn("重設",()=>{lastEdit=0;o.Skin.Style(new());Save();Navigate(1,true);},"reload")));
    }
    void Select(int id){
        if(id>=16)try{Artwork.Cached(o.At(id).Files[0]);}catch{status.Text="讀取失敗，保留目前造型";return;}
        o.Selected=id;slot=0;ResetTrack();Save();Navigate(1,true);
    }
    internal void TestTabs(){for(int i=1;i<=4;i++){tab=i%4;Navigate(1);UpdateLayout();}}
    void Appearance(){
        if(active!=o.Skin)ResetTrack();Preview();StateButtons();
        var tabs=Wrap();var names=new[]{"造型庫","圖片編輯","動畫","卡片外觀"};
        for(int i=0;i<names.Length;i++){int idx=i;var b=Btn(names[i],()=>{tab=idx;Navigate(1);},"",tab==i);b.Margin=new(0,0,5,7);tabs.Children.Add(b);}
        page.Children.Add(tabs);
        if(tab==0)Library();else if(tab==1)EditSkin();else if(tab==2)MotionPage();else CardOptions();
    }
    void MotionPage(){
        Group("桌面動態",Toggle("啟用動畫與 GIF",o.Motion,x=>o.Motion=x),
            Scale("動畫速度",o.Speed,.25,3,.05,x=>o.Speed=x,"×"),
            Scale("漂浮幅度",o.Amplitude,0,10,.5,x=>o.Amplitude=x," px"),
            Choose("點擊效果",["輕柔彈跳","搖擺","輕壓"],o.ClickStyle,i=>o.ClickStyle=i),
            Scale("睡眠時間",o.SleepSeconds,0,600,5,x=>o.SleepSeconds=x," 秒"),
            Help("設為 0 不進入睡眠。將滑鼠移到角色上就會醒來。"),
            Toggle("省電模式，降低動畫更新頻率",o.Battery,x=>o.Battery=x),
            Toggle("完全靜態，暫停動畫、音波與 GIF",o.Static,x=>o.Static=x));
    }
    void Library(){
        var filter=Box(search);filter.ToolTip="搜尋造型或角色名稱";
        var collection=Stack();
        void Populate(){
            collection.Children.Clear();
            foreach(bool builtin in new[]{true,false}){
                var grid=new UniformGrid{Columns=4};
                var ids=Enumerable.Range(builtin?0:16,builtin?16:o.Custom.Count).OrderBy(i=>o.At(i).Order).ToList();
                foreach(int id in ids){
                    var s=o.At(id);if(starred&&!s.Favorite||!(s.Name+" "+s.Character).Contains(search,StringComparison.CurrentCultureIgnoreCase))continue;
                    var b=Btn("",()=>Select(id),"",false,s.Name+" · 點選套用，拖曳排序");
                    b.Padding=new(3,8,3,8);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    var name=Label(s.Name,12,id==o.Selected?"Accent":"Ink",id==o.Selected);name.TextAlignment=TextAlignment.Center;name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;
                    var pic=new Image{Width=72,Height=72,Source=Artwork.RenderSkin(o,id,104),Stretch=Stretch.Uniform};
                    b.Content=Stack(pic,name);
                    var star=Btn("",()=>{s.Favorite=!s.Favorite;Save();Populate();},"star",false,s.Favorite?"取消收藏":"收藏造型");
                    star.Content=Glyph("star",s.Favorite?"Accent":"Muted",s.Favorite);star.Padding=new(4);star.VerticalAlignment=VerticalAlignment.Top;star.HorizontalAlignment=HorizontalAlignment.Right;
                    var item=new Grid{Children={b,star},AllowDrop=true};
                    if(id==o.Selected){
                        b.Res(BackgroundProperty,"Tint");
                        var check=Glyph("check","Accent");check.VerticalAlignment=VerticalAlignment.Top;check.HorizontalAlignment=HorizontalAlignment.Left;check.Margin=new(4);check.IsHitTestVisible=false;item.Children.Add(check);
                    }
                    var border=Ui.Panel(item,2);border.Margin=new(3);if(id==o.Selected)border.Res(Border.BorderBrushProperty,"Accent");
                    Point start=default;
                    b.PreviewMouseLeftButtonDown+=(_,e)=>start=e.GetPosition(this);
                    b.PreviewMouseMove+=(_,e)=>{if(e.LeftButton==MouseButtonState.Pressed&&b.IsPressed&&(e.GetPosition(this)-start).Length>7){
                        b.ReleaseMouseCapture();DragDrop.DoDragDrop(b,new DataObject("FloatSkin",id.ToString()),DragDropEffects.Move);}};
                    item.Drop+=(_,e)=>{
                        if(e.Data.GetData("FloatSkin") is string str&&int.TryParse(str,out int src)&&ids.Contains(src)&&src!=id){
                            int destination=ids.IndexOf(id);ids.Remove(src);ids.Insert(destination,src);
                            for(int j=0;j<ids.Count;j++)o.At(ids[j]).Order=j;
                            Save();Populate();e.Handled=true;
                        }
                    };
                    grid.Children.Add(border);
                }
                var header=Line(Label(builtin?"內建造型":"我的造型",15,"Ink",true),Help(grid.Children.Count+" 款"));
                header.Margin=new(2,13,4,8);collection.Children.Add(header);collection.Children.Add(grid);
                if(grid.Children.Count==0)collection.Children.Add(Help(builtin?"沒有符合的造型":"拖入圖片或按「新增造型」開始。"));
            }
        }
        var fav=Btn("收藏",()=>{starred=!starred;Navigate(1,true);},"star",starred,"僅顯示收藏");
        var searchRow=Line(new DockPanel{Children={Label("搜尋  "),filter}},Wrap(fav,Btn("新增造型",()=>SelectFile(true),"plus",true)));
        page.Children.Add(searchRow);page.Children.Add(Wrap(Btn("匯入造型包",()=>OpenPack(),"folder"),Btn("匯出造型包",ExportPack,"image")));page.Children.Add(collection);
        filter.TextChanged+=(_,_)=>{search=filter.Text;Populate();};Populate();
        var selected=o.Skin;
        var props=new List<FrameworkElement>{TextField("造型名稱",selected.Name,s=>{if(s!=""){selected.Name=s;Populate();}}),TextField("角色名稱",selected.Character,s=>selected.Character=s),
            TextField("造型作者",selected.Author,s=>selected.Author=s),Scale("定時輪替",o.RotateMinutes,0,120,1,x=>o.RotateMinutes=x," 分"),Help("設為 0 可停用。輪替會避開編輯中與翻譯中的時段。")};
        if(o.Selected>=16)props.Add(Btn("刪除這組造型",()=>Delete(selected),"close"));
        props.Add(Btn("恢復預設白貓",()=>{o.Builtins[0]=new Skin{Name=Artwork.Names[0]};Select(0);},"reload"));
        Group("使用中的造型",props.ToArray());
    }
    DockPanel TextField(string text,string value,Action<string> set,bool color=false){
        var box=Box(value);box.Width=205;box.MaxLength=color?7:60;
        box.TextChanged+=(_,_)=>{var s=box.Text.Trim();if(color&&!System.Text.RegularExpressions.Regex.IsMatch(s,"^#[0-9A-Fa-f]{6}$"))return;set(s);Save();};
        return Line(Label(text),box);
    }
    void EditSkin(){
        var s=o.Skin;
        Group("圖片與構圖",Wrap(Btn("新增造型",()=>SelectFile(true),"plus",true),Btn("框選裁切",Crop,"image"),
              Btn("水平翻轉",()=>{lastEdit=0;s.MirrorX=!s.MirrorX;Save();},"swap"),Btn("垂直翻轉",()=>{lastEdit=0;s.MirrorY=!s.MirrorY;Save();},"swap")),
              Help("拖入圖片會替換自訂造型目前的狀態。所有調整只改變顯示方式。"),
              Scale("旋轉",s.Angle,-180,180,1,x=>s.Angle=x,"°"),Scale("縮放",s.Zoom,.25,4,.05,x=>s.Zoom=x,"×"),
              Scale("水平位置",s.X,-1,1,.01,x=>s.X=x),Scale("垂直位置",s.Y,-1,1,.01,x=>s.Y=x),
              Btn("取消裁切",()=>{lastEdit=0;s.Left=s.Top=s.Right=s.Bottom=0;Save();},"reload"));
        if(o.Selected>=16)Group("本機去背",Toggle("移除與邊界連通的近似背景色",s.Cut,x=>s.Cut=x),Help("適用於單色背景。原始透明區域會保留，取消勾選即可還原。"));
        Group("輪廓與尺寸",Scale("桌面圖示",o.Size,32,200,1,x=>o.Size=x," px"),Scale("不透明度",o.Alpha,10,100,1,x=>o.Alpha=x,"%"),
            Choose("輪廓",["原始輪廓","圓形","圓角方形"],s.Shape,i=>s.Shape=i),Scale("外框粗細",s.Thickness,0,8,.5,x=>s.Thickness=x," px"),TextField("外框色碼",s.Outline,x=>s.Outline=x,true));
        Group("光影效果",Toggle("柔和陰影",s.Shadow,x=>s.Shadow=x),TextField("陰影色碼",s.ShadowColor,x=>s.ShadowColor=x,true),Scale("陰影強度",s.ShadowPower,0,1,.01,x=>s.ShadowPower=x),
            Toggle("發光",s.Glow,x=>s.Glow=x),TextField("發光色碼",s.GlowColor,x=>s.GlowColor=x,true),Scale("發光強度",s.GlowPower,0,1,.01,x=>s.GlowPower=x));
    }
    void Crop(){
        var s=o.Skin;BitmapSource bitmap;
        try{bitmap=o.Selected<16?Artwork.Theme(o.Selected).Images[0]:Artwork.Cached(s.Files.GetValueOrDefault(slot,s.Files[0])).Images[0];}catch{status.Text="圖片無法讀取";return;}
        double k=410d/Math.Max(bitmap.PixelWidth,bitmap.PixelHeight),w=k*bitmap.PixelWidth,h=k*bitmap.PixelHeight;
        var canvas=new Canvas{Width=w,Height=h,Background=new ImageBrush(bitmap),Cursor=Cursors.Cross};
        var rect=new Border{BorderBrush=Accent,BorderThickness=new(2),Background=Brush("#336D61F5"),IsHitTestVisible=false};
        canvas.Children.Add(rect);
        void Draw(Rect r){Canvas.SetLeft(rect,r.Left);Canvas.SetTop(rect,r.Top);rect.Width=r.Width;rect.Height=r.Height;}
        Draw(new Rect(w*s.Left,h*s.Top,w*(1-s.Left-s.Right),h*(1-s.Top-s.Bottom)));
        Point start=default;
        canvas.MouseLeftButtonDown+=(_,e)=>{start=e.GetPosition(canvas);canvas.CaptureMouse();};
        canvas.MouseMove+=(_,e)=>{if(canvas.IsMouseCaptured){var p=e.GetPosition(canvas);Draw(new Rect(start,new Point(Math.Clamp(p.X,0,w),Math.Clamp(p.Y,0,h))));}};
        canvas.MouseLeftButtonUp+=(_,_)=>canvas.ReleaseMouseCapture();
        var modal=new Window{Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,SizeToContent=SizeToContent.WidthAndHeight,ResizeMode=ResizeMode.NoResize};
        BaseWindow(modal,"在原圖拖曳選取範圍");
        modal.Content=Ui.Panel(Stack(canvas,Btn("套用裁切",()=>{if(rect.Width<w*.02||rect.Height<h*.02)return;
            lastEdit=0;s.Left=Canvas.GetLeft(rect)/w;s.Top=Canvas.GetTop(rect)/h;s.Right=Math.Max(0,1-s.Left-rect.Width/w);s.Bottom=Math.Max(0,1-s.Top-rect.Height/h);Save();modal.Close();},"check",true)));
        modal.ShowDialog();
    }
}
