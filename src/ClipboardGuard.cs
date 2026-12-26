namespace FloatTranslate;

// Duplicate the native handles while the clipboard is locked. Never deserialize private formats.
sealed class ClipboardGuard:IDisposable{
    [DllImport("user32.dll")] static extern bool OpenClipboard(nint window);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    [DllImport("user32.dll")] static extern uint EnumClipboardFormats(uint format);
    [DllImport("user32.dll")] static extern nint GetClipboardData(uint format);
    [DllImport("user32.dll")] static extern nint SetClipboardData(uint format,nint data);
    [DllImport("user32.dll")] internal static extern uint GetClipboardSequenceNumber();
    [DllImport("ole32.dll")] static extern nint OleDuplicateData(nint data,uint format,uint flags);
    [DllImport("kernel32.dll")] static extern nint GlobalFree(nint data);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint data);
    [DllImport("gdi32.dll")] static extern bool DeleteEnhMetaFile(nint data);
    readonly List<(uint format,nint handle)> saved=new();
    public uint Sequence{get;private set;}
    public bool Capture(){
        if(!OpenClipboard(0))return false;
        try{
            for(uint f=EnumClipboardFormats(0);f!=0;f=EnumClipboardFormats(f)){
                if(f is 3 or 0x80 or 0x83 or >=0x200 and <=0x3ff)return false;
                var raw=GetClipboardData(f);if(raw==0)return false;
                var ptr=OleDuplicateData(raw,f,2);if(ptr==0)return false;
                saved.Add((f,ptr));
            }
            Sequence=GetClipboardSequenceNumber();return true;
        }finally{CloseClipboard();}
    }
    public bool Restore(uint expected,nint owner){
        if(owner==0||!OpenClipboard(owner))return false;
        try{
            if(expected!=GetClipboardSequenceNumber()||!EmptyClipboard())return false;
            bool ok=true;
            for(int i=0;i<saved.Count;i++){
                var(f,p)=saved[i];
                if(SetClipboardData(f,p)!=0)saved[i]=(f,0);else ok=false;
            }
            return ok;
        }finally{CloseClipboard();}
    }
    public void Dispose(){
        foreach(var(f,p) in saved)if(p!=0){
            if(f is 2 or 9 or 0x82)DeleteObject(p);else if(f is 14 or 0x8e)DeleteEnhMetaFile(p);else GlobalFree(p);
        }
        saved.Clear();
    }
}
