using Microsoft.Win32;
namespace FloatTranslate;
partial class Options{
    public List<int> RecentSkins {get;set;}=[];
    public void TrackSkin(){
        RecentSkins??=[];
        RecentSkins=RecentSkins.Prepend(Selected).Where(i=>i>=0&&i<16+Custom.Count).Distinct().Take(6).ToList();
    }
}
partial class FloatWindow{
    internal void PickSkin(int id){
        if(id<0||id>=16+o.Custom.Count)return;
        try{
            if(id>=16)Artwork.Cached(o.At(id).Files[0]);
            o.Selected=id;VM.Apply();
            Preferences?.RepaintLibrary();
        }catch{Balloon("無法開啟這個造型，請重新匯入圖片。");}
    }
    async void ImportSkin(){
        var dialog=new OpenFileDialog{Title="加入新造型",Filter="圖片|*.png;*.jpg;*.jpeg;*.gif;*.webp;*.svg"};
        if(dialog.ShowDialog()!=true)return;
        try{
            var file=await Task.Run(()=>Artwork.Import(dialog.FileName));
            if(App.Exiting)return;
            int prior=o.Selected;
            var item=new Skin{Name=Path.GetFileNameWithoutExtension(dialog.FileName)};
            item.Files[0]=file;o.Custom.Add(item);o.Selected=o.Custom.Count+15;
            if(!VM.Flush()){o.Custom.Remove(item);o.Selected=prior;Artwork.Release(o,file);throw new IOException();}
            PickSkin(o.Selected);
        }catch{Balloon("無法匯入圖片，請檢查格式、大小及寫入權限。");}
    }
    internal void QuickSkins(ContextMenu menu){
        MenuItem Add(string label,Action? action=null){
            var item=new MenuItem{Header=label,Padding=new(7,4,7,4)};
            if(action!=null)item.Click+=(_,_)=>action();
            menu.Items.Add(item);return item;
        }
        void Gallery(string title,IEnumerable<int> ids){
            var parent=Add(title);
            var choices=ids.ToArray();
            if(choices.Length==0){parent.Items.Add(new MenuItem{Header="尚無收藏造型",IsEnabled=false});return;}
            parent.Items.Add(new MenuItem{Header="載入造型…"});
            parent.SubmenuOpened+=(sender,e)=>{
                if(!ReferenceEquals(parent,e.OriginalSource))return;
                parent.Items.Clear();
                foreach(int id in choices){
                    if(id>=16+o.Custom.Count)continue;
                    var skin=o.At(id);
                    var item=new MenuItem{MinHeight=44};
                    var caption=new TextBlock{Text=skin.Name+(id==o.Selected?"　使用中":""),VerticalAlignment=VerticalAlignment.Center,Margin=new(10,0,4,0),MaxWidth=200,TextTrimming=TextTrimming.CharacterEllipsis};
                    try{item.Header=Ui.Row(new Image{Source=Artwork.RenderSkin(o,id,64),Width=40,Height=40},caption);}
                    catch{item.Header=caption;item.IsEnabled=false;}
                    item.Click+=(_,_)=>PickSkin(id);parent.Items.Add(item);
                }
            };
        }
        void Values(string title,double[] values,double current,string unit,Action<double> set){
            var parent=Add(title+"　"+current+unit);
            foreach(double n in values.Append(current).Distinct().Order()){
                var item=new MenuItem{Header=n+unit,IsChecked=current==n};
                item.Click+=(_,_)=>{set(n);VM.Apply();};parent.Items.Add(item);
            }
        }
        Gallery("最近使用的造型",o.RecentSkins);
        Gallery("收藏造型",Enumerable.Range(0,16+o.Custom.Count).Where(i=>o.At(i).Favorite));
        Add("隨機切換造型",()=>{int prior=o.Selected;o.Randomize();int next=o.Selected;o.Selected=prior;PickSkin(next);});
        Add("快速匯入圖片…",ImportSkin);
        Values("角色大小",[32,48,64,76,96,120,160,200],o.Size," px",x=>o.Size=x);
        Values("透明度",[10,25,50,75,90,100],o.Alpha,"%",x=>o.Alpha=x);
        Add(o.Motion&&!o.Static?"關閉動畫":"開啟動畫",()=>{o.Motion=!o.Motion||o.Static;o.Static=false;VM.Apply();});
    }
}
partial class SettingsWindow{
    internal void RepaintLibrary(){if(section==1){slot=0;ResetTrack();Navigate(1,true);}}
}
