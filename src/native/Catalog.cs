using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace Luna
{
    // Only the native process chooses download addresses, target folders and filenames.
    public class Hit { public string project_id,title,description,author,icon_url,slug; public long downloads; }
    public class SearchPage { public Hit[] hits; public int total_hits; }
    public class Project { public string title,id,project_type,client_side,description,icon_url,slug; public Gallery[] gallery; public long downloads; }
    public class Gallery {public string url;}
    public class ModFile { public string filename,url; public bool primary; public long size; public Dictionary<string,string> hashes; }
    public class Dependency { public string dependency_type,project_id,version_id; }
    public class Release {
        public string id,project_id,version_type,version_number;
        public string[] loaders,game_versions; public Dependency[] dependencies; public ModFile[] files;
    }
    public class GameList { public GameVersion[] versions; }
    public class GameVersion { public string id,type,releaseTime,name; }
    public class Candidate { public string kind="mod",project, version, title, filename, number; public long bytes; internal string url, digest; }
    internal partial class Catalog
    {
        const string Api="https://api.modrinth.com/v2/";
        static readonly HttpClient Client=MakeClient();
        static HttpClient MakeClient()
        {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit=8;
            var handler=new HttpClientHandler {AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate};
            var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(24),MaxResponseContentBufferSize=16000000};
            client.DefaultRequestHeaders.UserAgent.ParseAdd("LunaLauncher/2.0 (Windows desktop; Minecraft Java mod manager)");
            return client;
        }
        internal static async Task<T> Read<T>(string url)
        {
            using(var response=await Client.GetAsync(url)) {
                if((int)response.StatusCode==429) throw new Rule("Слишком много запросов. Повторите попытку через минуту.");
                response.EnsureSuccessStatusCode();
                return Json.Read<T>(await response.Content.ReadAsStringAsync());
            }
        }
        public static async Task<string[]> Versions()
        {
            var list=await Read<GameList>("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json");
            return list.versions.Where(v=>v.type=="release" && Regex.IsMatch(v.id,@"^\d{1,2}\.\d{1,2}(\.\d{1,2})?\z")).Select(v=>v.id).ToArray();
        }
        public static string Id(string s)
        {
            if(!Regex.IsMatch(s??"", @"^[a-zA-Z0-9_-]{1,70}\z")) throw new Rule("Не удалось проверить идентификатор проекта.");
            return s;
        }
        static string Encode(object item) { return Uri.EscapeDataString(Json.Write(item)); }
        public static async Task<SearchPage> Search(Profile p, string query, int offset,string type="mod")
        {
            if(!Types.Contains(type))throw new Rule("Неизвестный тип контента.");
            var facets=new List<string[]>{new[]{"project_type:"+type}};
            if(type!="modpack") facets.Add(new[]{"versions:"+p.version});
            if(type=="mod") {
                facets.Add(new[]{"categories:"+p.loader.ToLowerInvariant()});
                facets.Add(new[]{"client_side:required","client_side:optional"});
            }
            string url=Api+"search?query="+Uri.EscapeDataString(query)+"&facets="+Encode(facets)+"&limit=12&offset="+Math.Max(0, Math.Min(offset,9900))+"&index="+(query==""?"downloads":"relevance");
            return await Read<SearchPage>(url);
        }
        static bool Compatible(Release v,Profile p)
        {
            return v.game_versions.Contains(p.version) && v.loaders.Contains(p.loader.ToLowerInvariant());
        }
        static async Task<Release> Version(Profile p, string project, string exact)
        {
            if(!String.IsNullOrEmpty(exact)) {
                var pinned=await Read<Release>(Api+"version/"+Id(exact));
                if(pinned.project_id==project && Compatible(pinned,p)) return pinned;
            } else {
                string filters="?loaders="+Encode(new[]{p.loader.ToLowerInvariant()})+"&game_versions="+Encode(new[]{p.version});
                var matches=(await Read<Release[]>(Api+"project/"+Id(project)+"/version"+filters)).Where(v=>v.project_id==project && Compatible(v,p)).ToList();
                var latest=matches.FirstOrDefault(v=>v.version_type=="release") ?? matches.FirstOrDefault();
                if(latest!=null) return latest;
            }
            throw new Rule("У проекта или обязательной зависимости нет файла для "+p.loader+" "+p.version+".");
        }
        public static void CheckSource(string url,string hash,long size)
        {
            Uri uri;
            if(!Uri.TryCreate(url,UriKind.Absolute,out uri) || uri.Scheme!="https" || uri.Host!="cdn.modrinth.com" ||
                !uri.IsDefaultPort || !uri.AbsolutePath.StartsWith("/data/") || uri.UserInfo!="" ||
                !Regex.IsMatch(hash??"",@"^[0-9a-fA-F]{128}\z") || size<=0 || size>268435456)
                throw new Rule("Источник, размер или контрольная сумма файла не прошли проверку.");
        }
        public static async Task<List<Candidate>> Resolve(Library library, string project,bool update=false)
        {
            Profile p=library.Current;
            if(p.loader=="Vanilla") throw new Rule("Для модов нужен загрузчик.");
            var todo=new Queue<Dependency>();
            todo.Enqueue(new Dependency {project_id=Id(project)});
            var result=new List<Candidate>();
            var known = new Dictionary<string,string>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var activeFiles=new HashSet<string>(library.Mods(p),StringComparer.OrdinalIgnoreCase);
            foreach(var mod in p.installed) {
                if(activeFiles.Contains(mod.file) && !(update && mod.project==project)) known[mod.project]=mod.version;
            }
            while(todo.Count>0) {
                var entry=todo.Dequeue();
                string id=Id(entry.project_id);
                if (known.ContainsKey(id)) {
                    if(!String.IsNullOrEmpty(entry.version_id) && known[id]!=entry.version_id)
                        throw new Rule("Одна из зависимостей требует другой версии уже выбранного мода.");
                    continue;
                }
                var existing=p.installed.Find(m=>m.project==id && activeFiles.Contains(m.file+".disabled"));
                if(existing!=null) throw new Rule("Сначала включите мод «"+existing.title+"» в сборке.");
                if(result.Count>=24) throw new Rule("Слишком много зависимостей. Попробуйте установить часть отдельно.");
                Project data=await Read<Project>(Api+"project/"+id);
                if(data.project_type!="mod" || data.client_side=="unsupported") throw new Rule("Проект не подходит для клиента Minecraft.");
                var version=await Version(p,id,entry.version_id);
                if(update && project==id && p.installed.Any(m=>m.project==id && m.version==version.id && activeFiles.Contains(m.file)))return result;
                var file=version.files.FirstOrDefault(f=>f.primary) ?? version.files.FirstOrDefault();
                if(file==null || !file.filename.EndsWith(".jar",StringComparison.OrdinalIgnoreCase) || !file.hashes.ContainsKey("sha512"))
                    throw new Rule("Не найден подходящий файл мода.");
                Library.SafeLeaf(file.filename);
                CheckSource(file.url,file.hashes["sha512"],file.size);
                if(!names.Add(file.filename) || (activeFiles.Contains(file.filename) && !(update && p.installed.Any(m=>m.file==file.filename && m.project==id))) || activeFiles.Contains(file.filename+".disabled"))
                    throw new Rule("Файл "+file.filename+" уже есть в сборке. Перезаписи не будет.");
                known[id]=version.id;
                result.Add(new Candidate {project=id,version=version.id,number=version.version_number,title=data.title,filename=file.filename,
                    bytes=file.size,url=file.url,digest=file.hashes["sha512"]});
                foreach(var dep in version.dependencies ?? new Dependency[0]) {
                    if(dep.dependency_type=="required") todo.Enqueue(dep);
                    if(dep.dependency_type=="incompatible" && dep.project_id!=null && known.ContainsKey(dep.project_id))
                        throw new Rule("Найден конфликт с другим модом сборки.");
                }
            }
            if(result.Count==0) throw new Rule("Этот мод уже установлен.");
            return result;
        }
        public static async Task Download(string url,string hash,long size,string destination,CancellationToken cancel,Action<string> progress=null)
        {
            CheckSource(url,hash,size);
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel)) {
                timeout.CancelAfter(TimeSpan.FromMinutes(3));
                var token=timeout.Token;
                using(var response=await Client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token)) {
                    response.EnsureSuccessStatusCode();
                    if((int)response.StatusCode!=200) throw new Rule("Источник не вернул файл.");
                    using(var body=await response.Content.ReadAsStreamAsync())
                    using(var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true))
                    using(var sha=SHA512.Create()) {
                        var buffer=new byte[65536]; long done=0; int n;
                        var clock=System.Diagnostics.Stopwatch.StartNew();
                        long next=300;
                        while((n=await body.ReadAsync(buffer,0,buffer.Length,token))>0) {
                            done+=n;
                            if(done>size) throw new Rule("Размер файла превышает заявленный.");
                            sha.TransformBlock(buffer,0,n,buffer,0);
                            await output.WriteAsync(buffer,0,n,token);
                            long elapsed=clock.ElapsedMilliseconds;
                            if(progress!=null && elapsed>=next) {
                                next=elapsed+300;
                                progress(String.Format("{0:P0} · {1:F1} из {2:F1} МБ · {3:F1} МБ/с",done/(double)size,done/1048576d,size/1048576d,done*1000d/elapsed/1048576d));
                            }
                        }
                        sha.TransformFinalBlock(buffer,0,0);
                        string actual=BitConverter.ToString(sha.Hash).Replace("-","");
                        if(done!=size || !actual.Equals(hash,StringComparison.OrdinalIgnoreCase))
                            throw new Rule("Размер или SHA-512 не совпадают. Файл отклонён.");
                    }
                }
            }
        }
        public static async Task Install(Library lib,List<Candidate> plan,CancellationToken token,Action<string> progress)
        {
            var p=lib.Current;
            string folder=lib.Dir(p,"mods");
            Directory.CreateDirectory(folder);
            string staging=Path.Combine(folder,".luna-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            var added=new List<string>();
            var moved=new Dictionary<string,string>();
            var before=p.installed.ToList();
            bool committed=false;
            try {
                for(int i=0;i<plan.Count;i++) {
                    var item=plan[i]; progress((i+1)+" / "+plan.Count+" · "+item.title);
                    await Download(item.url,item.digest,item.bytes,Path.Combine(staging,item.filename), token,progress);
                }
                token.ThrowIfCancellationRequested();
                foreach(var item in plan) {
                    var dest=Path.Combine(folder,item.filename);
                    var old=p.installed.Find(m=>m.project==item.project);
                    if(old!=null) {
                        Library.SafeLeaf(old.file);
                        string src=Path.Combine(folder,old.file);
                        if(File.Exists(src)) {
                            if(!String.IsNullOrEmpty(old.hash) && Tools.Digest(src)!=old.hash) throw new Rule("Файл изменён вручную. Обновление отменено.");
                            string swap=Path.Combine(staging,Guid.NewGuid().ToString("N"));
                            File.Move(src,swap); moved.Add(src,swap);
                        }
                    }
                    if(File.Exists(dest+".disabled")) throw new Rule("В сборке уже есть отключённая версия этого файла.");
                    File.Move(Path.Combine(staging,item.filename),dest);
                    added.Add(dest);
                    p.installed.RemoveAll(m=>m.project==item.project || m.file==item.filename);
                    p.installed.Add(new ModEntry {file=item.filename, title=item.title,version=item.version,project=item.project,hash=item.digest,url=item.url});
                }
                lib.Save();
                committed=true;
            } catch {
                p.installed=before;
                foreach(string file in added) File.Delete(file);
                foreach(var pair in moved) if(File.Exists(pair.Value)) File.Move(pair.Value,pair.Key);
                throw;
            } finally {
                // Keep the originals in staging if rollback itself was interrupted.
                if(committed || !moved.Values.Any(File.Exists)) {
                    foreach(string temp in Directory.GetFiles(staging)) File.Delete(temp);
                    Directory.Delete(staging);
                }
            }
        }
    }
}
