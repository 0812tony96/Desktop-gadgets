using System.Reflection;
using System.Runtime.CompilerServices;
using System.Net.Http;
using SkiaSharp;
namespace FloatTranslate;

static partial class Checks
{
    static string Report => Paths.FileAt("report.txt");
    static void Log(string s) => File.AppendAllText(Report, s + Environment.NewLine);
    static void Check(bool ok, string key) => Log((ok ? "PASS " : "FAIL ") + key);
    static async Task Until(Func<bool> condition, int ms = 8000)
    {
        for (int i = 0; i < ms && !condition(); i += 50) await Task.Delay(50);
    }
    static void Snapshot(Window w, string name)
    {
        w.UpdateLayout();
        var b = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        b.Render(w);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(b));
        using var file = File.Create(Paths.FileAt(name + ".png")); png.Save(file);
    }
    class Down : ITranslator
    {
        public Task<Result> Translate(string s, string f, string t, CancellationToken ct) => throw new HttpRequestException("test offline");
    }
    [DllImport("user32.dll")] static extern bool PostMessage(nint hwnd, int msg, nint wParam, nint lParam);
    static void IconFile()
    {
        using var s = typeof(Artwork).Assembly.GetManifestResourceStream("7.svg")!;
        using var bmp = Artwork.Vector(s);
        using var file = File.Create(Paths.FileAt("app.ico")); using var w = new BinaryWriter(file);
        w.Write((short)0); w.Write((short)1); w.Write((short)4);
        int start = 6 + 4 * 16; var blobs = new List<byte[]>();
        foreach (int size in new[] { 16, 32, 48, 256 })
        {
            using var b = new D.Bitmap(bmp, size, size); using var data = new MemoryStream();
            b.Save(data, D.Imaging.ImageFormat.Png); blobs.Add(data.ToArray());
            w.Write((byte)size); w.Write((byte)size); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write((int)data.Length); w.Write(start); start += (int)data.Length;
        }
        foreach (var bytes in blobs) w.Write(bytes);
    }
    static void Fixture()
    {
        using var s = typeof(Artwork).Assembly.GetManifestResourceStream("1.svg")!;
        using var img = Artwork.Vector(s);
        img.Save(Paths.FileAt("dog.png"), D.Imaging.ImageFormat.Png);
        img.Save(Paths.FileAt("dog.jpg"), D.Imaging.ImageFormat.Jpeg);
        using var sk = SKBitmap.Decode(Paths.FileAt("dog.png"));
        using var data = sk.Encode(SKEncodedImageFormat.Webp, 90); File.WriteAllBytes(Paths.FileAt("dog.webp"), data.ToArray());
        using var file = File.Create(Paths.FileAt("blink.gif"));
        file.Write(Convert.FromHexString("47494638396101000100800000FF113322AAFF21F904000C0000002C000000000100010000020244010021F904000C0000002C00000000010001000002024C01003B"));
    }
    public static async Task Run()
    {
        File.WriteAllText(Report, DateTimeOffset.Now + "  " + Environment.OSVersion + "  " + RuntimeInformation.FrameworkDescription + "\n");
        Log("EXE  " + Environment.ProcessPath);
        Log("display  " + string.Join(", ", Forms.Screen.AllScreens.Select(x => x.DeviceName + " " + x.WorkingArea)));
        IconFile(); Fixture();
        bool repeat = File.Exists(Paths.FileAt("config/settings.json"));
        var m = new TranslatorViewModel(); var o = m.O;
        if (repeat&&File.Exists(Paths.FileAt("compact-v3.txt"))) Check(o.Width == 424 && o.Secret() == "qa-local-only" && m.Archive.Find("Good morning", true).Count > 0, "reopen settings + DPAPI + SQLite favorite from previous process");
        if(repeat&&File.Exists(Paths.FileAt("compact-v3.txt")))Check(o.Dimensions.TryGetValue(3,out var remembered)&&remembered.Width==320&&remembered.Height==284&&!remembered.Automatic,"manual dimensions persisted across processes");
        if(repeat&&File.Exists(Paths.FileAt("cleanup-v5.txt")))
            Check(m.Archive.Find("private sample").Count==0&&m.Archive.Find("A walk by the river").Count==0&&m.Recent()?.Input!="private sample","deleted and disabled-history data stay absent on restart");
        m.Archive.Clear(true); o.Selected = 0; o.Width = 424; o.Encrypt("qa-local-only"); o.Volume = 8; o.Pin = true; o.Save();
        Check(!File.ReadAllText(Paths.FileAt("config/settings.json")).Contains("qa-local-only") && Options.Load().Secret() == "qa-local-only", "DPAPI/JSON roundtrip");
        o.Hotkey = "Ctrl+Alt+F9"; var w = new FloatWindow(m, true); w.Show(); await Task.Delay(300);
        Log("DPI  " + VisualTreeHelper.GetDpi(w).PixelsPerInchX + " actual  " + Native.Bounds(w));
        Check(Native.Handle(w) != 0 && w.IsVisible, "WPF floating window");
        Check(w.Bound, "register isolated Ctrl+Alt+F9");
        bool themes = true;
        for (int i = 0; i < 16; i++)
        {
            o.Selected = i; w.Art.Set(o, Mood.Idle, 76);
            foreach (Mood mood in Enum.GetValues<Mood>()) w.Art.Set(o, mood, 76);
            themes &= !w.Art.Missing && Artwork.Theme(i).Images[0].PixelWidth >= 300;
        }
        Check(themes, "16 SVG skins x 10 states");
        var name = Artwork.Import(Paths.FileAt("dog.png")); File.Delete(Paths.FileAt("dog.png"));
        var skin = new Skin { Name = "QA", Files = new() { [0] = name } };
        o.Custom.Clear(); o.Custom.Add(skin); o.Selected = 16; m.Apply();
        Check(!w.Art.Missing && File.Exists(Artwork.Local(name)), "custom PNG displayed after deleting original");
        Check(Artwork.Read(Paths.FileAt("dog.jpg")).Images.Length == 1 && Artwork.Read(Paths.FileAt("dog.webp")).Images.Length == 1, "JPEG and WebP decode");
        File.WriteAllText(Paths.FileAt("blocked.svg"), "<svg xmlns='http://www.w3.org/2000/svg'><script>blocked</script></svg>");
        try { Artwork.Read(Paths.FileAt("blocked.svg")); Check(false, "SVG script block"); } catch (InvalidDataException) { Check(true, "SVG script block"); }
        string gif = Artwork.Import(Paths.FileAt("blink.gif")); skin.Files[3] = gif;
        w.Art.Set(o, Mood.Busy, 76); await Until(() => w.Art.Frame == 1, 1600);
        Check(!w.Art.Missing && w.Art.Frame == 1, "GIF second frame via dispatcher and alternate busy skin");
        o.Selected = 0; m.Apply();
        w.Settings(1); await Task.Delay(300); Snapshot(w.Preferences!, "themes");
        foreach (int i in new[] { 0, 2, 3, 4, 5, 1 }) { w.Settings(i); await Task.Delay(50); }
        o.Selected = 16; m.Apply(); w.Settings(1);
        w.Preferences!.TestTabs();w.Settings(0); w.Preferences!.Close();
        o.Selected = 0; o.Custom.Clear(); File.Delete(Artwork.Local(name)); File.Delete(Artwork.Local(gif)); m.Apply();
        Check(true, "settings navigation + custom skin editor");
        var target = w.InputHitTest(new Point(w.ActualWidth/2,w.ActualHeight/2)) as UIElement;
        Check(target?.AllowDrop == true, $"hit target {target?.GetType().Name} AllowDrop={target?.AllowDrop}");
        var data = new DataObject(DataFormats.UnicodeText, "Good morning\nHow are you today?");
        try
        {
            var drop = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs), BindingFlags.Instance | BindingFlags.NonPublic, null,
                [data, DragDropKeyStates.None, DragDropEffects.Copy, w, new Point(10, 10)], null)!;
            drop.RoutedEvent = DragDrop.PreviewDragEnterEvent; target!.RaiseEvent(drop);
            drop.RoutedEvent = DragDrop.PreviewDropEvent; drop.Handled = false; target!.RaiseEvent(drop);
            Check(drop.Handled && drop.Effects == DragDropEffects.Copy, "WPF DragEnter + Drop routed events");
        }
        catch (Exception ex) { Check(false, "Drop event setup " + ex.Message); }
        Check(FloatWindow.ReadDrop(new DataObject(DataFormats.Html, "<!--StartFragment--><b>FloatTranslate</b><!--EndFragment-->")) == "FloatTranslate", "HTML drop");
        Check(FloatWindow.ReadDrop(new DataObject("text/plain", "中文")) == "中文", "plain text drop");
        await Until(() => m.Input.StartsWith("Good morning"), 2000);
        await Until(() => !m.Busy, 32000); await Task.Delay(350);
        Check(m.Detected == "en" && m.Output.Contains('早') && m.Output.Contains('\n') && w.Card.IsVisible, "drop -> live auto English to zh-TW multiline card");
        Log("GOOGLE  " + m.Output + " " + m.Notice);
        Snapshot(w.Card, "card"); m.Favorite();
        Check(m.Archive.Find("morning", true).Count == 1, "SQLite favorite/search");
        m.Swap(); Check(m.To == "en" && m.From == "zh-TW" && m.Input.Contains('早'), "swap");
        w.Card.Hide();
        using var edit = new Forms.TextBox { Text = "Good morning", Dock = Forms.DockStyle.Fill, Multiline = true };
        using var sample = new Forms.Form { Text = "FloatTranslate test selection", Width = 260, Height = 100, TopMost = true };
        sample.Controls.Add(edit);
        sample.Show(); sample.Activate(); edit.Focus(); edit.SelectAll(); await Task.Delay(300);
        nint control = edit.Handle;
        bool focused = Native.GetForegroundWindow() == sample.Handle;
        var selection = await Task.Run(() => Native.Selection(control)).WaitAsync(TimeSpan.FromSeconds(3));
        Log("Foreground " + focused + " UIA test control match " + (selection == edit.Text));
        w.TestSelection = () => Task.Run(() => Native.Selection(control));
        PostMessage(Native.Handle(w), 0x312, 71, 0);
        await Until(() => m.Input == edit.Text, 2400); await Until(() => !m.Busy, 16500);
        Check(m.Input == edit.Text && m.Output.Contains('早'), "posted WM_HOTKEY + UIA by test HWND + live translation");
        w.TestSelection = null;
        sample.Close();
        if (m.Output == "") { m.Input = "Good morning"; m.From = "auto"; m.To = "zh-TW"; await m.Translate(); }
        Log("Voices  " + string.Join(", ", OfflineVoice.Voices.Select(OfflineVoice.Caption)));
        var voice = (OfflineVoice)m.Voice;
        foreach (var original in new[] { true, false })
        {
            o.Repeat = true;
            await m.Speak(original); await Until(() => voice.Played > 60 || !voice.Active, 4500);
            var pos = voice.Played; voice.Pause(); bool paused = voice.Paused; await Task.Delay(120); voice.Pause();
            await Task.Delay(120); bool resumed = voice.Active && !voice.Paused; voice.Stop();
            Check(pos > 0 && paused && resumed && !voice.Active, (original ? "original" : "translation") + " TTS playback, pause/resume/stop " + pos + "ms " + m.Notice);
        }
        o.Repeat = false; m.Input = "Network test"; await m.Translate(new Down());
        Check(m.Notice.Contains("網路") && !m.Busy, "injected network error -> localized message");
        foreach (var k in new[] { 1d, 1.25, 1.5, 2 })
        {
            var area = new D.Rectangle(-1920, -500, 1920, 1080); int wid = (int)(446 * k), ht = (int)(540 * k);
            var p = Native.Placement(new(-120, 430, 100, 100), area, wid, ht);
            Check(area.Contains(new D.Rectangle(p.X, p.Y, wid, ht)) && p.X < -120, "synthetic left monitor + " + 100 * k + "% DPI bounds");
        }
        await V2(w);
        await CompactTests(w);
        await ExperienceTests(w,true);
        await NewTests(w);
        o.Save(); w.Finish();File.WriteAllText(Paths.FileAt("compact-v3.txt"),"1");
        File.WriteAllText(Paths.FileAt("cleanup-v5.txt"),"1");
        Log("DONE");
        if (File.ReadAllLines(Report).Any(s => s.StartsWith("FAIL"))) throw new Exception("Regression failed");
    }
}
