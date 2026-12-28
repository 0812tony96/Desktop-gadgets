global using System;
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Input;
global using System.Windows.Media;
global using System.Windows.Media.Imaging;
global using System.Windows.Threading;
global using System.ComponentModel;
global using System.Runtime.InteropServices;
global using System.Windows.Interop;
global using Forms = System.Windows.Forms;
global using D = System.Drawing;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace FloatTranslate;

static class Paths
{
    public static string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
    public static string FileAt(string relative) => Path.Combine(Root, relative);
    public static void Init()
    {
        foreach (var d in new[] { "config", "custom", "data" }) Directory.CreateDirectory(FileAt(d));

    }
}
partial class Skin
{
    public string Name { get; set; } = "我的造型";
    public Dictionary<int, string> Files { get; set; } = new();
    public int Shape { get; set; }
    public double Zoom { get; set; } = 1;
    public double X { get; set; }
    public double Y { get; set; }
    public double Left { get; set; }
    public double Right { get; set; }
    public double Top { get; set; }
    public double Bottom { get; set; }
    public string Outline { get; set; } = "#FFFFFF";
    public double Thickness { get; set; }
    public bool Shadow { get; set; } = true;
    public bool Glow { get; set; }
}
partial class Options
{
    public int TimeoutSeconds {get;set;}=12;
    public int Fallback {get;set;}
    public bool AllowFallback {get;set;}
    public bool UseCache {get;set;}=true;
    public int? X { get; set; }
    public int? Y { get; set; }
    public bool Topmost { get; set; } = true;
    public bool Locked { get; set; }
    public bool Snap { get; set; } = true;
    public bool Idle { get; set; } = true;
    public bool Fullscreen { get; set; } = true;
    public bool Motion { get; set; } = true;
    public bool Popup { get; set; }
    public bool ToTray { get; set; } = true;
    public string Hotkey { get; set; } = "Ctrl+Alt+T";
    public double Size { get; set; } = 76;
    public double Alpha { get; set; } = 100;
    public int Theme { get; set; }
    public int Accent { get; set; }
    public int Selected { get; set; }
    public Skin Basic { get; set; } = new();
    public List<Skin> Custom { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore]
    public Skin Skin => At(Selected);
    public int Schema {get;set;}=2;
    public List<Skin> Builtins {get;set;}=Artwork.Names.Select(n=>new Skin{Name=n}).ToList();
    public double RotateMinutes {get;set;}
    public Skin At(int id)=>id<16?Builtins[id]:Custom[id-16];
    public void Migrate(bool legacy){
        if(legacy){
            if(Selected>=8)Selected+=8;
            foreach(var b in Builtins) {b.Shape=Basic.Shape;b.Outline=Basic.Outline;b.Thickness=Basic.Thickness;b.Shadow=Basic.Shadow;b.Glow=Basic.Glow;}
        }
        if(Builtins.Count!=16)throw new InvalidDataException();
        if(Selected<0||Selected>=16+Custom.Count)Selected=0;
        Schema=2;
    }
    public void Randomize(){
        int next=Random.Shared.Next(15+Custom.Count);Selected=next>=Selected?next+1:next;
    }
    public double Width { get; set; } = 280;
    public double Font { get; set; } = 16;
    public bool Pin { get; set; }
    public int Engine { get; set; }
    public string Key { get; set; } = "";
    public string Region { get; set; } = "";
    public string From { get; set; } = "auto";
    public string To { get; set; } = "zh-TW";
    public double Seconds { get; set; }
    public bool History { get; set; } = true;
    public double Rate { get; set; } = 1;
    public double Volume { get; set; } = 80;
    public string Voice { get; set; } = "";
    public bool Repeat { get; set; }
    public int AutoRead { get; set; }
    public string Secret() => Key == "" ? "" : Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Key), null, DataProtectionScope.CurrentUser));
    public void Encrypt(string s) => Key = s == "" ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser));
    static string PathName => Paths.FileAt("config/settings.json");
    public static Options Load()
    {
        if (!File.Exists(PathName)) return new();
        try
        {
            string json=File.ReadAllText(PathName);
            var o=JsonSerializer.Deserialize<Options>(json)??new();
            using var doc=JsonDocument.Parse(json);o.Migrate(!doc.RootElement.TryGetProperty("Schema",out _));o.UpgradeCard(!doc.RootElement.TryGetProperty("InterfaceVersion",out _));
            o.Size = Math.Clamp(o.Size, 32, 200); o.Alpha = Math.Clamp(o.Alpha, 10, 100);
            return o;
        }
        catch { File.Copy(PathName, PathName + ".bak", true); return new(); }
    }
    public void Save()
    {
        File.WriteAllText(PathName + ".new", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(PathName + ".new", PathName, true);
    }
}
record Entry(long Id, string Time, string From, string To, string Input, string Output, bool Star);
partial class Archive : IDisposable
{
    readonly SqliteConnection db = new(new SqliteConnectionStringBuilder { DataSource = Paths.FileAt("data/history.db"), Pooling = false }.ToString());
    static Archive()=>SQLitePCL.Batteries_V2.Init();
    public Archive()
    {
        db.Open();
        Run("CREATE TABLE IF NOT EXISTS items(id INTEGER PRIMARY KEY,stamp TEXT,src TEXT,dst TEXT,original TEXT,result TEXT,star INTEGER DEFAULT 0)");
    }
    SqliteCommand Cmd(string sql, params object[] args)
    {
        var c = db.CreateCommand(); c.CommandText = sql;
        for (int i = 0; i < args.Length; i++) c.Parameters.AddWithValue("$p" + i, args[i]);
        return c;
    }
    void Run(string sql, params object[] args) { using var c = Cmd(sql, args); c.ExecuteNonQuery(); }
    public long Add(string from, string to, string a, string b, bool star = false)
    {
        Run("INSERT INTO items(stamp,src,dst,original,result,star) VALUES($p0,$p1,$p2,$p3,$p4,$p5)", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), from, to, a, b, star);
        using var c = Cmd("SELECT last_insert_rowid()"); return (long)c.ExecuteScalar()!;
    }
    public void Clear(bool all){Run(all ? "DELETE FROM items" : "DELETE FROM items WHERE star=0");Epoch++;Translation.Clear();Changed?.Invoke(true); }
    public void Mark(long id, bool star){Run("UPDATE items SET star=$p0 WHERE id=$p1",star,id);Changed?.Invoke(false); }
    public List<Entry> Find(string q = "", bool onlyStars = false,int limit=-1)
    {
        using var c = Cmd("SELECT * FROM items WHERE (instr(lower(original),lower($p0))>0 OR instr(lower(result),lower($p0))>0) AND star>=$p1 ORDER BY id DESC LIMIT $p2", q, onlyStars ? 1 : 0,limit);
        using var r = c.ExecuteReader(); var items = new List<Entry>();
        while (r.Read()) items.Add(new(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetBoolean(6)));
        return items;
    }
    public void Merge(Entry[] entries,Action commit){
        using var tx=db.BeginTransaction();
        using var c=Cmd("INSERT INTO items(stamp,src,dst,original,result,star) SELECT $p0,$p1,$p2,$p3,$p4,$p5 WHERE NOT EXISTS (SELECT 1 FROM items WHERE stamp=$p0 AND original=$p3 AND result=$p4)");
        c.Transaction=tx;
        using var promote=Cmd("UPDATE items SET star=1 WHERE stamp=$p0 AND original=$p1 AND result=$p2");promote.Transaction=tx;
        foreach(var e in entries.Reverse()){
            c.Parameters.Clear();int i=0;
            foreach(var v in new object[]{e.Time,e.From,e.To,e.Input,e.Output,e.Star})c.Parameters.AddWithValue("$p"+i++,v);
            if(c.ExecuteNonQuery()==0&&e.Star){promote.Parameters.Clear();promote.Parameters.AddWithValue("$p0",e.Time);promote.Parameters.AddWithValue("$p1",e.Input);promote.Parameters.AddWithValue("$p2",e.Output);promote.ExecuteNonQuery();}
        }
        commit();tx.Commit();Changed?.Invoke(false);
    }
    public void Dispose() => db.Dispose();
}

