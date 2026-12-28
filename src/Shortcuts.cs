using static FloatTranslate.Ui;
namespace FloatTranslate;

partial class Options
{
    public static readonly string[] Defaults=["Ctrl+Alt+T","Ctrl+Alt+H","Ctrl+Alt+E","Ctrl+Alt+J","Ctrl+Alt+Q","Ctrl+Alt+S"];
    public static readonly string[] Jobs=["翻譯為預設語言","顯示或隱藏角色","指定語言翻譯 A","指定語言翻譯 B","OCR 框選翻譯","朗讀反白文字"];
    public string[] Keys {get;set;}=[..Defaults];
    public bool[] EnabledKeys {get;set;}=[true,true,true,true,true,true];
    public string[] Targets {get;set;}=["en","ja"];
    public string Shortcut(int index)=>index==0?Hotkey:Keys[index];
    public void ValidateKeys(){
        if(Keys is not {Length:6}||EnabledKeys is not {Length:6}||Targets is not {Length:2}||
           Keys.Any(x=>string.IsNullOrEmpty(x)||x.Length>96)||Targets.Any(x=>!Languages.All.ContainsKey(x)||x=="auto")||
           OcrLocale==null||OcrLocale.Length>64)throw new InvalidDataException("無效的快捷鍵或辨識設定。");
        Keys[0]=Hotkey;
    }
}
partial class FloatWindow{
    readonly int[] registered=new int[6];
    readonly string[] messages=new string[6];
    bool isolated;
    static (uint mods,int vk) ParseGesture(string text){
        try{
            if(new KeyGestureConverter().ConvertFromInvariantString(text) is KeyGesture g&&g.Modifiers!=0&&g.Key!=Key.None)
                return ((uint)g.Modifiers,KeyInterop.VirtualKeyFromKey(g.Key));
        }catch{}
        return default;
    }
    public string ShortcutState(int i)=>registered[i]!=0?"已啟用":!o.EnabledKeys[i]?"已停用":messages[i]??"尚未註冊";
    public bool SetShortcut(int i,string shortcut,bool enabled,out string error,bool initial=false){
        var handle=Native.Handle(this);
        error="";
        int old=registered[i],next=0;
        if(enabled){
            var key=ParseGesture(shortcut);
            if(key.vk==0)error="請使用 Ctrl、Alt、Shift 或 Windows 鍵搭配其他按鍵。";
            else if(Enumerable.Range(0,6).Any(j=>j!=i&&registered[j]!=0&&ParseGesture(o.Shortcut(j))==key))
                error="與另一項快捷鍵重複。";
            else if(old!=0&&ParseGesture(o.Shortcut(i))==key)return true;
            else{
                next=old==71+i?171+i:71+i;
                if(!Native.RegisterHotKey(handle,next,key.mods|0x4000,key.vk))error="這組按鍵已被系統或其他程式占用。";
            }
            if(error!=""){if(initial)messages[i]=error;return false;}
        }
        if(old!=0)Native.UnregisterHotKey(handle,old);
        registered[i]=next;messages[i]="";
        o.Keys[i]=shortcut;if(i==0)o.Hotkey=shortcut;
        o.EnabledKeys[i]=enabled;Bound=registered[0]!=0;
        if(!initial)VM.Apply();
        return true;
    }
    internal void BindAll(){
        UnbindAll();
        foreach(int i in new[]{0,4,2,3,5,1}){
            if(isolated&&i!=0){messages[i]="測試中不註冊";continue;}
            SetShortcut(i,o.Shortcut(i),o.EnabledKeys[i],out _,true);
        }
    }
    void UnbindAll(){
        for(int i=0;i<registered.Length;i++){
            if(registered[i]!=0)Native.UnregisterHotKey(Native.Handle(this),registered[i]);
            registered[i]=0;
        }
    }
    void DispatchKey(int id){
        int slot=Array.IndexOf(registered,id);
        if(slot<0||id==0)return;
        if(Preferences?.RecordingKey==true){
            Preferences.ConflictNotice();return;
        }
        if(slot==4){StartOcr();return;}
        if(selecting!=null){selecting.Cancel();return;}
        if(slot==1){if(hidden)Reveal();else Minimize();return;}
        Hotkey(slot);
    }
}
partial class SettingsWindow
{
    internal bool RecordingKey=>IsActive&&Keyboard.FocusedElement is TextBox {Tag:"record"};
    internal void ConflictNotice()=>status.Text="這組按鍵已指派給快捷操作，請改用其他組合。";
    void KeyPage(){
        Group("全域快捷鍵",Help("按一下快捷鍵欄位，再按下新的組合。Esc 取消。新鍵註冊成功後才釋放舊鍵。"),
            Help("翻譯卡片取得焦點時，可用 Alt + ← / → 或滑鼠側鍵切換紀錄。"));
        var items=new List<FrameworkElement>();
        foreach(int slot in new[]{0,2,3,4,5,1}){
            var key=Box(o.Shortcut(slot));key.Tag="record";key.Width=164;key.IsReadOnly=true;key.Padding=new(8,6,8,6);
            var state=Help(host.ShortcutState(slot));state.Width=126;state.Margin=new(12,0,0,0);
            var check=new CheckBox{IsChecked=o.EnabledKeys[slot],Content=Label(Options.Jobs[slot],13),VerticalAlignment=VerticalAlignment.Center};
            void Change(string s,bool enabled){
                if(!host.SetShortcut(slot,s,enabled,out var error)){status.Text=error;MessageBox.Show(this,error,"無法套用快捷鍵");}
                else status.Text="快捷鍵已套用";
                check.IsChecked=o.EnabledKeys[slot];key.Text=o.Shortcut(slot);state.Text=host.ShortcutState(slot);
            }
            check.Click+=(_,_)=>Change(o.Shortcut(slot),check.IsChecked==true);
            key.GotKeyboardFocus+=(_,_)=>key.Text="請按下組合鍵";
            key.LostKeyboardFocus+=(_,_)=>key.Text=o.Shortcut(slot);
            key.PreviewKeyDown+=(_,e)=>{
                e.Handled=true;var k=e.Key==Key.System?e.SystemKey:e.Key;
                if(k==Key.Escape){key.Text=o.Shortcut(slot);check.Focus();return;}
                if(k is Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)return;
                try{Change(new KeyGestureConverter().ConvertToInvariantString(new KeyGesture(k,Keyboard.Modifiers))!,true);}
                catch{status.Text="按鍵組合無效。";}check.Focus();
            };
            var reset=Btn("預設",()=>Change(Options.Defaults[slot],true),"reload");
            items.Add(Line(check,Row(key,state,reset)));
            if(slot is 2 or 3){
                var codes=Languages.All.Keys.Where(k=>k!="auto").ToArray();
                items.Add(Choose("目標語言 "+(slot==2?"A":"B"),codes.Select(Languages.Label).ToArray(),Array.IndexOf(codes,o.Targets[slot-2]),i=>o.Targets[slot-2]=codes[i]));
            }
        }
        Group("點選欄位錄製",items.ToArray());
        Group("恢復預設值",Btn("恢復全部快捷鍵",()=>{
            var failed=new List<string>();
            var old=Enumerable.Range(0,6).Select(o.Shortcut).ToArray();var enabled=o.EnabledKeys.ToArray();
            for(int i=0;i<6;i++)host.SetShortcut(i,old[i],false,out _,true);
            for(int i=0;i<6;i++)if(!host.SetShortcut(i,Options.Defaults[i],true,out _,true)){
                failed.Add(Options.Jobs[i]);host.SetShortcut(i,old[i],enabled[i],out _,true);
            }
            o.Targets=["en","ja"];Save();Navigate(8,true);
            if(failed.Count>0)status.Text="以下快捷鍵有衝突　"+string.Join("、",failed);
        },"reload"));
    }
}
