using System.Windows.Media.Animation;
using System.Windows.Controls.Primitives;
namespace FloatTranslate;

partial class Card
{
    int? forced;
    CardDimensions? temporary;
    string? lastChoice;
    int picked;
    int Choice{
        get{
            if(forced.HasValue)return forced.Value;
            if(!O.Smart||preview||manual||vm.Input=="")return O.Layout;
            if(lastChoice!=vm.Input){lastChoice=vm.Input;picked=O.Pick(lastChoice);}
            return picked;
        }
    }
    bool Learning=>Choice==5||O.Learning;
    bool Tiny=>!manual&&Choice==4;
    bool Minimal=>Tiny||O.Plain&&!manual&&Choice!=5&&(vm.Output!=""||preview);
    int LayoutId=>Choice==5||manual&&Choice is 4 or 0?1:Choice;
    CardDimensions SizePreset=>temporary??O.Preset(LayoutId);
    internal void SwitchLayout(int layout){
        O.ChangeLayout(layout);manual=vm.Input==""&&vm.Output=="";
        forced=layout;temporary=null;detached=null;vm.Apply();
    }
    void ExpandCard(){
        manual=true;forced=1;temporary=null;Render();
    }
    readonly DispatcherTimer hideTools=new(){Interval=TimeSpan.FromMilliseconds(1500)};
    readonly DispatcherTimer activity=new(){Interval=TimeSpan.FromMilliseconds(160)};
    readonly Dictionary<bool,Button> speakers=new();
    readonly StackPanel waves=Ui.Row(),miniWave=Ui.Row();
    bool menuActive,keyboardUse,toolHidden,waiting;
    long lastInput,previousTick,started;
    double remaining,lastSeconds;
    int beat;
    bool KeepTools=>keyboardUse||IsMouseOver||MenuOpen()||vm.Voice.Active||editing;
    void ShowTools(bool show){
        Fold(!show);
        if(toolHidden==!show)return;
        toolHidden=!show;
        toolbar.IsHitTestVisible=show;
        toolbar.BeginAnimation(OpacityProperty,null);
        toolbar.Opacity=show?1:0;
        if(O.Motion&&!O.Static&&IsVisible)toolbar.BeginAnimation(OpacityProperty,
            new DoubleAnimation(show?0:1,show?1:0,TimeSpan.FromMilliseconds(150)){FillBehavior=FillBehavior.Stop});
    }
    void RefreshToolbar(bool restart=false){
        bool enabled=!Minimal&&O.ToolbarMode!=2;
        toolSlot.ShowIf(enabled);toolbar.ShowIf(enabled);Fold(enabled&&toolHidden);
        if(restart)hideTools.Stop();
        if(!enabled||O.ToolbarMode!=1||KeepTools||!IsVisible){
            hideTools.Stop();ShowTools(true);return;
        }
        if(restart)ShowTools(true);
        if(!toolHidden&&!hideTools.IsEnabled)hideTools.Start();
    }
    void StartCountdown(){
        timeout.Stop();previousTick=Environment.TickCount64;lastSeconds=O.Seconds;remaining=O.Seconds*1000;
        if(remaining>0&&IsVisible&&!preview)timeout.Start();
    }
    void InitExperience(){
        for(int i=0;i<5;i++)waves.Children.Add(new Border{Width=2,Height=5,CornerRadius=new(1),Margin=new(1,0,1,0)}.Res(Border.BackgroundProperty,"Accent"));
        for(int i=0;i<3;i++)miniWave.Children.Add(new Border{Width=1.5,Height=4,CornerRadius=new(1),Margin=new(.5,0,.5,0)}.Res(Border.BackgroundProperty,"Accent"));
        miniWave.Height=17;miniWave.VerticalAlignment=VerticalAlignment.Center;
        waves.Width=24;waves.Height=20;waves.VerticalAlignment=VerticalAlignment.Center;
        hideTools.Tick+=(_,_)=>{hideTools.Stop();if(!KeepTools)ShowTools(false);else RefreshToolbar();};
        MouseEnter+=(_,_)=>{keyboardUse=false;RefreshToolbar(true);};
        MouseLeave+=(_,_)=>{keyboardUse=false;RefreshToolbar(true);};
        PreviewMouseDown+=(_,_)=>keyboardUse=false;
        PreviewKeyDown+=(_,e)=>{
            keyboardUse=true;lastInput=Environment.TickCount64;RefreshToolbar(true);
            if(e.Key==Key.Apps||e.Key==Key.F10&&Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)){e.Handled=true;More(true);}
        };
        LostKeyboardFocus+=(_,_)=>{keyboardUse=false;RefreshToolbar();};
        PreviewMouseRightButtonUp+=(_,e)=>{
            if(speakers.Values.Any(b=>b.IsMouseOver))return;
            if(!Minimal&&O.ToolbarMode!=2&&(input.IsMouseOver||output.IsMouseOver||wordBox.IsMouseOver))return;
            e.Handled=true;More(true);
        };
        timeout.Interval=TimeSpan.FromMilliseconds(125);
        timeout.Tick+=(_,_)=>{
            long now=Environment.TickCount64,elapsed=now-previousTick;previousTick=now;
            if(O.Seconds<=0||!IsVisible){timeout.Stop();return;}
            if(IsMouseOver||MenuOpen()||vm.Voice.Active||editing||O.Pin||preview||vm.Busy||input.SelectionLength>0||output.SelectionLength>0||
               wordBox.SelectionLength>0||now-lastInput<1200||Mouse.Captured!=null)return;
            remaining-=elapsed;if(remaining<=0)Dismiss();
        };
        vm.SettingsChanged+=()=>{lastChoice=null;if(vm.Output!=""&&lastSeconds!=O.Seconds)StartCountdown();};
        activity.Tick+=(_,_)=>{
            beat++;
            if(vm.Busy)StatusTick();
            if(vm.Voice.Active&&!vm.Voice.Paused&&O.Motion&&!O.Static){
                if(Minimal)for(int i=0;i<3;i++)((Border)miniWave.Children[i]).Height=3+Math.Abs(8*Math.Sin(beat+i));
                for(int i=0;i<waves.Children.Count;i++)((Border)waves.Children[i]).Height=4+Math.Abs(11*Math.Sin(beat+i));
            }
        };
        IsVisibleChanged+=(_,_)=>{
            if(IsVisible){UpdateStatus();RefreshToolbar(true);}
            else{activity.Stop();hideTools.Stop();timeout.Stop();}
        };
    }
    void StatusTick(){
        bool wasLong=note.Text.Contains("稍候");
        note.Text=(Environment.TickCount64-started>=3000?"仍在翻譯，請稍候":"翻譯中")+
            (O.Motion&&!O.Static?new string('·',beat%4):"…");
        if(wasLong!=note.Text.Contains("稍候"))RequestLayout();
    }
    void UpdateStatus(){
        if(!vm.Busy&&vm.Output=="")timeout.Stop();
        if(vm.Busy&&!waiting){started=Environment.TickCount64;beat=0;timeout.Stop();}
        waiting=vm.Busy;
        if(waiting)StatusTick();else note.Text=Minimal&&vm.Notice.StartsWith("已複製")?"":vm.Notice;
        note.ShowIf(note.Text!="");retry.ShowIf(vm.Failed);
        activity.IsEnabled=IsVisible&&(waiting||vm.Voice.Active&&!vm.Voice.Paused&&O.Motion&&!O.Static);
    }
    Button Speaker(bool original){
        var b=IconButton("sound",original?"朗讀原文":"朗讀譯文",()=>ToggleSpeech(original));
        speakers[original]=b;
        b.PreviewMouseRightButtonUp+=(_,e)=>{e.Handled=true;SpeechMenu(original);};
        return b;
    }
    bool CanStop(bool src)=>vm.Voice.Active&&(vm.Voice.Original==src||!src&&Minimal);
    internal void ToggleSpeech(bool original){
        if(CanStop(original))vm.Voice.Stop();else _=vm.Speak(original);
    }
    void RefreshSpeakers(){
        foreach(var (src,b) in speakers){
            bool playing=CanStop(src);
            var icon=Ui.Glyph(playing?"stop":"sound",playing?"Accent":"Muted",playing);
            if(playing&&!src&&Minimal){
                if(miniWave.Parent is Panel parent)parent.Children.Remove(miniWave);
                icon.Width=icon.Height=13;
                b.Content=Ui.Row(icon,miniWave);
            }else b.Content=icon;
            b.ToolTip=(playing?"停止朗讀":src?"朗讀原文":"朗讀譯文")+"（右鍵調整語速及聲音）";
        }
        audio.ShowIf(vm.Voice.Active&&!Minimal);
        RefreshToolbar();
    }
    static MenuItem Command(string text,Action action,bool selected=false,string? icon=null){
        var item=new MenuItem{Header=text,IsChecked=selected};
        if(icon!=null)item.Icon=Ui.Glyph(icon,"Muted");
        item.Click+=(_,_)=>action();return item;
    }
    void ShowMenu(ContextMenu menu,FrameworkElement target,bool pointer){
        menu.PlacementTarget=target;menu.Placement=pointer?PlacementMode.MousePoint:PlacementMode.Bottom;
        menuActive=true;RefreshToolbar(true);
        menu.Closed+=(_,_)=>{menuActive=false;RefreshToolbar(true);};menu.IsOpen=true;
    }
    void SpeechMenu(bool src){
        var menu=new ContextMenu();
        int index=src?0:1;
        var code=O.Locale(src?(vm.Detected=="auto"?Languages.Guess(vm.Input):vm.Detected):vm.To);
        var profile=O.Profile(code);
        menu.Items.Add(Command("跟隨語言語速",()=>{O.SpeechRates[index]=0;vm.Apply();},O.SpeechRates[index]==0));
        foreach(double rate in Options.Rates)
            menu.Items.Add(Command(rate.ToString("0.0#")+"×",()=>{O.SpeechRates[index]=rate;vm.Apply();},rate==O.SpeechRates[index]));
        var voices=new MenuItem{Header="切換聲音"};
        voices.Items.Add(Command("自動選擇",()=>SelectVoice(""),profile.Voice==""));
        foreach(var v in OfflineVoice.Voices.Where(v=>v.Language.StartsWith(code.Split('-')[0]+"-")&&(!code.StartsWith("en-")||v.Language==code)))
            voices.Items.Add(Command(OfflineVoice.Caption(v),()=>SelectVoice(v.Id),v.Id==profile.Voice));
        menu.Items.Add(voices);
        menu.Items.Add(Command("慢速朗讀選取文字或首詞",()=>Slow(src)));
        menu.Items.Add(Command("語音設定",()=>Settings(3)));
        ShowMenu(menu,speakers[src],true);
        void SelectVoice(string id){
            profile.Voice=id;vm.Apply();
            if(vm.Voice.Active&&vm.Voice.Original==src)_=vm.Speak(src);
        }
    }
    void More(bool pointer){
        var menu=new ContextMenu();
        void Cmd(string text,string icon,Action action)=>menu.Items.Add(Command(text,action,false,icon));
        void Choices(string label,string[] names,int selected,Action<int> set){
            var parent=new MenuItem{Header=label};menu.Items.Add(parent);
            for(int i=0;i<names.Length;i++){int n=i;parent.Items.Add(Command(names[i],()=>set(n),selected==i));}
        }
        if(pointer){
            Cmd("展開完整卡片","expand",ExpandCard);
            Cmd(vm.Star?"取消收藏":"收藏","star",vm.Favorite);
            Cmd("重新翻譯","reload",()=>_=vm.Translate());
            Cmd(O.Pin?"取消釘選":"釘選","pin",()=>{O.Pin=!O.Pin;vm.Apply();});
            Cmd("複製原文","copy",()=>Copy(true));Cmd("複製譯文","copy",()=>Copy(false));
            Cmd("朗讀原文","sound",()=>ToggleSpeech(true));Cmd("朗讀譯文","sound",()=>ToggleSpeech(false));
            if(vm.Voice.Active){Cmd("暫停或繼續","pause",vm.Voice.Pause);Cmd("停止朗讀","stop",vm.Voice.Stop);}
            menu.Items.Add(new Separator());
        }
        Cmd("翻譯介面設定","gear",()=>Settings(6));
        var recentMenu=new MenuItem{Header="最近翻譯",Icon=Ui.Glyph("clock","Muted")};
        PopulateRecent(recentMenu);menu.Items.Add(recentMenu);
        if(pointer){
            Cmd("上一筆翻譯","previous",()=>MoveHistory(-1));Cmd("下一筆翻譯","next",()=>MoveHistory(1));
        }
        Cmd("歷史紀錄與收藏","clock",()=>Settings(4));
        Choices("切換介面模式",Options.Modes,LayoutId,SwitchLayout);
        Choices("字體大小",["縮小","預設","放大"],-1,i=>{
            O.Font=i==1?16:Math.Clamp(O.Font+i-1,10,36);O.SourceFont=i==1?14:Math.Clamp(O.SourceFont+i-1,10,36);vm.Apply();});
        Choices("自動朗讀",Options.ReadModes,O.AutoRead,i=>{O.AutoRead=i;vm.Apply();});
        Cmd("慢速朗讀原文","play",()=>Slow(true));Cmd("慢速朗讀譯文","play",()=>Slow(false));
        Cmd("交換語言與文字","swap",()=>{ExpandCard();vm.Swap();});
        Cmd(Learning?"關閉學習模式":"開啟學習模式","text",()=>{O.Learning=!Learning;if(Minimal||Choice==5)ExpandCard();vm.Apply();});
        menu.Items.Add(new Separator());
        if(!Minimal)Cmd("自動適應高度","expand",AutoSizeCard);
        Cmd("恢復預設尺寸","reload",()=>{if(Tiny)O.TinyMax=320;else if(LayoutId==O.Layout)O.ResetSize();else temporary=new(LayoutId switch{0=>230,2=>560,_=>280},300,true);detached=null;vm.Apply();});
        Cmd(O.FixedCard?"解除固定位置":"固定目前位置","pin",()=>{FixPosition(!O.FixedCard);vm.Apply();});
        if(pointer)Cmd("關閉卡片","close",Dismiss);
        ShowMenu(menu,pointer?this:more,pointer);
    }
}
