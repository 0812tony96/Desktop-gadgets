using System.Drawing.Imaging;
using System.Text.Json;
namespace FloatTranslate;
partial class Card{
    internal bool FitsControls(){
        var buttons=new[]{star,more,pin,close,go}.Where(b=>b.IsVisible).ToArray();
        var rects=buttons.Select(b=>new Rect(b.TranslatePoint(new Point(),this),b.RenderSize)).ToArray();
        return rects.All(r=>r.Left>=0&&r.Top>=0&&r.Right<=ActualWidth+1&&r.Bottom<=ActualHeight+1)
            &&rects.All(r=>rects.Where(other=>other!=r).All(t=>Rect.Intersect(r,t).IsEmpty||Rect.Intersect(r,t).Width<1));
    }
    internal bool ScrollTest(){
        output.ScrollToEnd();scroll.ScrollToEnd();UpdateLayout();
        return output.VerticalOffset>0||scroll.VerticalOffset>0;
    }
    internal string Metrics=>$"auto={O.AutoHeight} min={input.MinHeight:F1} edit={editing} " + $"{ActualWidth} × {ActualHeight} DIP / scroll {scroll.ExtentHeight:F1}:{scroll.ViewportHeight:F1}, original {input.ExtentHeight:F1}:{input.ViewportHeight:F1}, target {output.ExtentHeight:F1}:{output.ViewportHeight:F1}";
}
static partial class Checks{
    [DllImport("user32.dll")] static extern nint WindowFromPoint(D.Point point);
    static RenderTargetBitmap Raster(Window w,double scale=1){
        w.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth*scale),(int)Math.Ceiling(w.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        bmp.Render(w);return bmp;
    }
    static void SaveFrame(BitmapSource image,string name){
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using var f=File.Create(Paths.FileAt(name+".png"));encoder.Save(f);
    }
    static int Alpha(BitmapSource image,int x,int y){
        var pixel=new byte[4];image.CopyPixels(new Int32Rect(x,y,1,1),pixel,4,0);return pixel[3];
    }
    static bool Corners(BitmapSource b)=>new[]{0,b.PixelWidth-2}.All(x=>new[]{0,b.PixelHeight-2}.All(y=>Alpha(b,x,y)==0));
    public static async Task LayoutOnly(){
        File.WriteAllText(Report,"");
        var m=new TranslatorViewModel();
        m.O.Assign(new Options{Hotkey="Ctrl+Alt+F9"});
        var w=new FloatWindow(m,true);
        w.Show();await Task.Delay(180);
        await CompactTests(w);await ExperienceTests(w,false);w.Finish();
        if(File.ReadAllLines(Report).Any(s=>s.StartsWith("FAIL")))throw new Exception("Layout regression");
    }
    static async Task CompactTests(FloatWindow w){
        var m=w.VM;var o=m.O;var card=w.Card;
        var legacy=JsonSerializer.Deserialize<Options>("{\"Width\":416,\"Mode\":2,\"Font\":17,\"CardOpacity\":94,\"Glass\":true,\"Bubble\":true}")!;
        legacy.UpgradeCard(true);
        Check(legacy.Width==280&&legacy.AutoHeight&&!legacy.Glass&&!legacy.Bubble&&legacy.CardOpacity==100&&legacy.Learning,"migrate v2 width / defaults without losing study mode");
        o.Dimensions.Clear();o.Layout=1;o.ResetSize();o.FixedCard=false;o.Theme=1;o.Selected=0;
        o.Motion=true;o.Pin=true;o.Size=96;o.Bubble=false;o.Glass=false;o.OuterShadow=false;
        var area=Forms.Screen.PrimaryScreen!.WorkingArea;
        var backdrop=new Window{Width=536,Height=340,ShowInTaskbar=false,ShowActivated=false,Topmost=true,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Background=Brushes.White};
        backdrop.Show();
        await Task.Delay(130);
        var bg=Native.Bounds(backdrop);Native.Move(backdrop,new(area.Left+(area.Width-bg.Width)/2,area.Top+(area.Height-bg.Height)/2));
        bg=Native.Bounds(backdrop);
        double k=VisualTreeHelper.GetDpi(w).DpiScaleX;
        o.X=bg.Left+(int)(48*k);o.Y=bg.Top+(int)(106*k);
        w.Topmost=false;w.Topmost=true;
        m.Apply();await Task.Delay(200);
        bool shapes=true;
        for(int i=0;i<16;i++){
            o.Selected=i;
            foreach(var state in new[]{Mood.Idle,Mood.Hover,Mood.Moving,Mood.Drop}){
                w.Art.Set(o,state,o.Size);
                shapes&=Corners(Raster(w,k));
            }
        }
        Check(shapes,"alpha zero outside all 16 mascots in idle, hover, move and text drop states");
        o.Selected=0;w.Art.Set(o,Mood.Idle,o.Size);await Task.Delay(250);
        var rect=Native.Bounds(w);
        bool middle=WindowFromPoint(new(rect.Left+rect.Width/2,rect.Top+rect.Height/2))==Native.Handle(w);
        bool empty=WindowFromPoint(new(rect.Left+2,rect.Top+2))!=Native.Handle(w);
        Check(middle&&empty,$"Win32 hit at cat center={middle}, transparent corner passes through={empty}");
        m.Restore(new Entry(0,"","en","zh-TW","Good morning","早安",false));
        card.Open(w,false);await Task.Delay(320);
        double shortH=card.ActualHeight;
        Log("COMPACT "+card.Metrics);
        Check(Math.Abs(card.ActualWidth-280)<1&&shortH<255&&card.FitsControls(),"compact single phrase fits and has no toolbar overlap");
        var single=Raster(card,k);
        Check(Corners(single)&&Alpha(single,single.PixelWidth/2,3)==255,"card rounded corners transparent and top edge opaque");
        SaveFrame(single,"vertical");
        var stageColors=new[]{Brushes.White,Brushes.Black,Ui.Brush("#7291DA")};
        for(int i=0;i<3;i++){
            o.Theme=i==1?2:1;
            backdrop.Background=i==2?new LinearGradientBrush(Color.FromRgb(88,119,212),Color.FromRgb(97,203,168),30):stageColors[i];
            m.Apply();await Task.Delay(350);
            var cr=Native.Bounds(card);
            var wr=Native.Bounds(w);
            var allowed=new[]{Native.Handle(w),Native.Handle(card),Native.Handle(backdrop)};
            bool isolated=bg.Contains(wr)&&bg.Contains(cr);
            for(int y=bg.Top+3;isolated&&y<bg.Bottom-2;y+=8)
                for(int x=bg.Left+3;x<bg.Right-2;x+=8)
                    if(!allowed.Contains(WindowFromPoint(new(x,y)))){isolated=false;break;}
            string label=new[]{"light","dark","color"}[i];
            if(isolated){
                using var pic=new D.Bitmap(bg.Width-6,bg.Height-6);
                using(var g=D.Graphics.FromImage(pic))g.CopyFromScreen(bg.Left+3,bg.Top+3,0,0,pic.Size);
                int px=wr.Left-bg.Left,py=wr.Top-bg.Top;
                var corner=pic.GetPixel(px,py);var next=pic.GetPixel(px-12,py);
                Log("SURFACE "+label+" "+corner+" vs "+next);
                if(i<2)Check(corner.ToArgb()==next.ToArgb()&&(i==0?corner.R==255:corner.R==0),"screen background unchanged at widget edge "+label);
                pic.Save(Paths.FileAt(label+".png"),ImageFormat.Png);
            }else Log("SKIP obscured screen "+label+" "+bg+" "+wr+" "+cr);
        }
        backdrop.Close();o.Theme=1;o.Motion=false;
        m.Restore(new Entry(0,"","en","zh-TW","Would you like to take a walk by the river this afternoon?","今天下午要不要一起去河邊走走？",false));
        card.Open(w,false);await Task.Delay(150);
        Log("SENTENCE "+card.Metrics);
        Check(card.ActualHeight>shortH&&card.ActualHeight<310,"content grows for a wrapped sentence");
        SaveFrame(Raster(card,k),"sentence");
        foreach(int i in new[]{0,2,3,1}){
            o.ChangeLayout(i);o.SideBySide=false;m.Apply();card.Open(w,false);await Task.Delay(100);
            Log("MODE "+i+" "+card.Metrics);
            SaveFrame(Raster(card,k),"layout"+i);
        }
        o.Width=220;o.Inset=12;m.Apply();await Task.Delay(130);
        Check(card.FitsControls(),"220 DIP toolbar");
        SaveFrame(Raster(card,k),"narrow");
        m.Restore(new Entry(0,"","en","zh-TW",string.Concat(Enumerable.Repeat("The sky is blue. ",150)),string.Concat(Enumerable.Repeat("天空是藍色的。",180)),false));
        card.Open(w,false);await Task.Delay(180);
        Log("LONG "+card.Metrics);
        Check(card.ActualHeight<=area.Height/k*.6+1&&card.ScrollTest(),"long text scrolls at work area cap");
        await Task.Delay(150);SaveFrame(Raster(card,k),"long");
        m.Restore(new Entry(0,"","en","zh-TW","Apple","蘋果",false));await Task.Delay(150);
        Check(card.ActualHeight<260,"short content shrinks after long text");
        o.Width=280;o.AutoHeight=false;o.CardHeight=260;m.Apply();await Task.Delay(150);
        foreach(var side in new[]{Edge.Left,Edge.Right,Edge.Top,Edge.Bottom,Edge.Left|Edge.Top,Edge.Left|Edge.Bottom,Edge.Right|Edge.Top,Edge.Right|Edge.Bottom}){
            var r=Native.Bounds(card);
            double x=side.HasFlag(Edge.Left)?4:side.HasFlag(Edge.Right)?card.ActualWidth-4:card.ActualWidth/2;
            double y=side.HasFlag(Edge.Top)?4:side.HasFlag(Edge.Bottom)?card.ActualHeight-4:card.ActualHeight/2;
            var hit=Card.EdgeAt(new(x,y),card.ActualWidth,card.ActualHeight);
            D.Point at=new(r.Left+(int)(x*k),r.Top+(int)(y*k));
            card.BeginResize(hit,at);
            card.ResizeTo(new(at.X+(side.HasFlag(Edge.Left)?-10:10),at.Y+(side.HasFlag(Edge.Top)?-10:10)));
            card.FinishResize();await Task.Delay(65);
            var after=Native.Bounds(card);
            Check(hit==side&&((side&(Edge.Left|Edge.Right))==0||after.Width>r.Width)&&((side&(Edge.Top|Edge.Bottom))==0||after.Height>r.Height)&&card.FitsControls(),"resize "+side+" "+after.Size);
        }
        var savedSize=Options.Load();
        Check(!savedSize.AutoHeight&&Math.Abs(savedSize.Width-card.ActualWidth)<1&&Math.Abs(savedSize.CardHeight-card.ActualHeight)<1,"manual resize persisted without rounding drift");
        card.AutoSizeCard();await Until(()=>card.ActualHeight<260,1200);Log("RESTORE "+card.Metrics+" "+o.AutoHeight);Check(o.AutoHeight&&card.ActualHeight<260,"restore adaptive height");
        foreach(double dpi in new[]{1d,1.25,1.5,2}){
            var test=new D.Rectangle(-1920,0,1920,1080);
            int width=(int)(280*dpi),height=(int)(210*dpi);bool ok=true;
            foreach(int px in new[]{-1900,-150})foreach(int py in new[]{6,970}){
                var pet=new D.Rectangle(px,py,105,105);
                var p=Native.Placement(pet,test,width,height,(int)(8*dpi));
                var box=new D.Rectangle(p.X,p.Y,width,height);ok&=test.Contains(box)&&!pet.IntersectsWith(box);
            }
            Check(ok&&card.FitsControls()&&Corners(Raster(card,dpi)),"DPI render + synthetic edges "+dpi*100+"%");
        }
        o.Width=280;m.Apply();card.Hide();w.Settings(6);await Task.Delay(180);Snapshot(w.Preferences!,"interface");w.Preferences!.Close();
        o.ChangeLayout(3);o.Width=300;o.CardHeight=264;o.AutoHeight=false;
        card.Open(w,false);await Task.Delay(200);
        var lower=Native.Bounds(card);D.Point cornerPoint=new(lower.Right-6,lower.Bottom-6);
        card.BeginResize(Edge.Bottom|Edge.Right,cornerPoint);
        card.ResizeTo(new(cornerPoint.X+(int)Math.Round(20*k),cornerPoint.Y+(int)Math.Round(20*k)));
        card.FinishResize();await Task.Delay(150);
        Check(o.Width==320&&o.CardHeight==284,"free mode uses actual grip changes");card.Hide();
        o.ChangeLayout(1);o.Width=424;o.AutoHeight=true;o.Theme=0;o.Motion=true;o.X=null;o.Y=null;o.Size=76;
    }
}
