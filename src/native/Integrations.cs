using System;
using System.IO;
using System.IO.Pipes;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Deployment.Application;

namespace Luna
{
    // Settings that authorize external services stay outside imported game libraries.
    public sealed class Integrations
    {
        public const string ApplicationId="1587757731673284670";
        public string discordId="";
        public bool autoUpdate=true;
        public bool discordDisabled;
        public static Integrations Load(string home)
        {
            string file=Path.Combine(home,"integrations.json");
            var settings=File.Exists(file)?Json.Read<Integrations>(File.ReadAllText(file)):new Integrations();
            if(!String.IsNullOrEmpty(settings.discordId))return settings;
            settings.discordId=ApplicationId;
            string config=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"discord-id.txt");
            if(File.Exists(config)) {
                string id=File.ReadAllText(config).Trim();
                if(Regex.IsMatch(id,@"^[0-9]{16,22}\z"))settings.discordId=id;
            }
            return settings;
        }
        public void Store(string home,string id,bool updates,bool disabled=false)
        {
            if(!String.IsNullOrEmpty(id) && !Regex.IsMatch(id,@"^\d{16,22}\z"))throw new Rule("Введите числовой Application ID Discord.");
            discordDisabled=disabled || String.IsNullOrEmpty(id);
            discordId=id??"";autoUpdate=updates;
            Json.Save(Path.Combine(home,"integrations.json"),this);
        }
        public static bool Deployed {get {return ApplicationDeployment.IsNetworkDeployed;}}
        public static async Task<string> Update()
        {
            if(!Deployed)return "Портативная версия. Канал ClickOnce не подключён.";
            return await Task.Run(()=>{
                var app=ApplicationDeployment.CurrentDeployment;
                if(!app.CheckForUpdate())return "Обновлений нет.";
                return app.Update()?"Обновление установлено. Перезапустите Luna.":"Новая версия пока недоступна.";
            });
        }
    }

    internal sealed class Presence : IDisposable
    {
        NamedPipeClientStream pipe;
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        static async Task Write(Stream stream,int opcode,object message,CancellationToken cancel)
        {
            var bytes=Encoding.UTF8.GetBytes(Json.Write(message));
            using(var output=new MemoryStream()) {
                var writer=new BinaryWriter(output);writer.Write(opcode);writer.Write(bytes.Length);writer.Write(bytes);writer.Flush();
                var packet=output.ToArray();await stream.WriteAsync(packet,0,packet.Length,cancel);
            }
        }
        static async Task<byte[]> Receive(Stream stream,int size,CancellationToken token)
        {
            if(size<1 || size>1048576)throw new InvalidDataException();
            byte[] data=new byte[size];int pos=0;
            while(pos<size) {
                int n=await stream.ReadAsync(data,pos,size-pos,token);
                if(n==0)throw new EndOfStreamException();pos+=n;
            }
            return data;
        }
        internal static object Activity(string version)
        {
            return new {details=version==null?"В лаунчере":"Minecraft Java · "+version,
                assets=new {large_image="https://cdn.discordapp.com/app-icons/1587757731673284670/33bdf2e322ed20d3f4d493d503efbcc4.png?size=1024",large_text="Luna Launcher"},timestamps=new {start=DateTimeOffset.UtcNow.ToUnixTimeSeconds()}};
        }
        public async Task Start(string id,string version,string prefix="discord-ipc-")
        {
            if(String.IsNullOrEmpty(id))return;
            var token=stop.Token;
            for(int i=0;i<10;i++) {
                token.ThrowIfCancellationRequested();
                pipe=new NamedPipeClientStream(".",prefix+i,PipeDirection.InOut,PipeOptions.Asynchronous,System.Security.Principal.TokenImpersonationLevel.Identification);
                try {await pipe.ConnectAsync(130,token);break;}
                catch(TimeoutException){pipe.Dispose();pipe=null;}
            }
            if(pipe==null)throw new IOException();
            stop.CancelAfter(6000);
            await Write(pipe,0,new {v=1,client_id=id},token);
            var header=await Receive(pipe,8,token);
            if(BitConverter.ToInt32(header,0)!=1)throw new InvalidDataException();
            string response=Encoding.UTF8.GetString(await Receive(pipe,BitConverter.ToInt32(header,4),token));
            if(!response.Contains("READY"))throw new InvalidDataException();
            var payload=new {cmd="SET_ACTIVITY",nonce=Guid.NewGuid().ToString("N"),args=new {
                pid=Process.GetCurrentProcess().Id,activity=Activity(version)
            }};
            await Write(pipe,1,payload,token);
            var receipt=await Receive(pipe,8,token);
            if(BitConverter.ToInt32(receipt,0)!=1 || Encoding.UTF8.GetString(await Receive(pipe,BitConverter.ToInt32(receipt,4),token)).Contains("\"ERROR\""))throw new IOException();
            stop.CancelAfter(Timeout.Infinite);
            while(!token.IsCancellationRequested) {
                var h=await Receive(pipe,8,token);
                int op=BitConverter.ToInt32(h,0);
                var body=await Receive(pipe,BitConverter.ToInt32(h,4),token);
                if(op==2)return;
                if(op==3)await Write(pipe,4,Json.Read<object>(Encoding.UTF8.GetString(body)),token);
            }
        }
        public void Dispose(){stop.Cancel();if(pipe!=null)pipe.Dispose();stop.Dispose();}
    }
}
