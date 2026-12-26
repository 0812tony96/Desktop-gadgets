namespace FloatTranslate;

class App : Application
{
    public static bool Exiting;
    [STAThread]
    public static int Main(string[] args)
    {
        bool test = args.Contains("--self-test"), smoke = args.Contains("--smoke-test");
        using var mutex = new Mutex(true, @"Local\FloatTranslate.cxu49" + (test ? ".check" : ""), out bool first);
        if (!first) return 2;
        if (test || smoke) Paths.Root = Path.Combine(Paths.Root, "build", test ? "qa" : "smoke");
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        try
        {
            Paths.Init();
            if (test)
            {
                app.Startup += async (_, _) =>
                {
                    int code = 0;
                    try { await Checks.Run(); }
                    catch (Exception ex) { File.AppendAllText(Paths.FileAt("report.txt"), "\nFATAL " + ex); code = 1; }
                    Exiting = true; app.Shutdown(code);
                };
            }
            else
            {
                var vm = new TranslatorViewModel(); var widget = new FloatWindow(vm);
                app.MainWindow = widget; widget.Show();
                if (smoke)
                {
                    app.Dispatcher.InvokeAsync(async () =>
                    {
                        await Task.Delay(4100);
                        File.WriteAllText(Paths.FileAt("startup.txt"), "Visible=" + widget.IsVisible + "; Bounds=" + Native.Bounds(widget) + "; Bound=" + widget.Bound + "; Fullscreen=" + Native.Fullscreen());
                        widget.Exit();
                    });
                }
                app.SessionEnding += (_, _) => { Exiting = true; widget.Finish(); };
            }
            return app.Run();
        }
        catch (Exception ex)
        {
            if (test) File.AppendAllText(Paths.FileAt("report.txt"), "\nSTART " + ex);
            else MessageBox.Show("啟動或執行失敗，請確認檔案可寫入，且已安裝 Windows 媒體功能。\n" + ex.Message, "漂浮翻譯");
            return 1;
        }
    }
}