static class Languages
{
    public static readonly Dictionary<string, string> All = new()
    {
        ["auto"] = "自動偵測",
        ["zh-TW"] = "繁體中文",
        ["en"] = "英文",
        ["ja"] = "日文",
        ["ko"] = "韓文",
        ["fr"] = "法文",
        ["de"] = "德文",
        ["es"] = "西班牙文",
        ["zh-CN"] = "簡體中文",
        ["it"] = "義大利文",
        ["pt"] = "葡萄牙文",
        ["ru"] = "俄文",
        ["th"] = "泰文",
        ["vi"] = "越南文",
        ["id"] = "印尼文",
        ["ar"] = "阿拉伯文",
        ["hi"] = "印地文",
        ["nl"] = "荷蘭文"
    };
    public static string Label(string code) => All.GetValueOrDefault(code, code);
    public static string Guess(string s) => Regex.IsMatch(s, "[ぁ-ヿ]") ? "ja" : Regex.IsMatch(s, "[가-힣]") ? "ko" : Regex.IsMatch(s, "[一-鿿]") ? "zh-TW" : Regex.IsMatch(s, "[а-яА-Я]") ? "ru" : Regex.IsMatch(s, "[¿¡ñ]") ? "es" : Regex.IsMatch(s, "[ßöä]") ? "de" : Regex.IsMatch(s, "[êèçà]") ? "fr" : "en";
    public static string Normal(string s) => s switch { "zh" or "zh-Hans" => "zh-CN", "zh-Hant" => "zh-TW", _ => s };
}
record Result(string Text, string Code,bool Backup=false);
interface ITranslator { Task<Result> Translate(string text, string from, string to, CancellationToken ct); }
class Google(HttpClient http) : ITranslator
{
    public async Task<Result> Translate(string text, string from, string to, CancellationToken ct)
    {
        var url = "https://translate.googleapis.com/translate_a/single?client=gtx&dt=t&sl=" + Uri.EscapeDataString(from) + "&tl=" + Uri.EscapeDataString(to) + "&q=" + Uri.EscapeDataString(text);
        using var response = await http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct)); var r = doc.RootElement;
        return new(string.Concat(r[0].EnumerateArray().Select(x => x[0].GetString())), Languages.Normal(r[2].GetString() ?? from));
    }
}
class Azure(HttpClient http, Options o) : ITranslator
{
    static string Code(string s) => Uri.EscapeDataString(s switch { "zh-TW" => "zh-Hant", "zh-CN" => "zh-Hans", _ => s });
    public async Task<Result> Translate(string text, string from, string to, CancellationToken ct)
    {
        if (o.Key == "") throw new InvalidOperationException("請先在翻譯設定輸入 Azure 金鑰。");
        var url = "https://api.cognitive.microsofttranslator.com/translate?api-version=3.0&to=" + Code(to) + (from == "auto" ? "" : "&from=" + Code(from));
        using var msg = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(new[] { new { Text = text } }) };
        msg.Headers.Add("Ocp-Apim-Subscription-Key", o.Secret());
        if (o.Region != "") msg.Headers.Add("Ocp-Apim-Subscription-Region", o.Region);
        using var res = await http.SendAsync(msg, ct); res.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct)); var r = doc.RootElement[0];
        return new(r.GetProperty("translations")[0].GetProperty("text").GetString()!, from == "auto" ? Languages.Normal(r.GetProperty("detectedLanguage").GetProperty("language").GetString()!) : from);
    }
}
class Translation
{
    static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan };
    static readonly Dictionary<(int,string,string,string), (long time,Result result)> cache=new();
    internal static int CacheCount=>cache.Count;
    public static void Clear()=>cache.Clear();
    public static bool Temporary(Exception ex)=>ex is OperationCanceledException or HttpRequestException {StatusCode:null or System.Net.HttpStatusCode.RequestTimeout or System.Net.HttpStatusCode.TooManyRequests} || ex is HttpRequestException h&&(int?)h.StatusCode>=500;
    static async Task<Result> Fetch(Options o,int provider,ITranslator engine,string text,string from,string to,CancellationToken ct){
        var key=(provider,text,from,to);
        if(o.UseCache&&cache.TryGetValue(key,out var value)&&Environment.TickCount64-value.time<600000)return value.result;
        for(int attempt=0;;attempt++){
            ct.ThrowIfCancellationRequested();
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(o.TimeoutSeconds));
            try{
                var r=await engine.Translate(text,from,to,timeout.Token).WaitAsync(timeout.Token);
                ct.ThrowIfCancellationRequested();
                if(string.IsNullOrWhiteSpace(r.Text))throw new InvalidDataException();
                if(o.UseCache){
                    foreach(var stale in cache.Where(x=>Environment.TickCount64-x.Value.time>=600000).Select(x=>x.Key).ToArray())cache.Remove(stale);
                    if(cache.Count>=160)cache.Remove(cache.MinBy(x=>x.Value.time).Key);
                    cache[key]=(Environment.TickCount64,r);
                }
                return r;
            }catch(Exception e)when(!ct.IsCancellationRequested&&Temporary(e)&&attempt<2){
                await Task.Delay(300*(1<<attempt),ct);
            }
        }
    }
    public static async Task<Result> Run(Options o, string text, string from, string to, CancellationToken token, ITranslator? engine = null)
    {
        int primary=o.Engine,provider=primary;
        int alternate=o.AllowFallback?o.Fallback-1:-1;
        bool custom=engine!=null;
        ITranslator Make(int p)=>p==1?new Azure(Client,o):new Google(Client);
        engine??=Make(provider);
        var output = new StringBuilder(); string detected = from;
        foreach (var line in Regex.Split(text, @"(\r\n|\r|\n)"))
        {
            if (string.IsNullOrWhiteSpace(line)) { output.Append(line); continue; }
            int i = 0;
            while (i < line.Length)
            {
                int n = Math.Min(480, line.Length - i);
                if (i + n < line.Length)
                {
                    int split = line.LastIndexOfAny([' ', '。', '！', '？', '.', '!', '?'], i + n - 1, n);
                    if (split > i + 200) n = split - i + 1;
                    if (char.IsHighSurrogate(line[i + n - 1])) n--;
                }
                var chunk = line.Substring(i, n); i += n;
                if (string.IsNullOrWhiteSpace(chunk)) { output.Append(chunk); continue; }
                Result result;
                try{result=await Fetch(o,custom?-1:provider,engine,chunk,from,to,token);}
                catch(Exception e)when(!custom&&Temporary(e)&&!token.IsCancellationRequested&&provider==primary&&alternate>=0&&alternate!=primary&&o.AllowFallback&&o.Fallback==alternate+1&&o.Engine==primary){
                    engine=Make(provider=alternate);
                    result=await Fetch(o,provider,engine,chunk,from,to,token);
                }
                if (string.IsNullOrWhiteSpace(result.Text)) throw new InvalidDataException();
                if (detected == "auto") detected = result.Code;
                output.Append(result.Text);
                if (i < line.Length && chunk.EndsWith(' ') && !result.Text.EndsWith(' ')) output.Append(' ');
            }
        }
        return new(output.ToString(), detected,provider!=primary);
    }
    public static string Error(Exception e) => e switch
    {
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden } => "服務拒絕存取，請確認金鑰、區域或切換翻譯服務。",
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.TooManyRequests } => "請求次數已達上限，請稍後重試。",
        HttpRequestException => "無法連線至翻譯服務，請檢查網路或切換服務。",
        OperationCanceledException => "連線逾時，請稍後重新翻譯。",
        CryptographicException => "無法解密，請在這個 Windows 帳戶重新輸入金鑰。",
        InvalidOperationException when e.Message.StartsWith("請先") => e.Message,
        _ => "服務回應異常，請稍後重試或切換服務。"
    };
}
