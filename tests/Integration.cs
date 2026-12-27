using System;
using System.IO;
using System.Linq;
using System.Threading;
using PdfCraftTouchNavigator;

public static class Integration {
    static void Check(bool success,string label){if(!success)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);}
    public static int Main(string[] args){if(args.Length!=2){Console.Error.WriteLine("Usage: Integration.exe <pdfcraft.exe> <fixture.pdf>");return 2;}string dir=Path.Combine(Path.GetTempPath(),"pdfcraft-touch-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        string[] names={"1.pdf","2 - Zażółć.pdf","10.pdf"};string[] paths=names.Select(n=>Path.Combine(dir,n)).ToArray();CraftClient c=null;
        try{foreach(var p in paths)File.Copy(args[1],p);File.WriteAllText(Path.Combine(dir,"other.txt"),"not a PDF");
            var files=FolderNavigation.Files(paths[0]);Check(files.Select(Path.GetFileName).SequenceEqual(names),"natural order / PDF filter");Check(FolderNavigation.Neighbor(files,paths[0],-1)==null,"left boundary does not wrap");Check(FolderNavigation.Neighbor(files,paths[2],1)==null,"right boundary does not wrap");Check(FolderNavigation.Neighbor(files,paths[1],-1)==paths[0],"previous path");Check(FolderNavigation.Neighbor(files,paths[1],1)==paths[2],"next path");
            c=new CraftClient(args[0],paths[0],true);var s=c.WaitUntilOpen(paths[0],12000);Check(s.Path==paths[0],"managed PDFCraft starts on first file");s=c.State(true);Check(s.Ready,"reading-mode PDF navigation ready");Check(s.Next==paths[1],"next Unicode filename detected");c.Open(s.Next);s=c.WaitUntilOpen(paths[1]);Check(s.Path==paths[1],"next PDF opened (spaces + Polish characters)");c.Open(s.Next);s=c.WaitUntilOpen(paths[2]);Check(s.Path==paths[2],"next PDF opened");c.Open(s.Previous);s=c.WaitUntilOpen(paths[1]);Check(s.Path==paths[1],"previous PDF selected");var raw=c.Request("state");Check(CraftClient.List(CraftClient.Get(raw,"documents")).Count()==3,"no duplicate tabs on return");Check(paths.All(p=>File.ReadAllBytes(p).SequenceEqual(File.ReadAllBytes(args[1]))),"original files unchanged");c.Request("quit");Check(c.App.WaitForExit(5000),"clean quit");Console.WriteLine("ALL TESTS PASSED");return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}finally{if(c!=null){try{if(!c.App.HasExited)c.Request("quit");}catch{}try{if(!c.App.WaitForExit(3000))c.App.Kill();}catch{}c.Dispose();}foreach(var p in paths)if(File.Exists(p))File.Delete(p);string other=Path.Combine(dir,"other.txt");if(File.Exists(other))File.Delete(other);if(Directory.Exists(dir))Directory.Delete(dir,false);}}
}
