using System.Diagnostics;
namespace FloatTranslate;

static class MeasureRun
{
    [DllImport("user32.dll")] static extern uint GetGuiResources(nint process,int kind);
    public static async Task Execute(string[] args){
        int seconds=args.Contains("--endurance")?28800:args.Contains("--ten-minutes")?600:35;
        int interval=seconds>600?60:5;
        using var p=Process.GetCurrentProcess();
        var since=p.StartTime.ToUniversalTime();
        var log=Paths.FileAt("metrics.csv");
        File.WriteAllText(log,"phase,elapsed_s,cpu_pct,working_MiB,private_MiB,managed_MiB,gdi,user,handles,gen2\n");
        var watch=Stopwatch.StartNew();
        double oldTime=0,oldCpu=0;
        void Row(string name){
            p.Refresh();
            double t=watch.Elapsed.TotalSeconds,cpu=p.TotalProcessorTime.TotalSeconds;
            double percent=oldTime==0?0:100*(cpu-oldCpu)/(t-oldTime)/Environment.ProcessorCount;
            File.AppendAllText(log,FormattableString.Invariant($"{name},{(DateTime.UtcNow-since).TotalSeconds:F3},{percent:F4},{p.WorkingSet64/1048576d:F2},{p.PrivateMemorySize64/1048576d:F2},{GC.GetTotalMemory(false)/1048576d:F2},{GetGuiResources(p.Handle,0)},{GetGuiResources(p.Handle,1)},{p.HandleCount},{GC.CollectionCount(2)}\n"));
            oldTime=t;oldCpu=cpu;
        }
        Row("runtime");
        var vm=new TranslatorViewModel();
        vm.O.Assign(new Options{Hotkey="Ctrl+Alt+F10",EnabledKeys=[false,false,false,false,false,false],Fullscreen=false,SleepSeconds=0,Topmost=false,History=false,Popup=false,Volume=5});
        Row("model");
        var w=new FloatWindow(vm,true);Row("widget");
        var rendered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        w.ContentRendered+=(_,_)=>rendered.TrySetResult();
        w.Show();w.EnableMonitor();await rendered.Task.WaitAsync(TimeSpan.FromSeconds(15));
        Row("firstFrame");
        await Task.Delay(3500);Row("warm");
        var span=Stopwatch.StartNew();
        while(span.Elapsed.TotalSeconds<seconds){
            await Task.Delay(interval*1000);Row("idle");
        }
        w.Hide();await Task.Delay(1200);Row("hideStart");
        for(int i=0;i<6;i++){await Task.Delay(5000);Row("hidden");}
        if(seconds==35||args.Contains("--phases")){
            w.Show();w.Card.Open(w,true);await Task.Delay(400);Row("card");
            w.Settings(0);await Task.Delay(500);Row("settings");
            w.Settings(1);await Task.Delay(500);Row("skins");
            w.Preferences!.Close();await Task.Delay(300);Row("closed");
            await vm.Voice.Say("Hello","en");await Task.Delay(600);Row("speech");vm.Voice.Stop();
        }
        w.Finish();
    }
}
