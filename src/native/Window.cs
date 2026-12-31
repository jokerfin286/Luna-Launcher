using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Luna
{
    public sealed class Request
    {
        public int serial, number;
        public string description, group, theme, effect, resolution, java, build, kind, target;
        public string action, id, name, loader, version, icon, address, file, query, section, world, accent;
        public bool discordDisabled,still,minimize,full,backup, favorite;
    }
    internal sealed partial class Window : Form
    {
        const string Origin="https://luna.invalid/";
        readonly WebView2 web=new WebView2();
        Library lib;
        readonly Engine engine;
        readonly Integrations integrations=Integrations.Load(Program.Home);
        Presence presence;
        bool inGame;
        List<Candidate> plan;
        Pack pack;
        string busy;
        CancellationTokenSource download;
        bool cancelLaunch;
        bool closeWhenDone;
        public Window()
        {
            Text="Luna Launcher";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.None;
            AutoScaleMode=AutoScaleMode.None;
            var bounds=Screen.FromPoint(Cursor.Position).WorkingArea;
            float factor;
            using(var g=Graphics.FromHwnd(IntPtr.Zero)) factor=g.DpiX/96f;
            MinimumSize=new Size(Math.Min(bounds.Width,(int)(860*factor)),Math.Min(bounds.Height,(int)(550*factor)));
            Size=new Size(Math.Min(bounds.Width,(int)(1260*factor)),Math.Min(bounds.Height,(int)(768*factor)));
            MaximizedBounds=bounds;
            BackColor=Color.FromArgb(17,15,34);
            Padding=new Padding(3);
            web.Dock=DockStyle.Fill;
            web.DefaultBackgroundColor=BackColor;
            web.AllowExternalDrop=false;
            Controls.Add(web);
            lib=new Library(Program.Home);
            engine=new Engine(Path.Combine(Program.Tools,"portablemc.exe"),Program.Home,Status);
            Shown+=Initialize;
            FormClosing+=ClosingWindow;
            FormClosed+=(s,e)=>StopPresence();

        }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool ReleaseCapture();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr handle,int message,IntPtr wParam,IntPtr lParam);
        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST=0x84;
            base.WndProc(ref m);
            if(m.Msg!=WM_NCHITTEST || WindowState==FormWindowState.Maximized) return;
            Point p=PointToClient(Cursor.Position);
            bool l=p.X<8, r=p.X>=Width-8,t=p.Y<8,b=p.Y>=Height-8;
            int edge=t?(l?13:r?14:12):b?(l?16:r?17:15):l?10:r?11:0;
            if(edge!=0) m.Result=(IntPtr)edge;
        }
        async void Initialize(object sender,EventArgs e)
        {
            try {
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Program.Home,"WebView"));
                await web.EnsureCoreWebView2Async(env);
                var core=web.CoreWebView2;
                var settings=core.Settings;
                settings.IsNonClientRegionSupportEnabled=false;
                settings.AreDevToolsEnabled=false;
                settings.AreDefaultContextMenusEnabled=false;
                settings.IsStatusBarEnabled=false;
                settings.AreBrowserAcceleratorKeysEnabled=false;
                settings.IsZoomControlEnabled=false;
                settings.IsPinchZoomEnabled=false;
                settings.IsPasswordAutosaveEnabled=false;
                settings.IsGeneralAutofillEnabled=false;
                settings.AreHostObjectsAllowed=false;
                core.NavigationStarting+=(s,a)=> {a.Cancel=a.Uri!=Origin+"index.html";};
                core.NewWindowRequested+=(s,a)=>{a.Handled=true;};
                core.PermissionRequested+=(s,a)=> {a.State=CoreWebView2PermissionState.Deny;};
                core.DownloadStarting+=(s,a)=>{a.Cancel=true;};
                core.SetVirtualHostNameToFolderMapping("luna.invalid",Path.Combine(Program.Tools,"web220"),CoreWebView2HostResourceAccessKind.DenyCors);
                foreach(string route in new[]{"wall","skin"})
                    core.AddWebResourceRequestedFilter(Origin+route+"*",CoreWebView2WebResourceContext.All);
                core.WebResourceRequested+=(s,a)=>{
                    string name=new Uri(a.Request.Uri).AbsolutePath.TrimStart('/');
                    if(name=="wall" || name=="skin") {
                        string file=name=="wall"?Tools.Wall(lib,lib.Current):Path.Combine(Program.Home,"skin.png");
                        if(!File.Exists(file)){a.Response=env.CreateWebResourceResponse(null,404,"Not found","");return;}
                        string ext=Path.GetExtension(file).Substring(1);
                        string format=(ext=="mp4" || ext=="webm")?"video/"+ext:"image/"+(ext=="jpg"?"jpeg":ext);
                        a.Response=env.CreateWebResourceResponse(File.OpenRead(file),200,"OK","Content-Type: "+format+"\r\nCache-Control: no-store\r\n");return;
                    }
                };
                core.WebMessageReceived+=Message;
