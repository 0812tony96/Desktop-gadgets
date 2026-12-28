using Windows.Media.SpeechSynthesis;
using Windows.Media.Core;
using Windows.Storage.Streams;
using Sapi = System.Speech.Synthesis;
using MediaPlayer = Windows.Media.Playback.MediaPlayer;
using System.Runtime.CompilerServices;
namespace FloatTranslate;

record Utterance(string Text,string Language,bool? Original=null,int Start=0,bool Slow=false);
class VoiceProfile{
    public string Voice {get;set;}="";
    public double Rate{get;set;}=1;
    public double Volume{get;set;}=80;
}
partial class Options{
    public Dictionary<string,VoiceProfile> Profiles{get;set;}=new();
    public bool British{get;set;}
    public int Cycles{get;set;}=1;
    public double Interval{get;set;}
    public string Locale(string lang)=>lang=="en"?(British?"en-GB":"en-US"):lang;
    public VoiceProfile Profile(string lang){
        lang=Locale(lang);
        if(!Profiles.TryGetValue(lang,out var v))Profiles[lang]=v=new(){Voice=Voice,Rate=Rate,Volume=Volume};
        return v;
    }
}
interface ISpeech : IDisposable
{
    event Action<string>? Changed;
    bool Active { get; }
    bool? Original {get;}
    bool Paused { get; }
    Task Say(string text, string language);
    Task Play(params Utterance[] sequence);
    event Action<Utterance?>? Highlight;
    void Pause();
    void Stop();
    void Update();
}
class OfflineVoice(Options settings) : ISpeech
{
    public record VoiceInfo(string Id, string DisplayName, string Language, bool Female, VoiceInformation? Native);
    static readonly Lazy<List<VoiceInfo>> available = new(() =>
    {
        var all = new List<VoiceInfo>();
        try { foreach (var v in SpeechSynthesizer.AllVoices) all.Add(new(v.Id, v.DisplayName, v.Language, v.Gender == VoiceGender.Female, v)); } catch { }
        try
        {
            using var synth = new Sapi.SpeechSynthesizer();
            foreach (var item in synth.GetInstalledVoices().Where(x => x.Enabled))
            {
                var v = item.VoiceInfo;
                if (!all.Any(x => v.Name.StartsWith(x.DisplayName) && v.Culture.Name == x.Language))
                    all.Add(new(v.Id, v.Name, v.Culture.Name, v.Gender == Sapi.VoiceGender.Female, null));
            }
        }
        catch { }
        return all;
    });
    public static IReadOnlyList<VoiceInfo> Voices => available.Value;
    static async Task<IRandomAccessStream> Audio(VoiceInfo info, string text)
    {
        if (info.Native != null)
        {
            using var synth = new SpeechSynthesizer { Voice = info.Native };
            return await synth.SynthesizeTextToStreamAsync(text);
        }
        byte[] bytes = await Task.Run(() =>
        {
            using var synth = new Sapi.SpeechSynthesizer();
            using var memory = new MemoryStream();
            synth.SelectVoice(info.DisplayName); synth.SetOutputToWaveStream(memory);
            synth.Speak(text); synth.SetOutputToNull(); return memory.ToArray();
        });
        var audio = new InMemoryRandomAccessStream();
        using var writer = new DataWriter(audio.GetOutputStreamAt(0));
        writer.WriteBytes(bytes); await writer.StoreAsync(); await writer.FlushAsync(); writer.DetachStream().Dispose(); audio.Seek(0); return audio;
    }
    public event Action<string>? Changed;
    MediaPlayer? player;
    MediaSource? media;
    IRandomAccessStream? stream;
    int generation;
    internal double Speed=>player?.PlaybackSession.PlaybackRate??0;
    public double Played => player?.PlaybackSession.Position.TotalMilliseconds ?? 0;
    public bool? Original=>current?.Original;
    public bool Active=>current!=null;
    public bool Paused { get; private set; }
    readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    public static string Caption(VoiceInfo v) => v.DisplayName + " · " + v.Language + " · " + (v.Female ? "女聲" : "男聲");
    public static VoiceInfo? Choose(string code, string chosen)
    {
        string tag = code switch { "zh-TW" => "zh-TW", "zh-CN" => "zh-CN", "en" => "en-US", _ => code };
        if(code=="en-GB"||code=="en-US")return Voices.FirstOrDefault(v=>v.Language==code&&v.Id==chosen)??Voices.FirstOrDefault(v=>v.Language==code);
        var voices = Voices.Where(v => v.Language.StartsWith(code.Split('-')[0] + "-", StringComparison.OrdinalIgnoreCase));
        return voices.FirstOrDefault(v => v.Id == chosen) ?? voices.FirstOrDefault(v => v.Language == tag) ?? voices.FirstOrDefault();
    }
    public event Action<Utterance?>? Highlight;
    readonly List<Utterance> parts=new();
    Utterance? current;
    int index,cycle;
    public Task Say(string text,string language)=>Play(new Utterance(text,language));
    public Task Play(params Utterance[] sequence){
        Stop();
        foreach(var item in sequence)
            foreach(System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(item.Text,@"[^。！？.!?\r\n]+[。！？.!?]*|[。！？.!?]+")){
                if(string.IsNullOrWhiteSpace(match.Value))continue;
                parts.Add(item with{Text=match.Value,Start=item.Start+match.Index,Language=settings.Locale(item.Language)});
            }
        if(parts.Count==0){Changed?.Invoke("沒有可朗讀的文字。");return Task.CompletedTask;}
        cycle=index=0;return Next(generation);
    }
    async Task Next(int id){
        if(id!=generation)return;
        try{
            var item=current=parts[index];
            Changed?.Invoke("");
            var profile=settings.Profile(item.Language);
            var voice=Choose(item.Language,profile.Voice);
            if(voice==null){Stop();Changed?.Invoke($"缺少{Languages.Label(item.Language)}語音，請至 Windows 設定 → 時間與語言 → 語音 → 新增語音。");return;}
            var audio=await Audio(voice,item.Text);
            if(id!=generation){audio.Dispose();return;}
            stream=audio;media=MediaSource.CreateFromStream(audio,"audio/wav");
            var p=player=new MediaPlayer{AutoPlay=false};
            p.CommandManager.IsEnabled=false;
            p.MediaEnded+=(_,_)=>ui.InvokeAsync(async()=>{
                if(id!=generation||p!=player)return;
                Release();Highlight?.Invoke(null);
                if(++index>=parts.Count){
                    if(!settings.Repeat&&++cycle>=settings.Cycles){Stop();return;}
                    index=0;await Task.Delay(TimeSpan.FromSeconds(settings.Interval));
                }
                while(Paused&&id==generation)await Task.Delay(100);
                await Next(id);
            });
            p.MediaFailed+=(_,_)=>ui.InvokeAsync(()=>{if(id==generation&&player==p){Stop();Changed?.Invoke("語音播放失敗，請確認音訊輸出裝置。");}});
            p.MediaOpened+=(_,_)=>ui.InvokeAsync(()=>{if(id==generation&&player==p){Update();Highlight?.Invoke(item);}});
            p.Source=media;Update();if(!Paused)p.Play();Changed?.Invoke("");
        }catch{if(id==generation){Stop();Changed?.Invoke("朗讀失敗，請檢查 Windows 語音包及音訊裝置。");}}
    }
    public void Update(){
        if(player==null||current==null)return;
        var profile=settings.Profile(current.Language);
        player.Volume=profile.Volume/100;
        double rate=current.Original is bool src?settings.SpeechRates[src?0:1]:0;
        player.PlaybackSession.PlaybackRate=current.Slow?.6:rate>0?rate:profile.Rate;
    }
    public void Pause(){
        if(!Active)return;
        if(Paused)player?.Play();else player?.Pause();Paused=!Paused;Changed?.Invoke("");
    }
    void Release(){
        var p=player;player=null;p?.Pause();p?.Dispose();media?.Dispose();media=null;stream?.Dispose();stream=null;
    }
    public void Stop(){
        generation++;Release();current=null;parts.Clear();Paused=false;Highlight?.Invoke(null);Changed?.Invoke("");
    }
    public void Dispose()=>Stop();
}

