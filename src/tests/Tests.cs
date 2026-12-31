using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Linq;
using System.Drawing;
using System.IO.Compression;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Luna
{
    internal static class Tests
    {
        static int checks;
        static void Expect(bool condition,string label)
        {
            if(!condition) throw new Exception("FAIL "+label);
            checks++;
            Console.WriteLine("PASS  "+label);
        }
        static void Reject(Action action,string label)
        {
            try {action();}
            catch(Rule) {Expect(true,label);return;}
            throw new Exception("FAIL "+label+" accepted");
        }
        static void Entry(ZipArchive zip,string name,string text)
        {
            using(var w=new StreamWriter(zip.CreateEntry(name).Open())) w.Write(text);
        }
        static string MakePack(string home,string file,string extra)
        {
            var path=Path.Combine(home,file+".mrpack");
            using(var zip=ZipFile.Open(path,ZipArchiveMode.Create)) {
                Entry(zip,"modrinth.index.json",Json.Write(new {
                    formatVersion=1,game="minecraft",name="Sample",versionId="1.0",
                    dependencies=new Dictionary<string,string> { {"minecraft","1.21.1"},{"fabric-loader","0.16.14"} },
                    files=new[]{new {path="mods/server.jar",env=new {client="unsupported"}}}
                }));
                Entry(zip,"overrides/options.txt","original");
                Entry(zip,"client-overrides/options.txt","client");
                Entry(zip,"server-overrides/options.txt","server");
                Entry(zip,extra,"test");
            }
            return path;
        }
        static int Main(string[] args)
        {
            if(args.Length<1) { Console.WriteLine("Specify a disposable test parent.");return 2; }
            var root=Path.Combine(Path.GetFullPath(args[0]),"luna-test-"+Guid.NewGuid().ToString("N"));
            try {
                Run(root,args.Contains("--network")).GetAwaiter().GetResult();
                Console.WriteLine("PASS "+checks+" checks in a disposable library.");
                return 0;
            } catch(Exception ex) { Console.WriteLine(ex.ToString()); return 1; }
        }
        static string ReadFrame(BinaryReader reader,int opcode)
        {
            if(reader.ReadInt32()!=opcode)throw new InvalidDataException();
            return Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
        }
        static void SendFrame(BinaryWriter writer,int opcode,object message)
        {
            var bytes=Encoding.UTF8.GetBytes(Json.Write(message));
            writer.Write(opcode);writer.Write(bytes.Length);writer.Write(bytes);writer.Flush();
        }
        static async Task CheckPresence(string version)
        {
            string prefix="luna-check-"+Guid.NewGuid().ToString("N");
            using(var server=new NamedPipeServerStream(prefix+"0",PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous))
            using(var client=new Presence()) {
                var mock=Task.Run(()=>{
                    server.WaitForConnection();
                    var reader=new BinaryReader(server);
                    var writer=new BinaryWriter(server);
                    string handshake=ReadFrame(reader,0);
                    SendFrame(writer,1,new {evt="READY"});
                    string activity=ReadFrame(reader,1);
                    SendFrame(writer,1,new {cmd="SET_ACTIVITY"});
                    SendFrame(writer,2,new {code=1000});
                    return new[]{handshake,activity};
                });
                var session=client.Start(Integrations.ApplicationId,version,prefix);
                var both=Task.WhenAll(session,mock);
                if(await Task.WhenAny(both,Task.Delay(9000))!=both)throw new TimeoutException("Discord mock");
                await both;
                var frames=await mock;
                Expect(frames[0].Contains("1587757731673284670") && frames[1].Contains("SET_ACTIVITY") &&
                    frames[1].Contains("large_image") && frames[1].Contains("cdn.discordapp.com/app-icons/1587757731673284670/") &&
                    (version==null?frames[1].Contains("В лаунчере") && !frames[1].Contains("Minecraft"):frames[1].Contains(version)),
                    "Discord mock handshake and activity "+(version??"idle"));
            }
        }
        static async Task Run(string root,bool network)
        {
            var lib=new Library(root);
            Expect(lib.State.profiles.Count==3 && lib.Current.loader=="Fabric","fresh library");
            var first=lib.Current;
            string[] targets={"fabric:1.21.1","1.21.1","forge:1.21.1","neoforge:1.21.1","quilt:1.21.1"};
            int i=0;
            foreach(string loader in Library.Loaders) {
                lib.Put(null,"Test "+loader,loader,"1.21.1","snow");
                string cmd=Engine.Arguments(lib,"Example","",null);
                Expect(cmd.Contains(targets[i++]) && cmd.Contains(" --auth ") && cmd.Contains("--mc-dir ") && cmd.Contains("-Xmx4G"),"authenticated launch arguments "+loader);
            }
            Reject(()=>Engine.Arguments(lib,"",null,null),"no launch without an account");
            Reject(()=>lib.Put(null,"Test Fabric","Fabric","1.21.1","lava"),"duplicate profile");
            Reject(()=>lib.Put(null,"unsafe","Fabric","1.21.1 --extra","lava"),"invalid version");
            Reject(()=>Library.CheckServer("--flag:1234"),"invalid host");
            Reject(()=>Library.CheckServer("example.org:65536"),"invalid port");
            lib.AddServer("Test","example.org:25566");
            Expect(Engine.Arguments(lib,"Example","example.org:25566",null).EndsWith("--join-server-port 25566"),"server port passed");
            lib.State.current=first.id;lib.State.memory=6;lib.State.still=true;lib.Save();
            lib=new Library(root);
            Expect(lib.Current.id==first.id && lib.State.memory==6 && lib.State.still && lib.State.servers.Count==1,"round trip");
            string jar=Path.Combine(root,"fixture.jar");
            using(var archive=ZipFile.Open(jar,ZipArchiveMode.Create)) Entry(archive,"fabric.mod.json","{}");
            Expect(lib.ImportJars(new[]{jar})==1 && File.Exists(jar),"copy a local mod without changing the source");
            Reject(()=>lib.ImportJars(new[]{jar}),"no mod overwrites");
            string different=Path.Combine(root,"other.jar");
            using(var archive=ZipFile.Open(different,ZipArchiveMode.Create)) Entry(archive,"META-INF/mods.toml","name=sample");
            Reject(()=>lib.ImportJars(new[]{different}),"mismatched loader rejected");
            lib.Toggle("fixture.jar");
            Expect(lib.Mods(lib.Current).Single()=="fixture.jar.disabled","disable");
            lib.Toggle("fixture.jar.disabled");
            Expect(lib.Mods(lib.Current).Single()=="fixture.jar","enable");
            Reject(()=>lib.Toggle("../fixture.jar"),"no path traversal");
            Reject(()=>lib.Put(first.id,"Test","Vanilla","1.20.1","grass"),"guard modded game version");
            Expect(!lib.Mods(lib.State.profiles[1]).Any(),"profile isolation");
            var world=Directory.CreateDirectory(Path.Combine(lib.Dir(lib.Current,"saves"),"Test Мир 1"));
            File.WriteAllText(Path.Combine(world.FullName,"level.dat"),"fixture");
            Expect(Engine.Arguments(lib,"Example",null,"Test Мир 1").Contains("--join-world=\"Test Мир 1\""),"quick play with Unicode world name");
            lib.RememberGame("example.org:25566",null,DateTime.UtcNow);
            Expect(new Library(root).State.resume[first.id]=="server:example.org:25566","server resume persists");
            lib.RememberGame(null,null,DateTime.UtcNow.AddSeconds(-20));
            Expect(lib.State.resume[first.id]=="world:Test Мир 1" && lib.State.resume.Count==1,"recent world overrides server in this profile");
            var current=new Version("2.2.0.0");
            Expect(Releases.Newer(new Releases.ReleaseInfo{tag_name="v2.10.0"},current)=="2.10.0","numeric update ordering");
            Expect(Releases.Newer(new Releases.ReleaseInfo{tag_name="v2.2.0"},current)==null && Releases.Newer(new Releases.ReleaseInfo{tag_name="v2.1.1"},current)==null,"no downgrade notification");
            Reject(()=>Releases.Newer(new Releases.ReleaseInfo{tag_name="v2.3.0",prerelease=true},current),"ignore previews");
            Reject(()=>Releases.Newer(new Releases.ReleaseInfo{tag_name="v3.0.0/extra"},current),"invalid release tag");
            Expect(Releases.Page("previous").EndsWith("/tag/v2.1.1") && Releases.Page("other").EndsWith("/latest"),"fixed release links");
            string pictures=lib.Dir(lib.Current,"screenshots");
            Directory.CreateDirectory(pictures);
            using(var bmp=new Bitmap(4,4)) bmp.Save(Path.Combine(pictures,"shot.png"),System.Drawing.Imaging.ImageFormat.Png);
            Expect(lib.Shots(lib.Current).Count()==1 && lib.Picture("shot.png",false).StartsWith("data:image/jpeg;base64,"),"screenshot preview");
            Reject(()=>new Pack(MakePack(root,"bad","overrides/../../wrong.txt")),"unsafe ZIP");
            Reject(()=>Pack.Relative("mods/C:/bad.jar"),"absolute path");
            Reject(()=>Pack.Relative("mods/NUL.jar"),"reserved filename");
            Reject(()=>Pack.Relative("overrides/setup.exe"),"executable override");
            string packPath=MakePack(root,"good","overrides/config/mod.toml");
            var pack=new Pack(packPath);
            var previous=lib.Current.id;
            try {
                await pack.Install(lib,"Cancel",false,s=>{},new CancellationToken(true));
                throw new Exception("Uncancelled");
            } catch(OperationCanceledException) {
                Expect(lib.Current.id==previous && !Directory.Exists(lib.Dir(pack.Target)) && !Directory.GetDirectories(Path.Combine(lib.Root,"instances"),"*.partial-*").Any(),"cancel cleans the staging directory");
            }
            await pack.Install(lib,"Pack",false,s=>{},CancellationToken.None);
            string instance=lib.Dir(lib.Current);
            Expect(File.ReadAllText(Path.Combine(instance,"options.txt"))=="client" && !lib.Mods(lib.Current).Any(),"client overrides; server files skipped");
            Expect(Engine.Arguments(lib,"Example",null,null).Contains("fabric:1.21.1:0.16.14"),"pack loader pin");
            lib.Detach(lib.Current.id);
            Expect(Directory.Exists(instance),"detach keeps files");
            Reject(()=>Catalog.CheckSource("https://example.org/data/test",new string('a',128),100),"CDN allowlist");
            Reject(()=>Catalog.CheckSource("https://cdn.modrinth.com/data/test","wrong",10),"hash required");
            var broken=new Library(Path.Combine(root,"recovery"));
            var old=broken.Current.id;
            broken.Put(null,"Backup","Forge","1.20.1","grass");
            File.WriteAllText(broken.Manifest,"{");
            broken=new Library(broken.Home);
            Expect(broken.Current.id==old && broken.Notice!=null,"recover corrupt library from backup");
            var switched=new Library(root,Path.Combine(root,"Other","Luna Games"));
            switched.SetLocation();
            Expect(new Library(root).Current.id==switched.Current.id && File.Exists(lib.Manifest),"switch data location; original library remains");
            var sandbox=new Library(Path.Combine(root,"v2"));
            var original=sandbox.Current;
            string fixtureWorld=Directory.CreateDirectory(Path.Combine(sandbox.Dir(original,"saves"),"Fixture")).FullName;
            File.WriteAllText(Path.Combine(fixtureWorld,"level.dat"),"before");
            sandbox.ImportJars(new[]{jar});
            string backup=Tools.Backup(sandbox,false);
            Expect(Tools.Backup(sandbox,true).StartsWith("worlds-"),"automatic world archive");
            File.WriteAllText(Path.Combine(fixtureWorld,"level.dat"),"after");
            Tools.Restore(sandbox,backup,"Restored");
            Expect(sandbox.Current.id!=original.id && File.ReadAllText(Path.Combine(sandbox.Dir(sandbox.Current,"saves"),"Fixture","level.dat"))=="before" && File.ReadAllText(Path.Combine(fixtureWorld,"level.dat"))=="after","restore to isolated profile");
            string corrupt=Path.Combine(sandbox.Dir(sandbox.Current,"mods"),"fixture.jar");
            File.WriteAllText(corrupt,"invalid");
            Expect(Tools.Diagnose(sandbox).Any(msg=>msg.Contains("fixture.jar")),"damaged mod diagnostic");
            using(var zip=ZipFile.Open(Path.Combine(sandbox.Dir(sandbox.Current,"mods"),"wrong.jar"),ZipArchiveMode.Create))
                Entry(zip,"fabric.mod.json","{\"id\":\"fixture\",\"depends\":{\"minecraft\":\"1.7.10\"}}");
            Expect(Tools.Diagnose(sandbox).Any(msg=>msg.Contains("1.7.10") && msg.Contains("wrong.jar")),"doctor detects exact version requirement");
            var settings=new Request{effect="rain",theme="sakura"};
            Tools.ValidateSettings(settings);
            Tools.Apply(sandbox.Current,settings);
            sandbox.Save();
            Expect(sandbox.Current.effect=="rain" && original.effect=="auto","weather belongs to one instance");
            Reject(()=>Tools.ValidateSettings(new Request{effect="unknown"}),"invalid effect");
            int copies=Directory.GetFiles(Path.Combine(sandbox.Root,"backups"),"*.zip",SearchOption.AllDirectories).Length;
            await Journal.TrackPlay(sandbox,()=>{sandbox.Current.seconds+=60;return Task.FromResult(true);});
            var session=Journal.Read(sandbox).First();
            Expect(session.seconds==60 && session.copy==null && Directory.GetFiles(Path.Combine(sandbox.Root,"backups"),"*.zip",SearchOption.AllDirectories).Length==copies,"session statistics without automatic full archives");
            try{await Journal.TrackPlay(sandbox,()=>{sandbox.Current.seconds+=10;throw new Rule("fixture crash");});}catch(Rule){}
            Expect(Journal.Read(sandbox).First().label=="crash","interrupted game recorded separately");
            Journal.Clear(sandbox);
            Expect(Journal.Read(sandbox).Count==0 && sandbox.Current.seconds==0,"reset session statistics");
            Expect(Versions.Valid("a1.2.6") && Versions.Valid("1.14 Pre-Release 3") && !Versions.Valid("../a"),"legacy and invalid versions");
            string idle=Json.Write(Presence.Activity(null)),playing=Json.Write(Presence.Activity("1.21.1"));
            Expect(idle.Contains("В лаунчере") && !idle.Contains("Minecraft") && idle.Contains("Luna Launcher") && idle.Contains("cdn.discordapp.com/app-icons/1587757731673284670/"),"Discord idle activity without game version");
            Expect(playing.Contains("1.21.1") && playing.Contains("Luna Launcher"),"Discord activity during gameplay");
            var preferences=Integrations.Load(root);
            Expect(preferences.discordId=="1587757731673284670" && !preferences.discordDisabled,"built-in Luna Discord ID");
            Json.Save(Path.Combine(root,"integrations.json"),new {discordId="",autoUpdate=false});
            preferences=Integrations.Load(root);
            Expect(preferences.discordId==Integrations.ApplicationId && !preferences.discordDisabled && !preferences.autoUpdate,"upgrade from unconfigured Discord");
            preferences.Store(root,preferences.discordId,false,true);
            preferences=Integrations.Load(root);
            Expect(preferences.discordDisabled,"turn off activity");
            preferences.Store(root,preferences.discordId,false,false);
            Expect(!Integrations.Load(root).discordDisabled && preferences.discordId==Integrations.ApplicationId,"re-enable without typing ID");
            Reject(()=>preferences.Store(root,"not a valid id",false),"invalid Discord application ID rejected");
            preferences.Store(root,"123456789012345678",false);
            preferences.Store(root,"",false);
            Expect(Integrations.Load(root).discordDisabled,"Discord opt-out persists");
            await CheckPresence(null);
            await CheckPresence("1.21.1");
            if(!network) return;
            Expect(await Releases.Latest()!=null,"public GitHub release endpoint");
            var avatar=Json.Write(await Catalog.Avatar("Steve",null));
            Expect(avatar.Contains("data:image/png;base64,") && avatar.Contains("cape"),"live public profile textures without session access");
            var versions=await Catalog.Versions();
            Expect(versions.Contains("1.21.1") && versions.Length>50,"live Mojang version manifest");
            var hits=await Catalog.Search(lib.Current,"sodium",0);
            Expect(hits.hits.Any(h=>h.project_id=="AANobbMI"),"live Modrinth search");
            foreach(string kind in Catalog.Types.Where(x=>x!="mod")) {
                var results=await Catalog.Search(lib.Current,"",0,kind);
                Expect(results.hits.Length>0,"live "+kind+" results");
                var content=await Catalog.Content(lib.Current,results.hits.First().project_id,kind);
                Expect(content.bytes>0 && content.kind==kind,"live "+kind+" metadata");
            }
            var iris=await Catalog.Resolve(lib,"YL57xq9U");
            Expect(iris.Count>=2 && iris.Any(x=>x.project=="AANobbMI"),"live Iris dependencies include Sodium");
            var sodium=await Catalog.Resolve(lib,"AANobbMI");
            Expect(sodium.Count>0 && sodium[0].digest.Length==128,"live Modrinth file metadata");
            var file=sodium[0];
            string good=file.digest;file.digest=new string('0',128);
            try {
                await Catalog.Install(lib,sodium,CancellationToken.None,s=>{});
                throw new Exception("corrupted hash accepted");
            } catch(Rule e) {
                Expect(e.Message.Contains("SHA-512") && lib.Mods(lib.Current).Count()==1,"bad hash leaves previous mods untouched");
            }
            file.digest=good;
            await Catalog.Install(lib,sodium,CancellationToken.None,s=>{});
            Expect(lib.Mods(lib.Current).Contains(file.filename) && lib.Current.installed.Any(m=>m.project==file.project),"verified download; no execution");
            var reload=new Library(lib.Home,lib.Root);
            Expect(reload.Current.installed[0].project==file.project,"mod metadata round trip");
            lib.Toggle(file.filename);
            Expect(lib.Mods(lib.Current).Contains(file.filename+".disabled"),"disable downloaded mod");
            var livePath=Path.Combine(root,"test-client.mrpack");
            using(var zip=ZipFile.Open(livePath,ZipArchiveMode.Create)) {
                Entry(zip,"modrinth.index.json",Json.Write(new {
                    formatVersion=1,game="minecraft",name="Live",versionId="1.0",
                    dependencies=new Dictionary<string,string> { {"minecraft","1.21.1"},{"fabric-loader","0.16.14"} },
                    files=new[]{new {path="mods/"+file.filename,downloads=new[]{file.url},hashes=new {sha512=file.digest},fileSize=file.bytes}}
                }));
            }
            var live=new Pack(livePath);
            await live.Install(lib,"Network fixture",false,s=>{},CancellationToken.None);
            Expect(lib.Mods(lib.Current).Single()==file.filename && lib.Current.installed.Single().project==file.project,"mrpack installation using the live CDN and a synthetic index");
            string exported=Path.Combine(root,"share.mrpack");
            Tools.Export(lib,exported,"0.16.14");
            using(var zip=ZipFile.OpenRead(exported)) Expect(zip.Entries.Count==1,"export excludes user files and binaries");
            var shared=new Pack(exported);
            Expect(shared.ModNames().Single()==file.filename && shared.Changed(lib).Length==0,"share recognizes identical files");
            File.AppendAllText(Path.Combine(lib.Dir(lib.Current,"mods"),file.filename),"fixture");
            Expect(shared.Changed(lib).Single()=="≠ "+file.filename,"share detects changed content with same name");
            await new Pack(exported).Install(lib,"Round trip",false,s=>{},CancellationToken.None);
            Expect(lib.Mods(lib.Current).Single()==file.filename,"export and reinstall");
            string manifest=Json.Write(await Versions.List(lib));
            Expect(manifest.Contains("old_alpha") && manifest.Contains("snapshot") && manifest.Contains("1.21.1"),"version manifest");
            foreach(string loader in Library.Loaders.Where(x=>x!="Vanilla"))
                Expect((await Versions.Builds("1.21.1",loader)).Length>0,"live loader metadata "+loader);
        }
    }
}
