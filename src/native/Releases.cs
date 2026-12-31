using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Luna
{
    internal static class Releases
    {
        public class ReleaseInfo
        {
            public string tag_name {get;set;}
            public bool draft {get;set;}
            public bool prerelease {get;set;}
        }
        const string Repo="jokerfin286/Luna-Launcher";
        public static string Page(string id)
        {
            return "https://github.com/"+Repo+"/releases/"+(id=="previous"?"tag/v2.1.1":"latest");
        }
        public static string Newer(ReleaseInfo item,Version current)
        {
            if(item==null || item.draft || item.prerelease ||
               !Regex.IsMatch(item.tag_name??"",@"^v\d{1,5}\.\d{1,5}\.\d{1,5}\z"))
                throw new Rule("Не удалось определить версию выпуска.");
            var next=new Version(item.tag_name.Substring(1));
            return next>new Version(current.ToString(3))?next.ToString():null;
        }
        public static async Task<object> Latest()
        {
            var info=await Catalog.Read<ReleaseInfo>("https://api.github.com/repos/"+Repo+"/releases/latest");
            return new {newer=Newer(info,typeof(Releases).Assembly.GetName().Version)};
        }
    }
}
