using System.Windows.Controls.Primitives;
using System.Windows.Media.Effects;
namespace FloatTranslate;

[Flags] enum Edge { None=0,Left=1,Right=2,Top=4,Bottom=8 }
partial class Card
{
    bool queued,editing,reflowing,glassOn;
    double scale=1;
    Edge edge;
    D.Point origin;
    D.Rectangle initial,work;
    D.Point? detached;
    public void RequestLayout(){
        if(!IsVisible||queued||editing)return;
        queued=true;Dispatcher.InvokeAsync(()=>{queued=false;if(IsVisible&&!editing)Reflow();},DispatcherPriority.Loaded);
    }
    public void OnPetMove(Window owner){
        foldOrigin=null;
        if(!O.FollowPet||O.FixedCard){
            detached??=Native.Bounds(this).Location;
            if(O.Bubble)RequestLayout();
        }else Follow(owner);
    }
    public void Follow(Window owner){if(O.FixedCard||!O.FollowPet)return;anchor=owner;detached=null;RequestLayout();}
    internal void FixPosition(bool fixedPosition){
        O.FixedCard=fixedPosition;
        if(fixedPosition&&IsVisible){var p=Native.Bounds(this);O.CardX=p.Left;O.CardY=p.Top;}
        else{O.CardX=O.CardY=null;detached=null;}
    }
    internal void AutoSizeCard(){if(Transient)temporary=SizePreset with{Automatic=true};else O.AutoHeight=true;detached=null;vm.Apply();Reflow();}
    static void Slot(UIElement element,int row,int column){
        Grid.SetRow(element,row);Grid.SetColumn(element,column);
    }
    bool Transient=>LayoutId!=O.Layout||temporary!=null||O.Smart&&forced==null&&!preview;
    internal bool Horizontal=> (LayoutId==2||LayoutId==3&&O.SideBySide)&&Width-2*O.Inset>=342;
    void ArrangeFields(double bodyWidth,bool compact){
        bool side=Horizontal&&!compact;
        source.ShowIf(!compact);middle.ShowIf(!compact);expand.ShowIf(compact&&!Minimal);lesson.ShowIf(Learning&&!Minimal);
        DockPanel.SetDock(targetHead,Minimal?Dock.Right:Dock.Top);
        targetHead.VerticalAlignment=Minimal?VerticalAlignment.Center:VerticalAlignment.Top;
        to.ShowIf(!Minimal);
        output.VerticalContentAlignment=Minimal?VerticalAlignment.Center:VerticalAlignment.Top;
        output.ShowIf(!Tiny||preview||vm.Output!="");
        targetHead.ShowIf(!Tiny||preview||vm.Output!="");
        result.ShowIf(!Tiny||preview||vm.Output!="");
        grid.ColumnDefinitions[0].Width=side?new GridLength(1,GridUnitType.Star):new GridLength(0);
        grid.ColumnDefinitions[1].Width=side?new GridLength(34):new GridLength(0);
        grid.ColumnDefinitions[2].Width=new GridLength(1,GridUnitType.Star);
        Slot(source,0,side?0:2);Slot(middle,side?0:1,side?1:2);Slot(result,side?0:2,2);
        middle.Height=side?double.NaN:26;middle.Width=side?34:double.NaN;
        divider.ShowIf(O.Divider);divider.Height=side?double.NaN:1;divider.Width=side?1:double.NaN;
        swap.RenderTransformOrigin=new(.5,.5);
        swap.RenderTransform=new RotateTransform(side?0:90);
        swap.Background=body.Background;
        var muted=O.CustomColors?Ui.Brush(O.TextColor):Ui.Get("Ink");
        input.Foreground=output.Foreground=muted;
        input.FontSize=O.SourceFont;output.FontSize=O.Font;
        input.FontFamily=output.FontFamily=new FontFamily(O.FontName);
        output.FontWeight=FontWeights.Medium;
        example.FontSize=O.Font;example.Foreground=output.Foreground;example.FontFamily=output.FontFamily;
        example.ShowIf(preview&&vm.Output=="");
        prompt.Text=preview?"Good morning":"輸入或貼上文字";
        prompt.FontSize=preview?O.SourceFont:13;
        prompt.FontFamily=input.FontFamily;
        if(preview)prompt.Foreground=input.Foreground;else prompt.Res(TextBlock.ForegroundProperty,"Muted");
        foreach(var button in new[]{star,more,pin,close,go})
            button.Margin=new(Math.Clamp((bodyWidth-140)/10,1,6),0,Math.Clamp((bodyWidth-140)/10,1,6),0);
        RefreshToolbar();
        result.ToolTip=compact?"雙擊展開，右鍵開啟更多功能，Esc 關閉":null;
    }
    // Let WPF measure the two editors in a single scrolling document. The
    // surrounding window limits its viewport, leaving the toolbar outside it.
    void FitText(){
        foreach(var box in new[]{input,output}){
            box.MinHeight=Minimal?26:Math.Ceiling(box.FontSize*1.5+6);
        }
    }
    internal void Reflow(){
        if(!IsVisible||reflowing||anchor==null)return;
        reflowing=true;
        try{
            var a=Native.Bounds(anchor);
            if(anchor is FloatWindow pet){
                Rect ink=pet.Art.Ink();
                double factor=VisualTreeHelper.GetDpi(pet).DpiScaleX;
                a=new(a.Left+(int)Math.Round(ink.X*factor),a.Top+(int)Math.Round(ink.Y*factor),
                      (int)Math.Round(ink.Width*factor),(int)Math.Round(ink.Height*factor));
            }
            var center=new D.Point(a.Left+a.Width/2,a.Top+a.Height/2);
            D.Point? pos=detached??(O.FixedCard&&O.CardX is int x&&O.CardY is int y?new D.Point(x,y):foldOrigin);
            var bounds=editing?work:Native.Work(pos??center);
            double k=VisualTreeHelper.GetDpi(this).DpiScaleX;
            double maxH=bounds.Height/k;
            bool tiny=Tiny;
            var preset=SizePreset;
            bool compact=Minimal||(LayoutId==0||!O.ShowSource)&&!manual&&(vm.Output!=""||preview);
            double margin=O.OuterShadow&&!O.Glass&&!O.Plain?6:0;
            double tip=O.Bubble&&O.TailEnabled?O.TailSize:0;
            double radius=O.Plain?6:O.Radius;
            double width=tiny?TinyWidth(k,tip+2*margin):preset.Width;
            Width=Math.Clamp(width,tiny?120:220,Math.Max(tiny?120:220,Math.Min(900,bounds.Width/k)));
            var bg=O.CustomColors?Ui.Brush(O.Background):Ui.Dark?Ui.Get("Panel").Clone():Ui.Brush(O.Plain?"#FFFFFF":"#F7F8FD");
            bg.Opacity=O.CardOpacity/100;
            surface.Margin=new(margin);surface.Background=bg;
            surface.Effect=margin>0?new DropShadowEffect{Opacity=.18,ShadowDepth=1,BlurRadius=6,Color=Colors.Black}:null;
            body.Background=Brushes.Transparent;
            double pad=tiny?7:Math.Min(O.Plain?8:O.Inset,(Width-170-2*margin-tip)/2);
            body.Padding=new Thickness(pad);
            ArrangeFields(Width-2*(pad+margin)-tip,compact);
            swap.Background=bg;
            FitText();
            bool auto=tiny||preset.Automatic;
            double min=Minimal?42:CanFold?106+toolSlot.Height:140;
            double limit=auto?Math.Max(min,maxH*.6):Math.Clamp(preset.Height,min,Math.Max(min,maxH));
            MinHeight=min;MaxHeight=limit;
            SizeToContent=SizeToContent.Manual;
            int gap=(int)Math.Round(O.Gap*k);
            D.Point p=default;
            Edge side=O.Direction switch{2=>Edge.Right,3=>Edge.Top,4=>Edge.Bottom,_=>Edge.Left};
            for(int pass=0;pass<3;pass++){
                body.Margin=new Thickness(side==Edge.Left?tip:0,side==Edge.Top?tip:0,side==Edge.Right?tip:0,side==Edge.Bottom?tip:0);
                // Measure unconstrained first. A scroll viewer may otherwise keep the
                // previous mode's small viewport after leaving the one-line layout.
                if(auto){
                    surface.Measure(new Size(Width,double.PositiveInfinity));
                    Height=Math.Clamp(Math.Ceiling(surface.DesiredSize.Height*k)/k,min,limit);
                }else Height=limit;
                UpdateLayout();
                int pw=(int)Math.Round(ActualWidth*k),ph=(int)Math.Round(ActualHeight*k);
                p=pos.HasValue?Native.Fit(bounds,pos.Value.X,pos.Value.Y,pw,ph):
                    Native.Placement(a,bounds,pw,ph,gap,O.Direction,O.Alignment);
                Edge next=p.X>=a.Right?Edge.Left:p.X+pw<=a.Left?Edge.Right:p.Y>=a.Bottom?Edge.Top:
                    p.Y+ph<=a.Top?Edge.Bottom:center.X<p.X+pw/2?Edge.Left:Edge.Right;
                if(next==side||tip==0||pass==2)break;
                side=next;
            }
            if(!editing&&Native.Bounds(this).Location!=p)Native.Move(this,p);
            var local=new Point((center.X-p.X)/k-margin,(center.Y-p.Y)/k-margin);
            DrawSurface(side,local,tip,radius);
            bool glass=O.Glass&&tip==0&&!O.Plain;
            if(glass||glassOn){Native.Glass(this,glass,radius);glassOn=glass;}
        }finally{reflowing=false;}
    }
    double TinyWidth(double dpi,double extra){
        string text=vm.Output!=""?vm.Output:preview?"早安":vm.Failed?vm.Notice:"正在翻譯，請稍候";
        var ft=new FormattedText(text.Length>256?text[..256]:text,System.Globalization.CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,new Typeface(new FontFamily(O.FontName),FontStyles.Normal,FontWeights.Medium,FontStretches.Normal),
            O.Font,Brushes.Black,dpi);
        return Math.Clamp(Math.Ceiling(ft.WidthIncludingTrailingWhitespace)+80+extra,120,O.TinyMax);
    }
    void DrawSurface(Edge side,Point at,double tip,double radius){
        double w=surface.ActualWidth,h=surface.ActualHeight;
        var m=body.Margin;
        var rect=new Rect(m.Left,m.Top,Math.Max(1,w-m.Left-m.Right),Math.Max(1,h-m.Top-m.Bottom));
        var shape=new RectangleGeometry(rect,radius,radius);
        if(tip==0){surface.Clip=shape;return;}
        bool vert=side is Edge.Left or Edge.Right;
        bool start=side is Edge.Left or Edge.Top;
        double length=vert?h:w,depth=vert?w:h;
        double half=Math.Min(tip,length/5),safe=Math.Min(length/2,radius+half+2);
        double mid=Math.Clamp(vert?at.Y:at.X,safe,length-safe);
        Point PointAt(double d,double off)=>vert?new(start?d:depth-d,mid+off):new(mid+off,start?d:depth-d);
        var triangle=new StreamGeometry();
        using(var ctx=triangle.Open()){
            ctx.BeginFigure(PointAt(tip+1,-half),true,true);
            ctx.LineTo(PointAt(0,0),true,false);ctx.LineTo(PointAt(tip+1,half),true,false);
        }
        surface.Clip=Geometry.Combine(shape,triangle,GeometryCombineMode.Union,null);
    }
    internal static Edge EdgeAt(Point p,double w,double h){
        const int grip=5,corner=12;
        bool endX=p.X<corner||p.X>w-corner;
        bool endY=p.Y<corner||p.Y>h-corner;
        double x=endY?corner:grip,y=endX?corner:grip;
        return (p.X<x?Edge.Left:p.X>w-x?Edge.Right:Edge.None)|
            (p.Y<y?Edge.Top:p.Y>h-y?Edge.Bottom:Edge.None);
    }
    static Cursor EdgeCursor(Edge e)=>e switch{
        Edge.Left or Edge.Right=>Cursors.SizeWE,Edge.Top or Edge.Bottom=>Cursors.SizeNS,
        (Edge.Left|Edge.Top) or (Edge.Right|Edge.Bottom)=>Cursors.SizeNWSE,_=>Cursors.SizeNESW};
    static bool Interactive(DependencyObject? d){
        while(d!=null){
            if(d is TextBoxBase or ButtonBase or ScrollBar or Thumb or MenuItem)return true;
            d=d is Visual?VisualTreeHelper.GetParent(d):LogicalTreeHelper.GetParent(d);
        }
        return false;
    }
    void HookEdges(){
        PreviewMouseMove+=(_,e)=>{
            if(editing&&Mouse.Captured==this){ResizeTo(Forms.Cursor.Position);e.Handled=true;}
        };
        AddHandler(QueryCursorEvent,new QueryCursorEventHandler((_,e)=>{
            var hit=editing?edge:Tiny?Edge.None:EdgeAt(e.GetPosition(this),ActualWidth,ActualHeight);
            if(hit==Edge.None&&!editing)return;
            e.Cursor=hit==Edge.None?Cursors.SizeAll:EdgeCursor(hit);e.Handled=true;
        }),true);
        PreviewMouseLeftButtonDown+=(_,e)=>{
            if(Minimal&&e.ClickCount==2&&!targetHead.IsMouseOver){e.Handled=true;ExpandCard();return;}
            var hit=Tiny?Edge.None:EdgeAt(e.GetPosition(this),ActualWidth,ActualHeight);
            if(hit==Edge.None&&Interactive(e.OriginalSource as DependencyObject))return;
            e.Handled=true;
            if(hit!=Edge.None&&e.ClickCount==2){AutoSizeCard();return;}
            BeginResize(hit,Forms.Cursor.Position);
            if(!CaptureMouse())editing=false;
        };
        PreviewMouseLeftButtonUp+=(_,e)=>{
            if(!editing)return;
            e.Handled=true;ResizeTo(Forms.Cursor.Position);FinishResize();
        };
        LostMouseCapture+=(_,_)=>{if(editing)FinishResize();};
    }
    internal void BeginResize(Edge hit,D.Point at){
        foldOrigin=null;initial=Native.Bounds(this);origin=at;edge=hit;editing=true;
        work=Native.Work(at);scale=VisualTreeHelper.GetDpi(this).DpiScaleX;
    }
    internal void ResizeTo(D.Point at){
        if(!editing)return;
        int dx=at.X-origin.X,dy=at.Y-origin.Y;
        if(dx==0&&dy==0)return;
        if(edge==Edge.None){
            work=Native.Work(at);
            detached=Native.Fit(work,initial.Left+dx,initial.Top+dy,initial.Width,initial.Height);
            Native.Move(this,detached.Value);if(O.Bubble)Reflow();return;
        }
        bool l=edge.HasFlag(Edge.Left),t=edge.HasFlag(Edge.Top);
        int w=initial.Width+(l?-dx:edge.HasFlag(Edge.Right)?dx:0);
        int h=initial.Height+(t?-dy:edge.HasFlag(Edge.Bottom)?dy:0);
        if(l||edge.HasFlag(Edge.Right)){
            int max=l?initial.Right-work.Left:work.Right-initial.Left;
            var width=Math.Clamp(Math.Round(Math.Min(max,w)/scale),220,900);
            if(Transient)temporary=SizePreset with{Width=width};else O.Width=width;
        }
        if(t||edge.HasFlag(Edge.Bottom)){
            int max=t?initial.Bottom-work.Top:work.Bottom-initial.Top;
            var height=Math.Clamp(Math.Round(Math.Min(max,h)/scale),140,4096);
            if(Transient)temporary=SizePreset with{Automatic=false,Height=height};else{O.AutoHeight=false;O.CardHeight=height;}
        }
        Reflow();
        var next=Native.Bounds(this);
        detached=Native.Fit(work,l?initial.Right-next.Width:initial.Left,t?initial.Bottom-next.Height:initial.Top,next.Width,next.Height);
        Native.Move(this,detached.Value);
    }
    internal void FinishResize(){
        editing=false;if(Mouse.Captured==this)ReleaseMouseCapture();
        if(O.FixedCard)FixPosition(true);
        if(edge!=Edge.None||O.FixedCard)vm.Flush();
        RequestLayout();
    }
}
