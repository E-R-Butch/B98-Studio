using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Bee {
    internal static class DiagnosticsTests {
        static void Pass(bool ok,string test){
            if(!ok)throw new Exception(test);
            Console.WriteLine("PASS "+test);
        }
        static string[] Lines(){
            return Diagnostics.Recent().Split(new[]{Environment.NewLine},StringSplitOptions.RemoveEmptyEntries);
        }
        internal static void Verify(string folder){
            string root=Path.GetFullPath(Path.Combine(folder,"diagnostics-"+Guid.NewGuid().ToString("N")));
            Diagnostics.UseTestFolder(root);
            Pass(Diagnostics.Folder==root&&Lines().Length==0,"isolated empty diagnostics");
            var fault=new IOException(root,new System.ComponentModel.Win32Exception(5,root));
            Pass(Diagnostics.Error(fault)=="Win32 错误 5"&&!Diagnostics.Error(new IOException(root)).Contains(root),
                 "native error code survives wrapping without disclosing paths");
            Diagnostics.Log("连接成功\r\n模拟");
            string path=Diagnostics.FilePath;
            var initial=File.ReadAllLines(path,new UTF8Encoding(false,true));
            Pass(initial.Length==1&&initial[0].Contains("连接成功")&&initial[0].Contains("模拟")&&
                 initial[0].Contains("[B98 Studio ")&&initial[0][19]=='.'&&initial[0]==Diagnostics.Recent(),
                 "single UTF8 line with timestamp, version and readable message");
            for(int i=0;i<50;i++)Diagnostics.Log("重复告警");
            Pass(File.ReadAllLines(path).Length==2&&Diagnostics.Recent().Contains("49 次"),
                 "repeated events coalesced in memory");
            Diagnostics.Log("后续事件");
            Pass(File.ReadAllText(path).Contains("49 次")&&Lines().Last().EndsWith("后续事件"),
                 "repeat summary precedes next distinct event");
            Parallel.For(0,240,i=>Diagnostics.Log("并发样本 "+i));
            Diagnostics.Log("末行");
            var all=File.ReadAllLines(path);
            Pass(all.Count(s=>s.Contains("并发样本 "))==240&&Lines().Length==200&&
                 Lines().SequenceEqual(all.Skip(all.Length-200))&&Lines().Last().EndsWith("末行"),
                 "thread-safe diagnostics and most recent 200 lines in order");
            string unrelated=Path.Combine(root,"B98-Studio.other.log");
            File.WriteAllText(unrelated,"保留");
            string old=Path.Combine(root,"B98-Studio.previous.log");
            for(int i=0;i<2;i++){
                string marker="rotation-"+i;
                File.WriteAllText(path,new string('x',512*1024-24)+"\n"+marker+"\n",new UTF8Encoding(false));
                Diagnostics.Log("切换文件 "+i);
                Pass(File.ReadAllText(old).Contains(marker)&&File.ReadAllLines(path).Length==1&&
                     File.ReadAllText(unrelated)=="保留"&&Directory.GetFiles(root).Length==3,
                     "bounded rotation "+i+" preserves unrelated files");
            }
            Diagnostics.UseTestFolder(root);
            Pass(Lines().First()=="rotation-1"&&Lines().Last().EndsWith("切换文件 1"),
                 "recent logs survive restart across rotation");
            string blocked=Path.Combine(root,"unavailable");
            File.WriteAllText(blocked,"unchanged");
            Diagnostics.UseTestFolder(blocked);
            Diagnostics.Log("内存记录");
            Pass(Diagnostics.LastError.Length>0&&!Diagnostics.LastError.Contains(root)&&
                 Diagnostics.Recent().Contains("内存记录")&&File.ReadAllText(blocked)=="unchanged",
                 "unavailable directory leaves readable in-memory diagnostics without exposing path");
            Diagnostics.UseTestFolder(root);
            Diagnostics.Log("恢复记录");
            Pass(Diagnostics.LastError==""&&Lines().Last().EndsWith("恢复记录"),
                 "diagnostics test reset and disk write");
        }
    }
}
