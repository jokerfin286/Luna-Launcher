using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Luna
{
    public class PackIndex
    {
        public int formatVersion;
        public string game,name;
        public Dictionary<string,string> dependencies;
        public PackDownload[] files;
    }
    public class PackDownload
    {
        public string path;
        public string[] downloads;
        public Dictionary<string,string> hashes,env;
        public long fileSize;
    }
    internal sealed class Pack
    {
        internal readonly string Archive, Fingerprint;
        internal readonly Profile Target;
        internal readonly Dictionary<string,PackDownload> Remote=new Dictionary<string,PackDownload>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,string> overrides=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        long extracted;
        public string[] ModNames()
        {
            return Remote.Keys.Concat(overrides.Keys).Where(f=>f.StartsWith(@"mods\",StringComparison.OrdinalIgnoreCase)
                && f.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)).Select(f=>Path.GetFileName(f)).ToArray();
        }
        public string[] Changed(Library lib)
        {
            var active=new HashSet<string>(lib.Mods(lib.Current),StringComparer.OrdinalIgnoreCase);
            var changes=new List<string>();
            foreach(string name in ModNames().Where(active.Contains)){
                PackDownload file;
                if(!Remote.TryGetValue(@"mods\"+name,out file))changes.Add("? "+name);
                else if(!String.Equals(file.hashes["sha512"],Tools.Digest(Path.Combine(lib.Dir(lib.Current,"mods"),name)),StringComparison.OrdinalIgnoreCase))
                    changes.Add("≠ "+name);
            }
            return changes.ToArray();
        }
        public object Summary(Library lib=null)
        {
            return new {name=Target.name, version=Target.version,loader=Target.loader,loaderVersion=Target.loaderVersion,
                mods=ModNames(),changed=lib==null?null:Changed(lib),count=Remote.Count,optional=Remote.Count(f=>Optional(f.Value)),bytes=Remote.Sum(f=>f.Value.fileSize),local=overrides.Count};
        }
        static readonly Dictionary<string,string> Loaders = new Dictionary<string,string>{
            {"forge","Forge"},{"neoforge","NeoForge"},{"fabric-loader","Fabric"},{"quilt-loader","Quilt"}
        };
        static bool Optional(PackDownload file) { return file.env!=null && file.env.ContainsKey("client") && file.env["client"]=="optional"; }
        static string Hash(Stream stream)
        {
            using(var sha=SHA256.Create()) {
                string hash=Convert.ToBase64String(sha.ComputeHash(stream));
                stream.Position=0;
                return hash;
            }
        }
        public static string Relative(string raw)
        {
            if(String.IsNullOrWhiteSpace(raw) || raw.Length>196 || raw.Contains("\\") || raw.StartsWith("/") || raw.Contains(":"))
                throw new Rule("Недопустимый путь внутри сборки.");
            string[] parts=raw.Split('/');
            foreach(string part in parts) Library.SafeLeaf(part);
            string key=parts[0].ToLowerInvariant();
            string ext=Path.GetExtension(raw).ToLowerInvariant();
            if(new[]{".exe",".msi",".dll",".bat",".cmd",".com",".scr",".ps1",".lnk",".url",".vbs",".hta",".reg"}.Contains(ext) ||
               new[]{"versions","libraries","bin","runtime","logs","crash-reports","natives"}.Contains(key) ||
               (ext==".jar" && (key!="mods" || parts.Length!=2)))
                throw new Rule("Архив содержит неподдерживаемые исполняемые файлы или служебные папки.");
            return raw.Replace('/','\\');
        }
        static string Source(PackDownload file)
        {
            string url=(file.downloads ?? new string[0]).FirstOrDefault(s=>s!=null && s.StartsWith("https://cdn.modrinth.com/data/",StringComparison.OrdinalIgnoreCase));
            if(url==null || file.hashes==null || !file.hashes.ContainsKey("sha512"))
                throw new Rule("Поддерживаются сборки с файлами на cdn.modrinth.com и контрольными суммами SHA-512.");
            Catalog.CheckSource(url,file.hashes["sha512"],file.fileSize);
            return url;
        }
        static byte[] ReadEntry(ZipArchiveEntry entry,int limit)
        {
            if(entry==null || entry.Length>limit) throw new Rule("Нет подходящего индекса сборки Modrinth.");
            using(var input=entry.Open())
            using(var result=new MemoryStream()) {
                var chunk=new byte[32768]; int n;
                while((n=input.Read(chunk,0,chunk.Length))>0) {
                    if(result.Length+n>limit) throw new Rule("Файл превысил допустимый размер.");
                    result.Write(chunk,0,n);
                }
                return result.ToArray();
            }
        }
        public Pack(string path)
        {
            if(!path.EndsWith(".mrpack",StringComparison.OrdinalIgnoreCase) || new FileInfo(path).Length>268435456)
                throw new Rule("Выберите .mrpack размером до 256 МБ.");
            Archive=path;
            using(var stream=File.OpenRead(path)) {
                Fingerprint=Hash(stream);
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Read,false,Encoding.UTF8)) {
                    if(zip.Entries.Count>6000) throw new Rule("Слишком много вложений в архиве.");
                    var bytes=ReadEntry(zip.GetEntry("modrinth.index.json"),4194304);
                    var index=Json.Read<PackIndex>(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'));
                    if(index==null || index.formatVersion!=1 || index.game!="minecraft" || index.dependencies==null ||
                        !index.dependencies.ContainsKey("minecraft") || index.files==null || index.files.Length>1200)
                        throw new Rule("Нужна клиентская сборка Minecraft в формате Modrinth 1.");
                    string loader="Vanilla",build=null;
                    foreach(var dep in index.dependencies) {
                        if(dep.Key=="minecraft") continue;
                        if(build!=null || !Loaders.TryGetValue(dep.Key,out loader) ||
                            !Regex.IsMatch(dep.Value??"", @"^\d[a-zA-Z0-9._+-]{0,59}\z")) throw new Rule("Загрузчик сборки не поддерживается.");
                        build=dep.Value;
                    }
                    string name=(index.name??"").Trim();
                    if(name.Length>40) name=name.Substring(0,40);
                    Target=Library.NewProfile(name,loader,index.dependencies["minecraft"],"amethyst");
                    Target.loaderVersion=build;
                    foreach(var file in index.files) {
                        if(file.env!=null && file.env.ContainsKey("client") && file.env["client"]=="unsupported") continue;
                        string relative=Relative(file.path);
                        Source(file);
                        if(Remote.ContainsKey(relative)) throw new Rule("Повторяющийся файл в индексе сборки.");
                        Remote.Add(relative,file);
                    }
                    foreach(string prefix in new[]{"overrides/","client-overrides/"}) {
                        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach(var entry in zip.Entries.Where(x=>x.FullName.StartsWith(prefix,StringComparison.Ordinal) && x.Name!="")) {
                            string relative=Relative(entry.FullName.Substring(prefix.Length));
                            if(!seen.Add(relative) || entry.Length>67108864) throw new Rule("Слишком большое или повторяющееся вложение.");
                            overrides[relative]=entry.FullName;
                            Remote.Remove(relative);
                            extracted+=entry.Length;
                            if(extracted>536870912) throw new Rule("Вложения сборки превышают 512 МБ.");
                        }
                    }
                }
            }
        }
        static string Prepare(string stage,string relative)
        {
            string dest=Path.GetFullPath(Path.Combine(stage,relative));
            if(!dest.StartsWith(Path.GetFullPath(stage)+"\\",StringComparison.OrdinalIgnoreCase))
                throw new Rule("Файл должен находиться в папке сборки.");
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            return dest;
        }
        public async Task Install(Library lib,string name,bool includeOptional,Action<string> progress,CancellationToken cancel)
        {
            Library.Validate(name,Target.loader,Target.version,Target.icon);lib.UniqueName(name,null);
            Target.name=name.Trim();
            var files=Remote.Where(e=>includeOptional || !Optional(e.Value)).ToArray();
            if(new DriveInfo(Path.GetPathRoot(lib.Root)).AvailableFreeSpace<extracted+files.Sum(e=>e.Value.fileSize)+16777216)
                throw new Rule("Недостаточно места в выбранной библиотеке.");
            string dest=lib.Dir(Target);
            string stage=dest+".partial-"+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(stage);
            try {
                await Task.Run(()=>{
                    using(var stream=File.OpenRead(Archive)) {
                        if(Hash(stream)!=Fingerprint) throw new Rule("Архив изменился. Выберите его заново.");
                        using(var zip=new ZipArchive(stream, ZipArchiveMode.Read,false,Encoding.UTF8)) {
                            foreach(var local in overrides) {
                                cancel.ThrowIfCancellationRequested();
                                var entry=zip.GetEntry(local.Value);
                                var bytes=ReadEntry(entry,(int)entry.Length);
                                File.WriteAllBytes(Prepare(stage,local.Key),bytes);
                            }
                        }
                    }
                });
                int i=0;
                foreach(var file in files) {
                    cancel.ThrowIfCancellationRequested();
                    progress("Файлы сборки · "+(++i)+" / "+files.Length);
                    var info=file.Value;
                    string url=Source(info);
                    await Catalog.Download(url,info.hashes["sha512"],info.fileSize,Prepare(stage,file.Key),cancel,progress);
                    var match=Regex.Match(url, @"/data/([a-zA-Z0-9]+)/versions/([a-zA-Z0-9]+)/");
                    if(match.Success && file.Key.EndsWith(".jar",StringComparison.OrdinalIgnoreCase))
                        Target.installed.Add(new ModEntry {file=Path.GetFileName(file.Key),title=Path.GetFileNameWithoutExtension(file.Key),project=match.Groups[1].Value,version=match.Groups[2].Value,url=url,hash=info.hashes["sha512"]});
                }
                cancel.ThrowIfCancellationRequested();
                Directory.Move(stage,dest);
                lib.State.profiles.Add(Target);lib.State.current=Target.id;lib.Save();
            } finally {
                // Only this attempt owns this randomly named directory. Final instances are never removed.
                if(Directory.Exists(stage) && Path.GetDirectoryName(stage)==Path.Combine(lib.Root,"instances")) Directory.Delete(stage,true);
            }
        }
    }
}
