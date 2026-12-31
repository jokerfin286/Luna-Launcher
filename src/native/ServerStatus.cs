using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Luna
{
    // One Java Edition status request for an address explicitly saved by the player.
    internal static class ServerStatus
    {
        public class Reply {public Population players {get;set;} public GameVersion version {get;set;}}
        public class Population {public int online {get;set;} public int max {get;set;}}
        static void WriteVar(Stream stream,int value)
        {
            do {
                int n=value&127;value>>=7;
                stream.WriteByte((byte)(value>0?n|128:n));
            } while(value!=0);
        }
        static int ReadVar(Stream stream)
        {
            int value=0;
            for(int i=0;i<5;i++){
                int next=stream.ReadByte();
                if(next<0)throw new EndOfStreamException();
                value|=(next&127)<<(i*7);
                if(next<128)return value;
            }
            throw new InvalidDataException();
        }
        public static async Task<object> Query(string address)
        {
            Library.CheckServer(address);
            string[] parts=address.Split(':');int port=parts.Length==2?int.Parse(parts[1]):25565;
            using(var client=new TcpClient())
            using(var limit=new CancellationTokenSource(5500))
            using(limit.Token.Register(client.Close)) {
                var clock=Stopwatch.StartNew();
                await client.ConnectAsync(parts[0],port);
                return await Task.Run<object>(()=>{
                    using(var stream=client.GetStream())
                    using(var packet=new MemoryStream()) {
                        stream.ReadTimeout=4500;stream.WriteTimeout=3000;
                        WriteVar(packet,0);WriteVar(packet,767);
                        var host=Encoding.UTF8.GetBytes(parts[0]);WriteVar(packet,host.Length);
                        packet.Write(host,0,host.Length);packet.WriteByte((byte)(port>>8));packet.WriteByte((byte)port);packet.WriteByte(1);
                        WriteVar(stream,(int)packet.Length);packet.WriteTo(stream);stream.Write(new byte[]{1,0},0,2);
                        int size=ReadVar(stream);
                        if(size<2 || size>1048576 || ReadVar(stream)!=0)throw new InvalidDataException();
                        int n=ReadVar(stream);if(n<2 || n>size)throw new InvalidDataException();
                        byte[] bytes=new byte[n]; int offset=0;
                        while(offset<n) {
                            int count=stream.Read(bytes,offset,n-offset);
                            if(count==0) throw new EndOfStreamException();
                            offset+=count;
                        }
                        var result=Json.Read<Reply>(Encoding.UTF8.GetString(bytes));
                        return new {ms=clock.ElapsedMilliseconds,players=result.players,version=result.version==null?"":result.version.name};
                    }
                });
            }
        }
    }
}
