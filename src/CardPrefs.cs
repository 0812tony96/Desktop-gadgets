using static FloatTranslate.Ui;
namespace FloatTranslate;

record CardDimensions(double Width,double Height,bool Automatic);
partial class Options
{
    public static readonly string[] Modes=["迷你模式","直式模式","橫式模式","自由模式","超迷你模式"];
    public static readonly string[] ReadModes=["關閉","只朗讀原文","只朗讀譯文","原文 → 譯文","原文 → 譯文 → 原文"];
    public static readonly double[] Rates=[.5,.75,1,1.25,1.5,2];
    public int ToolbarMode {get;set;}
    public double TinyMax {get;set;}=320;
    public bool TailEnabled {get;set;}=true;
    public double TailSize {get;set;}=8;
    public bool Plain {get;set;}
    public bool Smart {get;set;}
    public int[] Limits {get;set;}=[24,42,180];
    public int[] Mapping {get;set;}=[4,0,1,2];
    public double[] SpeechRates {get;set;}=[0,0];
    public int Pick(string input){
        string text=input.Trim();
        int n=System.Globalization.StringInfo.ParseCombiningCharacters(text).Length;
        bool word=n<=Limits[0]&&System.Text.RegularExpressions.Regex.IsMatch(text,@"^[\p{L}\p{M}’'-]+$")&&
            (n<=4||!System.Text.RegularExpressions.Regex.IsMatch(text,@"[一-鿿ぁ-ヿ]"));
        return Mapping[word?0:n<=Limits[1]?1:n<=Limits[2]?2:3];
    }
    public CardDimensions Preset(int id)=>id==Layout?new(Width,CardHeight,AutoHeight):
        Dimensions.GetValueOrDefault(id)??new(id switch{0=>230,2=>560,_=>280},300,true);
    public int InterfaceVersion {get;set;}=1;
    public int Layout {get;set;}=1;
    public bool Learning {get;set;}
    public bool SideBySide {get;set;}
    public double CardHeight {get;set;}=300;
    public bool AutoHeight {get;set;}=true;
    public double SourceFont {get;set;}=14;
    public double Inset {get;set;}=12;
    public double Gap {get;set;}=8;
    public int Direction {get;set;}
    public bool Divider {get;set;}=true;
    public bool ShowSource {get;set;}=true;
    public bool OuterShadow {get;set;}
    public bool FixedCard {get;set;}
    public int? CardX {get;set;}
    public int? CardY {get;set;}
    public Dictionary<int,CardDimensions> Dimensions {get;set;}=new();
    public void ChangeLayout(int layout){
        Dimensions[Layout]=new(Width,CardHeight,AutoHeight);
        Layout=layout;
        if(Dimensions.TryGetValue(layout,out var value)){
            Width=value.Width;CardHeight=value.Height;AutoHeight=value.Automatic;
        }else if(layout!=4)ResetSize();
    }
    public void ResetSize(){
        if(Layout==4)TinyMax=320;
        Width=Layout switch{0=>230,2=>560,_=>280};
        AutoHeight=true;CardHeight=300;
    }
    public void UpgradeCard(bool old){
        if(old){
            Learning=Mode==2;Layout=Mode==0?0:1;
            // Old widths belonged to the large two-panel design. Keep one as a free-layout preset.
            if(Width!=416&&Width>=350)Dimensions[3]=new(Width,300,true);
            ResetSize();Glass=Bubble=OuterShadow=false;
            if(Radius==16)Radius=14;
            if(CardOpacity==94)CardOpacity=100;
            if(Font==17)Font=16;
        }
        ValidateKeys();
        InterfaceVersion=1;
        Gap=Math.Min(Gap,50);
        if(ToolbarMode is <0 or >2||TinyMax is <120 or >640||TailSize is <3 or >18||
           Limits is not {Length:3}||Limits.Any(n=>n is <1 or >5000)||Limits[1]>=Limits[2]||
           Mapping is not {Length:4}||Mapping.Any(n=>n is <0 or >5)||SpeechRates is not {Length:2}||
           SpeechRates.Any(n=>n!=0&&!Rates.Contains(n))||Gestures is not {Length:6}||Gestures.Any(i=>i<0||i>=Actions.Length)||Alignment is <0 or >2||Layout is <0 or >4||Direction is <0 or >4||Width is <220 or >900||
           CardHeight is <140 or >4096||SourceFont is <10 or >36||Font is <10 or >36||
           Gap is <0 or >80||Inset is <6 or >28||Dimensions==null||
           Dimensions.Any(k=>k.Key is <0 or >4||k.Value==null||k.Value.Width is <220 or >900||k.Value.Height is <140 or >4096))
            throw new InvalidDataException("無效的翻譯介面設定");
    }
}
partial class SettingsWindow
{
    void CardOptions(){
        var fonts=Fonts.SystemFontFamilies.Select(f=>f.Source).OrderBy(s=>s).ToArray();
        var layouts=Options.Modes;
        var buttonRow=Wrap();
        for(int i=0;i<layouts.Length;i++){
            int id=i;var button=Btn(layouts[i],()=>{
                if(o.Layout!=id)o.ChangeLayout(id);
                Save();Navigate(section,true);host.Card.ShowPreview(host);
            },"",o.Layout==i);
            button.Margin=new(0,0,6,4);buttonRow.Children.Add(button);
        }
        var options=new List<FrameworkElement>{buttonRow,
            Choose("智慧隱藏工具列",["永遠顯示","滑鼠移入時顯示","完全隱藏次要工具列"],o.ToolbarMode,x=>o.ToolbarMode=x),
            Choose("移出後的高度",["固定高度","智慧收合"],o.FoldToolbar?1:0,i=>o.FoldToolbar=i==1),
            Toggle("顯示歷史導覽按鈕與位置",o.HistoryBar,x=>o.HistoryBar=x),
            Help("使用滑鼠移入顯示時可選智慧收合。釘選、固定位置及手動高度會維持原尺寸。"),
            Choose("卡片樣式",["極簡圓角卡片","對話泡泡","純文字迷你卡片"],o.Bubble?1:o.Plain?2:0,x=>{o.Bubble=x==1;o.Plain=x==2;}),
            Toggle("顯示對話泡泡尾巴",o.TailEnabled,x=>o.TailEnabled=x),
            Scale("尾巴大小",o.TailSize,3,18,1,x=>o.TailSize=x," px")};
        if(o.Layout==4)options.Add(Help("雙擊展開完整卡片，按右鍵顯示所有功能，Esc 關閉。手動輸入時會先顯示原文。"));
        if(o.Layout==3)options.Add(Choose("自由模式排列",["上下排列","左右排列"],o.SideBySide?1:0,i=>o.SideBySide=i==1));
        options.Add(Toggle("學習模式 · 音標、詞性與例句",o.Learning,x=>o.Learning=x));
        options.Add(Toggle("顯示原文（迷你模式可按展開）",o.ShowSource,x=>o.ShowSource=x));
        options.Add(Toggle("顯示分隔線",o.Divider,x=>o.Divider=x));
        options.Add(Wrap(Btn("顯示即時預覽",()=>host.Card.ShowPreview(host),"text",true),
            Btn("恢復預設大小",()=>{o.ResetSize();Save();Navigate(section,true);},"reload")));
        Group("版面配置",options.ToArray());
        var modes=Options.Modes.Append("單字學習模式").ToArray();
        Group("智慧顯示",Toggle("依文字長度自動選擇介面",o.Smart,x=>o.Smart=x),
            Help("依原文的字元數分類。符合單字條件時優先套用單字設定。手動尺寸會分開保留。"),
            Choose("單一單字",modes,o.Mapping[0],i=>o.Mapping[0]=i),
            Scale("單字上限",o.Limits[0],1,60,1,x=>o.Limits[0]=(int)x," 字"),
            Choose("短句",modes,o.Mapping[1],i=>o.Mapping[1]=i),
            Scale("短句上限",o.Limits[1],1,100,1,x=>o.Limits[1]=(int)x," 字"),
            Choose("一般句子",modes,o.Mapping[2],i=>o.Mapping[2]=i),
            Scale("句子上限",o.Limits[2],101,2000,1,x=>o.Limits[2]=(int)x," 字"),
            Choose("長文章",modes,o.Mapping[3],i=>o.Mapping[3]=i));
        var auto=Toggle("高度隨內容調整，最多為工作區的 60%",o.AutoHeight,x=>o.AutoHeight=x);
        if(o.Layout==4)Group("超迷你尺寸",Scale("最大寬度",o.TinyMax,120,640,1,x=>o.TinyMax=x," px"));
        else Group("卡片尺寸",Scale("寬度",o.Width,220,900,1,x=>o.Width=x," px"),
            auto,
            Scale("手動高度",o.CardHeight,140,Math.Max(1400,o.CardHeight),1,x=>{o.CardHeight=x;o.AutoHeight=false;auto.IsChecked=false;}," px"));
        Group("角色與卡片",Choose("對齊位置",["上方","中央","下方"],o.Alignment,x=>o.Alignment=x),
            Toggle("跟隨角色移動",o.FollowPet,x=>o.FollowPet=x),
            Scale("與角色間距",o.Gap,0,50,1,x=>o.Gap=x," px"),
            Choose("優先展開方向",["自動","右側","左側","下方","上方"],o.Direction,i=>o.Direction=i),
            Toggle("記住卡片的獨立位置",o.FixedCard,x=>host.Card.FixPosition(x)),
            Toggle("釘選卡片",o.Pin,x=>o.Pin=x),
            Help("拖曳邊緣或四角調整大小。雙擊邊緣恢復自動高度，拖曳空白處移動。"));
        Group("文字排版",Choose("字型",fonts,Array.IndexOf(fonts,o.FontName),i=>o.FontName=fonts[i]),
            Scale("原文字號",o.SourceFont,10,36,1,x=>o.SourceFont=x," px"),Scale("譯文字號",o.Font,10,36,1,x=>o.Font=x," px"),
            Scale("卡片內距",o.Inset,6,28,1,x=>o.Inset=x," px"),Scale("圓角",o.Radius,0,36,1,x=>o.Radius=x," px"));
        Group("色彩與材質",Choose("顯示模式",["跟隨系統","淺色","深色"],o.Theme,i=>o.Theme=i),
            Choose("主題色",["鳶尾紫","潮汐綠","莓果紅","湖水藍"],o.Accent,i=>o.Accent=i),
            Toggle("使用自訂顏色",o.CustomColors,x=>o.CustomColors=x),
            TextField("背景色碼",o.Background,x=>o.Background=x,true),TextField("文字色碼",o.TextColor,x=>o.TextColor=x,true),
            Scale("背景不透明度",o.CardOpacity,10,100,1,x=>o.CardOpacity=x,"%"),
            Toggle("外部柔和陰影",o.OuterShadow,x=>o.OuterShadow=x),
            Toggle("毛玻璃背景",o.Glass,x=>o.Glass=x),
            Help("對話泡泡的尾巴開啟時暫停毛玻璃，避免產生矩形底板。"));
        int[] times=[0,3,5,10,30];
        int index=Array.FindIndex(times,t=>t==o.Seconds);
        var duration=Scale("自訂秒數",Math.Max(1,o.Seconds),1,120,1,x=>o.Seconds=x," 秒");
        var selector=Choose("自動關閉",["永不關閉","3 秒","5 秒","10 秒","30 秒","自訂秒數"],index<0?5:index,i=>{
            duration.ShowIf(i==5);o.Seconds=i<5?times[i]:duration.Children.OfType<Slider>().Single().Value;
        });
        duration.ShowIf(index<0);
        Group("翻譯完成後",selector,duration,Help("移入、反白、輸入、朗讀或釘選時暫停倒數。"));
    }
}
