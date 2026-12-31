using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;

namespace Luna
{
    internal sealed class Engine
    {
        readonly string executable, home, database, vault;
        readonly Action<object> status;
        Process process;
        DateTime? started;
        bool cancelled;
        public bool Running { get { return started.HasValue; } }
        public string LoginUrl {get; private set;}
        public string Username {get; private set;}
        readonly Dictionary<string,string> ids=new Dictionary<string,string>();
        public string PlayerId {get {return Username!=null && ids.ContainsKey(Username)?ids[Username]:null;}}
        public readonly List<string> Users=new List<string>();
        public void Choose(string name) {
            if(!Users.Contains(name)) throw new Rule("Выберите подключённый профиль.");
            Username=name;
            Json.Save(Path.Combine(home,"player.json"),name);
        }
        public Engine(string path,string local,Action<object> notify)
        {
            executable=path; home=local; status=notify;
            database=Path.Combine(home,"session.tmp.json");
            vault=Path.Combine(home,"session.bin");
        }
        // PortableMC only accepts a database file. Keep its temporary cleartext lifetime short.
        sealed class SessionList {public Session[] accounts {get;set;}}
        sealed class Session {public string uuid {get;set;} public string access_token {get;set;}}
        public async Task<object> Capes()
        {
            Guid id;
            if(!Guid.TryParse(PlayerId,out id) || !File.Exists(vault))throw new Rule("Обновите вход в Minecraft.");
            var session=await Task.Run(()=>{
                var raw=ProtectedData.Unprotect(File.ReadAllBytes(vault),null,DataProtectionScope.CurrentUser);
                try {
                    return Json.Read<SessionList>(Encoding.UTF8.GetString(raw)).accounts.FirstOrDefault(a=>{
                        Guid key;return Guid.TryParse(a.uuid,out key) && key==id;
                    });
                } finally {Array.Clear(raw,0,raw.Length);}
            });
            if(session==null || String.IsNullOrEmpty(session.access_token))throw new Rule("Обновите вход в Minecraft.");
            return await Catalog.OwnedCapes(id,session.access_token);
        }
        void Unseal()
        {
            if(File.Exists(database)) {
                if(new FileInfo(database).Length==0 && File.Exists(vault)) File.Delete(database);
                else return;
            }
            if(File.Exists(vault)) {
                byte[] raw=ProtectedData.Unprotect(File.ReadAllBytes(vault),null,DataProtectionScope.CurrentUser);
                try { Json.Atomic(database,raw,false); }
                finally { Array.Clear(raw,0,raw.Length); }
            }
        }
        void Seal()
        {
            if(!File.Exists(database)) return;
            byte[] raw=File.ReadAllBytes(database);
            try {
                if (raw.Length>0) Json.Atomic(vault,ProtectedData.Protect(raw,null,DataProtectionScope.CurrentUser),false);
                File.Delete(database);
            } finally { Array.Clear(raw,0,raw.Length); }
        }
        public static string Quote(string value)
        {
            if(value.IndexOfAny(new[]{'"','\r','\n','\0'})>=0 || value.EndsWith("\\")) throw new Rule("Недопустимый параметр игры.");
            return "\""+value+"\"";
        }
        public static string Arguments(Library lib,string user,string server,string world)
        {
            if(!Regex.IsMatch(user??"", @"^[a-zA-Z0-9_]{1,16}\z")) throw new Rule("Сначала войдите через Microsoft.");
            var p=lib.Current;
            string loader=p.loader.ToLowerInvariant();
            string release=loader=="vanilla"?p.version:loader+":"+p.version;
            if(!String.IsNullOrEmpty(p.loaderVersion)) {
                if(loader=="forge") release="forge::"+p.version+"-"+p.loaderVersion;
                else if(loader=="neoforge") release="neoforge::"+p.loaderVersion;
                else if(loader=="fabric" || loader=="quilt") release+=":"+p.loaderVersion;
            }
            var args="start "+Quote(release)+" --auth --username "+Quote(user)+" --mc-dir "+Quote(lib.Dir(p))+
                " --jvm-arg=-Xmx"+(p.ram>0?p.ram:lib.State.memory)+"G";
            if(!String.IsNullOrEmpty(p.resolution)) args+=" --resolution "+p.resolution;
            if(p.java=="mojang" || p.java=="system") args+=" --jvm-policy "+p.java;
            if(!String.IsNullOrEmpty(server)) {
                Library.CheckServer(server);
                if(!lib.State.servers.Any(s=>s.address==server)) throw new Rule("Сервер не найден.");
                var parts=server.Split(':');
                args+=" --join-server "+Quote(parts[0]);
                if(parts.Length==2) args+=" --join-server-port "+parts[1];
            } else if(!String.IsNullOrEmpty(world)) {
                Library.SafeLeaf(world);
                if(!lib.Worlds(p).Any(w=>w.Name==world)) throw new Rule("Мир не найден.");
                args+=" --join-world="+Quote(world);
            }
            return args;
        }
        public async Task Accounts(Library lib)
        {
            Username=null; Users.Clear(); ids.Clear();
            if(File.Exists(vault) || File.Exists(database)) await Run(lib,"auth list","list");
            var file=Path.Combine(home,"player.json");
            var preferred=File.Exists(file)?Json.Read<string>(File.ReadAllText(file)):null;
            Username=Users.Contains(preferred)?preferred:Users.FirstOrDefault();
        }
        public async Task Login(Library lib)
        {
            var previous=Users.ToArray();
            await Run(lib,"auth login --no-browser","login");
            await Accounts(lib);
            var added=Users.Except(previous).FirstOrDefault();
            if(added!=null) Choose(added);
            if(Username==null) throw new Rule("Не удалось подтвердить профиль Java Edition.");
        }
        public async Task Logout(Library lib)
        {
            if(Username!=null) await Run(lib,"auth forget "+Quote(Username),"forget");
            await Accounts(lib);
        }
        public Task Play(Library lib,string server,string world)
        {
            string cmd=Arguments(lib,Username,server,world);
            Directory.CreateDirectory(lib.Dir(lib.Current));
            return Run(lib,cmd,"play");
        }
        public void Cancel()
        {
            if(process==null || process.HasExited || Running) return;
            cancelled=true;
            process.Kill();
        }
        public static string Explain(string tag)
        {
            switch(tag) {
                case "error_auth_declined": return "Вход отменён в Microsoft.";
                case "error_auth_timed_out": return "Срок действия кода истёк. Начните вход заново.";
                case "error_auth_does_not_own_game": return "У этой учётной записи нет доступа к Minecraft Java Edition.";
                case "error_auth_outdated_token": case "error_account_not_found":
                    return "Сессия истекла. Выйдите и войдите через Microsoft заново.";
                case "error_msa_database_corrupted": return "Не удаётся прочитать сессию PortableMC.";
                case "error_download": case "error_reqwest": return "Не удалось загрузить файлы. Проверьте подключение и повторите попытку.";
                case "error_version_not_found": return "Версия не найдена. Проверьте сочетание загрузчика и версии игры.";
                case "error_jvm_not_found": return "Подходящая Java не найдена. Проверьте доступ к загрузкам Mojang.";
                case "error_io": return "Ошибка чтения или записи. Проверьте свободное место и доступ к папке.";
                case "error_run_command": return "Не удалось запустить Java. Проверьте папку игры.";
            }
            return "Операция не завершена. Код PortableMC — "+tag+".";
        }
        async Task Run(Library lib,string action,string kind)
        {
            if(process!=null) throw new Rule("Дождитесь завершения предыдущей операции.");
            Directory.CreateDirectory(lib.Shared);
            var info=new ProcessStartInfo {
                FileName=executable, WorkingDirectory=home, CreateNoWindow=true, UseShellExecute=false,
                RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,
                Arguments="--output machine --main-dir "+Quote(lib.Shared)+" --msa-db-file "+Quote(database)+" "+action
            };
            foreach(string k in info.EnvironmentVariables.Keys.Cast<string>().Where(k=>k.StartsWith("PMC_",StringComparison.OrdinalIgnoreCase)).ToArray())
                info.EnvironmentVariables.Remove(k);
            string failure=null;
            int gameCode=0; cancelled=false;
            long lastProgress=0;
            Stopwatch watch=Stopwatch.StartNew();
            Unseal();
            try {
                using(process=Process.Start(info)) {
                    var errors=process.StandardError.BaseStream.CopyToAsync(Stream.Null);
                    string line;
                    while((line=await process.StandardOutput.ReadLineAsync())!=null) {
                        // Do not forward process output, JVM arguments or logs to the UI.
                        if(line.Length>4096 || line.StartsWith("log_") || line.StartsWith("jvm_args")) continue;
                        var v=line.Split('\t');
                        string tag=v[0];
                        if(failure==null && Regex.IsMatch(tag,@"^error_[a-z0-9_]{1,60}\z")) failure=tag;
                        switch(tag) {
                            case "row":
                                if(kind=="list" && v.Length>=3 && v[2]!="uuid" && Regex.IsMatch(v[1],@"^[a-zA-Z0-9_]{1,16}\z")) {
                                    Users.Add(v[1]);
                                    Guid uuid;
                                    if(Guid.TryParse(v[2],out uuid))ids[v[1]]=uuid.ToString("N");
                                }
                                break;
                            case "auth_device_code":
                                if(kind!="login" || v.Length<3) break;
                                Uri uri;
                                if(!Uri.TryCreate(v[1],UriKind.Absolute,out uri) || uri.Scheme!="https" || !uri.IsDefaultPort ||
                                    (uri.Host!="www.microsoft.com" && uri.Host!="microsoft.com" && uri.Host!="login.microsoftonline.com" && uri.Host!="microsoftonline.com") ||
                                    !Regex.IsMatch(v[2],@"^[A-Za-z0-9-]{4,20}\z")) {
                                    Cancel(); throw new Rule("Адрес входа Microsoft не прошёл проверку.");
                                }
                                LoginUrl=uri.AbsoluteUri;
                                status(new {eventName="loginCode",code=v[2],host=uri.Host});
                                break;
                            case "download":
                                if(v.Length>1 && watch.ElapsedMilliseconds-lastProgress>=350 && Regex.IsMatch(v[1],@"^\d+/\d+$")) {
                                    lastProgress=watch.ElapsedMilliseconds;
                                    status(new {eventName="progress",text="Загрузка файлов · "+v[1]});
                                }
                                break;
                            case "download_resources": case "load_libraries": case "load_jvm": case "launching":
                                status(new {eventName="progress", text=tag=="load_jvm"?"Проверка Java":tag=="load_libraries"?"Проверка библиотек":tag=="launching"?"Запуск Minecraft":"Загрузка ресурсов"}); break;
                            case "launched":
                                if(kind=="play") {
                                    started=DateTime.UtcNow;
                                    Seal();
                                    status(new {eventName="running"});
                                }
                                break;
                            case "terminated":
                                if(v.Length>1) Int32.TryParse(v[1],out gameCode);
                                break;
                        }
                    }
                    await errors;
                    await Task.Run(()=>process.WaitForExit());
                    if(cancelled) throw new Rule("Операция отменена.");
                    if(process.ExitCode!=0) throw new Rule(Explain(failure ?? ("exit_"+process.ExitCode)));
                    if(kind=="play" && !started.HasValue)throw new Rule("PortableMC не подтвердил запуск игры.");
                    if(gameCode!=0) throw new Rule("Игра закрылась с кодом "+gameCode+". Проверьте моды и logs/latest.log в папке сборки.");
                }
            } finally {
                process=null; LoginUrl=null;
                try {
                    if(started.HasValue) {
                        lib.Current.seconds+=(long)(DateTime.UtcNow-started.Value).TotalSeconds;
                        lib.Current.last=DateTime.Now.ToString("dd.MM.yyyy HH:mm");
                        started=null;
                        lib.Save();
                    }
                } finally { Seal(); }
            }
        }
    }
}