#if INSPECT
                core.NavigationCompleted+=Inspect;
#endif
                core.Navigate(Origin+"index.html");
            } catch(Exception ex) {
#if INSPECT
                File.WriteAllText(Path.Combine(Program.Home,"error.txt"),ex.ToString());
#else
                MessageBox.Show("Не удалось открыть интерфейс. Проверьте Microsoft Edge WebView2 Runtime. Код "+ex.GetType().Name,"Luna");
#endif
                Close();
            }
        }
        void ClosingWindow(object sender,FormClosingEventArgs e)
        {
            if(busy==null || e.CloseReason!=CloseReason.UserClosing) return;
            e.Cancel=true;
            if(engine.Running) { WindowState=FormWindowState.Minimized; return; }
            closeWhenDone=true;
            if(busy=="play")cancelLaunch=true;
            if(download!=null) download.Cancel();
            if(busy=="login" || busy=="play") engine.Cancel();
        }
        void Send(object message)
        {
            if(!IsDisposed && web.CoreWebView2!=null) web.CoreWebView2.PostWebMessageAsJson(Json.Write(message));
        }
        void StopPresence() {
            var old=presence;presence=null;
            if(old!=null)old.Dispose();
        }
        async void StartPresence() {
            StopPresence();
            #if INSPECT
            await Task.CompletedTask; return;
#else
            if(integrations.discordDisabled || String.IsNullOrEmpty(integrations.discordId))return;
            var session=new Presence();
            presence=session;
            string gameVersion=inGame?lib.Current.version:null;
            try {await Task.Run(()=>session.Start(integrations.discordId,gameVersion));}
            catch(Exception) { /* Discord may start after Luna or restart while playing. */ }
            if(presence!=session)return;
            await Task.Delay(15000);
            if(presence==session && !IsDisposed)StartPresence();
#endif
        }
        void Status(object data)
        {
            Send(data);
            if(engine.Running && !inGame) {
                inGame=true; StartPresence();
                if(lib.State.minimize) WindowState=FormWindowState.Minimized;
            }
        }
        object Snapshot() {return new {library=lib.Snapshot(),user=engine.Username,accounts=engine.Users,integrations,deployed=Integrations.Deployed};}
        static string Error(Exception ex)
        {
            if(ex is Rule) return ex.Message;
            if(ex is HttpRequestException || ex is WebException) return "Не удалось связаться с сервисом. Проверьте интернет и повторите попытку.";
            if(ex is OperationCanceledException) return "Операция отменена или истекло время ожидания.";
            if(ex is UnauthorizedAccessException) return "Нет прав на запись. Выберите доступную папку.";
            if(ex is InvalidDataException) return "Файл повреждён или имеет неподдерживаемый формат.";
            if(ex is IOException) return "Ошибка работы с файлами. Проверьте свободное место и доступ к папке.";
            return "Не удалось выполнить действие ("+ex.GetType().Name+").";
        }
        async void Message(object sender,CoreWebView2WebMessageReceivedEventArgs e)
        {
            if(e.Source!=Origin+"index.html") return;
            if(e.WebMessageAsJson.Length>65536)return;
            Request q;
            try { q=Json.Read<Request>(e.WebMessageAsJson); } catch { return; }
            if(q==null || q.action==null) return;
            // Return from WebView2's callback before showing any native file picker.
            await Task.Yield();
            if(IsDisposed) return;
            bool owns=false;
            try {
                object result=null;
                switch(q.action) {
                    case "dragWindow":
                        if((Control.MouseButtons & MouseButtons.Left)!=0) {
                            var cursor=Cursor.Position;
                            ReleaseCapture();
                            PostMessage(Handle,0xA1,(IntPtr)2,(IntPtr)((cursor.X & 65535) | (cursor.Y<<16)));
                        }
                        return;
                    case "close": Close(); return;
                    case "min": WindowState=FormWindowState.Minimized; return;
                    case "max": MaximizedBounds=Screen.FromControl(this).WorkingArea; WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized; return;
                    case "cancel":
                        if(busy=="play")cancelLaunch=true;
                        if(download!=null) download.Cancel();
                        if(busy=="login" || busy=="play") engine.Cancel(); break;
                    case "openLogin":
                        if(engine.LoginUrl!=null) Browse(engine.LoginUrl);
                        else throw new Rule("Срок действия кода истёк.");
                        break;
                    case "openProject": Browse("https://modrinth.com/"+(Catalog.Types.Contains(q.kind)?q.kind:"mod")+"/"+Catalog.Id(q.id)); break;
                    case "releaseCheck":result=await Releases.Latest();break;
                    case "releasePage":Browse(Releases.Page(q.id));break;
                    case "link": Browse(q.id=="engine"?"https://github.com/theorzr/portablemc":"https://www.minecraft.net/"); break;
                    case "open":
                        string path=q.section=="library"?Path.Combine(lib.Root,"instances"):lib.Dir(String.IsNullOrEmpty(q.id)?lib.Current:lib.ById(q.id),q.section??"");
                        Directory.CreateDirectory(path);
                        Browse(path); break;
                    case "capeTexture": result=await Task.Run(()=>Catalog.Texture(new Catalog.Asset{url="https://textures.minecraft.net/texture/"+q.id}));break;
                    case "capes": result=await Task.Run(()=>engine.Capes());break;
                    case "avatar":
                        string player=engine.Username,uuid=engine.PlayerId;
                        result=await Task.Run(()=>Catalog.Avatar(player,uuid));break;
                    case "journal": var source=lib;result=await Task.Run(()=>Journal.Read(source));break;
                    case "refresh": result=Snapshot(); break;
                    case "picture":
                        var library=lib;
                        result=await Task.Run(()=>library.Picture(q.file,q.full)); break;
                    case "search":
                        result=await Catalog.Search(lib.Current,(q.query??"").Trim(),q.number,q.kind??"mod");break;
                    case "manifest":
                        var manifestLib=lib;
                        result=await Task.Run(()=>Versions.List(manifestLib));break;
                    case "loaders": result=await Task.Run(()=>Versions.Builds(q.version,q.loader));break;
                    case "details": result=await Catalog.Details(q.id);break;
                    case "status":
                        if(!lib.State.servers.Any(s=>s.address==q.address)) throw new Rule("Сервер не найден.");
                        result=await ServerStatus.Query(q.address);break;
                    case "versions": result=await Catalog.Versions(); break;
                    default:
                        if(busy!=null) throw new Rule("Дождитесь завершения текущей операции.");
                        busy=q.action; owns=true;
                        if(q.action!="install" && q.action!="applyUpdates" && q.action!="getContent") plan=null;
                        if(q.action!="importPack") pack=null;
                        result=await Change(q);
                        break;
                }
                Send(new {serial=q.serial,result});
            } catch(Exception ex) {Send(new {serial=q.serial,error=Error(ex)});}
            finally {
                if(owns) {
                    busy=null;
                    if(closeWhenDone) Close();
                }
            }
        }
        static void Browse(string destination)
        {
            Process.Start(new ProcessStartInfo(destination){UseShellExecute=true});
        }
        Task InstallPlan()
        {
            IProgress<string> report=new Progress<string>(ProgressText);
            return Task.Run(()=>Catalog.Install(lib,plan,download.Token,report.Report));
        }
        async Task<object> Change(Request q)
        {
            var cfg=lib.State;
            switch(q.action) {
                case "init":
                    StartPresence();
                    if(Integrations.Deployed && integrations.autoUpdate) { try{lib.Notice=await Integrations.Update();}catch(Exception){lib.Notice="Не удалось проверить обновления ClickOnce.";}}
                    try { await engine.Accounts(lib); }
                    catch(Exception ex) { lib.Notice="Не удалось восстановить вход. "+Error(ex); }
                    break;
                case "select": cfg.current=lib.ById(q.id).id; await Task.Run(()=>lib.Save()); break;
                case "profile":
                    Tools.ValidateSettings(q);
                    lib.Put(q.id,q.name,q.loader,q.version,q.icon);
                    Tools.Apply(String.IsNullOrEmpty(q.id)?lib.Current:lib.ById(q.id),q);
                    lib.Save();break;
                case "detach": lib.Detach(q.id); break;
                case "server": lib.AddServer(q.name,q.address); break;
                case "removeServer": foreach(var key in cfg.resume.Where(x=>x.Value=="server:"+q.address).Select(x=>x.Key).ToList())cfg.resume.Remove(key);
                    cfg.servers.RemoveAll(s=>s.address==q.address); cfg.favoriteServers.Remove(q.address); lib.Save(); break;
                case "settings":
                    if(q.number<1 || q.number>32 || !new[]{"violet","mint","rose","sky"}.Contains(q.accent)) throw new Rule("Проверьте параметры.");
                    bool statusChanged=integrations.discordDisabled!=q.discordDisabled;
                    integrations.Store(Program.Home,integrations.discordId,q.full,q.discordDisabled);
                    if(statusChanged)StartPresence();
                    cfg.automaticBackup=q.backup; cfg.memory=q.number; cfg.accent=q.accent; cfg.minimize=q.minimize; cfg.still=q.still; lib.Save(); break;
                case "location":
                    using(var folder=new FolderBrowserDialog { Description="Выберите родительскую папку. Luna откроет или создаст каталог Luna Games внутри неё.", ShowNewFolderButton=true }) {
                        if(folder.ShowDialog(this)!=DialogResult.OK) return null;
                        string target=Path.Combine(folder.SelectedPath,"Luna Games");
                        if(String.Equals(folder.SelectedPath,Path.GetFullPath(Path.Combine(Program.Home,"Games")),StringComparison.OrdinalIgnoreCase) ||
                            String.Equals(Path.GetFileName(folder.SelectedPath),"Luna Games",StringComparison.OrdinalIgnoreCase)) target=folder.SelectedPath;
                        var next=new Library(Program.Home,target);
                        next.SetLocation(); lib=next;
                    }
                    break;
                case "defaultLocation":
                    var original=new Library(Program.Home,Path.Combine(Program.Home,"Games"));
                    original.SetLocation();lib=original;
                    break;
                case "pickPack":
                    using(var picker=new OpenFileDialog { Filter="Сборка Modrinth (*.mrpack)|*.mrpack",Title="Выберите доверенную сборку",CheckFileExists=true }) {
                        if(picker.ShowDialog(this)!=DialogResult.OK) return null;
                        string path=picker.FileName;
                        pack=await Task.Run(()=>new Pack(path));
                        return await Task.Run(()=>pack.Summary(lib));
                    }
                case "importPack":
                    if(pack==null) throw new Rule("Выберите архив ещё раз.");
                    using(download=new CancellationTokenSource()) {
                        try { IProgress<string> report=new Progress<string>(ProgressText);
                            await Task.Run(()=>pack.Install(lib,q.name,q.full,report.Report,download.Token)); }
                        finally {download=null;pack=null;}
                    }
                    break;
                case "jars":
                    using(var picker=new OpenFileDialog { Filter="Моды (*.jar)|*.jar", Multiselect=true,Title="Добавить доверенные моды в сборку",CheckFileExists=true }) {
                        if(picker.ShowDialog(this)!=DialogResult.OK) return null;
                        string[] paths=picker.FileNames;
                        await Task.Run(()=>lib.ImportJars(paths));
                    }
                    break;
                case "clearStats": await Task.Run(()=>Journal.Clear(lib)); break;
                case "toggle": lib.Toggle(q.file); break;
                case "resolve": plan=await Catalog.Resolve(lib,q.id);return plan;
                case "install":
                    if(plan==null || plan.Count==0 || plan[0].project!=q.id || plan[0].kind!="mod") throw new Rule("Выберите мод ещё раз.");
                    using(download=new CancellationTokenSource()) {
                        try { await InstallPlan(); }
                        finally {download=null;plan=null;}
                    }
                    break;
                case "login": await engine.Login(lib); break;
                case "logout": await engine.Logout(lib); break;
                case "play":
                    cancelLaunch=false;
                    try {
                        if(cfg.automaticBackup && lib.Worlds(lib.Current).Any()) {
                            Status(new {eventName="progress",text="Копирование миров…"});
                            await Task.Run(()=>Tools.Backup(lib,true));
                        }
                        if(cancelLaunch)throw new OperationCanceledException();
                        var since=DateTime.UtcNow;
                        await Journal.TrackPlay(lib,()=>engine.Play(lib,q.address,q.world));
                        try{await Task.Run(()=>lib.RememberGame(q.address,q.world,since));}
                        catch(Exception){lib.Notice="Не удалось сохранить последний мир или сервер.";}
                        Status(new {eventName="finished"});
                    }
                    finally {
                        if(inGame){inGame=false;StartPresence();}
                        if(WindowState==FormWindowState.Minimized) WindowState=FormWindowState.Normal; }
                    break;
                default: return await Extra(q);
            }
            return await Task.Run(()=>Snapshot());
        }
    }
}
