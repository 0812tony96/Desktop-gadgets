using System.Diagnostics;
using System.Text.Json;
namespace FloatTranslate;

partial class Card{
    internal bool ToolsVisible=>toolbar.IsVisible&&toolbar.Opacity>.98;
    internal bool ToolsHidden=>toolbar.Opacity<.01;
    internal bool RetryVisible=>retry.IsVisible;
    internal bool Waiting=>note.Text.Contains("稍候");
    internal bool Counting=>timeout.IsEnabled;
    internal void TestExpand()=>ExpandCard();
    internal void TestEnter()=>RefreshToolbar(true);
    internal void TestSelection(bool select)=>output.Select(0,select?1:0);
}
partial class FloatWindow{
    internal void EnableMonitor()=>monitor.Start();
}
static partial class Checks{
    internal static async Task Idle(){
        File.WriteAllText(Report,DateTimeOffset.Now+"\n");
        var m=new TranslatorViewModel();
        m.O.Assign(new Options{Hotkey="Ctrl+Alt+F10",Fullscreen=false,Topmost=false,SleepSeconds=0});
        var w=new FloatWindow(m,true);w.Show();w.EnableMonitor();
        await Task.Delay(3500);
        using var proc=Process.GetCurrentProcess();
        async Task Sample(string label,int count){
            proc.Refresh();var baseline=proc.TotalProcessorTime;
            var watch=Stopwatch.StartNew();
            long low=proc.WorkingSet64,high=low;
            for(int i=0;i<count;i++){
                await Task.Delay(5000);proc.Refresh();
                low=Math.Min(low,proc.WorkingSet64);high=Math.Max(high,proc.WorkingSet64);
                Log($"WS {label} {watch.Elapsed.TotalSeconds:F1}s {proc.WorkingSet64/1048576d:F1} MiB private {proc.PrivateMemorySize64/1048576d:F1} MiB");
            }
            Log($"PERF {label} {watch.Elapsed.TotalSeconds:F1}s {(proc.TotalProcessorTime-baseline).TotalSeconds*100/watch.Elapsed.TotalSeconds/Environment.ProcessorCount:F3}% of {Environment.ProcessorCount} CPUs, working set {low/1048576d:F1}..{high/1048576d:F1} MiB");
        }
        await Sample("idle",24);w.Hide();await Sample("hidden",6);
        w.Finish();
    }
    sealed class SlowEngine:ITranslator{
        public async Task<Result> Translate(string s,string f,string t,CancellationToken ct){
            await Task.Delay(3700,ct);return new("早安","en");
        }
    }
    static async Task ExperienceTests(FloatWindow w,bool full){
        var m=w.VM;var o=m.O;var c=w.Card;
        var original=JsonSerializer.Serialize(o);
        o.Assign(new Options{Pin=true,Theme=1,Motion=true,Size=96,History=false,Hotkey="Ctrl+Alt+F9"});
        var area=Forms.Screen.PrimaryScreen!.WorkingArea;
        o.X=area.Left+area.Width/3;o.Y=area.Top+area.Height/3;
        m.Apply();await Task.Delay(250);
        var k=VisualTreeHelper.GetDpi(w).DpiScaleX;
        void Pair(string left,string right)=>m.Restore(new(0,"","en","zh-TW",left,right,false));
        Pair("How are you today?","今天過得如何？");o.ChangeLayout(4);c.Open(w,false);
        await Task.Delay(260);
        SaveFrame(Raster(c,k),"ultra");Log("TINY "+c.Metrics);
        Check(c.ActualWidth is >=119 and <220&&c.ActualHeight is >=41 and <58&&!c.ToolsVisible,"ultra has independent dimensions and two inline actions");
        Pair("Hi","嗨");await Task.Delay(130);
        Check(Math.Abs(c.ActualWidth-120)<1,"ultra lower width bound");
        Pair("Travel",string.Concat(Enumerable.Repeat("今天過得如何？",20)));await Task.Delay(170);
        Check(Math.Abs(c.ActualWidth-320)<1&&c.ActualHeight>75,"ultra caps width and wraps");
        c.TestExpand();await Task.Delay(150);
        Check(c.ToolsVisible&&c.ActualWidth>=220&&o.Layout==4,"expand without overwriting mode");
        Pair("How are you today?","今天過得如何？");
        bool all=true;
        foreach(int layout in new[]{0,1,2,3,4}){
            c.SwitchLayout(layout);await Task.Delay(130);
            all&=Corners(Raster(c,k))&&c.FitsControls()&&c.Horizontal==(layout==2);
        }
        Check(all,"all five modes clean corners, no toolbar overlap and orientation");
        c.SwitchLayout(1);o.ToolbarMode=1;m.Apply();c.Open(w,false);
        await Task.Delay(250);var before=Native.Bounds(c);
        await Task.Delay(1680);
        Log("SMART "+c.Metrics);Check(c.ToolsHidden&&Native.Bounds(c)==before,"toolbar delayed fade leaves bounds untouched");
        SaveFrame(Raster(c,k),"hidden");c.TestEnter();await Task.Delay(210);
        Check(c.ToolsVisible&&Native.Bounds(c)==before,"toolbar 150ms fade in");
        o.ToolbarMode=2;m.Apply();await Task.Delay(100);Log("HIDE "+c.Metrics);Check(!c.ToolsVisible&&c.ActualHeight<before.Height/k,"permanently hide toolbar");
        o.ToolbarMode=0;o.Bubble=true;
        bool bubble=true;
        foreach(int direction in new[]{1,2,3,4}){
            o.Direction=direction;m.Apply();await Task.Delay(180);
            var b=Raster(c,k);
            SaveFrame(b,"bubble"+direction);
            int x=direction==1?3:direction==2?b.PixelWidth-4:b.PixelWidth/2;
            int y=direction==3?3:direction==4?b.PixelHeight-4:b.PixelHeight/2;
            bubble&=Corners(b)&&Alpha(b,x,y)>150;
        }
        Check(bubble,"connected tail faces character on all four sides");
        o.Direction=1;o.Bubble=false;m.Apply();await Task.Delay(180);
        var pet=Native.Bounds(w);var bounds=Native.Bounds(c);
        double actual=(bounds.Left-pet.Left)/k-w.Art.Ink().Right;
        Check(Math.Abs(actual-o.Gap)<1.6&&bounds.Left<pet.Right,"gap from visible ink "+actual.ToString("F1")+" DIP");
        o.Plain=true;m.Apply();await Task.Delay(160);
        Check(c.ActualHeight<65&&!c.ToolsVisible,"plain text style hides chrome");o.Plain=false;
        m.Apply();await Task.Delay(120);
        var orig=Native.Bounds(c);var origin=Native.Bounds(w).Location;
        Native.Move(w,new(origin.X+36,origin.Y));c.OnPetMove(w);await Task.Delay(150);
        bool follows=Native.Bounds(c).Left==orig.Left+36;
        c.FixPosition(true);Native.Move(w,origin);c.OnPetMove(w);await Task.Delay(150);
        Check(follows&&Native.Bounds(c).Left==orig.Left+36,"follow pet and respect fixed card coordinates");
        c.FixPosition(false);
        o.Smart=true;o.Width=337;o.CardHeight=248;o.AutoHeight=false;
        bool smart=true;
        foreach(var (txt,id) in new[]{("Apple",4),("Hello, world",0),(new string('A',70),1),(new string('B',250),2)}){
            Pair(txt,"測試");c.Open(w,false);await Task.Delay(140);
            smart&=o.Pick(txt)==id&&Math.Abs(c.ActualWidth-(id switch{4=>120,0=>230,1=>337,_=>560}))<2;
        }
        Check(smart&&o.Width==337&&o.CardHeight==248&&!o.AutoHeight,"smart presets preserve manual dimensions");
        o.Smart=false;o.ResetSize();
        c.Hide();
        var stage=new Window{Width=276,Height=246,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            ShowActivated=false,ShowInTaskbar=false,Topmost=true,Background=Ui.Brush("#EFF2FA")};
        stage.Show();w.Topmost=false;w.Topmost=true;
        var wr=Native.Bounds(w);var canvas=Native.Bounds(stage);
        Native.Move(stage,new(wr.Left+(wr.Width-canvas.Width)/2,wr.Top-(int)(72*k)));
        canvas=Native.Bounds(stage);
        var drag=(DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs),System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,
            null,[new DataObject(DataFormats.UnicodeText,"Good morning"),DragDropKeyStates.None,DragDropEffects.Copy,w,new Point(40,40)],null)!;
        drag.RoutedEvent=DragDrop.PreviewDragEnterEvent;w.RaiseEvent(drag);
        await Task.Delay(360);
        Check(w.DropHint.IsVisible&&Corners(Raster(w,k)),"drop guidance and transparent pet");
        if(w.DropHint.IsVisible){
            var allowed=new[]{Native.Handle(stage),Native.Handle(w),((HwndSource)PresentationSource.FromVisual(w.DropHint)).Handle};
            bool clear=true;
            for(int y=canvas.Top+4;clear&&y<canvas.Bottom-4;y+=5)
                for(int x=canvas.Left+4;x<canvas.Right-4;x+=5)
                    if(!allowed.Contains(WindowFromPoint(new(x,y)))){clear=false;break;}
            if(clear){
                using var capture=new D.Bitmap(canvas.Width-8,canvas.Height-8);
                using(var g=D.Graphics.FromImage(capture))g.CopyFromScreen(canvas.Left+4,canvas.Top+4,0,0,capture.Size);
                capture.Save(Paths.FileAt("drag.png"),D.Imaging.ImageFormat.Png);
                Log("SURFACE drop preview captured on test backdrop");
            }else Log("SKIP drop preview obscured");
        }
        w.Feedback(false);stage.Close();
        Check(FloatWindow.ReadDrop(new DataObject("text/html","<b>Hello &amp; 你好</b>"))=="Hello & 你好","HTML text and entities");
        o.Gestures=[1,0,9,10,7,8];o.Alpha=75;
        w.RunGesture(2);w.RunGesture(3);w.RunGesture(4);w.RunGesture(5);
        Check(o.Size==100&&o.Alpha==80&&o.Selected!=0&&o.Layout==2,"gesture dispatch changes size opacity skin and mode");
        w.RunGesture(5,-1);o.Selected=0;o.Alpha=100;m.Apply();
        if(full){
            m.Input="Wait for this";var slow=m.Translate(new SlowEngine());c.Open(w,false);
            await Task.Delay(3250);Check(c.Waiting&&m.Busy&&c.IsVisible,"long request waiting indicator");await slow;
            m.Input="Offline retry";await m.Translate(new Down());await Task.Delay(100);
            Check(c.RetryVisible&&m.Failed,"retry control after failure");
            Pair("Good morning, how are you today?","早安，今天過得如何？");c.Open(w,false);
            var voice=(OfflineVoice)m.Voice;
            o.SpeechRates=[.75,1.25];
            foreach(bool src in new[]{true,false}){
                c.ToggleSpeech(src);await Until(()=>voice.Played>50||!voice.Active,4500);
                bool playing=voice.Active&&voice.Original==src&&voice.Played>0;
                bool rates=true;
                foreach(double rate in Options.Rates){o.SpeechRates[src?0:1]=rate;voice.Update();rates&=Math.Abs(voice.Speed-rate)<.01;}
                c.ToggleSpeech(src);
                Check(playing&&rates&&!voice.Active,"speaker stop and six rates "+(src?"source":"target"));
            }
            c.SwitchLayout(4);await m.Speak(true);
            await Until(()=>voice.Played>50||!voice.Active,4500);
            bool autoOriginal=voice.Active&&voice.Original==true;
            c.ToggleSpeech(false);
            Check(autoOriginal&&!voice.Active,"ultra single visible speaker stops original speech");
            c.SwitchLayout(1);
            o.Seconds=1;o.Pin=true;m.Apply();c.Open(w,false);await Task.Delay(1350);
            bool paused=c.IsVisible&&c.Counting;o.Pin=false;c.TestSelection(true);await Task.Delay(1220);
            paused&=c.IsVisible;c.TestSelection(false);await Task.Delay(1520);
            Check(paused&&!c.IsVisible,"pause close for pin and selection then resume");
            await ProbeDataObject();
        }
        o.Assign(JsonSerializer.Deserialize<Options>(original)!);m.Apply();c.Hide();m.Flush();
    }
}
