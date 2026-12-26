using Windows.Media.SpeechSynthesis;
using Windows.Media.Core;
using Windows.Storage.Streams;
using Sapi = System.Speech.Synthesis;
using MediaPlayer = Windows.Media.Playback.MediaPlayer;
using System.Runtime.CompilerServices;
namespace FloatTranslate;

interface ISpeech : IDisposable
{
    event Action<string>? Changed;
    bool Active { get; }
    bool Paused { get; }
    Task Say(string text, string language);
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
    public double Played => player?.PlaybackSession.Position.TotalMilliseconds ?? 0;
    public bool Active => player != null;
    public bool Paused { get; private set; }
    readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    public static string Caption(VoiceInfo v) => v.DisplayName + " · " + v.Language + " · " + (v.Female ? "女聲" : "男聲");
    public static VoiceInfo? Choose(string code, string chosen)
    {
        string tag = code switch { "zh-TW" => "zh-TW", "zh-CN" => "zh-CN", "en" => "en-US", _ => code };
        var voices = Voices.Where(v => v.Language.StartsWith(code.Split('-')[0] + "-", StringComparison.OrdinalIgnoreCase));
        return voices.FirstOrDefault(v => v.Id == chosen) ?? voices.FirstOrDefault(v => v.Language == tag) ?? voices.FirstOrDefault();
    }
    public async Task Say(string text, string language)
    {
        Stop(); int id = generation;
        if (string.IsNullOrWhiteSpace(text)) { Changed?.Invoke("沒有可朗讀的文字。"); return; }
        try
        {
            var voice = Choose(language, settings.Voice);
            if (voice == null) { Changed?.Invoke($"缺少{Languages.Label(language)}語音，請至 Windows 設定 → 時間與語言 → 語音 → 新增語音。"); return; }
            var audio = await Audio(voice, text);
            if (id != generation) { audio.Dispose(); return; }
            stream = audio; media = MediaSource.CreateFromStream(audio, "audio/wav");
            var p = player = new MediaPlayer { AutoPlay = false };
            p.CommandManager.IsEnabled = false;
            p.MediaEnded += (_, _) => ui.InvokeAsync(() => { if (id == generation) Stop(); });
            p.MediaFailed += (_, _) => ui.InvokeAsync(() => { if (id == generation) { Stop(); Changed?.Invoke("語音播放失敗，請確認音訊輸出裝置。"); } });
            p.MediaOpened += (_, _) => ui.InvokeAsync(() => { if (id == generation) Update(); });
            p.Source = media; Update(); p.Play(); Changed?.Invoke("");
        }
        catch { if (id == generation) { Stop(); Changed?.Invoke("朗讀失敗，請檢查 Windows 語音包及音訊裝置。"); } }
    }
    public void Update()
    {
        if (player == null) return;
        player.Volume = settings.Volume / 100; player.IsLoopingEnabled = settings.Repeat;
        player.PlaybackSession.PlaybackRate = settings.Rate;
    }
    public void Pause()
    {
        if (player == null) return;
        if (Paused) player.Play(); else player.Pause(); Paused = !Paused; Changed?.Invoke("");
    }
    public void Stop()
    {
        generation++; player?.Pause(); player?.Dispose(); player = null;
        media?.Dispose(); media = null; stream?.Dispose(); stream = null; Paused = false; Changed?.Invoke("");
    }
    public void Dispose() => Stop();
}

class TranslatorViewModel : INotifyPropertyChanged, IDisposable
{
    public readonly Options O = Options.Load();
    public readonly Archive Archive = new();
    public readonly ISpeech Voice;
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
    public bool Star, Busy;
    public Mood State;
    int revision, animation;
    CancellationTokenSource? request;
    public TranslatorViewModel()
    {
        From = O.From; To = O.To; Voice = new OfflineVoice(O);
        Voice.Changed += msg =>
        {
            if (msg != "") Notice = msg;
            SetMood(Voice.Active && !Voice.Paused ? Mood.Speaking : Busy ? Mood.Busy : Mood.Idle);
        };
    }
    public void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
    public void Apply()
    {
        try { O.Save(); } catch { Notice = "無法儲存設定，請檢查資料夾權限。"; }
        Voice.Update(); SettingsChanged?.Invoke(); Render?.Invoke();
    }
    public void Invalidate()
    {
        revision++; request?.Cancel(); Busy = false; Row = 0; Star = false; Notice = ""; Output = ""; Detected = From; Voice.Stop();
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
        Input = e.Input; Invalidate(); Detected = From = e.From; To = e.To; Output = e.Output; Row = e.Id; Star = e.Star; Render?.Invoke();
    }
    public void Swap()
    {
        var old = Detected == "auto" ? Languages.Guess(Input) : Detected;
        string prev = Output; From = To; To = old;
        if (prev != "") Input = prev; Invalidate();
    }
    public async Task Translate(ITranslator? engine = null)
    {
        Invalidate();
        if (string.IsNullOrWhiteSpace(Input)) { Notice = "請輸入、貼上或拖入要翻譯的文字。"; SetMood(Mood.Error); return; }
        var version = revision;
        using var cts = request = new CancellationTokenSource();
        Busy = true; SetMood(Mood.Busy);
        try
        {
            var r = await Translation.Run(O, Input, From, To, cts.Token, engine);
            if (version != revision) return;
            Detected = r.Code; Output = r.Text;
            if (O.History) try { Row = Archive.Add(Detected, To, Input, Output); } catch { Notice = "翻譯完成，但無法寫入本機紀錄。"; }
            Busy = false; SetMood(Mood.Done); Completed?.Invoke();
            if (O.AutoRead != 0) await Speak(O.AutoRead == 1);
        }
        catch (Exception ex)
        {
            if (version == revision) { Busy = false; Notice = Translation.Error(ex); SetMood(Mood.Error); }
        }
        finally { if (request == cts) request = null; }
    }
    public Task Speak(bool original)
    {
        Notice = ""; return Voice.Say(original ? Input : Output, original ? (Detected == "auto" ? Languages.Guess(Input) : Detected) : To);
    }
    public void Refresh() => Render?.Invoke();
    public void Favorite()
    {
        if (Output == "") return;
        if (Row == 0) Row = Archive.Add(Detected, To, Input, Output, true);
        else Archive.Mark(Row, !Star);
        Star = !Star; Render?.Invoke();
    }
    public void Dispose() { request?.Cancel(); Voice.Dispose(); Archive.Dispose(); }
}