partial class TranslatorViewModel : INotifyPropertyChanged, IDisposable
{
    public readonly Options O = Options.Load();
    Archive? archive;
    ISpeech? speech;
    public Archive Archive{
        get{
            if(archive==null){archive=new();archive.Changed+=SyncArchive;}
            return archive;
        }
    }
    public ISpeech Voice=>speech??=CreateVoice();
    internal bool VoiceLoaded=>speech!=null;
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? Render;
    public event Action? Completed;
    public event Action? SettingsChanged;
    public string From, To, Detected = "auto", Notice = "";
    string input = "", output = "";
    public string Input
    {
        get => input; set
        {
            if (value == input) return; input = value; Notify(); Invalidate();
        }
    }
    public string Output { get => output; private set { output = value; Notify(); } }
    public long Row;
    public bool Star, Busy, Failed;
    public Mood State;
    int revision, animation;
    internal int Revision=>revision;
    CancellationTokenSource? request;
    readonly DispatcherTimer saveTimer=new(){Interval=TimeSpan.FromMilliseconds(300)};
    public event Action<bool>? Saved;
    public bool Flush(){
        saveTimer.Stop();
        try{O.Save();Saved?.Invoke(true);return true;}
        catch{Notice="無法儲存設定，請檢查資料夾權限。";Saved?.Invoke(false);return false;}
    }
    public TranslatorViewModel()
    {
        saveTimer.Tick+=(_,_)=>Flush();From = O.From; To = O.To;
    }
    ISpeech CreateVoice(){
        var voice=new OfflineVoice(O);
        voice.Changed += msg =>
        {
            if (msg != "") Notice = msg;
            SetMood(Voice.Active && !Voice.Paused ? Mood.Speaking : Busy ? Mood.Busy : Mood.Idle);
        };
        return voice;
    }
    public void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
    public void Apply()
    {
        saveTimer.Stop();saveTimer.Start();
        speech?.Update(); SettingsChanged?.Invoke(); Render?.Invoke();
    }
    public void Invalidate()
    {
        revision++; request?.Cancel();pending=default; Busy = Failed = false; Row = 0; Star = false; Notice = ""; Output = ""; Detected = From; if(speech!=null)speech.Stop();else SetMood(Mood.Idle);
    }
    public async void SetMood(Mood m)
    {
        int seq = ++animation; State = m; Render?.Invoke();
        if (m is Mood.Done or Mood.Error)
        {
            await Task.Delay(1100); if (seq == animation) SetMood(Mood.Idle);
        }
    }
    public void Restore(Entry e)
    {
        if(e.Id>0){
            var stored=Archive.Record(e.Id);
            if(stored==null||stored.Input!=e.Input||stored.Output!=e.Output)return;
            e=stored;
        }
        Input = e.Input; Invalidate(); Detected = From = e.From; To = e.To; Output = e.Output; Row = e.Id; Star = e.Star; Render?.Invoke();
    }
    public void Swap()
    {
        var old = Detected == "auto" ? Languages.Guess(Input) : Detected;
        string prev = Output; From = To; To = old;
        if (prev != "") Input = prev; Invalidate();
    }
    (string,string,string,int) pending;
    public async Task Translate(ITranslator? engine = null,bool ocr=false)
    {
        if(Busy&&pending==(Input,From,To,O.Engine))return;
        Invalidate();pending=(Input,From,To,O.Engine);
        if (string.IsNullOrWhiteSpace(Input)) { Notice = "請輸入、貼上或拖入要翻譯的文字。"; SetMood(Mood.Error); return; }
        var version = revision;
        using var cts = request = new CancellationTokenSource();
        Busy = true; SetMood(Mood.Busy);
        try
        {
            var r = await Translation.Run(O, Input, From, To, cts.Token, engine);
            if (version != revision) return;
            Detected = r.Code;if(r.Backup)Notice="已使用你允許的備用翻譯服務。"; Output = r.Text;
            if (O.History) try { Row = Archive.Add(Detected, To, Input, Output); } catch { Notice = "翻譯完成，但無法寫入本機紀錄。"; }
            Busy = false; RecordResult(); SetMood(Mood.Done); Completed?.Invoke();
            if(ocr&&O.OcrSpeak)await Speak(true);
            else if(O.AutoRead!=0){
                var a=new Utterance(Input,Detected,true);var b=new Utterance(Output,To,false);
                await Voice.Play(O.AutoRead switch {1=>[a],2=>[b],3=>[a,b],_=>[a,b,a]});
            }
        }
        catch (Exception ex)
        {
            if (version == revision) { Busy = false; Failed=true; Notice = Translation.Error(ex); SetMood(Mood.Error); }
        }
        finally { if (request == cts) request = null; }
    }
    public Task Speak(bool original)
    {
        Notice = ""; return Voice.Play(new Utterance(original?Input:Output,original?(Detected=="auto"?Languages.Guess(Input):Detected):To,original));
    }
    public void Refresh() => Render?.Invoke();
    public void Favorite()
    {
        if (Output == "") return;
        try{
            if(Row!=0){Archive.Mark(Row,!Star);return;}
            if(!O.History&&MessageBox.Show("紀錄儲存已關閉。要將這一筆原文與譯文明確儲存到本機收藏嗎？","儲存收藏",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            Row=Archive.Add(Detected,To,Input,Output,true);
            Star=true;unsaved=null;HistoryChanged?.Invoke();
        }catch{Notice="無法更新收藏，請檢查資料庫權限。";}
        Refresh();
    }
    public void Dispose() { revision++;if(saveTimer.IsEnabled)Flush(); request?.Cancel(); if(archive!=null){archive.Changed-=SyncArchive;archive.Dispose();}speech?.Dispose(); }
}
