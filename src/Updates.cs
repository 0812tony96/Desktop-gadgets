using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using static FloatTranslate.Ui;
namespace FloatTranslate;

static class Updates
{
    internal const string Repo="https://github.com/0812tony96/Desktop-gadgets";
    const string Endpoint="https://api.github.com/repos/0812tony96/Desktop-gadgets/releases/latest";
    static Assembly Build=>typeof(Updates).Assembly;
    public static string Info(string key)=>Build.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a=>a.Key==key)?.Value is {Length:>0} s?s:"未提供";
    public static Version Current=>Build.GetName().Version!;
    internal static Version? Parse(string? value){
        if(value==null||!Regex.IsMatch(value,@"^[vV]?\d+\.\d+(\.\d+){0,2}(\+[\w.-]+)?$")||
           !Version.TryParse(value.TrimStart('v','V').Split('+')[0],out var parsed))return null;
        return new(parsed.Major,parsed.Minor,Math.Max(parsed.Build,0),Math.Max(parsed.Revision,0));
    }
    internal static string Describe(string json){
        using var doc=JsonDocument.Parse(json);
        var root=doc.RootElement;
        if(root.GetProperty("prerelease").GetBoolean()||root.GetProperty("draft").GetBoolean())return "目前沒有可用的正式版本。";
        var tag=root.GetProperty("tag_name").GetString();
        var parsed=Parse(tag);
        if(parsed==null)return "正式版標籤格式無法比對，請查看發行頁面。";
        return parsed>Current?$"發現較新版本 {tag}，請到正式發行頁面查看。":$"目前使用的版本已是最新或較新版本。最新正式版為 {tag}。";
    }
    public static async Task<string> Check(CancellationToken ct=default,HttpMessageHandler? handler=null){
        try{
            using var client=new HttpClient(handler??new HttpClientHandler{AllowAutoRedirect=false}){
                Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=2*1024*1024};
            client.DefaultRequestHeaders.UserAgent.ParseAdd("FloatTranslate/"+Current.ToString(3));
            using var result=await client.GetAsync(Endpoint,ct);
            if(result.StatusCode==HttpStatusCode.NotFound)return "尚未發佈正式 Release，或此專案未公開。";
            if(result.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)return "GitHub 暫時限制查詢，請稍後再試。";
            result.EnsureSuccessStatusCode();
            return Describe(await result.Content.ReadAsStringAsync(ct));
        }catch(OperationCanceledException){return "已取消或連線逾時。";}
        catch(HttpRequestException){return "無法連線至 GitHub，請檢查網路後再試。";}
        catch{return "無法讀取發行資訊，請查看正式發行頁面。";}
    }
}
partial class SettingsWindow{
    CancellationTokenSource? checking;
    void About(){
        void Open(string url){
            try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
            catch{status.Text="無法開啟連結，請檢查預設瀏覽器。";}
        }
        var version=Label("FloatTranslate 漂浮翻譯",22,"Ink",true);
        var info=Help($"版本 {Updates.Current.ToString(3)}　 ·　 建置日期 {Updates.Info("BuildDate")}　 ·　 Git 基準 {Updates.Info("Commit")}　 ·　 Windows x64");
        var image=new Image{Source=Artwork.RenderSkin(o,o.Selected,130),Width=84,Height=84};
        Group("應用程式資訊",Line(Stack(version,info,Help(Updates.Repo)),image),
            Wrap(Btn("GitHub 專案",()=>Open(Updates.Repo),"expand"),Btn("正式發行頁面",()=>Open(Updates.Repo+"/releases"),"folder")));
        var state=Label("僅在按下按鈕時查詢，不會下載或安裝更新。",13,"Muted");
        Button check=null!;
        check=Btn("手動檢查更新",async()=>{
            if(checking!=null)return;
            using var cts=checking=new();check.IsEnabled=false;state.Text="正在查詢 GitHub 正式版本…";
            try{state.Text=await Updates.Check(cts.Token);}
            finally{check.IsEnabled=true;if(checking==cts)checking=null;}
        },"reload",true);
        Group("GitHub Releases",Line(state,check));
        Group("本版更新紀錄",Label("本機螢幕文字辨識與翻譯",15,"Ink",true),
            Help("框選文字後，可先預覽、編輯或直接翻譯。原始截圖只在記憶體中處理。"),
            Label("歷史導覽與快捷鍵中心",15,"Ink",true),
            Help("修正已清除的紀錄仍可開啟或朗讀的問題，新增上一筆、下一筆和六組可自訂的快捷鍵。"),
            Label("角色與卡片",15,"Ink",true),Help("右鍵快速更換造型，工具列支援智慧收合，啟動時只載入當前需要的資源。"));
    }
}
