using System.Diagnostics;
using System.Runtime.InteropServices.ComTypes;
namespace FloatTranslate;

// Exchange only a fixed test object with a child of this binary. No keyboard,
// cursor, clipboard or other application's window participates in this test.
static partial class Checks
{
    static Guid iid=typeof(System.Runtime.InteropServices.ComTypes.IDataObject).GUID;
    [DllImport("ole32.dll",PreserveSig=false)] static extern void CreateStreamOnHGlobal(nint h,bool free,out IStream stream);
    [DllImport("ole32.dll",PreserveSig=false)] static extern void CoMarshalInterface(IStream s,ref Guid key,[MarshalAs(UnmanagedType.IUnknown)]object obj,int context,nint dest,int flags);
    [DllImport("ole32.dll",PreserveSig=false)] static extern void CoUnmarshalInterface(IStream s,ref Guid key,[MarshalAs(UnmanagedType.Interface)]out System.Runtime.InteropServices.ComTypes.IDataObject obj);
    internal static int Payload(){
        if(!Console.IsOutputRedirected)return 1;
        try{
            var app=new Application();
            var data=new DataObject();data.SetData(DataFormats.UnicodeText,"Good morning 早安");
            CreateStreamOnHGlobal(0,true,out var stream);
            CoMarshalInterface(stream,ref iid,data,0,0,0);
            stream.Stat(out var info,1);var bytes=new byte[(int)info.cbSize];
            stream.Seek(0,0,0);stream.Read(bytes,bytes.Length,0);
            Console.WriteLine(Convert.ToBase64String(bytes));Console.Out.Flush();
            app.Startup+=(_,_)=>Task.Run(async()=>{
                await Task.WhenAny(Task.Run(Console.ReadLine),Task.Delay(12000));
                await app.Dispatcher.InvokeAsync(()=>app.Shutdown());
            });
            int result=app.Run();GC.KeepAlive(data);return result;
        }catch(Exception e){Console.WriteLine("ERROR "+e.Message);return 1;}
    }
    static async Task ProbeDataObject(){
        using var child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--test-payload"){
            UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardInput=true,CreateNoWindow=true})!;
        try{
            var line=await child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(12));
            if(string.IsNullOrEmpty(line)||line.StartsWith("ERROR"))throw new IOException(line);
            var bytes=Convert.FromBase64String(line);
            CreateStreamOnHGlobal(0,true,out var s);s.Write(bytes,bytes.Length,0);s.Seek(0,0,0);
            CoUnmarshalInterface(s,ref iid,out var proxy);
            var data=new DataObject(proxy);
            Check(FloatWindow.ReadDrop(data)=="Good morning 早安","OLE Unicode IDataObject across processes (payload only)");
            Marshal.ReleaseComObject(proxy);
        }catch(Exception e){Check(false,"cross-process payload "+e.Message);}
        finally{
            child.StandardInput.Close();
            await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
        }
    }
}
