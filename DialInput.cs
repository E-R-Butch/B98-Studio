using System;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Bee {
    // This B98 has one Consumer Control collection, 3-byte report 03 + LE usage.
    // Register it only while an explicit foreground dial check is running.
    internal sealed class DialInput {
        [StructLayout(LayoutKind.Sequential)] struct Registration {public ushort Page,Usage;public uint Flags;public IntPtr Window;}
        [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterRawInputDevices(Registration[] devices,uint count,uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr handle,uint what,[Out] byte[] buffer,ref uint size,uint head);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint GetRawInputDeviceInfoW(IntPtr device,uint command,StringBuilder name,ref uint length);
        internal bool Registered {get;private set;}
        int last;
        internal bool Start(IntPtr hwnd){
            if(hwnd==IntPtr.Zero||!End())return false;
            var r=new Registration{Page=12,Usage=1,Flags=0,Window=hwnd};
            Registered=RegisterRawInputDevices(new[]{r},1,(uint)Marshal.SizeOf(r));
            return Registered;
        }
        internal bool End(){
            last=0;
            if(!Registered)return true;
            var rem=new Registration{Page=12,Usage=1,Flags=1,Window=IntPtr.Zero};
            if(RegisterRawInputDevices(new[]{rem},1,(uint)Marshal.SizeOf(rem)))Registered=false;
            return !Registered;
        }
        static readonly int[] usages={
            0xe2,0xe9,0xea,0xb5,0xb6,0xb7,0xcd,0x183,0xcc,
            0x18a,0x192,0x194,0x221,0x223,0x224,0x225,0x226,0x227,0x22a,0xb3,0xb4,0x6f,0x70
        };
        internal static bool Supports(int code){return code>=168&&code<168+usages.Length;}
        internal static int Qmk(int usage){
            int i=Array.IndexOf(usages,usage);
            return i<0?0:168+i;
        }
        internal static bool Matches(string path){
            return !string.IsNullOrEmpty(path)&&path.StartsWith(@"\\?\HID#VID_342D&PID_E494&MI_03&COL02#",StringComparison.OrdinalIgnoreCase);
        }
        internal void Decode(string id,byte[] bytes,int offset,int len,Action<int,bool> onMedia){
            if(!Matches(id)||offset<0||len>bytes.Length||len-offset<11)return;
            uint stride=BitConverter.ToUInt32(bytes,offset),count=BitConverter.ToUInt32(bytes,offset+4);
            if(stride!=3||count==0||count>(len-offset-8)/3)return;
            for(int i=0;i<count;i++){
                int start=offset+8+3*i;
                if(bytes[start]!=3)continue;
                int usage=BitConverter.ToUInt16(bytes,start+1);
                int now=Qmk(usage);
                // Another valid usage also ends the previous one.
                if(now==last)continue;
                int old=last;last=now;
                if(old!=0)onMedia(old,false);
                if(now!=0)onMedia(now,true);
            }
        }
        internal void Read(IntPtr message,Action<int,bool> onMedia){
            if(!Registered)return;
            uint head=(uint)(8+2*IntPtr.Size),size=0;
            if(GetRawInputData(message,0x10000003,null,ref size,head)!=0||size<head+11||size>65536)return;
            byte[] data=new byte[size];
            uint length=GetRawInputData(message,0x10000003,data,ref size,head);
            if(length>data.Length||length<head+11||BitConverter.ToUInt32(data,0)!=2)return;
            IntPtr device=IntPtr.Size==8?new IntPtr(BitConverter.ToInt64(data,8)):new IntPtr(BitConverter.ToInt32(data,8));
            var path=new StringBuilder(512);uint chars=512;
            if(GetRawInputDeviceInfoW(device,0x20000007,path,ref chars)==uint.MaxValue)return;
            Decode(path.ToString(),data,(int)head,(int)length,onMedia);
        }
    }

    // Store pulses by the two firmware slots. Changing the direction legend
    // never rewrites the board and never swaps bytes in backup files.
    internal sealed class DialStats {
        readonly int[] outputs=new int[2],counts=new int[2];
        readonly string[] unavailable=new string[2];
        readonly HashSet<int> held=new HashSet<int>();
        internal bool FnHeld;
        internal int Last=-1;
        internal int Total {get{return counts[0]+counts[1];}}
        internal int Count(int slot){return counts[slot-114];}
        internal int Code(int slot){return outputs[slot-114];}
        internal string Issue(int slot){return unavailable[slot-114];}
        internal bool MediaNeeded {get{return outputs.Any(DialInput.Supports);}}
        internal bool KeyboardNeeded {get{return outputs.Any(Meter.Supported);}}
        internal void Pause(){held.Clear();FnHeld=false;}
        internal void Clear(){Pause();Last=-1;counts[0]=counts[1]=0;}
        internal bool Configure(int[] map,bool encoder){
            bool changed=false;
            for(int i=0;i<2;i++){
                int code=map[114+i];
                string error=!encoder?"请先切到旋钮布局":
                  code==0?"该方向已禁用":
                  code==map[115-i]?"请为左右旋转绑定不同功能":
                  !Meter.Supported(code)&&!DialInput.Supports(code)?"请改绑普通键或音量键":
                  Codes.Layout.Any(k=>k.Id!=17&&map[k.Id]==code)?"与其他按键重复，请更换绑定":null;
                if(code!=outputs[i]||error!=unavailable[i])changed=true;
                outputs[i]=code;unavailable[i]=error;
            }
            if(changed)Clear();
            return changed;
        }
        internal int Input(int code,bool down,bool media){
            if(media?!DialInput.Supports(code):!Meter.Supported(code))return -1;
            int i=Array.IndexOf(outputs,code);
            if(i<0||unavailable[i]!=null)return -1;
            if(!down){held.Remove(code);return -1;}
            if(!held.Add(code)||FnHeld)return -1;
            counts[i]++;Last=114+i;
            return Last;
        }
    }
}
