using System.Text.Json;
using System.Net.Http;
using System.Text.RegularExpressions;
namespace FloatTranslate;
partial class Options{
    public int Mode{get;set;}=1;
    public bool Bubble{get;set;}=false;
    public bool Glass{get;set;}=false;
    public string Background{get;set;}="#F4F5FF";
    public string TextColor{get;set;}="#22213D";
    public bool CustomColors{get;set;}
    public double CardOpacity{get;set;}=100;
    public double Radius{get;set;}=14;
    public string FontName{get;set;}="Microsoft JhengHei UI";
}
record WordInfo(string Phonetic,string Part,string Example);
static class Study{
    static readonly Dictionary<string,WordInfo> words=new(StringComparer.OrdinalIgnoreCase){
        ["hello"]=new("/həˈloʊ/","感嘆詞","Hello, how can I help?"),
        ["apple"]=new("/ˈæpəl/","名詞","She packed an apple for lunch."),
        ["good"]=new("/ɡʊd/","形容詞","That sounds like a good idea."),
        ["morning"]=new("/ˈmɔːrnɪŋ/","名詞","I take a walk every morning."),
        ["translate"]=new("/trænzˈleɪt/","動詞","Can you translate this letter for me?"),
        ["learn"]=new("/lɜːrn/","動詞","I learn a new word every day."),
        ["today"]=new("/təˈdeɪ/","副詞","We are leaving today."),
        ["language"]=new("/ˈlæŋɡwɪdʒ/","名詞","We speak the same language."),
        ["cat"]=new("/kæt/","名詞","The cat is sleeping by the window."),
        ["world"]=new("/wɜːrld/","名詞","She travels around the world.")
    };
    static readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(9),MaxResponseContentBufferSize=1_000_000};
    public static string First(string input)=>Regex.Match(input,@"\b[a-zA-Z]{1,60}\b").Value;
    public static WordInfo? Local(string word)=>words.GetValueOrDefault(word);
    public static async Task<WordInfo> Lookup(string word){
        if(!Regex.IsMatch(word,"^[a-zA-Z]{1,60}$"))throw new InvalidDataException();
        var data=await client.GetByteArrayAsync("https://api.dictionaryapi.dev/api/v2/entries/en/"+word.ToLowerInvariant());
        using var json=JsonDocument.Parse(data);
        string Text(JsonElement e,string key)=>e.TryGetProperty(key,out var p)?p.GetString()??"":"";
        var entry=json.RootElement[0];string phonetic=Text(entry,"phonetic");
        if(phonetic=="")phonetic=entry.GetProperty("phonetics").EnumerateArray().Select(p=>Text(p,"text")).FirstOrDefault(v=>v!="")??"未收錄音標";
        var meanings=entry.GetProperty("meanings").EnumerateArray();
        var pair=meanings.SelectMany(m=>m.GetProperty("definitions").EnumerateArray().Select(d=>(pos:Text(m,"partOfSpeech"),ex:Text(d,"example")))).OrderByDescending(x=>x.ex!="").First();
        string pos=pair.pos switch{"noun"=>"名詞","verb"=>"動詞","adjective"=>"形容詞","adverb"=>"副詞","pronoun"=>"代名詞","preposition"=>"介系詞","conjunction"=>"連接詞","interjection"=>"感嘆詞","determiner"=>"限定詞",_=>"其他詞類"};
        return new(phonetic,pos,pair.ex!=""?pair.ex:"此詞條沒有例句。");
    }
}
partial class Card{
    readonly TextBlock definition=Ui.Label("",13,"Muted");
    readonly TextBox wordBox=Ui.Box();
    readonly StackPanel lesson=Ui.Stack();
    string lastWordSource="";
    int query;
    void InitStudy(){
        wordBox.MaxLength=60;wordBox.MinWidth=40;
        wordBox.TextChanged+=(_,_)=>{query++;ShowWord(Study.Local(wordBox.Text));};
        definition.MaxHeight=180;
        lesson.Children.Add(Ui.Line(wordBox,Ui.Btn("查英文字典",async()=>{
            var term=wordBox.Text.Trim();int ticket=++query;
            if(term==""||Study.First(term)!=term){definition.Text="請輸入一個英文單字。";return;}
            definition.Text="正在查詢…";
            try{var result=await Study.Lookup(term);if(ticket==query)ShowWord(result,true);}
            catch{if(ticket==query)definition.Text="查不到單字或連線失敗。";}
        },"text",false,"只將此單字送到 dictionaryapi.dev")));
        definition.Margin=new(2,6,0,2);lesson.Children.Add(definition);
        lesson.Children.Add(Ui.Label("點擊查詢才會傳送單字至 dictionaryapi.dev",11,"Muted"));
        lesson.Margin=new(0,9,0,0);
    }
    void ShowWord(WordInfo? info,bool online=false){
        definition.Text=info==null?"可輸入英文單字，或從原文選取一個詞。":info.Phonetic+"   ·   "+info.Part+"\n"+info.Example+(online?"\nWiktionary · CC BY-SA 3.0":"");
    }
}
