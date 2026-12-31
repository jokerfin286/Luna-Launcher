using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Luna
{
    // Compiled exclusively with -Inspect. It cannot run commands in the release build.
    internal sealed partial class Window
    {
        async Task<string> Eval(string js) {return await web.CoreWebView2.ExecuteScriptAsync(js);}
        async Task WaitFor(string js,int tries=40)
        {
            for(int i=0;i<tries;i++) {
                if((await Eval("Boolean("+js+")"))=="true") return;
                await Task.Delay(150);
            }
            throw new Exception("Timeout at "+js);
        }
        async Task CapturePage(string name)
        {
            await Task.Delay(580);
            using(var output=File.Create(Path.Combine(Program.Home,name+".png")))
                await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,output);
        }
        async void Inspect(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            long previous=0,longest=0;
            var pulse=new Timer {Interval=100};
            pulse.Tick+=(sender2,e2)=>{long now=watch.ElapsedMilliseconds;longest=Math.Max(longest,now-previous);previous=now;};
            pulse.Start();
            Exception error=null;
            try {
                await WaitFor("document.querySelector('.play')");
                await Eval("window.uiErrors=[];addEventListener('error',e=>uiErrors.push(e.message));addEventListener('unhandledrejection',()=>uiErrors.push('rejection'))");
                await CapturePage("home");
                await Eval("quickSearch();document.querySelector('#quickInput').value='1.21';document.querySelector('#quickInput').oninput()");
                await WaitFor("document.querySelector('#quickResults button')");
                await CapturePage("quick");
                await Eval("modal.close();instanceMenu(document.querySelector('.profile'),110,140);document.querySelector('#instanceMenu [data-action=star]').click()");
                await WaitFor("profile.favorite && !locked && document.querySelector('[data-action=undo]')");
                await Eval("document.querySelector('[data-action=undo]').click()");
                await WaitFor("!profile.favorite && !locked");
                await Eval("document.querySelector('[data-action=dismiss]').click()");
                await Eval("document.querySelector('[data-action=max]').click()");
                await Task.Delay(500);
                if(WindowState!=FormWindowState.Maximized)throw new Exception("Maximize failed");
                await Eval("document.querySelector('[data-action=max]').click()");
                await Task.Delay(500);
                if(WindowState!=FormWindowState.Normal)throw new Exception("Restore failed");
                WindowState=FormWindowState.Minimized;
                await Task.Delay(300); WindowState=FormWindowState.Normal;
                await WaitFor("!!document.querySelector('.play')");
                await Eval("navigate('library')");
                await CapturePage("library");
                for(int pass=0;pass<8;pass++){
                    await Eval("navigate('wardrobe');navigate('home');navigate('library')");
                    await WaitFor("!!document.querySelector('.coverButton')");
                }
                await Eval("navigate('versions')");
                await WaitFor("document.querySelector('.versionRow')",175);
                await CapturePage("versions");
                await Eval("document.querySelector('[data-action=filterVersion][data-value=snapshot]').click()");
                await WaitFor("document.querySelector('.versionRow')");
                await Eval("document.querySelector('[data-action=favoriteVersion]').click()");
                await WaitFor("config.favorites.length===1 && !locked");
                await Eval("document.querySelector('[data-action=useVersion]').click()");
                await WaitFor("document.querySelector('#version').value===config.favorites[0]");
                await Eval("modal.close();navigate('home');document.querySelectorAll('.choose')[1].click()");
                await WaitFor("profile.theme==='winter'&&!locked");
                await Task.Delay(750);
                await CapturePage("winter");
                await Eval("document.querySelector('[data-action=theme]').click()");
                await CapturePage("themes");
                await Eval("document.querySelector('input[value=sakura]').click();document.querySelector('input[value=rain]').click();document.querySelector('[data-action=applyTheme]').click()");
                await WaitFor("profile.theme==='sakura'&&profile.effect==='rain'&&!locked");
                await Task.Delay(700);await CapturePage("sakura");
                await Eval("navigate('wardrobe')");await WaitFor("document.querySelector('#annual')");await CapturePage("profile");
                await Eval("document.querySelector('[data-action=wardrobeTab][data-value=skin]').click()");
                await CapturePage("wardrobe");
                await Eval("document.querySelector('[data-action=wardrobeTab][data-value=cape]').click()");
                await CapturePage("capes");
                await Eval("navigate('vault');document.querySelector('[data-action=backup]').click()");
                await WaitFor("data.history.length>0 && !locked");
                await CapturePage("vault");
                await Eval("document.querySelector('.choose').click()");
                await WaitFor("profile.theme==='dusk'&&profile.effect==='auto'&&!locked");
                if(Environment.GetEnvironmentVariable("LUNA_SHORT")=="1") {Close();return;}
                await Eval("document.querySelector('[data-action=create]').click()");
                await WaitFor("document.querySelector('#version')");
                await CapturePage("create");
                await Eval("document.querySelector('#changeVersion').click()");
                await WaitFor("document.querySelector('[data-version]')");
                await CapturePage("picker");
                await Eval("document.querySelector('[data-version=\"1.21.1\"]').click()");
                await Eval("document.querySelector('#name').value='Очень длинная сборка для игры с друзьями';document.querySelector('[data-action=saveProfile]').click()");
                await WaitFor("document.querySelectorAll('.profile').length===4");
                Size=MinimumSize;
                await CapturePage("small");
                await Eval("document.querySelector('[data-action=play]').click()");
                await WaitFor("document.querySelector('[data-action=login]')");
                await CapturePage("login");
                await Eval("document.querySelector('[data-action=dismissModal]').click();document.querySelector('.choose').click()");
                await WaitFor("document.querySelector('.choose').getAttribute('aria-pressed')==='true'");
                await Eval("document.querySelector('[data-action=settings]').click()");
                await WaitFor("document.querySelector('#discordEnabled').checked");
                await Eval("document.querySelector('#discordEnabled').closest('details').open=true;document.querySelector('#discordEnabled').click()");
                await CapturePage("settings");
                await WaitFor("document.querySelector('[data-action=saveSettings]').getBoundingClientRect().bottom<=innerHeight");
                await Eval("document.querySelector('#clickVolume').value='14';document.querySelector('#memory').value='5';document.querySelector('[data-action=saveSettings]').click()");
                await WaitFor("!document.querySelector('dialog').open && config.memory===5 && clickVolume()===14 && integrations.discordDisabled");
                await Eval("document.querySelectorAll('.shortcut')[0].click()");
                await CapturePage("mods");
                await Eval("document.querySelector('[data-value=catalog]').click()");
                await WaitFor("document.querySelector('.catalogCard') || document.querySelector('#results .empty')",180);
                await CapturePage("catalog");
                if(Environment.GetEnvironmentVariable("LUNA_NETWORK_TEST")=="1") {
                    await Eval("document.querySelector('#query').value='Sodium';document.querySelector('#searchbar').requestSubmit()");
                    await WaitFor("document.querySelector('[data-action=resolve][data-value=AANobbMI]')",180);
                    await Eval("document.querySelector('[data-action=resolve][data-value=AANobbMI]').click()");
                    await WaitFor("document.querySelector('[data-action=install]')",200);
                    await CapturePage("confirm");
                    await Eval("document.querySelector('[data-action=install]').click();document.querySelector('nav [data-value=library]').click();window.installNavigated=browsing && !!document.querySelector('.bundle')");
                    await WaitFor("data.mods.length===1 && !locked && window.installNavigated",200);
                    await Eval("document.querySelector('.coverButton').click()");
                    await WaitFor("page==='home' && !modal.open && !locked");
                    await CapturePage("selected");
                    await Eval("modal.close();navigate('mods')");
                    await WaitFor("document.querySelector('[data-action=toggle]')");
                    await Eval("document.querySelector('[data-action=toggle]').click()");
                    await WaitFor("data.mods.length===1 && !data.mods[0].enabled && !locked");
                    await CapturePage("installed");
                    await Eval("document.querySelector('[data-action=undo]').click()");
                    await WaitFor("data.mods.length===1 && data.mods[0].enabled && !locked");
                }
                await Eval("document.querySelector('[data-value=servers]').click();document.querySelector('[data-action=newServer]').click()");
                await CapturePage("server");
                await Eval("document.querySelector('#serverName').value='Test'; document.querySelector('#address').value='example.org:80808'; document.querySelector('[data-action=saveServer]').click()");
                await WaitFor("!document.querySelector('#formError').hidden");
                await Eval("document.querySelector('#address').value='play.example.org';document.querySelector('[data-action=saveServer]').click()");
                await WaitFor("document.querySelector('[data-action=join]') && !locked");
                await Eval("document.querySelector('[data-value=home]').click()");
                await CapturePage("small-home");
                await WaitFor("document.querySelectorAll('.shortcut').length===3 && document.querySelector('.shortcut:last-child').getBoundingClientRect().right<=innerWidth");
                await Eval("document.querySelectorAll('.shortcut')[1].click()");
                await WaitFor("document.querySelector('[data-value=saves]')");
                await Eval("document.querySelector('[data-value=home]').click();document.querySelectorAll('.shortcut')[2].click()");
                await WaitFor("document.querySelector('[data-value=screenshots]')");
                await CapturePage("gallery");
                await Eval("navigate('library')");await CapturePage("small-library");
                await Eval("navigate('versions')");await CapturePage("small-versions");
                await Eval("navigate('wardrobe')");await CapturePage("small-wardrobe");
                await Eval("navigate('vault');document.querySelector('[data-action=diagnose]').click()");
                await WaitFor("document.querySelector('dialog').open && !locked");
                await CapturePage("checks");
                await WaitFor("uiErrors.length===0");
                File.WriteAllText(Path.Combine(Program.Home,"verified.txt"),"WebView2 scenarios completed. Elapsed ms "+watch.ElapsedMilliseconds+", max timer interval ms "+longest);
            } catch(Exception ex) {error=ex;}
            if(error!=null) {
                File.WriteAllText(Path.Combine(Program.Home,"error.txt"),error.ToString()+"\n"+await Eval("document.body.innerText.slice(0,350)"));
                await CapturePage("error");
            }
            pulse.Dispose();Close();
        }
    }
}

