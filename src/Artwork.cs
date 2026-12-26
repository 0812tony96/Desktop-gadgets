using System.Xml;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using System.Drawing.Imaging;
using SkiaSharp;
namespace FloatTranslate;

enum Mood { Idle, Hover, Drop, Busy, Done, Speaking, Error }
record Frames(BitmapSource[] Images, int[] Delays);
static class Artwork
{
    public static string[] Names = ["雪糰白貓", "奶油柴犬", "小幽靈", "迷你機器人", "星海水母", "薄荷史萊姆", "透明玻璃球", "極簡翻譯"];
    public static string[] States = ["待機", "滑鼠移入", "拖曳靠近", "翻譯中", "翻譯完成", "語音朗讀", "翻譯失敗"];
    static readonly Dictionary<int, Frames> Builtin = new();
    public static Frames Theme(int n)
    {
        if (!Builtin.TryGetValue(n, out var f))
        {
            using var s = typeof(Artwork).Assembly.GetManifestResourceStream(n + ".svg")!;
            using var bmp = Vector(s); f = new([Raster(bmp, 400)], [0]); Builtin[n] = f;
        }
        return f;
    }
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
        using var s = File.OpenRead(path);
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
    public static string Import(string path)
    {
        var name = Guid.NewGuid().ToString("N") + Path.GetExtension(path).ToLowerInvariant();
        if (new FileInfo(path).Length > 20 * 1024 * 1024) throw new InvalidDataException();
        File.Copy(path, Local(name));
        try { Read(Local(name)); return name; } catch { File.Delete(Local(name)); throw; }
    }
}
class Mascot : Grid
{
    readonly Border tile = new() { ClipToBounds = true, RenderTransformOrigin = new(.5, .5) };
    readonly ImageBrush image = new() { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox };
    readonly ScaleTransform scale = new();
    readonly TranslateTransform offset = new();
    readonly DispatcherTimer frames = new(), pulse = new();
    readonly StackPanel wave = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
    Frames? source;
    string current = "";
    int frame, phase;
    Mood mood;
    bool motion;
    bool shown;
    public bool Missing;
    public int Frame => frame;
    public Mascot()
    {
        IsHitTestVisible = false;
        tile.Background = image; tile.RenderTransform = new TransformGroup { Children = { scale, offset } };
        Children.Add(tile); Children.Add(wave);
        for (int i = 0; i < 5; i++) wave.Children.Add(new Border { Width = 4, Margin = new(1), Height = 6, CornerRadius = new(2), Background = Brushes.DeepSkyBlue, BorderBrush = Brushes.White, BorderThickness = new(.6) });
        frames.Tick += (_, _) => { if (source != null) { frame = (frame + 1) % source.Images.Length; image.ImageSource = source.Images[frame]; frames.Interval = TimeSpan.FromMilliseconds(source.Delays[frame]); } };
        pulse.Interval = TimeSpan.FromMilliseconds(95);
        pulse.Tick += (_, _) => { phase++; for (int i = 0; i < 5; i++) ((Border)wave.Children[i]).Height = 5 + (mood == Mood.Speaking ? Math.Abs(13 * Math.Sin(phase * .65 + i)) : ((phase / 2) % 5 == i ? 6 : 0)); };
        IsVisibleChanged += (_, _) => { shown = IsVisible; Animate(); };
    }
    public void Set(Options o, Mood state, double size)
    {
        Width = Height = size * 1.35; tile.Width = tile.Height = size;
        var skin = o.Skin;
        string id = o.Selected < 8 ? "@" + o.Selected : skin.Files.GetValueOrDefault((int)state, skin.Files.GetValueOrDefault(0, ""));
        if (current != id)
        {
            current = id; Missing = false;
            try { source = o.Selected < 8 ? Artwork.Theme(o.Selected) : Artwork.Read(Artwork.Local(id)); }
            catch { source = Artwork.Theme(0); Missing = true; }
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
        tile.CornerRadius = new(skin.Shape == 1 ? size : skin.Shape == 2 ? size * .24 : 0);
        tile.BorderThickness = new(skin.Thickness);
        tile.BorderBrush = Ui.Brush(skin.Outline);
        bool glow = state == Mood.Drop || skin.Glow || state == Mood.Error;
        tile.Effect = glow || skin.Shadow ? new DropShadowEffect { BlurRadius = glow ? 15 : 9, ShadowDepth = glow ? 0 : 3, Opacity = glow ? .95 : .33, Color = state == Mood.Error ? Colors.Crimson : glow ? Ui.Accent.Color : Colors.MidnightBlue } : null;
        mood = state; motion = o.Motion; Animate();
    }
    void Animate()
    {
        frames.Stop(); pulse.Stop();
        if (shown && motion && source?.Images.Length > 1) { frames.Interval = TimeSpan.FromMilliseconds(source.Delays[frame]); frames.Start(); }
        wave.Visibility = mood is Mood.Speaking or Mood.Busy ? Visibility.Visible : Visibility.Collapsed;
        if (shown && motion && wave.Visibility == Visibility.Visible) pulse.Start();
        foreach (var property in new[] { TranslateTransform.XProperty, TranslateTransform.YProperty }) offset.BeginAnimation(property, null);
        double zoom = motion ? mood == Mood.Drop ? 1.16 : mood == Mood.Hover ? 1.09 : 1 : 1;
        foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
        {
            var a = new DoubleAnimation(zoom, TimeSpan.FromMilliseconds(160)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            scale.BeginAnimation(p, shown && motion ? a : null);
        }
        if (!motion || !shown) return;
        var anim = new DoubleAnimation(0, mood switch { Mood.Error => 5, Mood.Done => -9, Mood.Drop => -5, _ => -2.5 }, TimeSpan.FromMilliseconds(mood switch { Mood.Error => 65, Mood.Done => 175, Mood.Drop => 300, _ => 1650 }))
        {
            AutoReverse = true,
            RepeatBehavior = mood is Mood.Error or Mood.Done ? new RepeatBehavior(3) : RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Timeline.SetDesiredFrameRate(anim, 30);
        offset.BeginAnimation(mood == Mood.Error ? TranslateTransform.XProperty : TranslateTransform.YProperty, anim);
    }
}

