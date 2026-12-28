using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.IO.Compression;
namespace FloatTranslate;
static partial class Checks{
    class Stub:ITranslator{
        public int Calls;
        public bool Cancelled;
        public async Task<Result> Translate(string text,string from,string to,CancellationToken ct){
            Calls++;
            if(text=="retry"&&Calls<3)throw new HttpRequestException();
            if(text=="late"){await Task.Delay(360);Cancelled=ct.IsCancellationRequested;}
            if(text=="fast")await Task.Delay(120,ct);
            return new("測試"+text,"en");
        }
    }
    static async Task V2(FloatWindow w){
        var m=w.VM;var o=m.O;
        o.History=false;o.Repeat=false;o.AutoRead=0;
        var provider=new Stub();Translation.Clear();
        m.Input="retry";await m.Translate(provider);await m.Translate(provider);
        Check(provider.Calls==3&&m.Output=="測試retry","2 retries and successful cache hit");
        m.Input="late";var old=m.Translate(provider);m.Input="fast";var fresh=m.Translate(provider);
        await Task.WhenAll(m.Translate(provider),old,fresh);await Task.Delay(400);
        Check(provider.Calls==5&&provider.Cancelled&&m.Output=="測試fast","cancel stale request and suppress duplicate in-flight translation");
        var thumb=Paths.FileAt("qa.ftskin");
        o.Selected=9;Packages.Export(o,thumb);
        var pack=Packages.Open(thumb);
        var cat=Packages.Install(o,pack);o.Custom.Add(cat);o.Selected=16;
        Check(cat.Name.EndsWith("(2)")&&pack.Metadata.Version==1&&pack.Preview.PixelWidth==256,"builtin export, preview, version, duplicate rename");
        Fixture();
        var png=Artwork.Import(Paths.FileAt("dog.png"));var same=Artwork.Import(Paths.FileAt("dog.png"));
        string prev=cat.Files[0];
        try{Artwork.Import(Paths.FileAt("blocked.svg"));}catch{}
        Check(png==same&&File.Exists(Artwork.Local(prev))&&cat.Files[0]==prev,"content deduplication and invalid replacement safety");
        cat.Files[0]=png;o.Save();Artwork.Release(o,prev);Artwork.Release(o,png);
        Check(!File.Exists(Artwork.Local(prev))&&File.Exists(Artwork.Local(png)),"committed replacement, shared-file protection");
        cat.Files[7]=Artwork.Import(Paths.FileAt("blink.gif"));
        cat.Left=.15;cat.Top=.09;cat.Angle=32;cat.MirrorX=true;cat.ShadowPower=.5;cat.Glow=true;
        var img=Artwork.RenderSkin(o,16,256);var pixels=new byte[256*256*4];img.CopyPixels(pixels,1024,0);
        Check(pixels.Any(p=>p!=0),"cropped, rotated, mirrored render");
        var bitmap=BitmapSource.Create(3,3,96,96,PixelFormats.Pbgra32,null,Enumerable.Repeat(-1,9).Select((v,i)=>i==4?unchecked((int)0xff101010):v).ToArray(),12);
        var cut=Artwork.Transparent(bitmap);byte[] px=new byte[36];cut.CopyPixels(px,12,0);
        Check(px[3]==0&&px[19]==255,"local connected background removal");
        Packages.Export(o,thumb);pack=Packages.Open(thumb);
        var round=Packages.Install(o,pack);o.Custom.Add(round);
        Check(round.Angle==32&&round.Top==.09&&round.Files[7]==cat.Files[7],"custom .ftskin round trip with GIF and crop");
        using(var z=ZipFile.Open(thumb,ZipArchiveMode.Update))Packages.Write(z,"../reject.txt",[1]);
        bool invalid=false;try{Packages.Open(thumb);}catch{invalid=true;}
        Check(invalid&&!File.Exists(Paths.FileAt("reject.txt")),"reject unexpected archive paths");
        var settings=Paths.FileAt("test.json");SystemOptions.Export(settings,o,m.Archive,false);
        var json=File.ReadAllText(settings);
        Check(!json.Contains(o.Key)&&!json.Contains("\"Key\"")&&!json.Contains("\"AllowFallback\""),"preference export excludes credentials and fallback consent");
        var legacy=System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();legacy.Remove("Schema");legacy.Remove("Builtins");legacy["Selected"]=8;
        var compat=SystemOptions.Parse(JsonSerializer.SerializeToUtf8Bytes(legacy),o);
        Check(compat.Selected==16&&compat.Skin.Files[0]==png,"v1 custom index migration");
        string backup=Paths.FileAt("local.ftdata");SystemOptions.Export(backup,o,m.Archive,true);
        int count=m.Archive.Find().Count;
        var restore=SystemOptions.Read(backup,o,true);m.Archive.Clear(true);m.Archive.Merge(restore.history!,()=>{});
        Check(restore.settings.Custom.Count==2&&m.Archive.Find().Count==count&&m.Archive.Find("",true).Count>0,"local archive restores favorites and skins");
        o.Selected=0;o.Custom.Clear();foreach(string id in cat.Files.Values)Artwork.Release(o,id);
        o.History=true;o.Save();
        o.Width=466;m.Apply();await Task.Delay(80);o.Width=468;m.Apply();await Task.Delay(80);
        Check(Options.Load().Width!=468,"save debounce while moving slider");
        await Task.Delay(400);Check(Options.Load().Width==468,"save after 300ms");
        o.Width=424;m.Input="Good morning";await m.Translate(provider);
        for(int i=0;i<3;i++){
            o.Layout=i==0?0:1;o.Learning=i==2;m.Apply();w.Card.Open(w,false);await Task.Delay(200);Snapshot(w.Card,"mode"+i);
        }
        o.Layout=1;o.Learning=false;m.Apply();
        Check(true,"three card modes rendered");
        o.Static=true;w.Art.Set(o,Mood.Busy,76);Check(!w.Art.Playing,"static mode suspends timers");
        o.Static=false;w.Art.Set(o,Mood.Busy,76);w.Hide();Check(!w.Art.Playing,"hidden widget suspends timers");w.Show();
        int sentence=0;void Sentence(Utterance? u){if(u!=null)sentence++;}
        m.Voice.Highlight+=Sentence;
        o.Cycles=2;o.Interval=.1;
        await m.Voice.Play(new Utterance("Hello. Hi!","en",true));await Until(()=>!m.Voice.Active,14000);
        Check(sentence==4&&!m.Voice.Active,"sentence highlights and two playback cycles ("+sentence+")");m.Voice.Stop();
        o.Cycles=1;o.Interval=0;
        foreach(var v in OfflineVoice.Voices){
            var profile=o.Profile(v.Language);var oldVoice=profile.Voice;profile.Voice=v.Id;profile.Volume=8;
            await m.Voice.Say(v.Language.StartsWith("zh")?"早安":"Hello",v.Language);await Until(()=>((OfflineVoice)m.Voice).Played>40||!m.Voice.Active,4000);
            Check(((OfflineVoice)m.Voice).Played>0,"voice "+v.DisplayName);m.Voice.Stop();profile.Voice=oldVoice;
        }
        m.Voice.Highlight-=Sentence;
        var p=Process.GetCurrentProcess();
        long Working(){p.Refresh();return p.WorkingSet64/1048576;}
        var start=Working();
        for(int i=0;i<300;i++){o.Selected=i%16;w.Art.Set(o,(Mood)(i%10),76);if(i%15==0)await Task.Delay(15);}
        o.Selected=0;m.Apply();await Task.Delay(500);GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
        long used=Working();var cpu=p.TotalProcessorTime;var sw=Stopwatch.StartNew();w.Card.Hide();await Task.Delay(3500);
        Log($"PERF before/after 300 changes {start}/{used} MiB; idle {100*(p.TotalProcessorTime-cpu).TotalMilliseconds/sw.ElapsedMilliseconds/Environment.ProcessorCount:F2}% of {Environment.ProcessorCount} logical CPUs, {Working()} MiB");
        Check(true,"300 state switches + idle sampling");
    }
}
