using System.Net;
using System.Net.Http;
using System.Text.Json;
namespace FloatTranslate;
partial class Card{
    internal double BarHeight=>toolSlot.ActualHeight;
    internal bool RibbonVisible=>ribbon.IsVisible;
    internal void TestFold(bool hidden)=>ShowTools(!hidden);
}
partial class FloatWindow{
    internal void TestShortcuts(bool defaults){
        o.Hotkey=defaults?Options.Defaults[0]:"Ctrl+Alt+F9";isolated=!defaults;BindAll();
    }
}
static partial class Checks{
    class OfflineHandler(HttpStatusCode code):HttpMessageHandler{
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
            =>code==0?throw new HttpRequestException("test"):Task.FromResult(new HttpResponseMessage(code));
    }
    static async Task V5(FloatWindow w){
        var m=w.VM;var o=m.O;var c=w.Card;
        var prior=JsonSerializer.Serialize(o);
        var archive=m.Archive;var saved=archive.Find();
        archive.Clear(true);
        o.Assign(new Options{Hotkey="Ctrl+Alt+F9",Pin=true,Theme=1,Motion=false,History=false});
        m.Apply();
        try{
            await OcrTests(w);
            archive.Clear(true);o.History=true;
            var first=archive.Add("en","zh-TW","Good morning","早安",true);
            var middle=archive.Add("en","zh-TW","A walk by the river","沿著河邊散步");
            var latest=archive.Add("en","zh-TW","See you tomorrow","明天見");
            m.Browse(0);c.Open(w,false);await Task.Delay(120);
            int epoch=archive.Epoch;
            await m.Speak(true);bool active=m.Voice.Active;
            bool back=c.MoveHistory(-1)&&m.Row==middle&&active&&!m.Voice.Active;
            await Task.Delay(160);
            Check(back&&c.Counter=="2 / 3"&&c.RibbonVisible,"previous and stop speech; position "+c.Counter);
            SaveFrame(Raster(c,VisualTreeHelper.GetDpi(c).DpiScaleX),"history-nav");
            Check(c.MoveHistory(1)&&m.Row==latest&&!c.MoveHistory(1)&&archive.Find().Count==3&&!m.Busy,"next without translation or duplicate");
            c.SwitchLayout(4);await Task.Delay(100);
            Check(!c.RibbonVisible&&c.MoveHistory(-1)&&m.Row==middle,"ultra navigation stays accessible");
            c.SwitchLayout(1);w.Settings(4);await Task.Delay(140);
            m.Favorite();bool yes=archive.Record(middle)?.Star==true&&m.Star;
            archive.Mark(middle,false);
            Check(yes&&!m.Star&&archive.Find("",true).Count==1,"card favorite + archive unstar synchronization");
            w.Preferences!.Close();
            archive.Clear(false);
            Check(archive.Record(first)?.Star==true&&archive.Find().Count==1&&m.Row==0&&m.Output==""&&m.Recent()?.Id==first,"clear ordinary records preserves favorites only");
            o.History=false;var stub=new Stub();m.Input="private sample";await m.Translate(stub);
            Check(archive.Find().Count==1&&m.Recent()?.Input=="private sample"&&Translation.CacheCount>0,"no history writes with history disabled");
            o.Gestures[2]=3;w.RunGesture(2);Check(archive.Find().Count==1,"recent shortcut no implicit insert");
            archive.Clear(true);
            bool gone=m.Recent()==null&&m.Output==""&&m.Input==""&&Translation.CacheCount==0;
            foreach(var action in new[]{3,4,5}){
                o.Gestures[2]=action;w.RunGesture(2);gone&=!m.Voice.Active&&m.Output==""&&m.Input=="";
            }
            m.Refresh();
            Check(gone&&archive.Find().Count==0&&!c.MoveHistory(0,first,epoch),"clear all invalidates recent, speech, menus and translation cache");
            m.Input="late";var pending=m.Translate(stub);archive.Clear(true);await pending;
            using(var db=new Archive())Check(db.Find().Count==0&&m.Output==""&&Translation.CacheCount==0,"late result cannot repopulate cleared data; reopen SQLite");
            archive.Add("en","zh-TW","New","新的");
            Check(!m.Browse(first,0,epoch),"stale menu blocked even when SQLite reuses row id");
            m.Restore(new Entry(0,"","en","zh-TW","How are you today?","你今天過得如何？",false));
            o.ToolbarMode=1;o.FoldToolbar=true;o.Pin=false;o.Motion=true;c.Open(w,false);m.Apply();await Task.Delay(320);
            var bounds=Native.Bounds(c);c.TestFold(true);await Task.Delay(340);
            var small=Native.Bounds(c);
            Log("FOLD "+bounds+" -> "+small);
            Check(bounds.Height>small.Height+15&&small.Location==bounds.Location&&c.BarHeight<1,"smart fold shrinks and keeps origin");
            SaveFrame(Raster(c,VisualTreeHelper.GetDpi(c).DpiScaleX),"fold");
            c.TestFold(false);await Task.Delay(350);
            Check(Math.Abs(Native.Bounds(c).Height-bounds.Height)<2,"smart fold expands to prior height");
            o.Pin=true;c.TestFold(true);await Task.Delay(200);
            Check(c.BarHeight>30,"pinned card keeps height");
            c.Hide();o.ToolbarMode=0;o.Motion=false;
            Check(!w.SetShortcut(3,o.Hotkey,true,out var err)&&err.Contains("重複"),"shortcut duplicate rejected");
            var h=Native.Handle(w);
            bool held=Native.RegisterHotKey(h,591,0x4003,0x7A);
            try{Check(held&&!w.SetShortcut(0,"Ctrl+Alt+F11",true,out _)&&w.Bound&&o.Hotkey=="Ctrl+Alt+F9","OS conflict preserves previous binding");}
            finally{if(held)Native.UnregisterHotKey(h,591);}
            Check(w.SetShortcut(0,o.Hotkey,false,out _)&&!w.Bound&&w.SetShortcut(0,o.Hotkey,true,out _)&&w.Bound,"disable and re-enable hotkey");
            o.Targets[1]="fr";m.Flush();var loaded=Options.Load();
            Check(loaded.Targets[1]=="fr"&&loaded.Hotkey==o.Hotkey&&loaded.FoldToolbar,"reload new preferences");
            w.PickSkin(9);w.PickSkin(4);w.PickSkin(0);
            Check(o.Selected==0&&o.RecentSkins.Take(3).SequenceEqual(new[]{0,4,9}),"quick skin order and selection");
            Check(Artwork.CachedBytes<=16L*1024*1024,"bounded image cache "+Artwork.CachedBytes);
            var menu=w.ContextMenu!;menu.PlacementTarget=w;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Right;
            menu.IsOpen=true;await Task.Delay(250);
            var recent=menu.Items.OfType<MenuItem>().First(x=>x.Header.ToString()=="最近使用的造型");
            recent.IsSubmenuOpen=true;await Task.Delay(350);
            var entries=recent.Items.OfType<MenuItem>().ToArray();
            Check(entries.Length>=3&&entries[0].Header is StackPanel gallery&&gallery.Children[0] is Image thumb&&thumb.ActualWidth>=38,"recent skin thumbnails");
            SaveMenu(menu,entries[0]);menu.IsOpen=false;
            o.Targets=["en","ja"];
            w.TestShortcuts(true);
            foreach(var (id,name) in new[]{(7,"ocr-options"),(8,"keys"),(9,"about")}){
                w.Settings(id);await Task.Delay(250);Snapshot(w.Preferences!,name);
            }
            w.Preferences!.Close();w.TestShortcuts(false);
            Check(Updates.Parse("v1.10.0")>Updates.Parse("1.9.9")&&Updates.Parse("1.5")==Updates.Parse("1.5.0+3")&&Updates.Parse("1.9.0-beta")==null,"release numeric comparison and prerelease guard");
            Check(Updates.Describe("{\"prerelease\":false,\"draft\":false,\"tag_name\":\"v9.0.1\"}").Contains("發現"),"stable release detected");
            Check((await Updates.Check(default,new OfflineHandler(HttpStatusCode.NotFound))).Contains("尚未")&&
                  (await Updates.Check(default,new OfflineHandler(0))).Contains("網路"),"no release + offline responses");
            Log("GITHUB "+await Updates.Check());
            Log("VERSION "+Updates.Current+" "+Updates.Info("Commit")+" "+Updates.Info("BuildDate"));
        }finally{
            archive.Clear(true);archive.Merge(saved.ToArray(),()=>{});
            o.Assign(JsonSerializer.Deserialize<Options>(prior)!);m.Apply();c.Hide();m.Flush();
        }
    }
    static void SaveMenu(ContextMenu menu,MenuItem child){
        var root=(FrameworkElement)PresentationSource.FromVisual(child).RootVisual;
        menu.UpdateLayout();root.UpdateLayout();
        var k=VisualTreeHelper.GetDpi(menu).DpiScaleX;
        int width=(int)Math.Ceiling(k*(menu.ActualWidth+root.ActualWidth+4)),height=(int)Math.Ceiling(k*Math.Max(menu.ActualHeight,root.ActualHeight+120));
        var b=new RenderTargetBitmap(width,height,96*k,96*k,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.DrawRectangle(new VisualBrush(menu),null,new Rect(0,0,menu.ActualWidth,menu.ActualHeight));
            dc.DrawRectangle(new VisualBrush(root),null,new Rect(menu.ActualWidth+4,105,root.ActualWidth,root.ActualHeight));
        }
        b.Render(visual);SaveFrame(b,"quick-skins");
    }
}
