using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace Bee {
    // Callers supply short, filtered events. Never include raw reports or exception messages here.
    internal static class Diagnostics {
        const int MaxBytes=512*1024,MaxLines=200;
        const string Current="B98-Studio.log",Previous="B98-Studio.previous.log";
        static readonly object gate=new object();
        static readonly Queue<string> tail=new Queue<string>();
        static readonly UTF8Encoding utf8=new UTF8Encoding(false);
        static readonly Stopwatch clock=Stopwatch.StartNew();
        static readonly string version=Assembly.GetExecutingAssembly().GetName().Version.ToString();
        static string folder=DefaultFolder(),error="",last;
        static int repeats;
        static long lastTime;
        static bool loaded;

        static string DefaultFolder(){
            try{
                string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if(!String.IsNullOrEmpty(root))return Path.Combine(root,"B98 Studio","Logs");
            }catch{}
            return "";
        }
        static string InFolder(string name){return folder.Length==0?"":Path.Combine(folder,name);}
        internal static string Folder {get{lock(gate)return folder;}}
        internal static string FilePath {get{lock(gate)return InFolder(Current);}}
        internal static string LastError {get{lock(gate)return error;}}

        internal static string Error(Exception failure){
            var cause=failure.GetBaseException();
            var win=cause as System.ComponentModel.Win32Exception;
            if(win!=null)return "Win32 错误 "+win.NativeErrorCode;
            return cause.GetType().Name+"  0x"+cause.HResult.ToString("X8");
        }

        internal static void UseTestFolder(string path){
            lock(gate){
                folder=Path.GetFullPath(path);
                tail.Clear();loaded=false;error="";last=null;repeats=0;
            }
        }
        static void Remember(string line){
            if(tail.Count>=MaxLines)tail.Dequeue();
            tail.Enqueue(line);
        }
        static void CheckPath(string path){
            if((File.Exists(path)||Directory.Exists(path))&&
               (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
        }
        static void LoadTail(){
            if(loaded)return;
            loaded=true;
            if(folder.Length==0)return;
            foreach(string name in new[]{Previous,Current}){
                try{
                    string path=InFolder(name);
                    CheckPath(folder);CheckPath(path);
                    if(!File.Exists(path)||new FileInfo(path).Length>MaxBytes)continue;
                    foreach(string line in File.ReadLines(path,utf8))
                        if(line.Length>0&&line.Length<=1200)Remember(line);
                }catch{}
            }
        }
        static void Append(string message){
            string line=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture)+
                "  [B98 Studio "+version+"]  "+message;
            Remember(line);
            try{
                if(folder.Length==0)throw new DirectoryNotFoundException();
                Directory.CreateDirectory(folder);
                string path=InFolder(Current),old=InFolder(Previous);
                CheckPath(folder);CheckPath(path);
                string data=line+Environment.NewLine;
                if(File.Exists(path)&&new FileInfo(path).Length>MaxBytes-utf8.GetByteCount(data)){
                    CheckPath(old);
                    if(File.Exists(old))File.Replace(path,old,null);
                    else File.Move(path,old);
                }
                File.AppendAllText(path,data,utf8);
                error="";
            }catch(Exception ex){
                error="日志写入失败（"+ex.GetType().Name+"），本次记录可在窗口中查看。";
            }
        }
        internal static void Log(string message){
            if(String.IsNullOrWhiteSpace(message))return;
            lock(gate){
                LoadTail();
                if(message.Length>1024)message=message.Substring(0,1024)+"…";
                message=message.Replace('\r',' ').Replace('\n',' ').Replace('\0',' ').Trim();
                long now=clock.ElapsedMilliseconds;
                if(message==last&&now-lastTime<5000){repeats++;return;}
                if(repeats>0)Append("上一条记录重复 "+repeats+" 次。");
                repeats=0;last=message;lastTime=now;
                Append(message);
            }
        }
        internal static string Recent(){
            lock(gate){
                LoadTail();
                var lines=tail.ToArray();
                if(repeats>0&&lines.Length>0)lines[lines.Length-1]+="  （重复 "+repeats+" 次）";
                return String.Join(Environment.NewLine,lines);
            }
        }
    }
}
