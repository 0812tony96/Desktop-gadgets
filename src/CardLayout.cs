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
    public void Follow(Window owner){anchor=owner;detached=null;RequestLayout();}
    internal void FixPosition(bool fixedPosition){
        O.FixedCard=fixedPosition;
        if(fixedPosition&&IsVisible){var p=Native.Bounds(this);O.CardX=p.Left;O.CardY=p.Top;}
        else{O.CardX=O.CardY=null;detached=null;}
    }
    internal void AutoSizeCard(){O.AutoHeight=true;detached=null;vm.Apply();Reflow();}
    static void Slot(UIElement element,int row,int column){
        Grid.SetRow(element,row);Grid.SetColumn(element,column);
    }
    internal bool Horizontal=> (O.Layout==2||O.Layout==3&&O.SideBySide)&&Width-2*O.Inset>=342;
    void ArrangeFields(double bodyWidth,bool compact){
        bool side=Horizontal&&!compact;
        source.ShowIf(!compact);middle.ShowIf(!compact);expand.ShowIf(compact);lesson.ShowIf(O.Learning);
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
        bool narrow=bodyWidth<202;
        go.Width=narrow?27:50;go.Margin=new(-24,0,0,0);
        go.Content=narrow?Ui.Glyph(vm.Output==""?"translate":"reload","White"):vm.Output==""?(object)new TextBlock{Text="翻譯",Foreground=Brushes.White,FontSize=13}:Ui.Glyph("reload","White");
        go.ShowIf(!compact&&bodyWidth>=168);
        toolbar.ShowIf(!compact||O.Learning);
        if(!toolbar.IsVisible&&compact)result.ToolTip="雙擊譯文即可展開，按 Esc 關閉";
        else result.ToolTip=null;
        if(bodyWidth<180){star.Width=more.Width=pin.Width=preferences.Width=close.Width=25;}
        else star.Width=more.Width=pin.Width=preferences.Width=close.Width=27;
    }
    // Let WPF measure the two editors in a single scrolling document. The
    // surrounding window limits its viewport, leaving the toolbar outside it.
    void FitText(){
        foreach(var box in new[]{input,output}){
            box.MinHeight=Math.Ceiling(box.FontSize*1.5+6);
        }
    }
    internal void Reflow(){
        if(!IsVisible||reflowing||anchor==null)return;
        reflowing=true;
        try{
            var a=Native.Bounds(anchor);
            var center=new D.Point(a.Left+a.Width/2,a.Top+a.Height/2);
            D.Point? pos=detached??(O.FixedCard&&O.CardX is int x&&O.CardY is int y?new D.Point(x,y):null);
            var bounds=editing?work:Native.Work(pos??center);
            double k=VisualTreeHelper.GetDpi(this).DpiScaleX;
            double maxH=bounds.Height/k;
            bool compact=(O.Layout==0||!O.ShowSource)&&!manual&&(vm.Output!=""||preview);
            Width=Math.Clamp(O.Width,220,Math.Max(220,Math.Min(900,bounds.Width/k)));
            double margin=O.OuterShadow&&!O.Glass?6:0;
            double pointer=O.Bubble&&!O.Glass?8:0;
            double pad=Math.Min(O.Inset,(Width-170-2*margin-pointer)/2);
            double inner=Width-2*(pad+margin)-pointer;
            body.Padding=new Thickness(pad);
            body.CornerRadius=new CornerRadius(O.Radius);
            var bg=O.CustomColors?Ui.Brush(O.Background):Ui.Dark?Ui.Get("Panel").Clone():Ui.Brush("#F7F8FD");
            bg.Opacity=O.CardOpacity/100;body.Background=tail.Fill=bg;
            body.Effect=margin>0?new DropShadowEffect{Opacity=.18,ShadowDepth=1,BlurRadius=6,Color=Colors.Black}:null;
            tail.ShowIf(pointer>0);
            ArrangeFields(inner,compact);
            double limit=O.AutoHeight?Math.Max(140,maxH*.6):Math.Clamp(O.CardHeight,140,Math.Max(140,maxH));
            FitText();
            MinHeight=140;MaxHeight=limit;
            if(O.AutoHeight){
                Height=double.NaN;
                SizeToContent=SizeToContent.Height;
            }else{
                SizeToContent=SizeToContent.Manual;
                Height=limit;
            }
            UpdateLayout();
            int pw=(int)Math.Round(Width*k),ph=(int)Math.Round(ActualHeight*k);
            int gap=(int)Math.Round(O.Gap*k);
            var p=pos.HasValue?Native.Fit(bounds,pos.Value.X,pos.Value.Y,pw,ph):Native.Placement(a,bounds,pw,ph,gap,O.Direction);
            bool left=p.X>=a.Right;
            body.Margin=new Thickness(margin+(left?pointer:0),margin,margin+(left?0:pointer),margin);
            tail.Margin=new(margin);tail.HorizontalAlignment=left?HorizontalAlignment.Left:HorizontalAlignment.Right;
            tail.Data=Geometry.Parse(left?"M10 0L0 9L10 18Z":"M0 0L10 9L0 18Z");
            UpdateLayout();
            if(!editing){
                var b=Native.Bounds(this);
                if(b.Width>0&&b.Height>0){
                    p=pos.HasValue?Native.Fit(bounds,pos.Value.X,pos.Value.Y,b.Width,b.Height):Native.Placement(a,bounds,b.Width,b.Height,gap,O.Direction);
                }
                if(b.Location!=p)Native.Move(this,p);
            }
            if(O.Glass||glassOn){Native.Glass(this,O.Glass,O.Radius);glassOn=O.Glass;}
        }finally{reflowing=false;}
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
            var hit=editing?edge:EdgeAt(e.GetPosition(this),ActualWidth,ActualHeight);
            if(hit==Edge.None&&!editing)return;
            e.Cursor=hit==Edge.None?Cursors.SizeAll:EdgeCursor(hit);e.Handled=true;
        }),true);
        PreviewMouseLeftButtonDown+=(_,e)=>{
            var hit=EdgeAt(e.GetPosition(this),ActualWidth,ActualHeight);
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
        initial=Native.Bounds(this);origin=at;edge=hit;editing=true;
        work=Native.Work(at);scale=VisualTreeHelper.GetDpi(this).DpiScaleX;
    }
    internal void ResizeTo(D.Point at){
        if(!editing)return;
        int dx=at.X-origin.X,dy=at.Y-origin.Y;
        if(dx==0&&dy==0)return;
        if(edge==Edge.None){
            work=Native.Work(at);
            detached=Native.Fit(work,initial.Left+dx,initial.Top+dy,initial.Width,initial.Height);
            Native.Move(this,detached.Value);return;
        }
        bool l=edge.HasFlag(Edge.Left),t=edge.HasFlag(Edge.Top);
        int w=initial.Width+(l?-dx:edge.HasFlag(Edge.Right)?dx:0);
        int h=initial.Height+(t?-dy:edge.HasFlag(Edge.Bottom)?dy:0);
        if(l||edge.HasFlag(Edge.Right)){
            int max=l?initial.Right-work.Left:work.Right-initial.Left;
            O.Width=Math.Clamp(Math.Round(Math.Min(max,w)/scale),220,900);
        }
        if(t||edge.HasFlag(Edge.Bottom)){
            int max=t?initial.Bottom-work.Top:work.Bottom-initial.Top;
            O.AutoHeight=false;O.CardHeight=Math.Clamp(Math.Round(Math.Min(max,h)/scale),140,4096);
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
