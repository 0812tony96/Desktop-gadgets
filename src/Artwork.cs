using System.Xml;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using System.Drawing.Imaging;
using SkiaSharp;
namespace FloatTranslate;

enum Mood { Idle, Hover, Drop, Busy, Done, Speaking, Error, Sleep, Moving, Click }
record Frames(BitmapSource[] Images, int[] Delays);
static partial class Artwork
{
    public static string[] Names = ["雪糰白貓", "奶油柴犬", "小幽靈", "迷你機器人", "星海水母", "薄荷史萊姆", "透明玻璃球", "極簡翻譯","柚子水豚","暮夜黑貓","楓糖小狐","雪地企鵝","小小恐龍","棉花糖雲","星際旅人","紫晶小龍"];
    public static string[] States = ["待機", "滑鼠移入", "拖曳靠近", "翻譯中", "翻譯完成", "語音朗讀", "翻譯失敗","睡眠中","拖動角色","點擊互動"];
    // The active mascot owns its animation. Cache only still frames and charge
    // actual pixel stride, with one budget shared by themes, imports and cutouts.
    const long Capacity=16*1024*1024;
    static readonly Dictionary<string,(Frames value,long bytes,long used)> recent=new();
    static long clock;
    internal static long CachedBytes {get{lock(recent)return recent.Values.Sum(x=>x.bytes);}}
    public static void Trim(){lock(recent)recent.Clear();}
    static Frames Fetch(string key,Func<Frames> decode){
        lock(recent)if(recent.TryGetValue(key,out var hit)){
            recent[key]=(hit.value,hit.bytes,++clock);return hit.value;
        }
        var frames=decode();
        if(frames.Images.Length>1)return frames;
        long bytes=frames.Images.Sum(b=>((long)b.PixelWidth*b.Format.BitsPerPixel+31)/32*4*b.PixelHeight);
        if(bytes>Capacity)return frames;
        lock(recent){
            while(recent.Count>=64||CachedBytes+bytes>Capacity)recent.Remove(recent.MinBy(x=>x.Value.used).Key);
            recent[key]=(frames,bytes,++clock);
        }
        return frames;
    }
    public static Frames Theme(int n)=>Fetch("@"+n,()=>{
        using var stream=typeof(Artwork).Assembly.GetManifestResourceStream(n+".png");
        if(stream!=null){
            var bitmap=new BitmapImage();
            bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
            return new([bitmap],[0]);
        }
        using var s=typeof(Artwork).Assembly.GetManifestResourceStream(n+".svg")!;
        using var bmp=Vector(s);return new([Raster(bmp,400)],[0]);
    });
    public static D.Bitmap Vector(Stream s)
    {
        using var reader = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 600000 });
        var doc = XDocument.Load(reader);
        var allowed = "svg g defs path circle rect line ellipse polygon polyline linearGradient radialGradient stop title desc".Split(' ');
        if (doc.Root?.Name.LocalName != "svg" || doc.Descendants().Take(2001).Count() > 2000) throw new InvalidDataException();
        foreach (var el in doc.Descendants())
        {
            if (!allowed.Contains(el.Name.LocalName) || el.Ancestors().Take(32).Count() >= 32) throw new InvalidDataException();
            foreach (var a in el.Attributes())
            {
                if (a.IsNamespaceDeclaration) continue;
                string key = a.Name.LocalName.ToLowerInvariant(), v = a.Value.ToLowerInvariant();
                if (key.StartsWith("on") || key is "href" or "src" or "base" || v.Contains('@') || v.Contains('\\') || v.Contains("://") ||
                   (v.Contains("url") && !Regex.IsMatch(v, @"^url\(#[\w.-]+\)$"))) throw new InvalidDataException();
            }
        }
        var svg = Svg.SvgDocument.FromSvg<Svg.SvgDocument>(doc.Root.ToString());
        var size = svg.GetDimensions();
        if (!(size.Width > 0 && size.Height > 0 && size.Width < 50000 && size.Height < 50000)) throw new InvalidDataException();
        double scale = 512 / Math.Max(size.Width, size.Height);
        return svg.Draw(Math.Max(1, (int)(size.Width * scale)), Math.Max(1, (int)(size.Height * scale)));
    }
    static BitmapSource Raster(D.Image src, int max)
    {
        double k = Math.Min(1, (double)max / Math.Max(src.Width, src.Height));
        int w = Math.Max(1, (int)(src.Width * k)), h = Math.Max(1, (int)(src.Height * k));
        using var b = new D.Bitmap(w, h, D.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = D.Graphics.FromImage(b))
        {
            g.InterpolationMode = D.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(src, 0, 0, w, h);
        }
        var d = b.LockBits(new D.Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, D.Imaging.PixelFormat.Format32bppPArgb);
        try
        {
            var image = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, d.Scan0, d.Stride * h, d.Stride);
            image.Freeze(); return image;
        }
        finally { b.UnlockBits(d); }
    }
    public static string Local(string name) => Paths.FileAt("custom/" + Path.GetFileName(name));
    public static Frames Read(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (new FileInfo(path).Length > 20 * 1024 * 1024) throw new InvalidDataException();
        using var stream = File.OpenRead(path);
        return Decode(stream,ext);
    }
    public static Frames Decode(Stream s,string ext){
        if (ext == ".svg") { using var v = Vector(s); return new([Raster(v, 512)], [0]); }
        if (ext == ".webp")
        {
            using var codec = SKCodec.Create(s);
            if (codec == null || codec.Info.Width * (long)codec.Info.Height > 32000000) throw new InvalidDataException();
            using var b = SKBitmap.Decode(codec); using var encoded = b.Encode(SKEncodedImageFormat.Png, 95);
            using var stream = encoded.AsStream(); using var png = D.Image.FromStream(stream); return new([Raster(png, 512)], [0]);
        }
        if (ext is not (".png" or ".gif" or ".jpg" or ".jpeg")) throw new InvalidDataException();
        using var img = D.Image.FromStream(s);
        if ((long)img.Width * img.Height > 32000000) throw new InvalidDataException();
        int count = img.RawFormat.Guid == ImageFormat.Gif.Guid ? img.GetFrameCount(FrameDimension.Time) : 1;
        if (count > 500) throw new InvalidDataException();
        var frames = new BitmapSource[count]; var times = new int[count];
        var delays = count > 1 && img.PropertyIdList.Contains(0x5100) ? img.GetPropertyItem(0x5100)?.Value : null;
        int limit = Math.Min(512, (int)Math.Sqrt(12000000 / count));
        for (int i = 0; i < count; i++)
        {
            if (count > 1) img.SelectActiveFrame(FrameDimension.Time, i);
            times[i] = delays?.Length >= i * 4 + 4 ? Math.Clamp(BitConverter.ToInt32(delays, i * 4) * 10, 34, 60000) : 100;
            frames[i] = Raster(img, limit);
        }
        return new(frames, times);
    }
    public static string Import(string path){
        if(new FileInfo(path).Length>20*1024*1024)throw new InvalidDataException();
        return Store(File.ReadAllBytes(path),Path.GetExtension(path));
    }
    public static string Store(byte[] bytes,string ext){
        ext=ext.ToLowerInvariant();
        if(ext is not (".png" or ".jpeg" or ".jpg" or ".webp" or ".gif" or ".svg"))throw new InvalidDataException();
        var name=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))+(ext==".jpeg"?".jpg":ext);
        var dest=Local(name);
        if(File.Exists(dest)&&File.ReadAllBytes(dest).AsSpan().SequenceEqual(bytes)){Cached(name);return name;}
        var temp=Local(Guid.NewGuid().ToString("N")+ext);
        try{File.WriteAllBytes(temp,bytes);Read(temp);File.Move(temp,dest,true);return name;}finally{File.Delete(temp);}
    }
    public static Frames Cached(string name){
        string path=Local(name);
        return Fetch(path+File.GetLastWriteTimeUtc(path).Ticks,()=>Read(path));
    }
    public static void Release(Options o,string name){
        if(o.Custom.Any(s=>s.Files.Values.Contains(name,StringComparer.OrdinalIgnoreCase)))return;
        lock(recent)foreach(string key in recent.Keys.Where(k=>k.Contains(Local(name),StringComparison.OrdinalIgnoreCase)).ToArray())recent.Remove(key);
        if(Regex.IsMatch(name,@"^(?:[A-Fa-f0-9]{32}|[A-Fa-f0-9]{64})\.(?:png|gif|jpe?g|svg|webp)$"))try{File.Delete(Local(name));}catch{}
    }
}
class Mascot : Grid
{
    readonly Border silhouette=new();readonly Border shadow=new();readonly Border tile = new() { ClipToBounds = true, RenderTransformOrigin = new(.5, .5) };
    readonly ImageBrush image = new() { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox };
    readonly ScaleTransform scale = new();
    readonly TranslateTransform offset = new();
    readonly DispatcherTimer frames = new(), pulse = new();
    readonly StackPanel wave = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
    Frames? source;
    string current = "";bool cut;
    int frame, phase;
    Mood mood;
    bool motion,battery;
    double speed=1,amplitude=2.5;
    int effect;
    readonly RotateTransform tilt=new();
    readonly Viewbox moon=new(){Width=20,Height=20,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
        Child=new System.Windows.Shapes.Path{Data=Geometry.Parse("M13 2A10 10 0 1 0 22 15Q9 18 13 2Z"),Fill=Brushes.Gold,Stroke=Brushes.SlateBlue,StrokeThickness=1.5}};
    double Delay(double ms)=>Math.Max(battery?90:33,ms/speed);
    public bool Playing=>frames.IsEnabled||pulse.IsEnabled;

