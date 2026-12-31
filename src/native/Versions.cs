using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Xml.Linq;

namespace Luna
{
    internal static class Versions
    {
        public class LoaderRow { public Loader loader {get;set;} }
        public class Loader { public string version {get;set;} public bool stable {get;set;} }
        public class Forge { public Dictionary<string,string> promos {get;set;} }
        public static bool Valid(string s)
        {
            if((s??"").Contains(" ")) return s=="3D Shareware v1.34" || Regex.IsMatch(s, @"^1\.14(?:\.[12])? Pre-Release \d+\z");
            return Regex.IsMatch(s??"", @"^[a-zA-Z0-9][a-zA-Z0-9_+ .-]{0,62}[a-zA-Z0-9_+-]\z") && !s.Contains("..");
        }
        public static async Task<object> List(Library lib)
        {
            string path=Path.Combine(lib.Home,"versions.json");
            GameList manifest; bool offline=false;
            try {
                manifest=await Catalog.Read<GameList>("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json");
                if(manifest.versions.Length<1) throw new InvalidDataException();
                Json.Save(path,manifest);
            } catch {
                if(!File.Exists(path)) throw;
                manifest=Json.Read<GameList>(File.ReadAllText(path)); offline=true;
            }
            string root=Path.Combine(lib.Shared,"versions");
            return new {offline,items=manifest.versions.Where(x=>Valid(x.id)).Select(x=>new {
                id=x.id,type=x.type,date=x.releaseTime.Substring(0,10),
                installed=File.Exists(Path.Combine(root,x.id,x.id+".jar"))
            }).ToArray()};
        }
        public static async Task<string[]> Builds(string version,string loader)
        {
            if(!Valid(version)) throw new Rule("Недопустимый номер версии.");
            if(loader=="Vanilla") return new string[0];
            if(loader=="Fabric" || loader=="Quilt") {
                string host=loader=="Fabric"?"https://meta.fabricmc.net/v2/":"https://meta.quiltmc.org/v3/";
                var rows=await Catalog.Read<LoaderRow[]>(host+"versions/loader/"+Uri.EscapeDataString(version));
                return rows.Select(v=>v.loader).OrderByDescending(l=>l.stable).Select(l=>l.version).Distinct().Take(80).ToArray();
            }
            if(loader=="Forge") {
                var forge=await Catalog.Read<Forge>("https://files.minecraftforge.net/net/minecraftforge/forge/promotions_slim.json");
                return new[]{"recommended","latest"}.Select(x=>version+"-"+x).Where(forge.promos.ContainsKey).Select(k=>forge.promos[k]).Distinct().ToArray();
            }
            if(loader=="NeoForge" && Regex.IsMatch(version,@"^(1|26)\.\d+(\.\d+)?$")) {
                var parts=version.Split('.');
                string prefix=parts[0]=="1"?parts[1]+"."+(parts.Length==3?parts[2]:"0")+".":version+".";
                using(var client=new HttpClient {Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=4000000}) {
                    var xml=await client.GetStringAsync("https://maven.neoforged.net/releases/net/neoforged/neoforge/maven-metadata.xml");
                    return XDocument.Parse(xml).Descendants("version").Select(x=>x.Value).Where(x=>x.StartsWith(prefix,StringComparison.Ordinal)).Reverse().Take(80).ToArray();
                }
            }
            return new string[0];
        }
    }
}
