using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KBHub {
    static class Updates {
        internal const string AssetName="KBHub-Setup-x64.exe";
        const string Repo="ConspicuousDev/kbhub";
        const int Limit=32*1024*1024;
        static readonly Version Local=typeof(Updates).Assembly.GetName().Version;
        public static string VersionName {get{return Local.ToString(3);}}
        [DataContract] internal class Asset {
            [DataMember(Name="name")] public string Name;
            [DataMember(Name="digest")] public string Digest;
            [DataMember(Name="size")] public long Size;
        }
        [DataContract] internal class Release {
            [DataMember(Name="tag_name")] public string Tag;
            [DataMember(Name="prerelease")] public bool Preview;
            [DataMember(Name="draft")] public bool Draft;
            [DataMember(Name="assets")] public Asset[] Assets;
            public Asset Setup;
        }
        internal static Release Parse(Stream json) {
            var r=(Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(json);
            Version version;
            if(r==null || r.Draft || r.Preview) return null;
            string tag=r.Tag??"";
            string number=tag.StartsWith("v",StringComparison.Ordinal)?tag.Substring(1):tag;
            if(!Version.TryParse(number,out version) || version.Build<0 || version.Revision>=0 ||
               version.ToString()!=number) throw new InvalidDataException("Expected a stable release tag such as v0.6.1.");
            if(version<=new Version(VersionName)) return null;
            r.Setup=r.Assets==null?null:r.Assets.SingleOrDefault(a=>a.Name==AssetName);
            if(r.Setup==null || r.Setup.Size<=0 || r.Setup.Size>Limit)
                throw new InvalidDataException("The release has no compatible x64 installer.");
            string digest=r.Setup.Digest??"";
            if(digest.Length!=71 || !digest.StartsWith("sha256:",StringComparison.Ordinal) ||
                !digest.Substring(7).All(Uri.IsHexDigit))
                throw new InvalidDataException("GitHub has no SHA-256 digest for this installer.");
            return r;
        }
        static HttpWebResponse Open(string url,bool json) {
            for(int i=0;i<5;i++) {
                var uri=new Uri(url);
                if(uri.Scheme!="https" || !uri.IsDefaultPort ||
                   (uri.Host!="github.com" && uri.Host!="api.github.com" && uri.Host!="release-assets.githubusercontent.com" &&
                    uri.Host!="objects.githubusercontent.com"))
                    throw new InvalidDataException("Unexpected release download location.");
                var req=(HttpWebRequest)WebRequest.Create(uri);
                req.UserAgent="KBHub/"+VersionName;
                req.Accept=json?"application/vnd.github+json":"application/octet-stream";
                req.AllowAutoRedirect=false;
                req.Timeout=20000; req.ReadWriteTimeout=30000;
                var response=(HttpWebResponse)req.GetResponse();
                if(response.StatusCode==HttpStatusCode.OK) return response;
                using(response) {
                    string next=response.Headers["Location"];
                    if(String.IsNullOrEmpty(next)) throw new InvalidDataException("GitHub returned an unexpected response.");
                    url=new Uri(uri,next).AbsoluteUri;
                }
            }
            throw new InvalidDataException("Too many redirects.");
        }
        public static Release Latest() {
            ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            using(var response=Open("https://api.github.com/repos/"+Repo+"/releases/latest",true))
            using(var stream=response.GetResponseStream()) return Parse(stream);
        }
        internal static void CopyVerified(Stream input,Stream output,Asset asset) {
            byte[] buffer=new byte[32768];
            int bytes;
            using(var sha=SHA256.Create()) {
                while((bytes=input.Read(buffer,0,buffer.Length))!=0) {
                    if(output.Length+bytes>asset.Size) throw new InvalidDataException("Installer size mismatch.");
                    output.Write(buffer,0,bytes);
                    sha.TransformBlock(buffer,0,bytes,buffer,0);
                }
                sha.TransformFinalBlock(buffer,0,0);
                string hash="sha256:"+BitConverter.ToString(sha.Hash).Replace("-","");
                if(output.Length!=asset.Size || !hash.Equals(asset.Digest,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Installer verification failed. No update was run.");
            }
        }
        public static string Download(Release r) {
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KBHub","Updates",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string file=Path.Combine(dir,AssetName);
            try {
                using(var response=Open("https://github.com/"+Repo+"/releases/download/"+r.Tag+"/"+AssetName,false))
                using(var stream=response.GetResponseStream())
                using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    CopyVerified(stream,output,r.Setup);
                return file;
            } catch { if(File.Exists(file)) File.Delete(file); throw; }
        }
    }

    sealed partial class MainWindow {
        bool updating;
        async void CheckUpdates() {
            if(updating) return;
            updating=true;options.Enabled=false;
            try {
                var release=await Task.Run(Updates.Latest);
                if(IsDisposed || quitting) return;
                ShowEditor();
                if(release==null) {
                    MessageBox.Show(this,"KBHub "+Updates.VersionName+" is up to date.","Updates");return;
                }
                if(MessageBox.Show(this,"Download KBHub "+release.Tag+" from GitHub?","Update available",
                    MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK) return;
                var file=await Task.Run(()=>Updates.Download(release));
                if(IsDisposed || quitting) return;
                ShowEditor();
                if(MessageBox.Show(this,"Installer verified. Close KBHub and start setup? Your profiles will be kept.",
                    "KBHub "+release.Tag,MessageBoxButtons.OKCancel,MessageBoxIcon.Question)==DialogResult.OK) {
                    Process.Start(new ProcessStartInfo(file){UseShellExecute=true});
                    Quit();
                } else File.Delete(file);
            } catch(Exception ex) {
                if(IsDisposed || quitting) return;
                var web=ex as WebException;
                var response=web==null?null:web.Response as HttpWebResponse;
                string msg=response!=null && response.StatusCode==HttpStatusCode.NotFound
                    ?"No public release was found. The repository may still be private." : ex.Message;
                if(response!=null) response.Close();
                ShowEditor();
                MessageBox.Show(this,msg,"Could not update KBHub",MessageBoxButtons.OK,MessageBoxIcon.Information);
            } finally {
                updating=false;if(!IsDisposed) options.Enabled=true;
            }
        }
    }
}
