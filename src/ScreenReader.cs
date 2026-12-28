using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Globalization;
namespace FloatTranslate;

partial class Options{
    public string OcrLocale {get;set;}="auto";
    public bool OcrPreview {get;set;}=true;
    public bool OcrMerge {get;set;}
    public bool OcrSpeak {get;set;}
}
static class ScreenReader
{
    public const string Install="請在 Windows 設定 → 時間與語言 → 語言與地區，新增所需語言並安裝基本輸入及光學字元辨識元件。";
    public static Language[] Installed(){
        try{return OcrEngine.AvailableRecognizerLanguages.ToArray();}catch{return [];}
    }
    public static string Code(Language lang){
        string tag=lang.LanguageTag.ToLowerInvariant();
        return tag.StartsWith("zh")?(tag.Contains("hant")||tag.Contains("tw")||tag.Contains("hk")?"zh-TW":"zh-CN"):tag.Split('-')[0];
    }
    public static string Join(IEnumerable<string> lines,bool merge){
        string result=string.Join(merge?" ":"\n",lines.Select(l=>l.Trim()).Where(l=>l!=""));
        return Regex.Replace(result,@"(?<=[一-鿿ぁ-ヿ，。、！？])[ \t]+(?=[一-鿿ぁ-ヿ，。、！？])","");
    }
    public static D.Bitmap Capture(D.Rectangle rect){
        if(rect.Width<4||rect.Height<4||(long)rect.Width*rect.Height>64_000_000)throw new InvalidDataException("請重新框選較合適的範圍。");
        var bmp=new D.Bitmap(rect.Width,rect.Height,D.Imaging.PixelFormat.Format32bppArgb);
        try{
            using var g=D.Graphics.FromImage(bmp);
            g.CopyFromScreen(rect.Location,D.Point.Empty,rect.Size,D.CopyPixelOperation.SourceCopy);
            return bmp;
        }catch{bmp.Dispose();throw;}
    }
    static SoftwareBitmap Pixels(D.Bitmap source){
        double scale=Math.Min(1,(double)OcrEngine.MaxImageDimension/Math.Max(source.Width,source.Height));
        int width=Math.Max(1,(int)(source.Width*scale)),height=Math.Max(1,(int)(source.Height*scale));
        using var image=scale<1?new D.Bitmap(source,width,height):null;
        var bmp=image??source;
        var data=bmp.LockBits(new D.Rectangle(0,0,width,height),D.Imaging.ImageLockMode.ReadOnly,D.Imaging.PixelFormat.Format32bppArgb);
        var bytes=new byte[width*height*4];
        try{
            for(int y=0;y<height;y++)Marshal.Copy(data.Scan0+y*data.Stride,bytes,y*width*4,width*4);
            return SoftwareBitmap.CreateCopyFromBuffer(bytes.AsBuffer(),BitmapPixelFormat.Bgra8,width,height,BitmapAlphaMode.Ignore);
        }finally{bmp.UnlockBits(data);Array.Clear(bytes);}
    }
    public static async Task<string> Read(D.Bitmap source,string locale,bool merge,CancellationToken token=default){
        var available=Installed();
        var languages=locale=="auto"?available.GroupBy(Code).Select(g=>g.First()).OrderBy(l=>Priority(Code(l))).Take(6):
            available.Where(l=>l.LanguageTag.Equals(locale,StringComparison.OrdinalIgnoreCase));
        static int Priority(string code)=>code switch{"en"=>0,"zh-TW"=>1,"zh-CN"=>2,"ja"=>3,"ko"=>4,_=>5};
        using var bitmap=Pixels(source);
        double best=-1;string answer="";bool tried=false;
        foreach(var lang in languages){
            token.ThrowIfCancellationRequested();
            var engine=OcrEngine.TryCreateFromLanguage(lang);
            if(engine==null)continue;
            tried=true;
            var result=await engine.RecognizeAsync(bitmap);
            token.ThrowIfCancellationRequested();
            string text=Join(result.Lines.Select(line=>line.Text),merge);
            // Some CJK recognizers confuse rounded Latin letters with digits at large font sizes.
            // Compare independent readings instead of replacing characters in names or codes.
            static int Mixed(string s)=>Regex.Matches(s,@"\b[a-zA-Z]+0+[a-zA-Z]+\b").Count;
            if(Mixed(text)>0&&Code(lang).StartsWith("zh")&&source.Width<=4096&&source.Width*(long)source.Height<=3500000){
                var heights=result.Lines.SelectMany(l=>l.Words).Select(w=>w.BoundingRect.Height).Order().ToArray();
                double size=heights.Length==0?0:heights[heights.Length/2];
                foreach(int target in new[]{22,17,26,19,20,24,16,18,21,23,15,25}){
                    if(size<=target||Mixed(text)==0)break;
                    double scale=target/size;
                    using var smaller=new D.Bitmap(source,Math.Max(1,(int)(source.Width*scale)),Math.Max(1,(int)(source.Height*scale)));
                    using var retry=Pixels(smaller);
                    var second=await engine.RecognizeAsync(retry);token.ThrowIfCancellationRequested();
                    string alternative=Join(second.Lines.Select(l=>l.Text),merge);
                    var words=Regex.Matches(alternative,@"\b[A-Za-z]+\b").Select(x=>x.Value).ToArray();
                    text=Regex.Replace(text,@"\b[a-zA-Z]+0+[a-zA-Z]+\b",m=>words.FirstOrDefault(
                        word=>word.Equals(m.Value.Replace('0','o'),StringComparison.OrdinalIgnoreCase))??m.Value);
                }
            }
            int count=text.Count(char.IsLetterOrDigit);
            if(count==0)continue;
            string code=Code(lang);
            int script=Regex.Matches(text,code switch{"zh-TW" or "zh-CN"=>"[一-鿿]","ja"=>"[ぁ-ヿ]","ko"=>"[가-힣]","en"=>"[a-zA-Z]",_=>@"\p{L}"}).Count;
            double score=(double)script/count*3+Math.Log(1+count)*.15-(text.Length-count-text.Count(char.IsWhiteSpace))*.03;
            if(score>best){best=score;answer=text;}
        }
        if(!tried)throw new InvalidDataException("找不到指定的本機 OCR 語言包。"+Install);
        if(answer.Length==0)throw new InvalidDataException("未辨識到文字，請放大文字或縮小框選範圍後再試。");
        return answer;
    }
}

