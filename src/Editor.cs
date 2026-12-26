using System.Text.Json;
namespace FloatTranslate;

partial class Skin{
    public string Character {get;set;}="";
    public string Author {get;set;}="";
    public bool Favorite {get;set;}
    public int Order {get;set;}
    public bool MirrorX {get;set;}
    public bool MirrorY {get;set;}
    public bool Cut {get;set;}
    public double Angle {get;set;}
    public string ShadowColor {get;set;}="#262555";
    public string GlowColor {get;set;}="#8476FF";
    public double ShadowPower {get;set;}=.33;
    public double GlowPower {get;set;}=.9;
    public Skin Clone()=>JsonSerializer.Deserialize<Skin>(JsonSerializer.Serialize(this))!;
    public void Style(Skin other){
        foreach(var p in typeof(Skin).GetProperties())
            if(p.Name is not ("Files" or "Character" or "Author" or "Name" or "Favorite" or "Order"))p.SetValue(this,p.GetValue(other));
    }
}
static partial class Artwork{
    static readonly Dictionary<string,Frames> masks=new();
    public static Frames Process(string id,bool cut){
        var source=Cached(id);
        if(!cut)return source;
        if(masks.TryGetValue(id,out var found))return found;
        if(masks.Count>=2)masks.Remove(masks.Keys.First());
        return masks[id]=new(source.Images.Select(Transparent).ToArray(),source.Delays);
    }
    // Flood only edge-connected pixels near the most frequent border colour.
    internal static BitmapSource Transparent(BitmapSource source){
        int w=source.PixelWidth,h=source.PixelHeight;
        var p=new byte[w*h*4];source.CopyPixels(p,w*4,0);
        var border=Enumerable.Range(0,w).SelectMany(x=>new[]{x,(h-1)*w+x}).Concat(Enumerable.Range(0,h).SelectMany(y=>new[]{w*y,w*y+w-1})).ToArray();
        var cluster=border.GroupBy(i=>(p[i*4]/24,p[i*4+1]/24,p[i*4+2]/24,p[i*4+3]/24)).MaxBy(c=>c.Count())!;
        int seed=cluster.First()*4;
        if(p[seed+3]<200||cluster.Count()<border.Length/8)return source;
        int b=p[seed],g=p[seed+1],r=p[seed+2];
        var queue=new Queue<int>(border);var seen=new bool[w*h];
        while(queue.TryDequeue(out int i)){
            if(seen[i])continue;seen[i]=true;
            int k=i*4,db=p[k]-b,dg=p[k+1]-g,dr=p[k+2]-r;
            if(db*db+dg*dg+dr*dr>48*48)continue;
            Array.Clear(p,k,4);
            if(i%w>0)queue.Enqueue(i-1);if(i%w<w-1)queue.Enqueue(i+1);
            if(i>=w)queue.Enqueue(i-w);if(i<w*(h-1))queue.Enqueue(i+w);
        }
        var result=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,p,w*4);result.Freeze();return result;
    }
    public static BitmapSource RenderSkin(Options o,int index,int size=160){
        var view=new Mascot();
        int old=o.Selected;
        try{
            o.Selected=index;view.Set(o,Mood.Idle,size/1.35);
            view.Measure(new(size,size));view.Arrange(new Rect(0,0,size,size));view.UpdateLayout();
            var b=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);b.Render(view);b.Freeze();return b;
        }finally{o.Selected=old;}
    }
}

partial class Options{
    public double Speed {get;set;}=1;
    public double Amplitude {get;set;}=2.5;
    public double SleepSeconds {get;set;}=60;
    public int ClickStyle {get;set;}
    public bool Battery {get;set;}
    public bool Static {get;set;}
}
