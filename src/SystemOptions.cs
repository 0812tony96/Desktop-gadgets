using System.IO.Compression;
using Microsoft.Win32;
using static FloatTranslate.Ui;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace FloatTranslate;

partial class Options{
    public bool StartHidden{get;set;}
    public bool Taskbar{get;set;}
    public bool Resident{get;set;}=true;
    public bool Peek{get;set;}
    public Dictionary<string,int[]> Positions{get;set;}=new();
    public void Assign(Options value){
        foreach(var p in typeof(Options).GetProperties().Where(p=>p.CanWrite))p.SetValue(this,p.GetValue(value));
    }
}
static class SystemOptions{
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool Startup(){
        using var k=Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue("FloatTranslate")!=null;
    }
    public static void Startup(bool on){
        using var k=Registry.CurrentUser.CreateSubKey(RunKey);
        if(on)k.SetValue("FloatTranslate","\""+Environment.ProcessPath+"\"");
        else k.DeleteValue("FloatTranslate",false);
    }
    static readonly JsonSerializerOptions opts=new(){MaxDepth=16,WriteIndented=true};
    public static byte[] Public(Options o){
        var node=JsonSerializer.SerializeToNode(o,opts)!.AsObject();
        foreach(string key in new[]{"Key","Region","AllowFallback"})node.Remove(key);
        return JsonSerializer.SerializeToUtf8Bytes(node,opts);
    }
    public static Options Parse(byte[] data,Options current){
        var value=JsonSerializer.Deserialize<Options>(data,opts)!;
        using var doc=JsonDocument.Parse(data);
        bool legacy=!doc.RootElement.TryGetProperty("Schema",out var schema);
        if(!legacy&&schema.GetInt32()!=2)throw new InvalidDataException();
        value.Migrate(legacy);value.UpgradeCard(!doc.RootElement.TryGetProperty("InterfaceVersion",out _));
        value.Key=current.Key;value.Region=current.Region;value.AllowFallback=false;
        if(value.Accent is <0 or >3||value.Theme is <0 or >2||value.Mode is <0 or >2||value.Engine is <0 or >1||
        value.CardOpacity is <10 or >100||value.Radius is <0 or >36||
        !Regex.IsMatch(value.Background,@"\A#[0-9a-fA-F]{6}\z")||!Regex.IsMatch(value.TextColor,@"\A#[0-9a-fA-F]{6}\z")||
        !Languages.All.ContainsKey(value.From)||!Languages.All.ContainsKey(value.To)||value.To=="auto"||value.AutoRead is <0 or >4||
        value.TimeoutSeconds is <3 or >40||value.Seconds is <0 or >120||value.Interval is <0 or >10||value.Cycles is <1 or >10||
        value.Size is <32 or >200||value.Alpha is <10 or >100||value.Rate is <.5 or >2||value.Volume is <0 or >100||
        !MotionPreset.Capture(value).Valid||value.Profiles.Values.Any(v=>v.Rate is <.5 or >2||v.Volume is <0 or >100)||
        value.Positions.Values.Any(a=>a.Length!=2)||value.Custom.Count>500||value.Builtins.Any(s=>s.Files.Count!=0)||
        value.FontName.Length>100||value.FontName.IndexOfAny([':', '/', '\\','#'])>=0||string.IsNullOrWhiteSpace(value.FontName))throw new InvalidDataException();
        foreach(var s in value.Builtins.Concat(value.Custom))Packages.Validate(s);
        foreach(var s in value.Custom){
            if(!s.Files.ContainsKey(0))throw new InvalidDataException();
            foreach(string name in s.Files.Values)if(!Regex.IsMatch(name,@"\A[a-fA-F0-9]{32}(?:[a-fA-F0-9]{32})?\.(?:png|jpg|jpeg|svg|gif|webp)\z"))throw new InvalidDataException();
        }
        return value;
    }
    static IEnumerable<string> Images(Options o)=>o.Custom.SelectMany(s=>s.Files.Values).Distinct();
    public static void Export(string path,Options o,Archive db,bool all){
        var data=Public(o);
        if(!all){File.WriteAllBytes(path,data);return;}
        Packages.Atomic(path,zip=>{
            Packages.Write(zip,"settings.json",data);
            byte[] history=JsonSerializer.SerializeToUtf8Bytes(db.Find());
            if(history.Length>64*1024*1024||data.Length>4*1024*1024)throw new InvalidDataException();
            Packages.Write(zip,"history.json",history);
            long total=data.Length+history.Length;
            foreach(string image in Images(o)){
                var bytes=File.ReadAllBytes(Artwork.Local(image));
                total+=bytes.Length;if(total>500*1024*1024)throw new InvalidDataException();
                Packages.Write(zip,image,bytes);
            }
        });
    }
    public static (Options settings,Entry[]? history) Read(string path,Options current,bool all){
        if(!all){
            if(new FileInfo(path).Length>4194304)throw new InvalidDataException();
            var prefs=Parse(File.ReadAllBytes(path),current);
            foreach(var id in Images(prefs))Artwork.Cached(id);
            return (prefs,null);
        }
        if(new FileInfo(path).Length>512L*1024*1024)throw new InvalidDataException();
        using var zip=ZipFile.OpenRead(path);
        if(zip.Entries.Count>5002||zip.Entries.Sum(e=>e.Length)>500L*1024*1024)throw new InvalidDataException();
        var entries=zip.Entries.ToDictionary(e=>e.FullName);
        var o=Parse(Packages.Read(entries["settings.json"],4194304),current);
        var history=JsonSerializer.Deserialize<Entry[]>(Packages.Read(entries["history.json"],64*1024*1024),opts)!;
        if(history.Any(e=>e.Input==null||e.Output==null||e.Time==null||e.From==null||e.To==null))throw new InvalidDataException();
        var ids=Images(o).ToArray();if(ids.Length+2!=entries.Count)throw new InvalidDataException();
        foreach(var id in ids)Packages.ImageCheck(id,Packages.Read(entries[id],20*1024*1024));
        var map=ids.ToDictionary(x=>x,x=>Artwork.Store(Packages.Read(entries[x],20*1024*1024),Path.GetExtension(x)));
        foreach(var skin in o.Custom)foreach(var(i,id)in skin.Files.ToArray())skin.Files[i]=map[id];
        return(o,history);
    }
}
partial class SettingsWindow{
    void SystemPage(){
        var login=Toggle("登入 Windows 後自動啟動（預設關閉）",SystemOptions.Startup(),on=>{
            try{SystemOptions.Startup(on);}catch{MessageBox.Show(this,"無法修改 Windows 登入啟動設定。");Navigate(5);}
        });
        Group("啟動與視窗",login,Toggle("啟動時最小化至系統匣",o.StartHidden,x=>o.StartHidden=x),
            Toggle("在工作列顯示角色",o.Taskbar,x=>o.Taskbar=x),Toggle("系統匣常駐",o.Resident,x=>o.Resident=x),
            Toggle("貼齊邊緣後自動半隱藏",o.Peek,x=>o.Peek=x),
            Help("按 Ctrl + Alt + H 暫時隱藏或顯示角色。隱藏時會保留系統匣入口。螢幕配置改變時自動記住各配置的位置。"));
        Group("設定與本機資料",Wrap(Btn("匯出設定",()=>SaveData(false),"folder"),Btn("匯入設定",()=>LoadData(false),"folder"),
            Btn("備份本機資料",()=>SaveData(true),"folder"),Btn("還原本機資料",()=>LoadData(true),"reload")),
            Help("設定檔不含金鑰、區域或備用授權。完整備份另含造型圖片及明文紀錄，請妥善保管。還原會合併歷史紀錄。"),
            Btn("恢復原廠設定",()=>{
                if(MessageBox.Show(this,"還原偏好設定並關閉登入啟動？自訂造型、金鑰、紀錄與收藏會保留。","恢復原廠設定",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                try{SystemOptions.Startup(false);Install(new Options{Custom=o.Custom,Key=o.Key,Region=o.Region},null);}catch{MessageBox.Show(this,"還原失敗，請確認設定目錄可寫入。");}
            },"reload"));
    }
    void SaveData(bool all){
        var dlg=new SaveFileDialog{InitialDirectory=Paths.FileAt("data"),FileName=all?"漂浮翻譯.ftdata":"漂浮翻譯設定.json",Filter=all?"本機備份|*.ftdata":"設定檔|*.json"};
        if(dlg.ShowDialog(this)!=true)return;
        try{SystemOptions.Export(dlg.FileName,o,vm.Archive,all);status.Text="匯出完成";}catch{MessageBox.Show(this,"無法寫入或備份內容超過上限。");}
    }
    void LoadData(bool all){
        var dlg=new OpenFileDialog{InitialDirectory=Paths.FileAt("data"),Filter=all?"本機備份|*.ftdata":"設定檔|*.json"};
        if(dlg.ShowDialog(this)!=true||MessageBox.Show(this,"套用匯入的偏好並保留現有造型？備用翻譯服務需重新允許。","匯入",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        try{
            var (prefs,entries)=SystemOptions.Read(dlg.FileName,o,all);
            foreach(var s in o.Custom)if(!prefs.Custom.Any(x=>JsonSerializer.Serialize(x)==JsonSerializer.Serialize(s)))prefs.Custom.Add(s);
            Install(prefs,entries);
        }catch{MessageBox.Show(this,"無法讀取檔案，請確認版本、格式與圖片是否齊全。");}
    }
    void Install(Options prefs,Entry[]? entries){
        vm.Invalidate();var prior=new Options();prior.Assign(o);
        prefs.Hotkey=prior.Hotkey==prefs.Hotkey?prior.Hotkey:host.Rebind(prefs.Hotkey)?prefs.Hotkey:prior.Hotkey;
        try{
            o.Assign(prefs);if(entries!=null)vm.Archive.Merge(entries,o.Save);else o.Save();
        }catch{o.Assign(prior);host.Rebind(prior.Hotkey);o.Save();throw;}
        vm.From=o.From;vm.To=o.To;vm.Invalidate();Translation.Clear();ResetTrack();Save();Navigate(5);status.Text="已套用";
    }
}
