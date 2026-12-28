using System.Windows.Controls.Primitives;
using static FloatTranslate.Ui;
namespace FloatTranslate;

partial class Options
{
    public static readonly string[] Actions=["不執行任何操作","開啟手動翻譯","翻譯剪貼簿文字","開啟上一筆翻譯","朗讀上一筆原文","朗讀上一筆譯文","開啟設定","切換造型","切換翻譯模式","調整角色大小","調整角色透明度","隱藏角色"];
    public int[] Gestures {get;set;}=[1,0,0,0,0,0];
    public bool FollowPet {get;set;}=true;
    public int Alignment {get;set;}=1;
}
partial class SettingsWindow
{
    void GestureOptions(){
        string[] names=["左鍵單擊","左鍵雙擊","滑鼠中鍵","Shift + 左鍵","Ctrl + 左鍵","滑鼠滾輪"];
        var rows=names.Select((name,i)=>(FrameworkElement)Choose(name,Options.Actions,o.Gestures[i],x=>o.Gestures[i]=x)).ToList();
        rows.Add(Help("右鍵固定開啟選單。指定雙擊後，單擊會等到系統的雙擊時間結束。大小及透明度可用滾輪雙向調整，點擊則循環增加。"));
        Group("角色快速操作",rows.ToArray());
    }
}
partial class FloatWindow
{
    readonly DispatcherTimer single=new(){Interval=TimeSpan.FromMilliseconds(Forms.SystemInformation.DoubleClickTime)};
    readonly Border hint=new(){CornerRadius=new(10),Padding=new(10,6,10,6),Background=Ui.Brush("#ED302F49"),IsHitTestVisible=false};
    Popup? dropHint;
    int gesture;
    Entry? recent;
    internal Border DropHint=>hint;
    internal void Feedback(bool enter,bool valid=true){
        if(!enter){
            if(dropHint!=null)dropHint.IsOpen=false;
            near=false;Paint();return;
        }
        if(dropHint?.IsOpen==true&&near==valid)return;
        near=valid;Wake();Paint();
        hint.Child=new TextBlock{Text=valid?"放開即可翻譯":"請拖入反白文字，或使用快捷鍵",FontSize=13,Foreground=Brushes.White};
        dropHint??=new Popup{Child=hint,PlacementTarget=this,Placement=PlacementMode.Top,AllowsTransparency=true,IsHitTestVisible=false,StaysOpen=true};
        dropHint.IsOpen=true;
    }
    void SetupActions(){
        single.Tick+=(_,_)=>{single.Stop();RunGesture(0);};
        MouseDown+=(_,e)=>{if(e.ChangedButton==MouseButton.Middle){e.Handled=true;RunGesture(2);}};
        MouseWheel+=(_,e)=>{if(o.Gestures[5]!=0){e.Handled=true;RunGesture(5,Math.Sign(e.Delta));}};
        VM.Completed+=()=>recent=new(VM.Row,"",VM.Detected,VM.To,VM.Input,VM.Output,VM.Star);
        IsVisibleChanged+=(_,_)=>{if(!IsVisible){single.Stop();Feedback(false);}};
    }
    void Press(MouseButtonEventArgs e){
        gesture=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?3:Keyboard.Modifiers.HasFlag(ModifierKeys.Control)?4:
            e.ClickCount==2&&o.Gestures[1]!=0?1:0;
        single.Stop();
    }
    void ClickAction(){
        if(gesture==0&&o.Gestures[1]!=0)single.Start();else RunGesture(gesture);
    }
    void Problem(string message){
        VM.Notice=message;VM.SetMood(Mood.Error);Card.Open(this,true);
    }
    internal void RunGesture(int slot,int delta=1){
        var action=o.Gestures[slot];
        switch(action){
            case 0:return;
            case 1:Card.Open(this,true);return;
            case 2:
                try{var text=Clipboard.GetText();if(!string.IsNullOrWhiteSpace(text)){Submit(text);return;}}catch(COMException){}
                Problem("剪貼簿沒有可讀取的文字，請重新複製。");return;
            case 3:case 4:case 5:
                Entry? entry=recent;
                try{entry??=VM.Archive.Find().FirstOrDefault();}
                catch{Problem("無法開啟本機翻譯紀錄。");return;}
                if(entry==null){Problem("尚無上一筆翻譯。");return;}
                if(VM.Input!=entry.Input||VM.Output!=entry.Output||VM.Row!=entry.Id)VM.Restore(entry);
                Card.Open(this,false);if(action!=3)_=VM.Speak(action==4);return;
            case 6:Settings(0);return;
            case 7:o.Randomize();break;
            case 8:Card.SwitchLayout((o.Layout+delta+5)%5);return;
            case 9:o.Size=slot!=5&&o.Size>=200?32:Math.Clamp(o.Size+delta*4,32,200);break;
            case 10:o.Alpha=slot!=5&&o.Alpha>=100?10:Math.Clamp(o.Alpha+delta*5,10,100);break;
            case 11:Minimize();return;
        }
        VM.Apply();Wake();
    }
}
