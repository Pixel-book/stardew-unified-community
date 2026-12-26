using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text;

namespace Unified.Desktop;

internal sealed class WinShell : IShell
{
    private const string Origin="https://launcher.unified.invalid/";
    private Form? form;
    private WebView2? browser;
    private bool playing;
    public int Run(string html,Action<string> receive,bool check)
    {
        ApplicationConfiguration.Initialize();
        using var window=new Form { Text="Stardew Unified · Community",StartPosition=FormStartPosition.CenterScreen,MinimumSize=new Size(660,405),BackColor=Color.FromArgb(33,71,77) };
        form=window;
        var work=Screen.PrimaryScreen?.WorkingArea??new Rectangle(0,0,1280,720);
        var width=(int)Math.Min(1300*window.DeviceDpi/96.0,Math.Min(work.Width*.88,work.Height*1.43));
        window.ClientSize=new Size(width,width*9/16);
        using var control=new WebView2 { Dock=DockStyle.Fill,DefaultBackgroundColor=window.BackColor,AllowExternalDrop=false };
        browser=control;
        window.Controls.Add(control);
        window.FormClosing+=(_,e)=>{ if(playing && e.CloseReason==CloseReason.UserClosing)e.Cancel=true; };
        int result=1;
        using var timeout=new System.Windows.Forms.Timer{ Interval=30000 };
        timeout.Tick+=(_,_)=>window.Close();
        window.Shown+=async (_,_)=>{
            try
            {
                var cache=check?Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Stardew Unified Community","WebView");
                var env=await CoreWebView2Environment.CreateAsync(null,cache);
                await control.EnsureCoreWebView2Async(env);
                var web=control.CoreWebView2;
                web.Settings.AreDevToolsEnabled=false;
                web.Settings.AreDefaultContextMenusEnabled=false;
                web.Settings.IsZoomControlEnabled=false;
                web.Settings.IsStatusBarEnabled=false;
                web.Settings.IsGeneralAutofillEnabled=false;
                web.Settings.IsPasswordAutosaveEnabled=false;
                web.NewWindowRequested+=(_,e)=>e.Handled=true;
                web.NavigationStarting+=(_,e)=>e.Cancel=e.Uri!=Origin;
                web.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
                web.WebMessageReceived+=(_,e)=>{
                    if(e.Source!=Origin||check)return;
                    try{receive(e.TryGetWebMessageAsString());}catch(ArgumentException){ }
                };
                var bytes=Encoding.UTF8.GetBytes(html);
                web.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
                web.WebResourceRequested+=(_,e)=>{
                    var ok=e.Request.Method=="GET"&&e.Request.Uri==Origin;
                    e.Response=env.CreateWebResourceResponse(ok?new MemoryStream(bytes,false):null,ok?200:404,ok?"OK":"Not found",
                        "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store");
                };
                web.NavigationCompleted+=async (_,e)=>{
                    if(check)
                    {
                        try
                        {
                            if(e.IsSuccess && await web.ExecuteScriptAsync("!!document.querySelector('.scene canvas') && document.querySelectorAll('button').length>3")== "true") result=0;
                        }
                        finally {window.Close();}
                    }
                    else if(e.IsSuccess)result=0;
                };
                web.Navigate(Origin);
            }
            catch(Exception ex){if(!check)Error(ex.Message);window.Close();}
        };
        if(check){timeout.Start();window.Opacity=0;window.ShowInTaskbar=false;}
        Application.Run(window);
        form=null;browser=null;
        return result;
    }
    private void OnUI(Action action)
    {
        if(form is not {IsDisposed:false} f)return;
        if(f.InvokeRequired) f.BeginInvoke(action);else action();
    }
    public string? Choose(bool folder)
    {
        if(form?.InvokeRequired==true)return (string?)form.Invoke(()=>Choose(folder));
        if(folder)
        {
            using var picker=new FolderBrowserDialog{Description="选择游戏和 SMAPI 所在的文件夹",UseDescriptionForTitle=true,ShowNewFolderButton=false};
            return picker.ShowDialog(form)==DialogResult.OK?picker.SelectedPath:null;
        }
        using var file=new OpenFileDialog{Title="导入 Stardrop 配置",Filter="JSON|*.json",CheckFileExists=true,RestoreDirectory=true};
        return file.ShowDialog(form)==DialogResult.OK?file.FileName:null;
    }

    public void Eval(string script)=>OnUI(()=>{if(browser?.CoreWebView2 is {} web)_=web.ExecuteScriptAsync(script);});
    public void Playing(bool active)=>OnUI(()=>{
        playing=active;
        if(active)form!.Hide();
        else {form!.Show();form.Activate();}
    });
    public void Error(string message)=>MessageBox.Show(message,"Stardew Unified");
}
