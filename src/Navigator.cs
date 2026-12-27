using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("PDFCraft Touch Navigator")]
[assembly: System.Reflection.AssemblyDescription("Independent folder navigation add-on for PDFCraft")]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.1.0.0")]

namespace PdfCraftTouchNavigator {
    public static class Native {
        [DllImport("shlwapi.dll", CharSet=CharSet.Unicode)] public static extern int StrCmpLogicalW(string a,string b);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h,out RECT r);
        [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h,ref POINT p);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
        [DllImport("user32.dll",SetLastError=true)] public static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint vk);
        [DllImport("user32.dll",SetLastError=true)] public static extern bool UnregisterHotKey(IntPtr h,int id);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [StructLayout(LayoutKind.Sequential)] public struct RECT{public int Left,Top,Right,Bottom;}
        [StructLayout(LayoutKind.Sequential)] public struct POINT{public int X,Y;}
        public static bool TabletMode() {
            int digitizer=GetSystemMetrics(94); // digitizer ready + touch input
            bool touch=(digitizer & 0x80)!=0 && (digitizer & 3)!=0;
            return touch && GetSystemMetrics(0x2003)==0; // convertible/slate mode
        }
    }

    // Receives only two ordinary Windows hotkey messages while the managed reader
    // is in the foreground. No keyboard hook, polling of key states, or key logging.
    sealed class HotkeyWindow : NativeWindow, IDisposable {
        bool registered; public event Action<int> Arrow;
        public HotkeyWindow(){CreateHandle(new CreateParams{Caption="PDFCraft Touch Navigator Hotkeys",Parent=new IntPtr(-3)});}
        public bool SetEnabled(bool value){if(value==registered)return true;if(!value){Native.UnregisterHotKey(Handle,1);Native.UnregisterHotKey(Handle,2);registered=false;return true;}
            bool a=Native.RegisterHotKey(Handle,1,0x4000,0x25);bool b=Native.RegisterHotKey(Handle,2,0x4000,0x27);if(!(a&&b)){if(a)Native.UnregisterHotKey(Handle,1);if(b)Native.UnregisterHotKey(Handle,2);return false;}registered=true;return true;}
        protected override void WndProc(ref Message m){if(m.Msg==0x312&&registered){int id=m.WParam.ToInt32();if((id==1||id==2)&&Arrow!=null)Arrow(id==1?-1:1);return;}base.WndProc(ref m);}
        public void Dispose(){SetEnabled(false);DestroyHandle();}
    }

    public static class FolderNavigation {
        public static string[] Files(string current) {
            if(string.IsNullOrWhiteSpace(current)) return new string[0];
            string dir=Path.GetDirectoryName(Path.GetFullPath(current));
            return Directory.EnumerateFiles(dir).Where(x=>String.Equals(Path.GetExtension(x),".pdf",StringComparison.OrdinalIgnoreCase))
                .OrderBy(x=>Path.GetFileName(x),Comparer<string>.Create((a,b)=>{int n=Native.StrCmpLogicalW(a,b);return n!=0?n:StringComparer.OrdinalIgnoreCase.Compare(a,b);})).ToArray();
        }
        public static int Index(string[] files,string current){return Array.FindIndex(files,x=>String.Equals(Path.GetFullPath(x),Path.GetFullPath(current),StringComparison.OrdinalIgnoreCase));}
        public static string Neighbor(string[] files,string current,int delta){if(String.IsNullOrEmpty(current))return null;int i=Index(files,current);int j=i+delta;return i>=0&&j>=0&&j<files.Length?files[j]:null;}
    }

    public sealed class CraftState {
        public string Path; public bool Blocked; public bool FocusedText; public double Scale=1; public double[] Viewport=null;
        public string[] Files=new string[0]; public DateTime At=DateTime.UtcNow;
        public string Previous{get{return FolderNavigation.Neighbor(Files,Path,-1);}} public string Next{get{return FolderNavigation.Neighbor(Files,Path,1);}}
        public bool Ready{get{return !Blocked&&!FocusedText&&!string.IsNullOrEmpty(Path)&&Files.Length>1;}}
    }

    public sealed class CraftClient : IDisposable {
        public readonly string Exe,Cli; public readonly int Port; public readonly Process App; private readonly string token;
        private readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=16*1024*1024,RecursionLimit=100};
        public CraftClient(string exe,string initial,bool hidden=false) {
            Exe=exe;Cli=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(exe),"pdfcraft-cli.exe");
            if(!File.Exists(Exe)||!File.Exists(Cli))throw new FileNotFoundException("Nie znaleziono PDFCraft i PDFCraft CLI.");
            byte[] secret=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(secret);token=BitConverter.ToString(secret).Replace("-","");
            var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();Port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
            var args=new List<string>{"--new-window","--control",Port.ToString(System.Globalization.CultureInfo.InvariantCulture)};
            if(!string.IsNullOrEmpty(initial))args.Add(System.IO.Path.GetFullPath(initial));
            var psi=new ProcessStartInfo(Exe,JoinArgs(args)){UseShellExecute=false,CreateNoWindow=true,WindowStyle=hidden?ProcessWindowStyle.Hidden:ProcessWindowStyle.Normal};
            // Token is inherited only by the managed app; never put it in argument strings or files.
            psi.EnvironmentVariables["PDFCRAFT_CONTROL_TOKEN"]=token;
            App=Process.Start(psi);if(App==null)throw new InvalidOperationException("Nie można uruchomić PDFCraft.");
        }
        public static string Quote(string s){if(s.Length>0&&!s.Any(c=>char.IsWhiteSpace(c)||c=='"'))return s;var b=new StringBuilder("\"");int slash=0;foreach(char c in s){if(c=='\\'){slash++;continue;}if(c=='"'){b.Append('\\',slash*2+1);b.Append('"');}else{b.Append('\\',slash);b.Append(c);}slash=0;}b.Append('\\',slash*2);b.Append('"');return b.ToString();}
        public static string JoinArgs(IEnumerable<string> args){return string.Join(" ",args.Select(Quote));}
        public Dictionary<string,object> Request(string method,params string[] parameters){
            var args=new List<string>{"ui","--control",Port.ToString(System.Globalization.CultureInfo.InvariantCulture),method};args.AddRange(parameters);
            var psi=new ProcessStartInfo(Cli,JoinArgs(args)){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            psi.EnvironmentVariables["PDFCRAFT_CONTROL_TOKEN"]=token;
            using(var p=Process.Start(psi)) {
                if(p==null)throw new IOException("Nie udało się połączyć z PDFCraft.");
                var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
                if(!p.WaitForExit(3500)){try{p.Kill();}catch{}throw new TimeoutException("PDFCraft nie odpowiedział na czas.");}
                Task.WaitAll(stdout,stderr);if(p.ExitCode!=0)throw new IOException("PDFCraft: "+stderr.Result.Trim());
                var data=json.DeserializeObject(stdout.Result) as Dictionary<string,object>;
                if(data==null)throw new IOException("Niepoprawna odpowiedź PDFCraft.");return data;
            }
        }
        public static object Get(Dictionary<string,object> d,string key){object v;return d!=null&&d.TryGetValue(key,out v)?v:null;}
        public static Dictionary<string,object> Map(object o){return o as Dictionary<string,object>;}
        public static IEnumerable<object> List(object o){var e=o as IEnumerable;return e==null||o is string?Enumerable.Empty<object>():e.Cast<object>();}
        public static bool Flag(Dictionary<string,object>d,string k){var o=Get(d,k);return o is bool&&(bool)o;}
        public CraftState State(bool inspectFocus=true){
            var d=Request("state");var s=new CraftState();
            foreach(var item in List(Get(d,"documents"))){var doc=Map(item);if(Flag(doc,"active")){s.Path=Get(doc,"path") as string;break;}}
            var active=Map(Get(d,"active"));var win=Map(Get(d,"window"));
            s.Blocked=Flag(d,"close_prompt")||Flag(d,"password_prompt")||Flag(d,"palette_open")||Get(d,"dialog")!=null||Get(d,"progress")!=null||Flag(active,"find_open")||Flag(active,"organize")||Flag(active,"comment_composer_open");
            string mode=(Get(d,"mode") as string??"").ToLowerInvariant();string tool=(Get(d,"quick_tool") as string??"").ToLowerInvariant();
            if(mode.Contains("edit")||mode.Contains("form")||mode.Contains("sign")||tool.Contains("text")||tool.Contains("draw")||tool.Contains("ink"))s.Blocked=true;
            var vp=List(Get(active,"viewport")).Select(Convert.ToDouble).ToArray();if(vp.Length==4)s.Viewport=vp;
            if(Get(win,"pixels_per_point")!=null)s.Scale=Math.Max(.75,Math.Min(4,Convert.ToDouble(Get(win,"pixels_per_point"))));
            if(!String.IsNullOrEmpty(s.Path)){try{s.Files=FolderNavigation.Files(s.Path);}catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}}
            if(inspectFocus&&!s.Blocked&&!String.IsNullOrEmpty(s.Path)){
                try{var focus=Request("inspect","focused=true");foreach(var w in List(Get(focus,"widgets"))){string desc=json.Serialize(w).ToLowerInvariant();if(desc.Contains("textinput")||desc.Contains("textedit")||desc.Contains("textbox")||desc.Contains("text field")||desc.Contains("search box")||desc.Contains("password")){s.FocusedText=true;break;}}}catch{s.FocusedText=true;}
            }
            s.At=DateTime.UtcNow;return s;
        }
        public void Open(string path){if(!File.Exists(path))throw new FileNotFoundException("Plik nie jest już dostępny.",path);Request("open","path="+System.IO.Path.GetFullPath(path));}
        public CraftState WaitUntilOpen(string path,int timeoutMs=5000){var w=Stopwatch.StartNew();Exception last=null;while(w.ElapsedMilliseconds<timeoutMs){try{var s=State(false);if(String.Equals(path,s.Path,StringComparison.OrdinalIgnoreCase)||s.Blocked)return s;}catch(Exception e){last=e;}Thread.Sleep(130);}throw new IOException("Dokument nie otworzył się w oczekiwanym czasie.",last);}
        public bool Foreground(out IntPtr h){h=Native.GetForegroundWindow();uint pid;if(h==IntPtr.Zero)return false;Native.GetWindowThreadProcessId(h,out pid);if(pid!=(uint)App.Id)return false;App.Refresh();IntPtr main=App.MainWindowHandle;return main!=IntPtr.Zero&&h==main&&Native.IsWindowVisible(h)&&!Native.IsIconic(h);}
        public void Dispose(){App.Dispose();}
    }

    public static class InstallLocator {
        public static string Locate(){var roots=new List<string>();string env=Environment.GetEnvironmentVariable("PDFCRAFT_HOME");if(!String.IsNullOrWhiteSpace(env))roots.Add(env);
            foreach(string root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)})if(!String.IsNullOrEmpty(root)){roots.Add(Path.Combine(root,"ArtCraft","PdfCraft"));roots.Add(Path.Combine(root,"PdfCraft"));roots.Add(Path.Combine(root,"Programs","PdfCraft"));}
            foreach(var baseKey in new[]{Registry.CurrentUser,Registry.LocalMachine})try{using(var key=baseKey.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\pdfcraft.exe")){if(key!=null){var value=key.GetValue("") as string;if(!String.IsNullOrWhiteSpace(value))roots.Add(Path.GetDirectoryName(value.Trim('"')));}}}catch{}
            foreach(var root in roots.Where(x=>!String.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase)){var exe=Path.Combine(root,"pdfcraft.exe");if(File.Exists(exe)&&File.Exists(Path.Combine(root,"pdfcraft-cli.exe")))return exe;}
            return null;
        }
    }

    sealed class CircleButton:Form {
        readonly int dir; bool selectable,hover; public event Action<int> Pressed;
        public CircleButton(int dir){this.dir=dir;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;StartPosition=FormStartPosition.Manual;Text=dir<0?"Poprzedni PDF":"Następny PDF";Cursor=Cursors.Hand;BackColor=Color.FromArgb(25,34,48);MouseEnter+=(s,e)=>{hover=true;Invalidate();};MouseLeave+=(s,e)=>{hover=false;Invalidate();};MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left&&selectable&&Pressed!=null)Pressed(dir);};}
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}}
        protected override void WndProc(ref Message m){if(m.Msg==0x21){m.Result=(IntPtr)3;return;}base.WndProc(ref m);} // MA_NOACTIVATE
        public void Present(Rectangle rect,bool enabled){if(selectable!=enabled){selectable=enabled;Cursor=enabled?Cursors.Hand:Cursors.Default;Invalidate();}
            if(Size!=rect.Size){Size=rect.Size;using(var g=new GraphicsPath()){g.AddEllipse(0,0,Width,Height);var old=Region;Region=new Region(g);if(old!=null)old.Dispose();}Invalidate();}
            if(!Visible)Show();Native.SetWindowPos(Handle,new IntPtr(-1),rect.X,rect.Y,rect.Width,rect.Height,0x10|0x40);}
        protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;float n=Math.Min(Width,Height);var fill=selectable?(hover?Color.FromArgb(36,111,205):Color.FromArgb(29,78,151)):Color.FromArgb(68,75,84);
            using(var brush=new SolidBrush(fill))g.FillEllipse(brush,1,1,n-2,n-2);
            using(var border=new Pen(selectable?Color.FromArgb(180,215,255):Color.FromArgb(130,135,143),Math.Max(1f,n*.025f)))g.DrawEllipse(border,n*.025f,n*.025f,n*.95f,n*.95f);
            using(var pen=new Pen(selectable?Color.White:Color.FromArgb(185,190,198),n*.085f)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;float c=n*.5f,dx=n*.12f,dy=n*.19f;g.DrawLines(pen,new[]{new PointF(c-dir*dx,c-dy),new PointF(c+dir*dx,c),new PointF(c-dir*dx,c+dy)});}}
    }

    sealed class NavigationContext:ApplicationContext {
        readonly CraftClient client;readonly CircleButton left=new CircleButton(-1),right=new CircleButton(1);readonly NotifyIcon tray;readonly System.Windows.Forms.Timer tick;
        readonly ToolStripMenuItem status,keysItem,autoItem,alwaysItem,neverItem;readonly HotkeyWindow hotkeys;
        CraftState current;bool polling,navigating,quitting,hotkeyWarning;int pending;bool pendingFromMenu,keys=true;string circles="auto";DateTime nextPoll=DateTime.MinValue,lastError=DateTime.MinValue;
        static string SettingsFile{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PDFCraft Touch Navigator","settings.txt");}}
        public NavigationContext(CraftClient c,bool forceCircles=false){client=c;LoadSettings();if(forceCircles)circles="always";left.Pressed+=Navigate;right.Pressed+=Navigate;
            var menu=new ContextMenuStrip();status=new ToolStripMenuItem("PDFCraft Touch Navigator — uruchamianie…"){Enabled=false};menu.Items.Add(status);menu.Items.Add(new ToolStripSeparator());
            var open=new ToolStripMenuItem("Otwórz PDF…");open.Click+=OpenFile;menu.Items.Add(open);
            keysItem=new ToolStripMenuItem("Strzałki ← → na klawiaturze"){Checked=keys,CheckOnClick=true};keysItem.CheckedChanged+=(s,e)=>{keys=keysItem.Checked;SaveSettings();};menu.Items.Add(keysItem);
            var show=new ToolStripMenuItem("Przyciski dotykowe");autoItem=new ToolStripMenuItem("Automatycznie (tryb tabletu)");alwaysItem=new ToolStripMenuItem("Zawsze pokazuj");neverItem=new ToolStripMenuItem("Ukryj");show.DropDownItems.AddRange(new ToolStripItem[]{autoItem,alwaysItem,neverItem});autoItem.Click+=(s,e)=>SetMode("auto");alwaysItem.Click+=(s,e)=>SetMode("always");neverItem.Click+=(s,e)=>SetMode("never");menu.Items.Add(show);UpdateChecks();
            var previous=new ToolStripMenuItem("Poprzedni plik");previous.Click+=(s,e)=>Navigate(-1,true);menu.Items.Add(previous);var next=new ToolStripMenuItem("Następny plik");next.Click+=(s,e)=>Navigate(1,true);menu.Items.Add(next);
            menu.Items.Add(new ToolStripSeparator());var exit=new ToolStripMenuItem("Wyłącz dodatek (pozostaw PDFCraft)");exit.Click+=(s,e)=>ExitThread();menu.Items.Add(exit);
            tray=new NotifyIcon{Icon=SystemIcons.Application,Text="PDFCraft Touch Navigator",Visible=true,ContextMenuStrip=menu};tray.DoubleClick+=(s,e)=>OpenFile(s,e);
            hotkeys=new HotkeyWindow();hotkeys.Arrow+=d=>{if(keys&&Fresh&&current.Ready&&Foreground())Navigate(d);};
            tick=new System.Windows.Forms.Timer{Interval=120};tick.Tick+=Tick;tick.Start();
        }
        void SetMode(string value){circles=value;UpdateChecks();SaveSettings();Layout();}
        void UpdateChecks(){autoItem.Checked=circles=="auto";alwaysItem.Checked=circles=="always";neverItem.Checked=circles=="never";}
        void LoadSettings(){try{var lines=File.ReadAllLines(SettingsFile);foreach(string l in lines){if(l=="keys=off")keys=false;if(l=="circles=always")circles="always";if(l=="circles=never")circles="never";}}catch{}}
        void SaveSettings(){try{Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile));File.WriteAllLines(SettingsFile,new[]{"keys="+(keys?"on":"off"),"circles="+circles});}catch{}}
        void HideCircles(){if(left.Visible)left.Hide();if(right.Visible)right.Hide();}
        bool Fresh{get{return current!=null&&(DateTime.UtcNow-current.At).TotalSeconds<3;}}
        bool Foreground(){IntPtr h;try{return client.Foreground(out h);}catch{return false;}}
        void Layout(){IntPtr h;bool fg=false;try{fg=client.Foreground(out h);}catch{h=IntPtr.Zero;}
            bool shouldRegister=fg&&keys&&Fresh&&current.Ready&&!navigating;
            if(!hotkeys.SetEnabled(shouldRegister)&&!hotkeyWarning){hotkeyWarning=true;Notice("Strzałki są zarezerwowane przez inny program. Przyciski dotykowe nadal działają.");}
            if(!shouldRegister)hotkeyWarning=false;
            if(!fg||!Fresh||!current.Ready||navigating||circles=="never"||(circles=="auto"&&!Native.TabletMode())){HideCircles();return;}
            Native.RECT r;if(!Native.GetClientRect(h,out r)){HideCircles();return;}Native.POINT origin=new Native.POINT();if(!Native.ClientToScreen(h,ref origin)){HideCircles();return;}
            // Put circles on the document viewport's two sides, not over the toolbars.
            int w=r.Right-r.Left,height=r.Bottom-r.Top;int x0=0,x1=w,y0=0,y1=height;var v=current.Viewport;
            if(v!=null){x0=Math.Max(0,(int)Math.Round(v[0]*current.Scale));x1=Math.Min(w,(int)Math.Round(v[2]*current.Scale));y0=Math.Max(0,(int)Math.Round(v[1]*current.Scale));y1=Math.Min(height,(int)Math.Round(v[3]*current.Scale));}
            int size=(int)Math.Round(64*current.Scale),margin=(int)Math.Round(12*current.Scale);if(x1-x0<size*3||y1-y0<size+margin*2){HideCircles();return;}
            int y=origin.Y+(y0+y1-size)/2;left.Present(new Rectangle(origin.X+x0+margin,y,size,size),current.Previous!=null);right.Present(new Rectangle(origin.X+x1-margin-size,y,size,size),current.Next!=null);
        }
        async void Tick(object sender,EventArgs e){if(quitting)return;if(client.App.HasExited){ExitThread();return;}Layout();if(polling||navigating||DateTime.UtcNow<nextPoll)return;if(!Foreground()&&current!=null)return;polling=true;nextPoll=DateTime.UtcNow.AddMilliseconds(700);
            try{var s=await Task.Run(()=>client.State(true));if(!quitting){current=s;RefreshStatus();Layout();}}catch{if(!quitting){current=null;HideCircles();status.Text="Łączenie z PDFCraft…";nextPoll=DateTime.UtcNow.AddMilliseconds(950);}}finally{polling=false;if(pending!=0&&!quitting){int d=pending;bool menu=pendingFromMenu;pending=0;Navigate(d,menu);}}}
        void RefreshStatus(){if(current==null||String.IsNullOrEmpty(current.Path)){status.Text="Otwórz plik PDF, aby przewijać folder";return;}int i=FolderNavigation.Index(current.Files,current.Path);status.Text=i>=0?String.Format("Plik {0}/{1}: {2}",i+1,current.Files.Length,Path.GetFileName(current.Path)):Path.GetFileName(current.Path);}
        void Notice(string message){if((DateTime.UtcNow-lastError).TotalSeconds<2)return;lastError=DateTime.UtcNow;tray.BalloonTipTitle="PDFCraft Touch Navigator";tray.BalloonTipText=message;tray.ShowBalloonTip(3500);}
        void Navigate(int delta){Navigate(delta,false);}
        async void Navigate(int delta,bool fromMenu){if(quitting||navigating||!Fresh||!current.Ready||(!fromMenu&&!Foreground()))return;if(polling){pending=delta;pendingFromMenu=fromMenu;return;}string expected=current.Path;string neighbor=delta<0?current.Previous:current.Next;if(neighbor==null)return;navigating=true;HideCircles();
            try{current=await Task.Run(()=>{var live=client.State(true);if(!live.Ready||!String.Equals(live.Path,expected,StringComparison.OrdinalIgnoreCase))return live;string target=delta<0?live.Previous:live.Next;if(target==null)return live;client.Open(target);return client.WaitUntilOpen(target);});if(!quitting){RefreshStatus();}}
            catch(Exception e){if(!quitting)Notice(e.Message);}finally{navigating=false;nextPoll=DateTime.MinValue;Layout();}}
        async void OpenFile(object sender,EventArgs e){if(navigating||polling)return;using(var dialog=new OpenFileDialog{Filter="Dokumenty PDF (*.pdf)|*.pdf",CheckFileExists=true,Title="Otwórz PDF w zarządzanym oknie"}){if(dialog.ShowDialog()!=DialogResult.OK)return;navigating=true;try{current=await Task.Run(()=>{client.Open(dialog.FileName);return client.WaitUntilOpen(dialog.FileName);});RefreshStatus();}catch(Exception ex){Notice(ex.Message);}finally{navigating=false;nextPoll=DateTime.MinValue;}}}
        protected override void ExitThreadCore(){if(quitting)return;quitting=true;tick.Stop();hotkeys.Dispose();HideCircles();left.Dispose();right.Dispose();tray.Visible=false;tray.Dispose();client.Dispose();base.ExitThreadCore();}
    }

    static class Program {
        [STAThread] static void Main(string[] args){try{Native.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{}Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            try{string initial=args.FirstOrDefault(x=>!x.StartsWith("--")&&File.Exists(x)&&String.Equals(Path.GetExtension(x),".pdf",StringComparison.OrdinalIgnoreCase));string exe=InstallLocator.Locate();if(exe==null){using(var d=new OpenFileDialog{Title="Wskaż pdfcraft.exe (zainstalowany PDFCraft)",Filter="PDFCraft|pdfcraft.exe",CheckFileExists=true}){if(d.ShowDialog()!=DialogResult.OK)return;exe=d.FileName;}}
                var client=new CraftClient(exe,initial);Application.Run(new NavigationContext(client,args.Contains("--always-buttons")));}
            catch(Exception ex){MessageBox.Show(ex.Message,"PDFCraft Touch Navigator",MessageBoxButtons.OK,MessageBoxIcon.Error);}}
    }
}
