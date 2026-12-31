using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

namespace Luna
{
    internal partial class Catalog
    {
        public class Player {public string id {get;set;} public Property[] properties {get;set;}}
        public class Property {public string name {get;set;} public string value {get;set;}}
        public class Appearance {public Textures textures {get;set;}}
        public class Textures {public Asset SKIN {get;set;} public Asset CAPE {get;set;}}
        public class Asset {public string url {get;set;} public Metadata metadata {get;set;}}
        public class Metadata {public string model {get;set;}}

        internal static async Task<string> Texture(Asset asset)
        {
            if(asset==null)return null;
            var match=Regex.Match(asset.url??"", @"^https?://textures\.minecraft\.net/texture/([a-f0-9]{32,64})\z");
            if(!match.Success)throw new InvalidDataException();
            using(var response=await Client.GetAsync("https://textures.minecraft.net/texture/"+match.Groups[1].Value)) {
                response.EnsureSuccessStatusCode();
                var png=await response.Content.ReadAsByteArrayAsync();
                if(png.Length<24 || png.Length>262144 || !png.Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) ||
                   !png.Skip(16).Take(7).SequenceEqual(new byte[]{0,0,0,64,0,0,0}) || (png[23]!=32 && png[23]!=64))
                    throw new InvalidDataException();
                return "data:image/png;base64,"+Convert.ToBase64String(png);
            }
        }
        public class Cloak {public string alias {get;set;} public string url {get;set;} public string state {get;set;}}
        public class Wardrobe {public string id {get;set;} public Cloak[] capes {get;set;}}
        public static async Task<object> OwnedCapes(Guid id,string token)
        {
            using(var req=new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get,"https://api.minecraftservices.com/minecraft/profile")) {
                req.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",token);
                using(var response=await Client.SendAsync(req)) {
                    response.EnsureSuccessStatusCode();
                    var profile=Json.Read<Wardrobe>(await response.Content.ReadAsStringAsync());
                    Guid key;
                    if(!Guid.TryParse(profile.id,out key)||key!=id||profile.capes==null)throw new InvalidDataException();
                    return profile.capes.Where(x=>Regex.IsMatch(x.url??"",@"^https?://textures\.minecraft\.net/texture/[a-f0-9]{32,64}\z"))
                        .Select(x=>new {name=x.alias,active=x.state=="ACTIVE",hash=x.url.Split('/').Last()}).ToArray();
                }
            }
        }
        public static async Task<object> Avatar(string name,string uuid)
        {
            if(!Regex.IsMatch(name??"", @"^[a-zA-Z0-9_]{1,16}\z"))throw new Rule("Войдите в Minecraft.");
            if(uuid==null)uuid=(await Read<Player>("https://api.minecraftservices.com/minecraft/profile/lookup/name/"+name)).id;
            Guid id;
            if(!Guid.TryParse(uuid,out id))throw new InvalidDataException();
            var player=await Read<Player>("https://sessionserver.mojang.com/session/minecraft/profile/"+id.ToString("N"));
            if(!String.Equals(player.id,id.ToString("N"),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            var property=player.properties.FirstOrDefault(x=>x.name=="textures");
            var textures=property==null?new Textures():Json.Read<Appearance>(Encoding.UTF8.GetString(Convert.FromBase64String(property.value))).textures??new Textures();
            var skin=await Texture(textures.SKIN);
            string cape=null;bool capeError=false;
            try {cape=await Texture(textures.CAPE);}catch(Exception){capeError=true;}
            return new {skin,cape,capeError,slim=textures.SKIN!=null && textures.SKIN.metadata!=null && textures.SKIN.metadata.model=="slim"};
        }
    }
}
