// Single-user Windows installer and launcher. No service, scheduled task or Git checkout.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.Reflection;

[assembly: AssemblyTitle("KICKBACK")]
[assembly: AssemblyDescription("Redline Refinery - Windows launcher")]
[assembly: AssemblyVersion("1.0.0.0")]

internal static class Launcher
{
    const string Pin = "https://raw.githubusercontent.com/Chillysoop/kickback/main/windows.sha256";
    const string Releases = "https://github.com/Chillysoop/kickback/releases/download/windows-";
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Kickback");
    static readonly string Self = Path.Combine(Root,"KickbackLauncher.exe");
    static readonly string Active = Path.Combine(Root,"current.txt");
    static readonly string Builds = Path.Combine(Root,"versions");
    static readonly Regex Sha = new Regex(@"\A[0-9a-f]{64}\z");
    static Form window;
    static Label label;
    static bool quiet;

    static void Status(string text)
    {
        if(quiet) return;
        if(window==null)
        {
            window = new Form {
                Text="KICKBACK", ClientSize=new Size(380,108), StartPosition=FormStartPosition.CenterScreen,
                FormBorderStyle=FormBorderStyle.FixedDialog, ControlBox=false, BackColor=Color.FromArgb(22,32,39),
                Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)
            };
            window.Controls.Add(new Label { Left=19,Top=16,Width=350,Height=34,Text="KICKBACK",
                ForeColor=Color.Orange,Font=new Font("Segoe UI",17,FontStyle.Bold) });
            label=new Label { Left=20,Top=61,Width=342,Height=39,ForeColor=Color.White,Font=new Font("Segoe UI",10) };
            window.Controls.Add(label);
            window.Show();
        }
        label.Text=text;
        window.Refresh();
        Application.DoEvents();
    }
    static void Log(string message)
    {
        try { File.AppendAllText(Path.Combine(Root,"launcher.log"),DateTime.UtcNow.ToString("u")+" "+message+Environment.NewLine); }
        catch(IOException) { }
        catch(UnauthorizedAccessException) { }
    }
    static string Hash(string file)
    {
        using(var sha=SHA256.Create())
        using(var input=File.OpenRead(file))
            return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();
    }
    static string Game(string dir) { return Path.Combine(dir,"KICKBACK","KICKBACK.exe"); }
    static bool Complete(string dir)
    {
        var root = Path.Combine(dir,"KICKBACK");
        return File.Exists(Game(dir)) && File.Exists(Path.Combine(root,"UnityPlayer.dll"))
            && File.Exists(Path.Combine(root,"KICKBACK_Data","Managed","Assembly-CSharp.dll"))
            && File.Exists(Path.Combine(root,"KICKBACK_Data","resources.assets"))
            && File.Exists(Path.Combine(root,"MonoBleedingEdge","EmbedRuntime","mono-2.0-bdwgc.dll"));
    }
    static HttpWebResponse Download(string url,int timeout)
    {
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="KICKBACK-Windows/1";
        req.Timeout=timeout;
        req.ReadWriteTimeout=timeout;
        req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        var res=(HttpWebResponse)req.GetResponse();
        if(res.StatusCode!=HttpStatusCode.OK || res.ResponseUri.Scheme!="https")
        { res.Dispose(); throw new InvalidDataException("Unexpected server response."); }
        return res;
    }
    static string ReadPin()
    {
        using(var response=Download(Pin+"?check="+DateTime.UtcNow.Ticks,5500))
        using(var input=new StreamReader(response.GetResponseStream()))
        {
            var data=new char[128];
            var id=new string(data,0,input.ReadBlock(data,0,data.Length)).Trim().ToLowerInvariant();
            if(!Sha.IsMatch(id)) throw new InvalidDataException("Invalid build ID.");
            return id;
        }
    }
    static void Fetch(string id,string destination)
    {
        var stage=Path.Combine(Root,"staging-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        string zip=Path.Combine(stage,"game.zip");
        try
        {
            Status("Downloading the Windows build...");
            using(var response=Download(Releases+id.Substring(0,16)+"/KICKBACK-Windows.zip",30000))
            using(var s=response.GetResponseStream())
            using(var f=File.Create(zip))
            {
                var buf=new byte[131072]; int n;long last=0;
                while((n=s.Read(buf,0,buf.Length))>0)
                {
                    f.Write(buf,0,n);
                    if(f.Position-last>1048576) {
                        last=f.Position;
                        Status("Downloading   "+(last/1048576)+" MB"+(response.ContentLength>0?"  /  "+((response.ContentLength+1048575)/1048576)+" MB":""));
                    }
                }
            }
            Status("Verifying and unpacking...");
            if(Hash(zip)!=id) throw new InvalidDataException("The game download failed verification.");
            string unpack=Path.Combine(stage,"unpacked");
            using(var archive=ZipFile.OpenRead(zip))
            {
                string prefix=Path.GetFullPath(Path.Combine(unpack,"KICKBACK"))+Path.DirectorySeparatorChar;
                foreach(var entry in archive.Entries)
                {
                    string path=entry.FullName.Replace('/','\\');
                    if(path=="KICKBACK\\")continue;
                    if(path.Contains(":")||Path.IsPathRooted(path)||!Path.GetFullPath(Path.Combine(unpack,path)).StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Unexpected archive entry.");
                }
                archive.ExtractToDirectory(unpack);
            }
            if(!Complete(unpack)) throw new InvalidDataException("Missing Windows game files.");
            if(Directory.Exists(destination)) Directory.Move(destination,Path.Combine(Root,"incomplete-"+Guid.NewGuid().ToString("N")));
            Directory.Move(unpack,destination);
        }
        finally
        {
            try { Directory.Delete(stage,true); } catch(IOException) { } catch(UnauthorizedAccessException) { }
        }
    }
    static void CommitFile(string src,string dest)
    {
        if(File.Exists(dest)) File.Replace(src,dest,null);
        else File.Move(src,dest);
    }
    static void Install()
    {
        string here=Application.ExecutablePath;
        if(!String.Equals(here,Self,StringComparison.OrdinalIgnoreCase) && (!File.Exists(Self)||Hash(here)!=Hash(Self)))
        {
            string temp=Path.Combine(Root,Guid.NewGuid().ToString("N")+".exe");
            File.Copy(here,temp);
            CommitFile(temp,Self);
        }
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string file=Path.Combine(desktop,"KICKBACK.lnk");
        dynamic link=shell.CreateShortcut(file);
        if(File.Exists(file) && !String.Equals((string)link.TargetPath,Self,StringComparison.OrdinalIgnoreCase))
            link=shell.CreateShortcut(Path.Combine(desktop,"KICKBACK (auto-update).lnk"));
        link.TargetPath=Self;
        link.WorkingDirectory=Root;
        link.Arguments="";
        link.IconLocation=Self+",0";
        link.Description="Check main for the latest KICKBACK build and play";
        link.Save();
    }
    [STAThread]
    static int Main(string[] args)
    {
        bool install=!String.Equals(Application.ExecutablePath,Self,StringComparison.OrdinalIgnoreCase);
        quiet=Array.IndexOf(args,"--sync-only")>=0;
        bool offline=Array.IndexOf(args,"--offline")>=0;
        Application.EnableVisualStyles();
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        bool first;
        using(var single=new Mutex(true,@"Local\Chillysoop.Kickback.Update",out first))
        {
            if(!first) return 2;
            try
            {
                Directory.CreateDirectory(Builds);
                string current=File.Exists(Active)?File.ReadAllText(Active).Trim():"";
                string chosen=Sha.IsMatch(current)?Path.Combine(Builds,current):"";
                bool cached=chosen!=""&&Complete(chosen);
                Status(offline?"Opening the installed build...":"Checking main for a new build...");
                try
                {
                    if(!offline)
                    {
                        string id=ReadPin();
                        string target=Path.Combine(Builds,id);
                        if(!Complete(target)) Fetch(id,target);
                        if(id!=current)
                        {
                            File.WriteAllText(Active+".new",id,Encoding.ASCII);
                            CommitFile(Active+".new",Active);
                        }
                        chosen=target;
                        Log("Ready "+id);
                    }
                    else if(!cached) throw new InvalidOperationException("No installed game yet. Connect once to install.");
                    else Log("Offline "+current);
                }
                catch(Exception ex)
                {
                    if(!cached) throw;
                    Log("Keeping cached build. "+ex.Message);
                    Status("Update unavailable. Using the installed build.");
                    if(!quiet)Thread.Sleep(900);
                }
                if(install)Install();
                if(!quiet)
                    Process.Start(new ProcessStartInfo(Game(chosen)){WorkingDirectory=Path.GetDirectoryName(Game(chosen)), UseShellExecute=false});
                return 0;
            }
            catch(Exception ex)
            {
                Log(ex.Message);
                if(!quiet)MessageBox.Show("Could not start KICKBACK.\n\n"+ex.Message+"\n\nCheck your connection and try again.","KICKBACK",MessageBoxButtons.OK,MessageBoxIcon.Error);
                return 1;
            }
            finally { if(window!=null) window.Dispose(); }
        }
    }
}

