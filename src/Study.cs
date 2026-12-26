using System.Text.Json;
using System.Net.Http;
using System.Text.RegularExpressions;
namespace FloatTranslate;
partial class Options{
    public int Mode{get;set;}=1;
    public bool Bubble{get;set;}=true;
    public bool Glass{get;set;}=true;
    public string Background{get;set;}="#F4F5FF";
    public string TextColor{get;set;}="#22213D";
    public bool CustomColors{get;set;}
    public double CardOpacity{get;set;}=94;
    public double Radius{get;set;}=16;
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
    readonly StackPanel lesson=Ui.Stack(),mainFields=Ui.Stack();
    readonly TextBlock caption=Ui.Label("漂浮翻譯",16,"Ink",true);
    readonly System.Windows.Shapes.Path pointer=new(){Width=15,Height=24,Stretch=Stretch.Fill,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
    FrameworkElement headingRow=null!,bottom=null!,resultHead=null!;
    readonly Button mini;
    Border fields=null!;
    Window? anchor;
    string lastWordSource="";
    bool manual;
    int query;
    void InitStudy(){
        wordBox.MaxLength=60;
        wordBox.TextChanged+=(_,_)=>{query++;ShowWord(Study.Local(wordBox.Text));};
        definition.MaxHeight=84;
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
    internal void LayoutMode(){
        var o=vm.O;bool minimal=o.Mode==0&&vm.Output!=""&&!manual;
        headingRow.ShowIf(!minimal);bottom.ShowIf(!minimal);mainFields.ShowIf(!minimal);resultHead.ShowIf(!minimal);
        mini.ShowIf(minimal);lesson.ShowIf(o.Mode==2&&!minimal);
        if(lastWordSource!=vm.Input){lastWordSource=vm.Input;wordBox.Text=Study.First(vm.Input);}
        caption.Text=o.Bubble&&o.Skin.Character!=""?o.Skin.Character:"漂浮翻譯";
        caption.MaxWidth=o.Width-206;caption.TextWrapping=TextWrapping.NoWrap;caption.TextTrimming=TextTrimming.CharacterEllipsis;
        var brush=o.CustomColors?Ui.Brush(o.Background):Ui.Get("Glass");
        var bg=brush.Clone();bg.Opacity=o.CardOpacity/100;body.Background=pointer.Fill=bg;
        fields.Background=o.CustomColors?Brushes.Transparent:Ui.Get("Panel");
        body.CornerRadius=new(o.Radius);
        input.Foreground=output.Foreground=o.CustomColors?Ui.Brush(o.TextColor):Ui.Get("Ink");
        input.FontFamily=output.FontFamily=new FontFamily(o.FontName);
        pointer.ShowIf(o.Bubble);
        if(IsVisible)Dispatcher.InvokeAsync(()=>{if(IsVisible){Tail();Native.Glass(this,vm.O);}},DispatcherPriority.Loaded);
    }
    void Tail(){
        if(anchor==null)return;
        bool left=Native.Bounds(anchor).Left<Native.Bounds(this).Left;
        pointer.HorizontalAlignment=left?HorizontalAlignment.Left:HorizontalAlignment.Right;
        pointer.Data=Geometry.Parse(left?"M15 0L1 12L15 24Z":"M0 0L14 12L0 24Z");
    }
}
