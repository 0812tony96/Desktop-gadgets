using System.Windows.Media.Animation;
namespace FloatTranslate;
partial class Options{
    public bool HistoryBar {get;set;}=true;
    public bool FoldToolbar {get;set;}
}
partial class Card
{
    readonly Border toolSlot=new(){Height=34,ClipToBounds=true};
    readonly StackPanel ribbon=Ui.Row();
    readonly Button older=IconButton("previous","上一筆（Alt + ←）",()=>{}),
        newer=IconButton("next","下一筆（Alt + →）",()=>{}),
        number=Ui.Btn("",()=>{},"",false,"最近翻譯");
    long lastRow=-1;
    internal string Counter=>number.Content is TextBlock t?t.Text:"";
    internal bool MoveHistory(int direction,long id=0,int? epoch=null){
        if(!vm.Browse(direction==0?id:vm.Row,direction,epoch))return false;
        manual=false;temporary=null;scroll.ScrollToTop();output.ScrollToHome();StartCountdown();Render();return true;
    }
    void PopulateRecent(ItemsControl list){
        var epoch=vm.Archive.Epoch;
        list.Items.Add(Command("回到最新翻譯",()=>MoveHistory(0)));
        list.Items.Add(new Separator());
        foreach(var entry in vm.Archive.Latest()){
            long id=entry.Id;
            string line=entry.Input.ReplaceLineEndings(" ").Trim();
            if(line.Length>32)line=line[..32]+"…";
            list.Items.Add(Command(line.Replace("_","__"),()=>MoveHistory(0,id,epoch),vm.Row==id,entry.Star?"star":null));
        }
    }
    void InitNavigation(){
        ribbon.HorizontalAlignment=HorizontalAlignment.Center;
        ribbon.Margin=new(0,4,0,0);
        older.Click+=(_,_)=>MoveHistory(-1);newer.Click+=(_,_)=>MoveHistory(1);
        number.Padding=new(8,3,8,3);
        number.Click+=(_,_)=>{var m=new ContextMenu();PopulateRecent(m);ShowMenu(m,number,false);};
        ribbon.Children.Add(older);ribbon.Children.Add(number);ribbon.Children.Add(newer);
        vm.HistoryChanged+=()=>{lastChoice=null;lastRow=-1;UpdateNavigation();};
        PreviewKeyDown+=(_,e)=>{
            var key=e.Key==Key.System?e.SystemKey:e.Key;
            if(Keyboard.Modifiers!=ModifierKeys.Alt||key is not (Key.Left or Key.Right))return;
            e.Handled=true;MoveHistory(key==Key.Left?-1:1);
        };
        PreviewMouseDown+=(_,e)=>{
            if(e.ChangedButton is not (MouseButton.XButton1 or MouseButton.XButton2))return;
            e.Handled=true;MoveHistory(e.ChangedButton==MouseButton.XButton1?-1:1);
        };
        toolSlot.SizeChanged+=(_,_)=>{if(!reflowing&&!editing)RequestLayout();};
        IsVisibleChanged+=(_,_)=>{if(!IsVisible){foldOrigin=null;toolSlot.BeginAnimation(HeightProperty,null);}};
    }
    void UpdateNavigation(){
        bool show=O.HistoryBar&&!Minimal&&vm.Row!=0;
        if(!show){lastRow=-1;ribbon.ShowIf(false);return;}
        if(lastRow==vm.Row)return;
        var (at,count)=vm.Archive.Position(vm.Row);
        lastRow=vm.Row;
        number.Content=Ui.Label($"{at} / {count}",12,"Muted",true);
        older.IsEnabled=at>1;newer.IsEnabled=at<count;
        ribbon.ShowIf(count>1);
    }
    D.Point? foldOrigin;
    bool CanFold=>O.FoldToolbar&&O.ToolbarMode==1&&!O.Pin&&!O.FixedCard&&SizePreset.Automatic&&!Minimal;
    void Fold(bool hidden){
        double target=hidden&&CanFold?0:34;
        if((double)toolSlot.GetAnimationBaseValue(HeightProperty)==target)return;
        double start=toolSlot.Height;
        toolSlot.BeginAnimation(HeightProperty,null);
        if(IsVisible&&foldOrigin==null)foldOrigin=Native.Bounds(this).Location;
        toolSlot.Height=target;
        if(O.Motion&&!O.Static&&IsVisible){
            var motion=new DoubleAnimation(start,target,TimeSpan.FromMilliseconds(175)){
                EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop};
            motion.Completed+=(_,_)=>{if(!toolHidden)foldOrigin=null;RequestLayout();};
            toolSlot.BeginAnimation(HeightProperty,motion);
        }else if(!hidden)foldOrigin=null;
        RequestLayout();
    }
}
