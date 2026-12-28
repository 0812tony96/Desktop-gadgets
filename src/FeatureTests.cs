using System.Drawing.Imaging;
using System.Text.Json;
namespace FloatTranslate;
static partial class Checks{
    public static async Task Features(){
        File.WriteAllText(Report,"");
        var vm=new TranslatorViewModel();
        vm.O.Assign(new Options{Hotkey="Ctrl+Alt+F9",History=false,Pin=true,Theme=1,Motion=false});
        var w=new FloatWindow(vm,true);w.Show();await Task.Delay(160);
        await NewTests(w);
        w.Finish();
        if(File.ReadAllLines(Report).Any(s=>s.StartsWith("FAIL")))throw new Exception("Feature tests failed");
    }
    static async Task NewTests(FloatWindow w){
        await V5(w);
    }
    static D.Bitmap SampleText(string text,int dpi=100){
        var image=new D.Bitmap(550*dpi/100,144*dpi/100,D.Imaging.PixelFormat.Format32bppArgb);
        using var g=D.Graphics.FromImage(image);
        using var font=new D.Font("Microsoft JhengHei UI",30*dpi/100f,D.FontStyle.Regular,D.GraphicsUnit.Pixel);
        g.Clear(D.Color.White);
        g.TextRenderingHint=D.Text.TextRenderingHint.AntiAliasGridFit;
        g.DrawString(text,font,D.Brushes.Black,20*dpi/100,20*dpi/100);
        return image;
    }
    static async Task OcrTests(FloatWindow w){
        var langs=ScreenReader.Installed();
        Log("OCR languages "+string.Join(", ",langs.Select(l=>l.LanguageTag)));
        var en=langs.FirstOrDefault(l=>ScreenReader.Code(l)=="en");
        var zh=langs.FirstOrDefault(l=>ScreenReader.Code(l).StartsWith("zh"));
        if(en==null&&zh!=null){Log("Latin recognition using "+zh.LanguageTag);en=zh;}
        string english="";
        foreach(int dpi in new[]{100,125,150,200}){
            using var bmp=SampleText("Good morning\nHow are you today?",dpi);
            if(en==null){Log("SKIP English language pack missing");break;}
            english=await ScreenReader.Read(bmp,en.LanguageTag,false);
            Log("OCR "+dpi+" "+english.Replace("\n"," / "));
            Check(english.Contains("Good morning",StringComparison.OrdinalIgnoreCase)&&english.Contains('\n')&&english.Contains("today",StringComparison.OrdinalIgnoreCase),"local English multiline OCR "+dpi+"%");
            if(dpi==100){
                Check(!(await ScreenReader.Read(bmp,en.LanguageTag,true)).Contains('\n'),"OCR join lines");
                Check((await ScreenReader.Read(bmp,"auto",false)).Contains("morning",StringComparison.OrdinalIgnoreCase),"automatic English OCR");
            }
        }
        if(zh==null)Log("SKIP Chinese language pack missing");
        else{
            using var bmp=SampleText("今天是星期一\n你好世界",150);
            string chinese=await ScreenReader.Read(bmp,zh.LanguageTag,false);Log("Chinese "+chinese.Replace("\n"," / "));
            Check(chinese.Contains("今天")&&chinese.Contains("世界"),"Chinese OCR");
            var auto=await ScreenReader.Read(bmp,"auto",false);Log("auto Chinese "+auto.Replace("\n"," / "));
            Check(auto.Contains("今天")&&auto.Contains("世界"),"automatic Chinese OCR");
        }
        Check(RegionPicker.Box(new(70,-300),new(-800,60))==new D.Rectangle(-800,-300,870,360),"reverse mixed monitor selection geometry");
        var picker=new RegionPicker();var task=picker.Select();await Task.Delay(150);picker.Cancel();
        Check(await task==null&&!Application.Current.Windows.OfType<RegionShade>().Any(),"cancel overlay closes all screen windows");
        var shade=new RegionShade{Width=660,Height=280,Topmost=true};
        var sample=Ui.Label("Good morning\nHow are you today?",28);sample.Foreground=Brushes.Black;
        var canvas=(Canvas)shade.Content;
        canvas.Background=Brushes.White;Canvas.SetLeft(sample,60);Canvas.SetTop(sample,86);canvas.Children.Insert(0,sample);
        shade.Show();await Task.Delay(150);
        var rect=Native.Bounds(shade);var k=VisualTreeHelper.GetDpi(shade).DpiScaleX;
        shade.Draw(rect,new D.Rectangle(rect.Left+(int)(40*k),rect.Top+(int)(66*k),(int)(400*k),(int)(130*k)));
        await Task.Delay(120);SaveFrame(Raster(shade,k),"ocr-select");shade.Close();
        if(english!=""){
            // Only capture the interior of a test-owned, unobscured fixture.
            // Its contents are checked entirely offline and never passed to Translate.
            var fixture=new Window{Width=490,Height=158,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.CenterScreen,Topmost=true,ShowInTaskbar=false,Background=Brushes.White,
                Content=new TextBlock{Text="Local sample",Foreground=Brushes.Black,FontSize=36,Margin=new(24),VerticalAlignment=VerticalAlignment.Center}};
            fixture.Show();await Task.Delay(220);
            try{
                var area=Native.Bounds(fixture);area.Inflate(-8,-8);
                var selection=new RegionPicker();
                bool OnlyFixture(D.Rectangle box){
                    if(!Native.Bounds(fixture).Contains(box))return false;
                    for(int y=box.Top;y<box.Bottom;y+=5)for(int x=box.Left;x<box.Right;x+=5)
                        if(WindowFromPoint(new(x,y))!=Native.Handle(fixture))return false;
                    return true;
                }
                var capture=w.PickImage(selection,[w],CancellationToken.None,OnlyFixture);
                await Task.Delay(160);
                Check(!w.IsVisible&&Forms.Screen.AllScreens.All(screen=>Application.Current.Windows.OfType<RegionShade>().Any(win=>Native.Bounds(win)==screen.Bounds)),"overlay covers physical screen and hides mascot");
                selection.Finish(area);
                using var shot=await capture;
                if(shot==null)Log("SKIP fixture obscured");
                else{
                    var result=await Task.Run(()=>ScreenReader.Read(shot,"auto",false));
                    Check(w.IsVisible&&shot.Size==area.Size&&result.Contains("sample",StringComparison.OrdinalIgnoreCase),"GDI capture of owned window, worker OCR and widget recovery");
                }
            }finally{fixture.Close();}
            w.VM.O.OcrPreview=true;w.ShowRecognized(english);await Task.Delay(130);
            Check(w.Card.IsVisible&&!w.VM.Busy&&w.VM.Output==""&&w.VM.Input==english,"local editable OCR preview");
            w.VM.O.OcrPreview=false;w.ShowRecognized(english);await Until(()=>!w.VM.Busy,32000);await Task.Delay(160);
            Check(w.VM.Output.Contains('早'),"recognized text to live translation");
            SaveFrame(Raster(w.Card,k),"ocr-result");w.Card.Hide();
        }
    }
}
