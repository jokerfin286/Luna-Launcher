using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Luna
{
    internal sealed class Entry
    {
        public string id, date, label, version;
        // Preserve fields in existing 2.1.0 records.
        public string detail {get;set;}
        public string copy {get;set;}
        public long seconds;
    }
    internal static class Journal
    {
        static string PathFor(Library l) { return Path.Combine(l.Root,"luna-history.json"); }
        public static List<Entry> Read(Library l)
        {
            string path=PathFor(l);
            if(!File.Exists(path))return new List<Entry>();
            var list=Json.Read<List<Entry>>(File.ReadAllText(path));
            if(list==null || list.Any(e=>e==null))throw new Rule("Проверьте luna-history.json и его резервную копию.");
            return list;
        }
        public static void Clear(Library l)
        {
            var list=Read(l);
            list.RemoveAll(e=>e.label=="play" || e.label=="crash");
            Json.Atomic(PathFor(l),System.Text.Encoding.UTF8.GetBytes(Json.Write(list)),false);
            foreach(var p in l.State.profiles){p.seconds=0;p.last=null;}
            l.Save();
        }
        public static async Task TrackPlay(Library l,Func<Task> play)
        {
            var p=l.Current;
            long time=p.seconds;
            bool success=false;
            try {
                await play().ConfigureAwait(false);
                success=true;
            } finally {
                if(success || p.seconds>time)
                    Record(l,new Entry{id=p.id,date=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                        label=success?"play":"crash",version=p.version,seconds=p.seconds-time});
            }
        }
        static void Record(Library l,Entry item)
        {
            try {
                var list=Read(l);
                list.Insert(0,item);
                Json.Save(PathFor(l),list.Take(3000).ToArray());
            } catch(Exception){l.Notice="Не удалось записать статистику игры.";}
        }
    }
}
