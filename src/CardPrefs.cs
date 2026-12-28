using static FloatTranslate.Ui;
namespace FloatTranslate;

record CardDimensions(double Width,double Height,bool Automatic);
partial class Options
{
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
        }else ResetSize();
    }
    public void ResetSize(){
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
        InterfaceVersion=1;
        if(Layout is <0 or >3||Direction is <0 or >4||Width is <220 or >900||
           CardHeight is <140 or >4096||SourceFont is <10 or >36||Font is <10 or >36||
           Gap is <0 or >80||Inset is <6 or >28||Dimensions==null||
           Dimensions.Any(k=>k.Key is <0 or >3||k.Value==null||k.Value.Width is <220 or >900||k.Value.Height is <140 or >4096))
            throw new InvalidDataException("無效的翻譯介面設定");
    }
}
partial class SettingsWindow
{
    void CardOptions(){
        var fonts=Fonts.SystemFontFamilies.Select(f=>f.Source).OrderBy(s=>s).ToArray();
        var layouts=new[]{"迷你模式","直式模式","橫式模式","自由模式"};
        var buttonRow=Wrap();
        for(int i=0;i<layouts.Length;i++){
            int id=i;var button=Btn(layouts[i],()=>{
                if(o.Layout!=id)o.ChangeLayout(id);
                Save();Navigate(section,true);host.Card.ShowPreview(host);
            },"",o.Layout==i);
            button.Margin=new(0,0,6,4);buttonRow.Children.Add(button);
        }
        var options=new List<FrameworkElement>{buttonRow};
        if(o.Layout==3)options.Add(Choose("自由模式排列",["上下排列","左右排列"],o.SideBySide?1:0,i=>o.SideBySide=i==1));
        options.Add(Toggle("學習模式 · 音標、詞性與例句",o.Learning,x=>o.Learning=x));
        options.Add(Toggle("顯示原文（迷你模式可按展開）",o.ShowSource,x=>o.ShowSource=x));
        options.Add(Toggle("顯示分隔線",o.Divider,x=>o.Divider=x));
        options.Add(Wrap(Btn("顯示即時預覽",()=>host.Card.ShowPreview(host),"text",true),
            Btn("恢復預設大小",()=>{o.ResetSize();Save();Navigate(section,true);},"reload")));
        Group("版面配置",options.ToArray());
        var auto=Toggle("高度隨內容調整，最多為工作區的 60%",o.AutoHeight,x=>o.AutoHeight=x);
        Group("尺寸與位置",Scale("寬度",o.Width,220,900,1,x=>o.Width=x," px"),
            auto,
            Scale("手動高度",o.CardHeight,140,Math.Max(1400,o.CardHeight),1,x=>{o.CardHeight=x;o.AutoHeight=false;auto.IsChecked=false;}," px"),
            Scale("與角色間距",o.Gap,0,80,1,x=>o.Gap=x," px"),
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
            Toggle("角色對話泡泡",o.Bubble,x=>o.Bubble=x),
            Scale("顯示時間",o.Seconds,0,120,1,x=>o.Seconds=x," 秒"));
    }
}
