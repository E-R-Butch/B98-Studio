using System;
using System.IO;
using System.Linq;

namespace Bee {
    // A VIA assignment is persistent until restored. Record the preimage
    // before either write. Only the two base-layer ScrLk positions are lent.
    internal static class Rollover {
        internal const int Full=0x7011,Six=0x7012,Scroll=71;
        internal static readonly int[] Slots={15,2*116+15};
        static string Record(string folder,int mode){
            if(mode!=Full&&mode!=Six)throw new ArgumentOutOfRangeException("mode");
            return Path.Combine(folder,"B98-ScrLk-"+mode.ToString("X4")+".b98");
        }
        internal static int Pending(string folder){
            bool full=File.Exists(Record(folder,Full)),six=File.Exists(Record(folder,Six));
            return full&&six?-1:full?Full:six?Six:0;
        }
        internal static bool CanBorrow(Profile p){
            return p!=null&&Slots.All(i=>p.Map[i]==Scroll);
        }
        static void Save(Profile before,string path){
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{before.Save(temp,false);File.Move(temp,path);}
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
        static void Restore(Protocol dev,int mode,string path){
            dev.Identify();
            bool conflict=false;
            foreach(int i in Slots.Reverse()){
                int code=dev.ReadKey(i);
                if(code==mode)dev.WriteKey(i,Scroll);
                else if(code!=Scroll)conflict=true;
            }
            if(conflict)throw new IOException("ScrLk 已被其他程序修改，已保留恢复文件。");
            if(!Slots.All(i=>dev.ReadKey(i)==Scroll))throw new IOException("未能核实 ScrLk 原键位。");
            File.Delete(path);
        }
        internal static void KeepBackup(string folder){
            int mode=Pending(folder);
            if(mode<=0)throw new IOException("恢复文件不明确，请先检查自动备份。");
            string path=Record(folder,mode);
            string name="ScrLk-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".b98";
            File.Move(path,Path.Combine(folder,name));
        }
        internal static void Recover(Protocol dev,string folder){
            int mode=Pending(folder);
            if(mode<=0)throw new IOException("无法确定恢复文件，请检查本地备份。");
            string path=Record(folder,mode);
            var before=Profile.Load(path);
            dev.Identify();
            var actual=dev.ReadMap();
            if(!CanBorrow(before)||Enumerable.Range(0,580).Any(i=>actual[i]!=before.Map[i]&&
               (!Slots.Contains(i)||actual[i]!=mode)))
                throw new IOException("当前键位与恢复文件不匹配。请连接原键盘，或在「配置管理」核对备份。");
            if(dev.ReadRollover()!=0)throw new IOException("请先松开所有按键再恢复。");
            Restore(dev,mode,path);
        }
        internal static bool Activate(Protocol dev,Profile current,int mode,string folder,
                                      Func<bool> active,Func<bool> confirm,Action restoring){
            string path=Record(folder,mode);
            if(Pending(folder)!=0)throw new IOException("请先恢复上次借用的 ScrLk 键。");
            var before=Profile.Read(dev);
            if(!CanBorrow(before)||!before.Map.SequenceEqual(current.Map))
                throw new IOException("键位与当前配置不符，请刷新并检查两层 ScrLk。");
            if(!active())return false;
            if(dev.ReadRollover()!=0)throw new IOException("请松开全部按键，再选择目标模式。");
            Save(before,path);
            try{
                foreach(int i in Slots){
                    if(!active())return false;
                    if(dev.ReadKey(i)!=Scroll)throw new IOException("ScrLk 映射已改变，请刷新。");
                    if(!active())return false;
                    dev.WriteKey(i,mode);
                }
                if(!active())return false;
                if(dev.ReadRollover()!=0)throw new IOException("准备时已有按键按下，请松开再重试。");
                return active()&&confirm();
            }finally{
                try{restoring();}finally{Restore(dev,mode,path);}
            }
        }
    }
    internal sealed class ScrollConfirmation {
        internal bool Pressed {get;private set;}
        internal bool Feed(int switches){
            if(switches==256){Pressed=true;return false;}
            if(switches!=0)throw new IOException("检测到其他按键，请只按 ScrLk 后松开。");
            return Pressed;
        }
    }
}
