using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using static FloatTranslate.Ui;
using Microsoft.Win32;
namespace FloatTranslate;
record MotionPreset(bool On,bool Power,bool Static,double Speed,double Amplitude,int Click,double Sleep){
    public static MotionPreset Capture(Options o)=>new(o.Motion,o.Battery,o.Static,o.Speed,o.Amplitude,o.ClickStyle,o.SleepSeconds);
    public void Apply(Options o){
        o.Motion=On;o.Battery=Power;o.Static=Static;o.Speed=Speed;o.Amplitude=Amplitude;o.ClickStyle=Click;o.SleepSeconds=Sleep;
    }
    public bool Valid=>Speed is >=.25 and <=3&&Amplitude is >=0 and <=10&&Click is >=0 and <=2&&Sleep is >=0 and <=600;
}
record Manifest(int Version,Skin Skin,MotionPreset Animation);
record Package(Manifest Metadata,BitmapSource Preview,Dictionary<string,byte[]> Images);
static class Packages{
    static readonly JsonSerializerOptions strict=new(){UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,MaxDepth=12};
    public static void Validate(Skin s){
        if(s.Name.Length is 0 or >180||s.Author.Length>100||s.Character.Length>100||s.Files.Count>10||s.Files.Keys.Any(i=>i<0||i>9)
        ||s.Shape is <0 or >2||s.Zoom is <.25 or >4||Math.Abs(s.X)>1||Math.Abs(s.Y)>1||Math.Abs(s.Angle)>180||s.Thickness is <0 or >8
        ||s.Left<0||s.Top<0||s.Right<0||s.Bottom<0||s.Left+s.Right>.981||s.Top+s.Bottom>.981||s.ShadowPower is <0 or >1||s.GlowPower is <0 or >1
        ||new[]{s.Outline,s.ShadowColor,s.GlowColor}.Any(c=>!Regex.IsMatch(c,@"\A#[\da-fA-F]{6}\z")))throw new InvalidDataException();
    }
    public static void ImageCheck(string file,byte[] bytes){
        var ext=Path.GetExtension(file);
        using var s=new MemoryStream(bytes,false);
        if(ext!=".svg"){
            var expected=ext switch{".png"=>"89504E470D0A1A0A",".gif"=>"47494638",".jpg" or ".jpeg"=>"FFD8FF",".webp"=>"52494646",_=>throw new InvalidDataException()};
            if(!bytes.AsSpan().StartsWith(Convert.FromHexString(expected)))throw new InvalidDataException();
        }
        Artwork.Decode(s,ext);
    }
    public static byte[] Read(ZipArchiveEntry entry,int max){
        if(entry.Length>max||entry.Length<=0)throw new InvalidDataException();
        using var s=entry.Open();var data=new byte[(int)entry.Length];s.ReadExactly(data);if(s.ReadByte()!=-1)throw new InvalidDataException();return data;
    }
    public static void Write(ZipArchive zip,string key,byte[] data){
        using var dst=zip.CreateEntry(key,CompressionLevel.Fastest).Open();dst.Write(data);
    }
    public static void Atomic(string path,Action<ZipArchive> write){
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var zip=ZipFile.Open(tmp,ZipArchiveMode.Create))write(zip);File.Move(tmp,path,true);}finally{File.Delete(tmp);}
    }
    public static void Export(Options o,string path){
        var skin=o.Skin.Clone();Validate(skin);skin.Favorite=false;skin.Order=0;
        var files=new Dictionary<string,byte[]>();
        if(o.Selected<16){
            using var stream=typeof(Artwork).Assembly.GetManifestResourceStream(o.Selected+".svg")!;
            using var buffer=new MemoryStream();stream.CopyTo(buffer);files["state0.svg"]=buffer.ToArray();skin.Files=new(){[0]="state0.svg"};
        }else{
            foreach(var (i,name) in skin.Files.ToArray()){
                string target="state"+i+Path.GetExtension(name).ToLowerInvariant();
                var bytes=File.ReadAllBytes(Artwork.Local(name));if(bytes.Length>20*1024*1024)throw new InvalidDataException();
                ImageCheck(target,bytes);files[target]=bytes;skin.Files[i]=target;
                if(files.Values.Sum(x=>x.Length)>60*1024*1024)throw new InvalidDataException();
            }
        }
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(Artwork.RenderSkin(o,o.Selected,256)));
        using var thumb=new MemoryStream();encoder.Save(thumb);
        Atomic(path,zip=>{
            Write(zip,"skin.json",JsonSerializer.SerializeToUtf8Bytes(new Manifest(1,skin,MotionPreset.Capture(o))));
            Write(zip,"preview.png",thumb.ToArray());
            foreach(var (key,value) in files)Write(zip,key,value);
        });
    }
    public static Package Open(string path){
        if(new FileInfo(path).Length>65*1024*1024)throw new InvalidDataException();
        using var zip=ZipFile.OpenRead(path);
        if(zip.Entries.Count is <3 or >12||zip.Entries.Sum(e=>e.Length)>64*1024*1024)throw new InvalidDataException();
        var entries=zip.Entries.ToDictionary(e=>e.FullName,StringComparer.Ordinal);
        var meta=JsonSerializer.Deserialize<Manifest>(Read(entries["skin.json"],32768),strict)!;
        if(meta.Version!=1)throw new NotSupportedException();
        Validate(meta.Skin);
        if(!meta.Animation.Valid||!meta.Skin.Files.ContainsKey(0)||meta.Skin.Files.Count+2!=entries.Count)throw new InvalidDataException();
        var files=new Dictionary<string,byte[]>();
        foreach(var(i,file) in meta.Skin.Files){
            if(!Regex.IsMatch(file,@"\Astate"+i+@"\.(?:png|jpe?g|svg|webp|gif)\z"))throw new InvalidDataException();
            var data=Read(entries[file],20*1024*1024);ImageCheck(file,data);files[file]=data;
        }
        var thumb=Read(entries["preview.png"],1024*1024);ImageCheck("preview.png",thumb);
        return new(meta,Artwork.Decode(new MemoryStream(thumb),".png").Images[0],files);
    }
    public static Skin Install(Options o,Package p){
        var skin=p.Metadata.Skin.Clone();
        var name=skin.Name;
        for(int i=2;o.Builtins.Concat(o.Custom).Any(x=>x.Name.Equals(skin.Name,StringComparison.OrdinalIgnoreCase));i++)skin.Name=name+" ("+i+")";
        var written=new List<string>();
        try{
            foreach(var(i,file) in skin.Files.ToArray()){
                var id=Artwork.Store(p.Images[file],Path.GetExtension(file));written.Add(id);skin.Files[i]=id;
            }
            return skin;
        }catch{foreach(string f in written)Artwork.Release(o,f);throw;}
    }
}
partial class SettingsWindow{
    void ExportPack(){
        var d=new SaveFileDialog{Filter="漂浮翻譯造型包|*.ftskin",InitialDirectory=Paths.FileAt("custom"),FileName="我的造型.ftskin"};
        if(d.ShowDialog(this)!=true)return;
        try{Packages.Export(o,d.FileName);status.Text="已匯出造型包";}catch{MessageBox.Show(this,"無法匯出，請檢查圖片大小、內容和寫入權限。");}
    }
    async void OpenPack(string? path=null){
        if(path==null){
            var d=new OpenFileDialog{Filter="漂浮翻譯造型包|*.ftskin"};if(d.ShowDialog(this)!=true)return;path=d.FileName;
        }
        if(importing)return;
        importing=true;
        try{
            status.Text="驗證造型包中…";
            var pack=await Task.Run(()=>Packages.Open(path));
            if(!IsVisible)return;
            var meta=pack.Metadata;
            var modal=new Window{Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=365,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize};
            BaseWindow(modal,"匯入造型");
            var animate=new CheckBox{Content=Label("套用造型包的動畫設定"),Margin=new(0,14,0,14)};
            modal.Content=Ui.Panel(Stack(Label(meta.Skin.Name,20,"Ink",true),Help("作者  "+(meta.Skin.Author==""?"未署名":meta.Skin.Author)),
                new Image{Source=pack.Preview,Height=200},Help("共 "+meta.Skin.Files.Count+" 張圖片，同名造型將自動加上編號。"),animate,
                Wrap(Btn("匯入並套用",()=>modal.DialogResult=true,"check",true),Btn("取消",modal.Close))),24);
            if(modal.ShowDialog()!=true)return;
            var skin=Packages.Install(o,pack);var old=MotionPreset.Capture(o);
            if(!CommitFiles(()=>{if(animate.IsChecked==true)meta.Animation.Apply(o);o.Custom.Add(skin);o.Selected=15+o.Custom.Count;slot=0;})){
                old.Apply(o);foreach(var f in skin.Files.Values)Artwork.Release(o,f);
            }
        }catch(NotSupportedException){MessageBox.Show(this,"不支援此版本的造型包。");}
        catch{MessageBox.Show(this,"造型包無效，或含有未允許的檔案、路徑或圖片。");}
        finally{importing=false;status.Text="造型中心";}
    }
}
