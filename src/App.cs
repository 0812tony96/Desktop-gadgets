namespace FloatTranslate;

class App : Application
{
    public static bool Exiting;
    [STAThread]
    public static int Main(string[] args)
    {
        if(args.SequenceEqual(new[]{"--test-payload"}))return Checks.Payload();
        bool interactive=args.Contains("--interactive-test");
        bool feature=args.Contains("--feature-test");
        bool quick=args.Contains("--layout-test");
        bool bench=args.Contains("--measure");
        bool sample=args.Contains("--idle-test");
        bool test = feature||bench||sample||quick||args.Contains("--self-test"), smoke = args.Contains("--smoke-test");
        using var mutex = new Mutex(true, @"Local\FloatTranslate.cxu49" + (bench?".measure":sample?".profile":test ? ".check" : interactive?".interactive":""), out bool first);
        if (!first) return 2;
        if(interactive)Paths.Root=Path.Combine(Paths.Root,"build","interactive");
        if (test || smoke) Paths.Root = Path.Combine(Paths.Root, "build", feature?"feature":bench?(args.Contains("--endurance")?"endurance":args.Contains("--ten-minutes")?"ten":"measure"):sample?"idle":quick?"layout":test ? "qa" : "smoke");
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        try
        {
            Paths.Init();
            if (test)
            {
                app.Startup += async (_, _) =>
                {
                    int code = 0;
                    try { if(feature)await Checks.Features();else if(bench)await MeasureRun.Execute(args);else if(sample)await Checks.Idle();else if(quick)await Checks.LayoutOnly();else await Checks.Run(); }
                    catch (Exception ex) { File.AppendAllText(Paths.FileAt("report.txt"), "\nFATAL " + ex); code = 1; }
                    Exiting = true; app.Shutdown(code);
                };
            }
            else
            {
                var vm = new TranslatorViewModel();
                if(interactive){vm.O.Taskbar=true;vm.O.StartHidden=false;vm.O.Hotkey="Ctrl+Alt+F9";vm.O.X=980;vm.O.Y=480;vm.O.Positions.Clear();vm.O.Size=110;vm.O.Idle=false;}
                var widget = new FloatWindow(vm);
                app.MainWindow = widget; widget.Show();if(vm.O.StartHidden&&!smoke)widget.Minimize();
                if(interactive){
                    vm.O.Pin=true;vm.O.History=false;vm.O.Fullscreen=false;vm.O.Topmost=true;vm.Apply();
                    vm.Completed+=()=>File.AppendAllText(Paths.FileAt("results.txt"),DateTime.Now.ToString("T")+"  "+(vm.Input.Trim() is "Good morning" or "Hello" or "Apple"?vm.Input.Trim()+" "+vm.Output:"其他輸入")+"\n");
                    app.Dispatcher.InvokeAsync(async()=>{await Task.Delay(360000);if(!Exiting)widget.Exit();});
                }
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
