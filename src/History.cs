namespace FloatTranslate;

partial class Archive
{
    public event Action<bool>? Changed;
    public int Epoch {get;private set;}
    static Entry ReadEntry(Microsoft.Data.Sqlite.SqliteDataReader r)=>
        new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetBoolean(6));
    public Entry? Record(long id,int direction=0){
        string query=id==0?"ORDER BY id DESC":direction switch{
            -1=>"WHERE id<$p0 ORDER BY id DESC",1=>"WHERE id>$p0 ORDER BY id",_=>"WHERE id=$p0"};
        using var cmd=Cmd("SELECT * FROM items "+query+" LIMIT 1",id==0?[]:[id]);
        using var reader=cmd.ExecuteReader();
        return reader.Read()?ReadEntry(reader):null;
    }
    public (long Position,long Total) Position(long id){
        using var cmd=Cmd("SELECT (SELECT count(*) FROM items WHERE id<=$p0),count(*) FROM items",id);
        using var r=cmd.ExecuteReader();r.Read();return(r.GetInt64(0),r.GetInt64(1));
    }
    public List<Entry> Latest(){
        using var cmd=Cmd("SELECT * FROM items ORDER BY id DESC LIMIT 12");
        using var r=cmd.ExecuteReader();List<Entry> items=[];
        while(r.Read())items.Add(ReadEntry(r));
        return items;
    }
}
partial class TranslatorViewModel
{
    public event Action? HistoryChanged;
    Entry? unsaved;
    public Entry? Recent()=>unsaved??Archive.Record(0);
    void RecordResult(){
        unsaved=Row==0?new(0,"",Detected,To,Input,Output,false):null;
        HistoryChanged?.Invoke();
    }
    void SyncArchive(bool cleared){
        if(cleared){
            unsaved=null;pending=default;
            if(Busy||Row==0||Archive.Record(Row)==null){
                Invalidate();Input="";Detected=From=O.From;To=O.To;
            }
        }
        if(Row!=0){
            if(Archive.Record(Row) is Entry e)Star=e.Star;
            else{Invalidate();Input="";}
        }
        HistoryChanged?.Invoke();Refresh();
    }
    public bool Browse(long id,int step=0,int? epoch=null){
        if(epoch.HasValue&&epoch!=Archive.Epoch)return false;
        var item=Archive.Record(id,step);
        if(item==null)return false;
        Restore(item);return true;
    }
}
partial class SettingsWindow{
    Action? updateHistory;
    void OnHistoryChanged()=>updateHistory?.Invoke();
}
