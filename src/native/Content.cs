using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Luna
{
    internal partial class Catalog
    {
        public static readonly string[] Types={"mod","shader","modpack","resourcepack","datapack"};
        public static async Task<object> Details(string id)
        {
            var p=await Read<Project>(Api+"project/"+Id(id));
            return new {p.title,p.description,p.downloads,p.icon_url,p.slug,images=(p.gallery??new Gallery[0]).Select(i=>i.url).Take(5).ToArray()};
        }
        public static async Task<Candidate> Content(Profile p,string id,string kind)
        {
            if(kind=="mod" || !Types.Contains(kind)) throw new Rule("Выберите раздел каталога.");
            var project=await Read<Project>(Api+"project/"+Id(id));
            bool datapack=kind=="datapack";
            if(project.project_type!=kind && !(datapack && project.project_type=="mod"))throw new Rule("Проект относится к другой категории.");
            var versions=await Read<Release[]>(Api+"project/"+id+"/version"+(kind=="modpack"?"":"?game_versions="+Encode(new[]{p.version})+(datapack?"&loaders="+Encode(new[]{"datapack"}):"")));
            string ext=kind=="modpack"?".mrpack":".zip";
            foreach(var v in versions.OrderByDescending(x=>x.version_type=="release")) {
                if(datapack && !v.loaders.Contains("datapack"))continue;
                if(kind!="modpack" && !v.game_versions.Contains(p.version))continue;
                var file=v.files.OrderByDescending(x=>x.primary).FirstOrDefault(f=>f.filename.EndsWith(ext,StringComparison.OrdinalIgnoreCase));
                if(file==null || !file.hashes.ContainsKey("sha512"))continue;
                Library.SafeLeaf(file.filename);
                CheckSource(file.url,file.hashes["sha512"],file.size);
                return new Candidate{kind=kind,project=id,title=project.title,version=v.id,filename=file.filename,number=v.version_number,bytes=file.size,url=file.url,digest=file.hashes["sha512"]};
            }
            throw new Rule("Для этой версии нет подходящего файла.");
        }
        public static async Task<string> FetchContent(Library l,Candidate item,string world,CancellationToken cancel,Action<string> progress)
        {
            string folder;
            switch(item.kind) {
                case "shader":folder=l.Dir(l.Current,"shaderpacks");break;
                case "resourcepack":folder=l.Dir(l.Current,"resourcepacks");break;
                case "datapack":
                    var target=l.Worlds(l.Current).FirstOrDefault(x=>x.Name==world);
                    if(target==null)throw new Rule("Выберите мир для датапака.");
                    folder=Path.Combine(target.FullName,"datapacks");break;
                case "modpack":folder=Path.Combine(l.Root,"downloads");break;
                default:throw new Rule("Неверная категория файла.");
            }
            Directory.CreateDirectory(folder);
            string dest=Path.Combine(folder,item.filename);
            if(File.Exists(dest)) {
                if(Tools.Digest(dest)==item.digest)return dest;
                throw new Rule("Файл с таким именем уже существует.");
            }
            string stage=Path.Combine(folder,".download-"+Guid.NewGuid().ToString("N"));
            try {
                await Download(item.url,item.digest,item.bytes,stage,cancel,progress);
                cancel.ThrowIfCancellationRequested();File.Move(stage,dest);
            } finally { if(File.Exists(stage))File.Delete(stage); }
            return dest;
        }
        public static async Task<List<Candidate>> Updates(Library l,Action<string> progress,CancellationToken cancel)
        {
            var all=new List<Candidate>();
            var active=new HashSet<string>(l.Mods(l.Current));
            var installed=l.Current.installed.Where(m=>active.Contains(m.file)).ToList();
            int i=0;
            foreach(var mod in installed) {
                cancel.ThrowIfCancellationRequested();
                progress("Проверка "+(++i)+" / "+installed.Count+" · "+mod.title);
                foreach(var candidate in await Resolve(l,mod.project,true)) {
                    var existing=all.Find(c=>c.project==candidate.project);
                    if(existing==null) all.Add(candidate);
                    else if(existing.version!=candidate.version)throw new Rule("Разные версии одной зависимости. Обновите моды по отдельности.");
                }
            }
            if(all.Select(x=>x.filename).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=all.Count)
                throw new Rule("Совпали имена файлов разных модов.");
            return all;
        }
        public static async Task<object> CheckMigration(Library l,Profile source,string version,string loader)
        {
            var test=Library.NewProfile("Compatibility",loader,version,"grass");
            var active=l.Mods(source).Where(x=>x.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)).ToList();
            var unavailable=new List<string>();var unknown=new List<string>();
            foreach(var file in active) {
                var m=source.installed.Find(x=>x.file==file);
                if(loader=="Vanilla") {unavailable.Add(file);continue;}
                if(m==null) {unknown.Add(file);continue;}
                try { await Version(test,Id(m.project),null); }
                catch(Rule){unavailable.Add(m.title);}
                catch(System.Net.Http.HttpRequestException){unknown.Add(m.title);}
            }
            return new {count=active.Count,unavailable,unknown};
        }
    }
}