    bool shown;
    public bool Missing;
    public int Frame => frame;
    public Mascot()
    {
        IsHitTestVisible = false;
        tile.Background = image; tile.RenderTransform = new TransformGroup { Children = { scale, tilt, offset } };
        shadow.Child=silhouette;silhouette.Child=tile;Children.Add(shadow);Children.Add(moon);Children.Add(wave);
        for (int i = 0; i < 5; i++) wave.Children.Add(new Border { Width = 4, Margin = new(1), Height = 6, CornerRadius = new(2), Background = Brushes.DeepSkyBlue, BorderBrush = Brushes.White, BorderThickness = new(.6) });
        frames.Tick += (_, _) => { if (source != null) { frame = (frame + 1) % source.Images.Length; image.ImageSource = source.Images[frame]; frames.Interval = TimeSpan.FromMilliseconds(Delay(source.Delays[frame])); } };
        pulse.Interval = TimeSpan.FromMilliseconds(95);
        pulse.Tick += (_, _) => { phase++; for (int i = 0; i < 5; i++) ((Border)wave.Children[i]).Height = 5 + (mood == Mood.Speaking ? Math.Abs(13 * Math.Sin(phase * .65 + i)) : ((phase / 2) % 5 == i ? 6 : 0)); };
        IsVisibleChanged += (_, _) => {
            shown=IsVisible;
            if(!shown&&source?.Images.Length>1){source=null;image.ImageSource=null;}
            if(shown&&source==null&&current!=""&&!current.StartsWith('@')){
                try{source=Artwork.Process(current,cut);}catch{source=Artwork.Theme(0);Missing=true;}
                image.ImageSource=source.Images[frame=0];
            }
            Animate();
        };
    }
    public void Set(Options o, Mood state, double size)
    {
        Width = Height = size * 1.35; tile.Width = tile.Height = size;
        var skin = o.Skin;
        string id = o.Selected < 16 ? "@" + o.Selected : skin.Files.GetValueOrDefault((int)state, skin.Files.GetValueOrDefault(0, ""));
        if (source==null||current != id||skin.Cut!=cut||Missing)
        {
            current = id; cut=skin.Cut; Missing = false;
            try { source = o.Selected < 16 ? Artwork.Theme(o.Selected) : Artwork.Process(id,skin.Cut); }
            catch { try{source=Artwork.Cached(skin.Files[0]);}catch{source??=Artwork.Theme(0);} Missing = true; }
            frame = 0; image.ImageSource = source.Images[0];
        }
        var bmp = source!.Images[0];
        double w = Math.Max(.02, 1 - skin.Left - skin.Right), h = Math.Max(.02, 1 - skin.Top - skin.Bottom);
        double side = Math.Max(w * bmp.PixelWidth, h * bmp.PixelHeight) / skin.Zoom;
        double vw = side / bmp.PixelWidth, vh = side / bmp.PixelHeight;
        image.Viewbox = new Rect(skin.Left + w / 2 - vw * (.5 + skin.X), skin.Top + h / 2 - vh * (.5 + skin.Y), vw, vh);
        // Restrict the source rectangle even when letterboxing the cropped area.
        image.Viewport = new Rect(.5 + skin.X - w / (2 * vw), .5 + skin.Y - h / (2 * vh), w / vw, h / vh);
        image.Viewbox = new Rect(skin.Left, skin.Top, w, h);
        image.RelativeTransform=new TransformGroup{Children={new ScaleTransform(skin.MirrorX?-1:1,skin.MirrorY?-1:1,.5,.5),new RotateTransform(skin.Angle,.5,.5)}};
        tile.CornerRadius = new(skin.Shape == 1 ? size : skin.Shape == 2 ? size * .24 : 0);
        // Never stroke the transparent square enclosing a cut-out image.
        tile.BorderThickness = new(skin.Shape==0?0:skin.Thickness);
        silhouette.Effect=skin.Shape==0&&skin.Thickness>0?new DropShadowEffect{
            BlurRadius=skin.Thickness*2,ShadowDepth=0,Color=Ui.Brush(skin.Outline).Color,Opacity=1}:null;
        tile.BorderBrush = Ui.Brush(skin.Outline);
        bool glow = state == Mood.Drop || skin.Glow || state == Mood.Error;
        shadow.Effect=skin.Shadow?new DropShadowEffect{BlurRadius=12,ShadowDepth=3,Color=Ui.Brush(skin.ShadowColor).Color,Opacity=skin.ShadowPower}:null;
        tile.Effect=glow?new DropShadowEffect{BlurRadius=16,ShadowDepth=0,Opacity=state is Mood.Drop or Mood.Error?1:skin.GlowPower,Color=state==Mood.Error?Colors.Crimson:state==Mood.Drop?Ui.Accent.Color:Ui.Brush(skin.GlowColor).Color}:null;
        mood=state;motion=o.Motion&&!o.Static;speed=o.Speed;amplitude=o.Amplitude;effect=o.ClickStyle;battery=o.Battery||state==Mood.Sleep;
        moon.Margin=new(0,size*.08,size*.12,0);moon.ShowIf(state==Mood.Sleep&&!o.Static);
        pulse.Interval=TimeSpan.FromMilliseconds(Delay(95));Animate();
    }
    // Measure the unanimated image after its crop, scale, mask and rotation.
    // Ignore transient embellishments and transparent canvas padding.
    (string,bool,Rect,Rect,Matrix,CornerRadius,Thickness,double) lastShape;
    Rect ink;
    public Rect Ink(){
        var key=(current,cut,image.Viewport,image.Viewbox,image.RelativeTransform.Value,tile.CornerRadius,tile.BorderThickness,tile.Width);
        if(key==lastShape)return ink;
        lastShape=key;
        const int n=160;
        var brush=image.CloneCurrentValue();brush.ImageSource=source!.Images[0];
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            double radius=tile.CornerRadius.TopLeft*n/tile.Width;
            dc.DrawRoundedRectangle(brush,null,new Rect(0,0,n,n),radius,radius);
        }
        var bmp=new RenderTargetBitmap(n,n,96,96,PixelFormats.Pbgra32);
        bmp.Render(visual);var pixels=new byte[n*n*4];bmp.CopyPixels(pixels,n*4,0);
        int l=n,t=n,r=-1,b=-1;
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            if(pixels[4*(n*y+x)+3]<32)continue;
            l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);
        }
        if(r<0||tile.BorderThickness.Left>0){l=t=0;r=b=n-1;}
        double s=tile.Width/n,p=(Width-tile.Width)/2;
        return ink=new(p+l*s,p+t*s,(r+1-l)*s,(b+1-t)*s);
    }
    void Animate()
    {
        frames.Stop();pulse.Stop();
        if(!motion&&source!=null){frame=0;image.ImageSource=source.Images[0];}
        double angle=mood==Mood.Moving?-10:mood==Mood.Sleep?-6:mood==Mood.Click&&effect==1?13:0;
        tilt.BeginAnimation(RotateTransform.AngleProperty,shown&&motion?new DoubleAnimation(angle,TimeSpan.FromMilliseconds(Delay(290))){EasingFunction=new BackEase{Amplitude=.4,EasingMode=EasingMode.EaseOut}}:null);
        if (shown && motion && source?.Images.Length > 1) { frames.Interval = TimeSpan.FromMilliseconds(Delay(source.Delays[frame])); frames.Start(); }
        wave.Visibility = mood is Mood.Speaking or Mood.Busy ? Visibility.Visible : Visibility.Collapsed;
        if (shown && motion && wave.Visibility == Visibility.Visible) pulse.Start();
        foreach (var property in new[] { TranslateTransform.XProperty, TranslateTransform.YProperty }) offset.BeginAnimation(property, null);
        double zoom = motion ? mood == Mood.Drop ? 1.10 : mood == Mood.Hover ? 1.09 : mood==Mood.Click&&effect==2?.86:mood==Mood.Sleep?.91:1 : 1;
        foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
        {
            var a = new DoubleAnimation(zoom, TimeSpan.FromMilliseconds(Delay(160))) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            scale.BeginAnimation(p, shown && motion ? a : null);
        }
        if (!motion || !shown) return;
        var anim = new DoubleAnimation(0, mood switch { Mood.Error => 5, Mood.Done => -9, Mood.Drop => -5, Mood.Click=>effect==0?-8:0,Mood.Sleep=>-1,_ => -Math.Min(amplitude,tile.Width*.12) }, TimeSpan.FromMilliseconds(Delay(mood switch { Mood.Error => 65, Mood.Done => 175, Mood.Drop => 300, Mood.Click=>140,Mood.Sleep=>3600,_ => 1650 })))
        {
            AutoReverse = true,
            RepeatBehavior = mood==Mood.Click?new RepeatBehavior(1):mood is Mood.Error or Mood.Done ? new RepeatBehavior(3) : RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Timeline.SetDesiredFrameRate(anim,battery?6:mood==Mood.Idle?9:30);
        offset.BeginAnimation(mood == Mood.Error ? TranslateTransform.XProperty : TranslateTransform.YProperty, anim);
    }
}
