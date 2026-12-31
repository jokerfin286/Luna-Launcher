using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace Luna
{
    internal static class Tools
    {
        [DllImport("kernel32.dll")] static extern bool GetPhysicallyInstalledSystemMemory(out ulong kb);
        public static int Memory() { ulong kb; return GetPhysicallyInstalledSystemMemory(out kb)?(int)(kb/1048576):0; }
        static readonly string[] Themes={"dusk","winter","sakura","end","forest","ocean","nether","auto","custom"};
        public static string Wall(Library lib,Profile p)
        {
            string key=Regex.IsMatch(p.custom??"", @"^[0-9a-f]{32}\.(png|jpg|webp|mp4|webm)\z")?p.custom:"none";
            return Path.Combine(lib.Home,"walls",key);
        }
        public static void ValidateSettings(Request q)
        {
            if(!new[]{"auto","rain","winter","forest","sakura","none"}.Contains(q.effect??"auto") || !Themes.Contains(q.theme??"dusk") || (q.description??"").Length>140 || (q.group??"").Length>30 ||
                q.number<0 || q.number>32 || !Regex.IsMatch(q.resolution??"",@"^(|[1-9]\d{2,3}x[1-9]\d{2,3})\z") ||
                !Regex.IsMatch(q.build??"",@"^[0-9A-Za-z._+-]{0,60}\z") || (q.build??"").Contains(".."))
                throw new Rule("Проверьте параметры сборки.");
        }
        public static void Apply(Profile p,Request q)
        {
            p.effect=q.effect??"auto"; p.theme=q.theme??"dusk"; p.description=q.description??""; p.group=q.group??"";
            p.resolution=q.resolution??"";p.java=q.java??"";p.ram=q.number;p.favorite=q.favorite;
            p.loaderVersion=q.loader=="Vanilla"?"":q.build??"";
        }
        public static string Legacy(string home)
        {
            if(Path.GetFileName(home)!="LunaLauncher") return null;
            var old=Path.Combine(Path.GetDirectoryName(home),"LumaLauncher");
            try {
                string pointer=Path.Combine(old,"location.json");
                string root=File.Exists(pointer)?Json.Read<string>(File.ReadAllText(pointer)):Path.Combine(old,"Games");
                if(Path.IsPathRooted(root) && !root.StartsWith(@"\\") && File.Exists(Path.Combine(root,"library.json"))) return root;
            } catch(IOException) {} catch(ArgumentException) {}
            return null;
        }
        static IEnumerable<string> Walk(string dir)
        {
            if(!Directory.Exists(dir)) yield break;
            if(File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint)) throw new Rule("Копирование ссылок и подключённых папок отключено.");
            foreach(string path in Directory.EnumerateFiles(dir)) {
                if(File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) throw new Rule("Символьные ссылки не копируются.");
                yield return path;
            }
            foreach(string sub in Directory.EnumerateDirectories(dir))
                foreach(string file in Walk(sub)) yield return file;
        }
        static readonly string[] Parts={"mods","saves","config","defaultconfigs","screenshots","shaderpacks","resourcepacks","kubejs","scripts","journeymap","xaero"};
        static IEnumerable<string> Files(string dir,bool worlds)
        {
            foreach(var part in worlds?new[]{"saves"}:Parts)
                foreach(var file in Walk(Path.Combine(dir,part))) yield return file;
            if(worlds) yield break;
            foreach(string leaf in new[]{"options.txt","optionsof.txt","servers.dat","optionsshaders.txt"}) {
                var path=Path.Combine(dir,leaf);
                if(File.Exists(path) && !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) yield return path;
            }
        }
        static string BackupDir(Library l,Profile p) {return Path.Combine(l.Root,"backups",p.id);}
        public static object Backups(Library l,Profile p)
        {
            string dir=BackupDir(l,p);
            if(!Directory.Exists(dir))return new object[0];
            return new DirectoryInfo(dir).GetFiles("*.zip").OrderByDescending(x=>x.LastWriteTimeUtc)
                .Select(x=>new {file=x.Name,worlds=x.Name.StartsWith("worlds-"),size=x.Length,date=x.LastWriteTime.ToString("dd.MM.yyyy HH:mm")}).ToArray();
        }
        public static string Backup(Library l,bool worlds,Profile target=null)
        {
            var p=target??l.Current;
            string folder=BackupDir(l,p),source=l.Dir(p);
            Directory.CreateDirectory(folder);
            var files=Files(source,worlds).ToArray();
            if(worlds && files.Length==0)return null;
            if(worlds) {
                var last=new DirectoryInfo(folder).GetFiles("worlds-*.zip").OrderByDescending(x=>x.LastWriteTimeUtc).FirstOrDefault();
                if(last!=null && last.LastWriteTimeUtc>files.Select(x=>File.GetLastWriteTimeUtc(x)).Max() && last.LastWriteTimeUtc>DateTime.UtcNow.AddDays(-1))return last.Name;
            }
            string name=(worlds?"worlds-":"full-")+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff")+".zip";
            string dest=Path.Combine(folder,name);
            try {
                using(var zip=ZipFile.Open(dest+".partial",ZipArchiveMode.Create)) {
                    using(var writer=new StreamWriter(zip.CreateEntry("luna-profile.json").Open(),new UTF8Encoding(false))) writer.Write(Json.Write(p));
                    foreach(string file in files) zip.CreateEntryFromFile(file,"game/"+file.Substring(source.Length+1).Replace('\\','/'),CompressionLevel.Fastest);
                }
                File.Move(dest+".partial",dest);
            } finally { if(File.Exists(dest+".partial"))File.Delete(dest+".partial"); }
            return name;
        }
        public static Profile Clone(Library l,Profile source,string name)
        {
            l.UniqueName(name,null);
            Library.Validate(name,source.loader,source.version,source.icon);
            var p=Json.Read<Profile>(Json.Write(source));
            p.id=Guid.NewGuid().ToString("N");p.name=name;p.favorite=false;p.seconds=0;p.last=null;
            return p;
        }
        public static void ImportWorld(Library l,string root)
        {
            if(!File.Exists(Path.Combine(root,"level.dat"))) throw new Rule("Не найден файл level.dat.");
            string name=Path.GetFileName(root);
            Library.SafeLeaf(name);
            string dest=Path.Combine(l.Dir(l.Current,"saves"),name);
            if(Directory.Exists(dest) || dest.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase))throw new Rule("Мир уже существует или выбран неверный путь.");
            var files=Walk(root).ToArray();
            string stage=dest+"-"+Guid.NewGuid().ToString("N");
            foreach(string file in files) {
                string path=Path.Combine(stage,file.Substring(root.Length+1));
                Directory.CreateDirectory(Path.GetDirectoryName(path)); File.Copy(file,path);
            }
            Directory.Move(stage,dest);
        }
        public static void Publish(Library l,Profile p)
        {
            l.State.profiles.Add(p);l.State.current=p.id;l.Save();
        }
        public static void Copy(Library l,string dir,Profile p,bool disableMods=false)
        {
            string dest=l.Dir(p);
            if(Directory.Exists(dest)) throw new Rule("Такая папка уже существует.");
            dir=Path.GetFullPath(dir).TrimEnd('\\');
            if(dest.StartsWith(dir+"\\",StringComparison.OrdinalIgnoreCase)) throw new Rule("Выберите отдельную игровую папку.");
            var files=Files(dir,false).ToArray();
            Directory.CreateDirectory(dest);
            foreach(string file in files) {
                var rel=file.Substring(dir.Length+1);
                string target=Path.Combine(dest,rel);
                if(disableMods && rel.StartsWith("mods\\",StringComparison.OrdinalIgnoreCase) && rel.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)) target+=".disabled";
                Directory.CreateDirectory(Path.GetDirectoryName(target)); File.Copy(file,target,false);
            }
            Publish(l,p);
        }
        public static void Restore(Library l,string file,string name)
        {
            Library.SafeLeaf(file);
            if(!file.EndsWith(".zip")) throw new Rule("Выберите копию Luna.");
            using(var zip=ZipFile.OpenRead(Path.Combine(BackupDir(l,l.Current),file))) {
                var meta=zip.GetEntry("luna-profile.json");
                if(meta==null || meta.Length>4000000) throw new Rule("Копия повреждена.");
                Profile p;
                using(var reader=new StreamReader(meta.Open())) p=Clone(l,Json.Read<Profile>(reader.ReadToEnd()),name);
                ValidateSettings(new Request{theme=p.theme,resolution=p.resolution,number=p.ram,build=p.loaderVersion});
                if(file.StartsWith("worlds-"))p.installed.Clear();
                string dest=l.Dir(p);
                foreach(var entry in zip.Entries.Where(x=>x.FullName.StartsWith("game/"))) {
                    var path=Path.Combine(dest,Pack.Relative(entry.FullName.Substring(5)));
                    if(!Path.GetFullPath(path).StartsWith(dest+"\\",StringComparison.OrdinalIgnoreCase)) throw new Rule("Некорректный путь в копии.");
                    Directory.CreateDirectory(Path.GetDirectoryName(path));entry.ExtractToFile(path,false);
                }
                Publish(l,p);
            }
        }
        public static string Digest(string path)
        {
            using(var s=File.OpenRead(path))using(var sha=SHA512.Create())return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant();
        }
        public static void Export(Library l,string output,string build)
        {
            var p=l.Current;
            var deps=new Dictionary<string,string>{{"minecraft",p.version}};
            if(p.loader!="Vanilla") {
                if(String.IsNullOrEmpty(build)) throw new Rule("Сначала выберите версию загрузчика.");
                deps[p.loader.ToLowerInvariant()+((p.loader=="Fabric" || p.loader=="Quilt")?"-loader":"")]=build;
            }
            string root=l.Dir(p);
            var index=new List<object>();
            string stage=output+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var zip=ZipFile.Open(stage,ZipArchiveMode.Create)) {
                    foreach(var file in Files(root,false)) {
                        string rel=file.Substring(root.Length+1).Replace('\\','/');
                        if(!rel.StartsWith("mods/") || !rel.EndsWith(".jar",StringComparison.OrdinalIgnoreCase))continue;
                        var m=p.installed.Find(x=>x.file==Path.GetFileName(file));
                        if(m==null || String.IsNullOrEmpty(m.url) || Digest(file)!=m.hash)
                            throw new Rule("Для экспорта нужны проверенные ссылки Modrinth. Отключите локальный мод "+Path.GetFileName(file)+".");
                        using(var sha=SHA1.Create())using(var stream=File.OpenRead(file)) {
                            Catalog.CheckSource(m.url,m.hash,stream.Length);
                            index.Add(new {path=rel,downloads=new[]{m.url},hashes=new{sha512=m.hash,sha1=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant()},fileSize=stream.Length});
                        }
                    }
                    using(var writer=new StreamWriter(zip.CreateEntry("modrinth.index.json").Open(),new UTF8Encoding(false)))
                        writer.Write(Json.Write(new {formatVersion=1,game="minecraft",versionId="1.0",name=p.name,dependencies=deps,files=index}));
                }
                File.Move(stage,output);
            } finally { if(File.Exists(stage))File.Delete(stage); }
        }
        public static string[] Diagnose(Library l)
        {
            var problems=new List<string>();
            var p=l.Current;
            var ids=new HashSet<string>();
            foreach(string file in l.Mods(p).Where(x=>x.EndsWith(".jar",StringComparison.OrdinalIgnoreCase))) {
                string path=Path.Combine(l.Dir(p,"mods"),file);
                var mod=p.installed.Find(x=>x.file==file);
                if(mod!=null && !String.IsNullOrEmpty(mod.hash) && Digest(path)!=mod.hash) problems.Add("Изменена контрольная сумма — "+file);
                try {
                    using(var zip=ZipFile.OpenRead(path)) {
                        var manifest=zip.GetEntry("fabric.mod.json");
                        if(manifest!=null && manifest.Length<1048576)using(var r=new StreamReader(manifest.Open())) {
                            var doc=Json.Read<Dictionary<string,object>>(r.ReadToEnd());
                            object raw,required;
                            if(doc.TryGetValue("depends",out raw) && raw is Dictionary<string,object> &&
                                ((Dictionary<string,object>)raw).TryGetValue("minecraft",out required) && required is string){
                                var exact=((string)required).TrimStart('=');
                                if(Regex.IsMatch(exact,@"^\d+\.\d+(\.\d+)?\z") && exact!=p.version)
                                    problems.Add("В fabric.mod.json требуется Minecraft "+exact+" вместо "+p.version+" — "+file);
                            }
                            if(doc.ContainsKey("id") && !ids.Add(Convert.ToString(doc["id"]))) problems.Add("Повторяющийся Fabric ID — "+file);
                            if(p.loader=="Forge" && zip.GetEntry("META-INF/mods.toml")==null)problems.Add("Проверьте совместимость Fabric с Forge — "+file);
                        }
                    }
                } catch(Exception ex) {problems.Add("Не удалось прочитать "+file+" ("+ex.GetType().Name+")");}
            }
            if(Memory()>0 && (p.ram==0?l.State.memory:p.ram)>Memory()-2) problems.Add("Уменьшите лимит памяти, оставив не менее 2 ГБ системе.");
            string log=Path.Combine(l.Dir(p,"logs"),"latest.log");
            if(File.Exists(log)) using(var f=new FileStream(log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)) {
                f.Position=Math.Max(0,f.Length-1048576);
                using(var r=new StreamReader(f)) {
                    var text=r.ReadToEnd();
                    if(text.Contains("OutOfMemoryError")) problems.Add("Java не хватило памяти. Снизьте дальность прорисовки или увеличьте лимит.");
                    if(text.Contains("UnsupportedClassVersionError")) problems.Add("Версия Java не подходит. Попробуйте Java Mojang.");
                    if(Regex.IsMatch(text,"incompatible mods|missing mandatory dependencies|mod resolution failed",RegexOptions.IgnoreCase))problems.Add("В журнале есть конфликт модов или отсутствует зависимость.");
                    foreach(var file in l.Mods(p).Where(j=>j.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)).Take(500)){
                        int at=text.LastIndexOf(file,StringComparison.OrdinalIgnoreCase);
                        if(at>=0 && Regex.IsMatch(text.Substring(Math.Max(0,at-160),Math.Min(at,160)),@"(?i)error|failed|exception|incompatible"))
                            problems.Add("Рядом с ошибкой упомянут мод (причина не подтверждена) — "+file);
                    }
                    if(text.Contains("GLFW error"))problems.Add("Ошибка графики GLFW. Проверьте драйвер видеокарты.");
                }
            }
            return problems.ToArray();
        }
    }
}
