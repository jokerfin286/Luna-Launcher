using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Luna
{
    internal sealed partial class Window
    {
        void ProgressText(string text){Status(new {eventName="progress",text});}
        static void Favorite(List<string> values,string value)
        {
            if(!values.Remove(value))values.Add(value);
        }
        async Task<object> Extra(Request q)
        {
            var cfg=lib.State;
            var current=lib.Current;
            switch(q.action) {
                case "favoriteVersion":
                    if(!Versions.Valid(q.version))throw new Rule("Неизвестная версия.");
                    Favorite(cfg.favorites,q.version);lib.Save();break;
                case "favoriteServer":
                    if(!cfg.servers.Any(s=>s.address==q.address))throw new Rule("Неизвестный адрес.");
                    Favorite(cfg.favoriteServers,q.address);lib.Save();break;
                case "setTheme":
                    Tools.ValidateSettings(q);current.theme=q.theme;current.effect=q.effect??"auto";lib.Save();break;
                case "star":
                    var star=lib.ById(q.id);
                    star.favorite=!star.favorite;lib.Save();break;
                case "reorder":
                    var move=lib.ById(q.id);int index=cfg.profiles.IndexOf(lib.ById(q.target));
                    cfg.profiles.Remove(move);cfg.profiles.Insert(index,move);lib.Save();break;
                case "chooseAccount":engine.Choose(q.name);break;
                case "checkMigration":return await Catalog.CheckMigration(lib,lib.ById(q.id),q.version,q.loader);
                case "duplicate":
                    var source=lib.ById(q.id);
                    var copy=Tools.Clone(lib,source,q.name);
                    bool migrate=q.version!=null && (q.version!=source.version || q.loader!=source.loader);
                    if(migrate) {
                        Library.Validate(q.name,q.loader,q.version,source.icon);
                        copy.loader=q.loader;copy.version=q.version;copy.loaderVersion="";
                    }
                    await Task.Run(()=>Tools.Copy(lib,lib.Dir(source),copy,migrate));break;
                case "diagnose":return await Task.Run(()=>Tools.Diagnose(lib));
                case "backup":await Task.Run(()=>Tools.Backup(lib,false));break;
                case "restore":await Task.Run(()=>Tools.Restore(lib,q.file,q.name));break;
                case "backups":
                    string backups=Path.Combine(lib.Root,"backups",current.id);
                    Directory.CreateDirectory(backups);Browse(backups);return null;
                case "export":
                    using(var file=new SaveFileDialog { Filter="Modrinth (*.mrpack)|*.mrpack",FileName="Luna-"+current.version+".mrpack",DefaultExt="mrpack" }) {
                        if(file.ShowDialog(this)!=DialogResult.OK)return null;
                        string output=file.FileName;
                        if(File.Exists(output))throw new Rule("Укажите новое имя файла.");
                        string build=current.loaderVersion;
                        if(current.loader!="Vanilla" && String.IsNullOrEmpty(build))build=(await Versions.Builds(current.version,current.loader)).FirstOrDefault();
                        await Task.Run(()=>Tools.Export(lib,output,build));
                    }
                    break;
                case "legacy":
                    string old=Tools.Legacy(Program.Home);
                    if(old==null || Path.GetFullPath(old)==Path.GetFullPath(lib.Root))throw new Rule("Отдельная библиотека Luma не найдена.");
                    var prior=Json.Read<Preferences>(File.ReadAllText(Path.Combine(old,"library.json")));
                    if(prior.format!=1)throw new Rule("Неподдерживаемая версия библиотеки.");
                    await Task.Run(()=>{
                        foreach(var p in prior.profiles) {
                            if(!System.Text.RegularExpressions.Regex.IsMatch(p.id,@"^[a-f0-9]{32}\z"))throw new Rule("Повреждён идентификатор сборки.");
                            string name=p.name;int seq=1;
                            while(cfg.profiles.Any(a=>a.name.Equals(name,StringComparison.OrdinalIgnoreCase))) name=p.name.Substring(0,Math.Min(28,p.name.Length))+" · Luma "+seq++;
                            var imported=Tools.Clone(lib,p,name);
                            imported.seconds=p.seconds;imported.last=p.last;
                            Tools.Copy(lib,Path.Combine(old,"instances",p.id),imported);
                        }
                        foreach(var s in prior.servers) if(!cfg.servers.Any(x=>x.address==s.address))lib.AddServer(s.name,s.address);
                    });
                    break;
                case "importFolder":
                    using(var picker=new FolderBrowserDialog{Description="Выберите папку игры со своими mods, saves или config.",ShowNewFolderButton=false}) {
                        if(picker.ShowDialog(this)!=DialogResult.OK)return null;
                        string root=picker.SelectedPath;
                        if(!new[]{"mods","saves","config","resourcepacks"}.Any(k=>Directory.Exists(Path.Combine(root,k))))throw new Rule("Не найдены папки модов, миров или конфигурации.");
                        lib.UniqueName(q.name,null);
                        var imported=Library.NewProfile(q.name,q.loader,q.version,"lagoon");
                        await Task.Run(()=>Tools.Copy(lib,root,imported));
                    }
                    break;
                case "importWorld":
                    using(var picker=new FolderBrowserDialog {Description="Выберите папку мира с файлом level.dat", ShowNewFolderButton=false}) {
                        if(picker.ShowDialog(this)!=DialogResult.OK)return null;
                        string root=picker.SelectedPath;
                        await Task.Run(()=>Tools.ImportWorld(lib,root));
                    }
                    break;
                case "skin":
                case "wall":
                    bool skin=q.action=="skin";
                    using(var picker=new OpenFileDialog{Filter=skin?"Скин 64×64 (*.png)|*.png":"Фоны|*.png;*.jpg;*.webp;*.mp4;*.webm",CheckFileExists=true}) {
                        if(picker.ShowDialog(this)!=DialogResult.OK)return null;
                        string file=picker.FileName,ext=Path.GetExtension(file).ToLowerInvariant();
                        if(skin) {
                            if(ext!=".png" || new FileInfo(file).Length>2097152)throw new Rule("Выберите PNG 64×64.");
                            using(var img=Image.FromFile(file)) if(img.Width!=64 || img.Height!=64 || img.RawFormat.Guid!=System.Drawing.Imaging.ImageFormat.Png.Guid)throw new Rule("Нужен скин PNG 64×64.");
                            Json.Atomic(Path.Combine(lib.Home,"skin.png"),File.ReadAllBytes(file),true);
                        } else {
                            if(!new[]{".png",".jpg",".webp",".mp4",".webm"}.Contains(ext) || new FileInfo(file).Length>157286400)throw new Rule("Поддерживаются PNG, JPG, WebP, MP4 и WebM до 150 МБ.");
                            var folder=Path.Combine(lib.Home,"walls");Directory.CreateDirectory(folder);
                            string key=Guid.NewGuid().ToString("N")+ext;
                            await Task.Run(()=>File.Copy(file,Path.Combine(folder,key)));
                            current.custom=key;current.theme="custom";lib.Save();
                        }
                    }
                    break;
                case "skinPage": Browse("https://www.minecraft.net/msaprofile/mygames/editskin");return null;
                case "checkUpdates":
                    using(download=new CancellationTokenSource()) {
                        try {plan=await Catalog.Updates(lib,ProgressText,download.Token);return plan;}
                        finally{download=null;}
                    }
                case "applyUpdates":
                    if(plan==null || plan.Count==0 || plan.Any(i=>i.kind!="mod"))throw new Rule("Сначала проверьте обновления.");
                    using(download=new CancellationTokenSource()) {
                        try {
                            ProgressText("Резервная копия…");
                            await Task.Run(()=>Tools.Backup(lib,false));
                            await InstallPlan();
                        } finally {download=null;plan=null;}
                    }
                    break;
                case "resolveContent":
                    plan=new List<Candidate>{await Catalog.Content(current,q.id,q.kind)};return plan;
                case "getContent":
                    if(plan==null || plan.Count!=1 || plan[0].project!=q.id || plan[0].kind=="mod")throw new Rule("Повторите выбор файла.");
                    using(download=new CancellationTokenSource()) {
                        try {
                            IProgress<string> report=new Progress<string>(ProgressText);
                            string path=await Task.Run(()=>Catalog.FetchContent(lib,plan[0],q.world,download.Token,report.Report));
                            if(plan[0].kind=="modpack") {
                                pack=await Task.Run(()=>new Pack(path)); return new {pack=pack.Summary()};
                            }
                        } finally {download=null;plan=null;}
                    }
                    break;
                default:throw new Rule("Команда не поддерживается.");
            }
            return await Task.Run(()=>Snapshot());
        }
    }
}