sealed class RegionShade : Window
{
    readonly System.Windows.Shapes.Path veil=new(){Fill=Ui.Brush("#830D1121")};
    readonly Border frame=new(){BorderThickness=new(2),BorderBrush=Ui.Brush("#72EDDF"),CornerRadius=new(2)};
    readonly TextBlock label=Ui.Label("",14);
    readonly Border badge=new(){Background=Ui.Brush("#F5252941"),CornerRadius=new(8),Padding=new(12,7,12,7)};
    public RegionShade(){
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
        Background=Brushes.Transparent;ShowInTaskbar=false;Topmost=true;Cursor=Cursors.Cross;
        badge.Child=label;label.Foreground=Brushes.White;
        Content=new Canvas{Background=Brushes.Transparent,Children={veil,frame,badge}};
    }
    internal void Draw(D.Rectangle screen,D.Rectangle? selected){
        var box=selected.HasValue?D.Rectangle.Intersect(screen,selected.Value):D.Rectangle.Empty;
        var canvas=new Rect(0,0,ActualWidth,ActualHeight);
        var clip=new RectangleGeometry(canvas);
        frame.ShowIf(!box.IsEmpty);badge.ShowIf(selected==null||!box.IsEmpty);
        double x=24,y=24;
        if(!box.IsEmpty){
            double kx=ActualWidth/screen.Width,ky=ActualHeight/screen.Height;
            var inner=new Rect((box.Left-screen.Left)*kx,(box.Top-screen.Top)*ky,box.Width*kx,box.Height*ky);
            veil.Data=new CombinedGeometry(GeometryCombineMode.Exclude,clip,new RectangleGeometry(inner));
            frame.Width=inner.Width;frame.Height=inner.Height;Canvas.SetLeft(frame,inner.Left);Canvas.SetTop(frame,inner.Top);
            x=inner.Left;y=inner.Top>46?inner.Top-41:inner.Bottom+7;
        }else veil.Data=clip;
        label.Text=selected is D.Rectangle r?$"{r.Width} × {r.Height} px   ·   放開辨識":"拖曳框選文字   ·   Esc 或右鍵取消";
        badge.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        Canvas.SetLeft(badge,Math.Clamp(x,0,Math.Max(0,ActualWidth-badge.DesiredSize.Width)));
        Canvas.SetTop(badge,Math.Clamp(y,0,Math.Max(0,ActualHeight-badge.DesiredSize.Height)));
    }
}
sealed class RegionPicker
{
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint hwnd,nint after,int x,int y,int w,int h,uint flags);
    readonly TaskCompletionSource<D.Rectangle?> done=new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly List<(RegionShade window,D.Rectangle rect)> screens=[];
    D.Point? start;
    internal static D.Rectangle Box(D.Point a,D.Point b)=>D.Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));
    public Task<D.Rectangle?> Select(){
        try{
            foreach(var display in Forms.Screen.AllScreens){
                var window=new RegionShade{ShowActivated=false};
                var rect=display.Bounds;
                screens.Add((window,rect));
                window.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)Cancel();};
                window.MouseRightButtonDown+=(_,_)=>Cancel();
                window.Closing+=(_,e)=>{if(!done.Task.IsCompleted){e.Cancel=true;window.Dispatcher.BeginInvoke(Cancel);}};
                window.MouseLeftButtonDown+=(_,_)=>{
                    window.Activate();start=Forms.Cursor.Position;if(!window.CaptureMouse())Cancel();
                };
                window.LostMouseCapture+=(_,_)=>{if(start.HasValue)Cancel();};
                window.MouseMove+=(_,_)=>{
                    if(!start.HasValue)return;
                    var selected=Box(start.Value,Forms.Cursor.Position);
                    foreach(var (w,r) in screens)w.Draw(r,selected);
                };
                window.MouseLeftButtonUp+=(_,_)=>{
                    if(!start.HasValue)return;
                    var r=Box(start.Value,Forms.Cursor.Position);Finish(r.Width>=4&&r.Height>=4?r:null);
                };
                window.Show();
                if(!SetWindowPos(Native.Handle(window),-1,rect.Left,rect.Top,rect.Width,rect.Height,0x10))throw new InvalidOperationException();
                window.UpdateLayout();window.Draw(rect,null);
            }
            screens.FirstOrDefault(x=>x.rect.Contains(Forms.Cursor.Position)).window?.Activate();
        }catch{Cancel();throw;}
        return done.Task;
    }
    public void Cancel()=>Finish(null);
    internal void Finish(D.Rectangle? rect){
        if(!done.TrySetResult(rect))return;
        start=null;
        foreach(var (w,_) in screens){if(w.IsMouseCaptured)w.ReleaseMouseCapture();w.Close();}
        screens.Clear();
    }
}
partial class FloatWindow
{
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    RegionPicker? selecting;
    CancellationTokenSource? recognizing;
    internal void CancelOcr(){recognizing?.Cancel();selecting?.Cancel();}
    internal async void StartOcr(){
        if(selecting!=null){selecting.Cancel();return;}
        recognizing?.Cancel();
        using var cts=recognizing=new();
        try{
            var picker=selecting=new RegionPicker();
            var hiddenWindows=new Window?[]{this,card,popup,Preferences}.OfType<Window>().Where(w=>w.IsVisible).ToArray();
            string text;
            var revision=VM.Revision;
            using(var image=await PickImage(picker,hiddenWindows,cts.Token)){
                if(image==null)return;
                text=await Task.Run(()=>ScreenReader.Read(image,o.OcrLocale,o.OcrMerge,cts.Token));
            }
            if(!cts.IsCancellationRequested&&!App.Exiting&&revision==VM.Revision)ShowRecognized(text);
        }catch(OperationCanceledException){}
        catch(Exception ex){if(!App.Exiting)Problem(ex is InvalidDataException?ex.Message:"無法完成螢幕辨識。"+ScreenReader.Install);}
        finally{if(recognizing==cts)recognizing=null;}
    }
    internal async Task<D.Bitmap?> PickImage(RegionPicker picker,Window[] windows,CancellationToken token,Func<D.Rectangle,bool>? allowed=null){
        D.Bitmap? image=null;
        try{
            try{
                foreach(var window in windows)window.Hide();
                var area=await picker.Select();
                if(area==null||token.IsCancellationRequested)return null;
                await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.Render);
                DwmFlush();
                if(token.IsCancellationRequested||allowed!=null&&!allowed(area.Value))return null;
                image=ScreenReader.Capture(area.Value);
            }finally{
                selecting=null;
                if(!App.Exiting)foreach(var window in windows)if(window!=popup)window.Show();
            }
            return image;
        }catch{image?.Dispose();throw;}
    }
    internal void ShowRecognized(string text){
        if(hidden)Reveal();
        VM.Invalidate();VM.From=o.From;VM.To=o.To;VM.Input=text;Wake();
        if(o.OcrPreview){
            VM.Notice="本機辨識完成，可修正文字後按 Ctrl + Enter 翻譯。";Card.Open(this,true);
            if(o.OcrSpeak)_=VM.Speak(true);
        }else{
            _=VM.Translate(ocr:true);Card.Open(this,false);
        }
    }
}
partial class SettingsWindow{
    void OcrPage(){
        var installed=ScreenReader.Installed();
        var codes=new[]{"auto"}.Concat(installed.Select(l=>l.LanguageTag)).ToList();
        if(!codes.Contains(o.OcrLocale))codes.Add(o.OcrLocale);
        var labels=codes.Select(t=>t=="auto"?"自動比較可用語言":
            installed.FirstOrDefault(x=>x.LanguageTag==t) is Language lang?Languages.Label(ScreenReader.Code(lang))+" · "+t:t+"（未安裝）").ToArray();
        Group("框選螢幕文字",Help("只在框選完成時擷取一次，截圖不儲存、不上傳。直接翻譯會把辨識文字交給選定的翻譯服務。"),
            Choose("辨識語言",labels,codes.IndexOf(o.OcrLocale),i=>o.OcrLocale=codes[i]),
            Choose("辨識完成後",["先預覽文字","直接翻譯"],o.OcrPreview?0:1,i=>o.OcrPreview=i==0),
            Choose("多行文字",["保留換行","自動合併"],o.OcrMerge?1:0,i=>o.OcrMerge=i==1),
            Toggle("自動朗讀辨識出的原文",o.OcrSpeak,x=>o.OcrSpeak=x),
            Wrap(Ui.Btn("開始框選",host.StartOcr,"expand",true),Ui.Btn("設定快捷鍵",()=>Navigate(8),"gear")));
        Group("本機語言包",Help(installed.Length==0?"未偵測到 Windows OCR 語言包。":"目前可用　"+string.Join("、",installed.Select(l=>l.LanguageTag))),
            Help(ScreenReader.Install),Help("以螢幕實際像素擷取，支援跨螢幕框選。自動模式依字元特徵比較最多六個語言，若結果不理想請指定語言。"));
    }
}
