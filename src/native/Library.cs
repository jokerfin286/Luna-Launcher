using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.IO.Compression;

namespace Luna
{
    internal static class Json
    {
        public static string Write(object obj) { return new JavaScriptSerializer {MaxJsonLength = 20000000}.Serialize(obj); }
        public static T Read<T>(string text) { return new JavaScriptSerializer {MaxJsonLength = 20000000}.Deserialize<T>(text); }
        public static void Atomic(string path, byte[] bytes, bool backup)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(path)) File.Replace(temp, path, backup ? path + ".bak" : null);
                else File.Move(temp, path);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static void Save(string path, object obj) { Atomic(path, Encoding.UTF8.GetBytes(Write(obj)), true); }
    }

    internal class Rule : Exception { public Rule(string message) : base(message) {} }
    public class Profile
    {
        public string id, name, loader, version, icon, loaderVersion;
        public long seconds;
        public string theme="dusk", effect="auto", description="", group="", resolution="", custom="", java="";
        public bool favorite;
        public int ram;
        public string last;
        public List<ModEntry> installed = new List<ModEntry>();
    }
    public class ModEntry { public string project, version, file, title, hash, url; }
    public class Server { public string name, address; }
    public class Preferences
    {
        public int format = 1, memory = 4;
        public string current, accent = "violet";
        public bool still, minimize, automaticBackup=true;
        public List<string> favorites=new List<string>();
        public Dictionary<string,string> resume=new Dictionary<string,string>();
        public List<string> favoriteServers=new List<string>();
        public List<Profile> profiles = new List<Profile>();
        public List<Server> servers = new List<Server>();
    }

    internal sealed class Library
    {
        public readonly string Home;
        public readonly string Root;
        public Preferences State;
        public string Manifest { get { return Path.Combine(Root, "library.json"); } }
        public string Shared { get { return Path.Combine(Root,"runtime"); } }
        public Profile Current { get { return State.profiles.First(p => p.id == State.current); } }
        public static readonly string[] Loaders = {"Fabric", "Vanilla", "Forge", "NeoForge", "Quilt"};
        public static readonly string[] Icons = {"grass", "snow", "lava", "amethyst", "lagoon", "rose"};
        public static readonly string[] Folders = {"mods","screenshots","saves","resourcepacks","shaderpacks","logs"};
        public string Notice;
        public Library(string home, string location = null)
        {
            Home = home;
            Directory.CreateDirectory(home);
            string pointer = Path.Combine(home, "location.json");
            Root = location ?? (File.Exists(pointer) ? Json.Read<string>(File.ReadAllText(pointer)) : Path.Combine(Home, "Games"));
            if (String.IsNullOrWhiteSpace(Root) || !Path.IsPathRooted(Root) || Root.StartsWith(@"\\"))
                throw new Rule("Недоступен путь к библиотеке Luna.");
            if (!Directory.Exists(Root) && location == null && File.Exists(pointer))
                throw new Rule("Папка библиотеки недоступна. Подключите выбранный диск и откройте Luna снова.");
            Directory.CreateDirectory(Root);
            if (File.Exists(Manifest)) {
                try { State = Load(Manifest); }
                catch (Exception) {
                    if (!File.Exists(Manifest + ".bak"))
                        throw new Rule("Файл library.json повреждён. Папки сборок сохранены. Восстановите файл из копии.");
                    State = Load(Manifest + ".bak");
                    File.Copy(Manifest, Manifest + "." + DateTime.UtcNow.Ticks + ".broken");
                    File.Copy(Manifest + ".bak", Manifest, true);
                    Notice = "Библиотека восстановлена из резервной копии.";
                }
            } else {
                if (Directory.EnumerateFileSystemEntries(Root).Any())
                    throw new Rule("В этой папке есть файлы, но нет library.json. Выберите другую папку.");
                State = new Preferences();
                State.profiles.Add(NewProfile("Выживание", "Fabric", "1.21.1", "grass"));
                State.profiles.Add(NewProfile("Классика", "Vanilla", "1.21.11", "snow"));
                State.profiles.Add(NewProfile("Приключения", "Forge", "1.20.1", "lava"));
                State.profiles[1].theme="winter";
                State.profiles[2].theme="nether";
                State.current = State.profiles[0].id;
                Save();
            }
        }
        public void SetLocation() { Json.Save(Path.Combine(Home, "location.json"), Root); }
        static Preferences Load(string path)
        {
            var data = Json.Read<Preferences>(File.ReadAllText(path));
            if (data.format != 1 || data.profiles.Count == 0 || !data.profiles.Any(p => p.id == data.current)
                || data.profiles.Select(p => p.id).Distinct().Count()!=data.profiles.Count
                || data.memory < 1 || data.memory > 32 || data.servers == null)
                throw new Rule("Не удалось прочитать библиотеку.");
            if(data.resume==null)data.resume=new Dictionary<string,string>();
            foreach (Profile p in data.profiles) {
                if (!Regex.IsMatch(p.id, @"^[a-f0-9]{32}\z")) throw new Rule("Неверный ID сборки.");
                Validate(p.name, p.loader, p.version, p.icon);
                if (!String.IsNullOrEmpty(p.loaderVersion) && !Regex.IsMatch(p.loaderVersion, @"^[a-zA-Z0-9_+.-]{1,60}\z"))
                    throw new Rule("Неверный номер загрузчика.");
                if(p.ram<0 || p.ram>32 || !Regex.IsMatch(p.resolution??"",@"^(|[1-9]\d{2,3}x[1-9]\d{2,3})\z")) throw new Rule("Недопустимые параметры Java.");
                if (p.installed == null) p.installed = new List<ModEntry>();
            }
            return data;
        }
        public void Save()
        {
            try { Json.Save(Manifest, State); }
            catch { if(File.Exists(Manifest)) State = Load(Manifest); throw; }
        }
        public static void Validate(string name, string loader, string version, string icon)
        {
            if (String.IsNullOrWhiteSpace(name) || name.Length > 40 || name.Any(Char.IsControl))
                throw new Rule("Введите название длиной до 40 символов.");
            if (!Icons.Contains(icon) || !Loaders.Contains(loader) ||
                !Versions.Valid(version))
                throw new Rule("Выберите загрузчик и версию Minecraft.");
        }
        public static Profile NewProfile(string name, string loader, string version, string icon)
        {
            Validate(name,loader,version,icon);
            return new Profile {id = Guid.NewGuid().ToString("N"), name = name.Trim(), loader=loader, version=version, icon=icon};
        }
        public void UniqueName(string name, string id)
        {
            if (State.profiles.Any(p => p.id != id && String.Equals(p.name, name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new Rule("Сборка с таким названием уже есть.");
        }
        public Profile ById(string id)
        {
            var target = State.profiles.FirstOrDefault(p=>p.id==id);
            if (target == null) throw new Rule("Сборка не найдена.");
            return target;
        }
        public void Put(string id, string name, string loader, string version, string icon)
        {
            Validate(name, loader, version, icon);
            UniqueName(name, id);
            if (String.IsNullOrEmpty(id)) {
                Profile p=NewProfile(name, loader, version, icon);
                State.profiles.Add(p);
                State.current=p.id;
            } else {
                Profile p=ById(id);
                if (p.version != version || p.loader != loader) {
                    if (Mods(p).Any() || Worlds(p).Any() || !String.IsNullOrEmpty(p.loaderVersion))
                        throw new Rule("В сборке уже есть миры, моды или закреплённый загрузчик. Создайте отдельную сборку для этой версии.");
                    p.loader=loader; p.version=version;
                }
                p.name=name.Trim(); p.icon=icon;
            }
            Save();
        }
        public void Detach(string id)
        {
            if (State.profiles.Count < 2) throw new Rule("Оставьте хотя бы одну сборку.");
            var removed=ById(id);
            Json.Save(Path.Combine(Root,"removed",id+".json"),removed);
            State.profiles.Remove(removed);
            if (id==State.current) State.current=State.profiles[0].id;
            Save();
        }
        public static void CheckServer(string address)
        {
            string[] parts = (address ?? "").Split(':');
            int port;
            if (parts.Length>2 || parts[0].Length>253 ||
                !parts[0].Split('.').All(s=>Regex.IsMatch(s, @"^[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\z")) ||
                (parts.Length==2 && (!Regex.IsMatch(parts[1],@"^[0-9]{1,5}\z") || !Int32.TryParse(parts[1], out port) || port<1 || port>65535)))
                throw new Rule("Укажите домен или IPv4. Пример — play.example.org:25565.");
        }
        public void AddServer(string name,string address)
        {
            CheckServer(address);
            if (String.IsNullOrWhiteSpace(name) || name.Length>48) throw new Rule("Введите название сервера.");
            if (State.servers.Any(s=>String.Equals(s.address,address,StringComparison.OrdinalIgnoreCase))) throw new Rule("Этот адрес уже добавлен.");
            State.servers.Add(new Server {name=name.Trim(),address=address}); Save();
        }
        public string Dir(Profile p, string sub = "")
        {
            if (sub!="" && !Folders.Contains(sub)) throw new Rule("Неизвестный раздел.");
            var folder=Path.Combine(Root,"instances",p.id,sub);
            return folder.TrimEnd('\\');
        }
        public static void SafeLeaf(string name)
        {
            if (String.IsNullOrEmpty(name) || name.Length>182 || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                name.Trim()!=name || name.EndsWith(".") || Regex.IsMatch(name, @"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)",RegexOptions.IgnoreCase))
                throw new Rule("Недопустимое имя файла.");
        }
        static IEnumerable<string> Files(string dir)
        {
            return Directory.Exists(dir) ? Directory.EnumerateFiles(dir).Where(p=>!File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint)) : Enumerable.Empty<string>();
        }
        static bool Ends(string name, string ext) { return name.EndsWith(ext, StringComparison.OrdinalIgnoreCase); }
        public IEnumerable<string> Mods(Profile p)
        {
            return Files(Dir(p,"mods")).Where(f=>Ends(f,".jar") || Ends(f,".jar.disabled")).Select(Path.GetFileName).OrderBy(n=>n);
        }
        public IEnumerable<DirectoryInfo> Worlds(Profile p)
        {
            string folder=Dir(p,"saves");
            if (!Directory.Exists(folder)) return Enumerable.Empty<DirectoryInfo>();
            return new DirectoryInfo(folder).EnumerateDirectories().Where(d=>!d.Attributes.HasFlag(FileAttributes.ReparsePoint)
                && File.Exists(Path.Combine(d.FullName,"level.dat"))).OrderByDescending(d=>File.GetLastWriteTimeUtc(Path.Combine(d.FullName,"level.dat")));
        }
        public void RememberGame(string server,string world,DateTime since)
        {
            if(String.IsNullOrEmpty(server) && String.IsNullOrEmpty(world)){
                var latest=Worlds(Current).FirstOrDefault();
                if(latest==null || File.GetLastWriteTimeUtc(Path.Combine(latest.FullName,"level.dat"))<since)return;
                world=latest.Name;
            }
            State.resume[Current.id]=String.IsNullOrEmpty(server)?"world:"+world:"server:"+server;
            Save();
        }
        public IEnumerable<FileInfo> Shots(Profile p)
        {
            return Files(Dir(p,"screenshots")).Where(f=>Ends(f,".png") || Ends(f,".jpeg") || Ends(f,".jpg")).Select(f=>new FileInfo(f)).OrderByDescending(f=>f.LastWriteTimeUtc);
        }
        public string Picture(string name, bool full)
        {
            SafeLeaf(name);
            var shot=Shots(Current).FirstOrDefault(f=>f.Name==name);
            if (shot==null || shot.Length>33554432) throw new Rule("Откройте снимок в папке сборки.");
            using (var stream=shot.OpenRead())
            using (var original=Image.FromStream(stream,false,false)) {
                if ((long)original.Width*original.Height>48000000) throw new Rule("Слишком большой снимок для просмотра.");
                double scale=Math.Min(1, (full?2200.0:400.0)/Math.Max(original.Width,original.Height));
                using (var thumb=new Bitmap(original, Math.Max(1,(int)(scale*original.Width)),Math.Max(1,(int)(scale*original.Height))))
                using (var buffer=new MemoryStream()) {
                    thumb.Save(buffer,System.Drawing.Imaging.ImageFormat.Jpeg);
                    return "data:image/jpeg;base64,"+Convert.ToBase64String(buffer.ToArray());
                }
            }
        }
        public object Snapshot()
        {
            Profile p=Current;
            var entries=p.installed.ToLookup(i=>i.file);
            var mods=Mods(p).Select(file=>{
                bool enabled=Ends(file,".jar");
                string jar=enabled?file:file.Substring(0,file.Length-9);
                var m=entries[jar].FirstOrDefault();
                return new {file,enabled,project=m==null?null:m.project,title=m==null?Path.GetFileNameWithoutExtension(jar):m.title};
            }).ToArray();
            var worlds=Worlds(p).Select(w=>new {name=w.Name, date=File.GetLastWriteTime(Path.Combine(w.FullName,"level.dat")).ToString("dd.MM.yyyy  HH:mm")}).ToArray();
            var shots=Shots(p).Select(s=>new {name=s.Name,date=s.LastWriteTime.ToString("dd.MM.yyyy  HH:mm")}).ToArray();
            double free=Math.Round(new DriveInfo(Path.GetPathRoot(Root)).AvailableFreeSpace/1073741824d,1);
            string notice=Notice; Notice=null;
            bool standard=Root.Equals(Path.Combine(Home,"Games"),StringComparison.OrdinalIgnoreCase);
            return new {settings=State, mods, worlds, shots, root=Root,free,notice,standard,
                memory=Tools.Memory(), history=Tools.Backups(this,p),legacy=Tools.Legacy(Home)!=null,
                custom=File.Exists(Tools.Wall(this,p)),skin=File.Exists(Path.Combine(Home,"skin.png"))};
        }
        public void Toggle(string name)
        {
            SafeLeaf(name);
            if(!Mods(Current).Contains(name)) throw new Rule("Файл изменился. Обновите список.");
            string old=Path.Combine(Dir(Current,"mods"),name);
            string dest=Ends(name,".jar")?old+".disabled":old.Substring(0,old.Length-9);
            if(File.Exists(dest)) throw new Rule("Файл с таким именем уже есть.");
            File.Move(old,dest);
        }
        public int ImportJars(string[] paths)
        {
            if (Current.loader=="Vanilla") throw new Rule("Для модов нужна сборка с загрузчиком.");
            var dir=Dir(Current,"mods");
            Directory.CreateDirectory(dir);
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string path in paths) {
                string name=Path.GetFileName(path);
                SafeLeaf(name);
                if(!Ends(name,".jar") || !files.Add(name) || File.Exists(Path.Combine(dir,name)) || File.Exists(Path.Combine(dir,name+".disabled")))
                    throw new Rule("Нужны новые JAR-файлы с разными именами. Существующие файлы сохранены.");
                using(var zip=ZipFile.OpenRead(path)) {
                    string[] supported;
                    switch(Current.loader) {
                        case "Fabric": supported=new[]{"fabric.mod.json"};break;
                        case "Quilt": supported=new[]{"quilt.mod.json","fabric.mod.json"};break;
                        case "Forge": supported=new[]{"META-INF/mods.toml","mcmod.info"};break;
                        case "NeoForge": supported=new[]{"META-INF/neoforge.mods.toml","META-INF/mods.toml"};break;
                        default: throw new Rule("Для модов нужна сборка с загрузчиком.");
                    }
                    if(!supported.Any(x=>zip.GetEntry(x)!=null)) throw new Rule("В файле "+name+" нет описания мода для "+Current.loader+".");
                }
            }
            var written=new List<string>();
            try {
                foreach(string path in paths) {
                    string dest=Path.Combine(dir,Path.GetFileName(path));
                    File.Copy(path,dest,false); written.Add(dest);
                }
            } catch { foreach(string dest in written) File.Delete(dest); throw; }
            return written.Count;
        }
    }
}
