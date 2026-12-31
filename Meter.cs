using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
namespace Bee {
    // Process registration is foreground only. Only matching B98 reports reach the counters.
    internal static class Meter {
        [StructLayout(LayoutKind.Sequential)] struct Registration {public ushort Page,Usage;public uint Flags;public IntPtr Window;}
        [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterRawInputDevices(Registration[] devices,uint n,uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr handle,uint what,[Out] byte[] buffer,ref uint size,uint head);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint GetRawInputDeviceInfoW(IntPtr device,uint command,StringBuilder name,ref uint length);
        const uint Remove=1,NoLegacy=0x30,NoHotkeys=0x200;
        internal static uint Flags(IntPtr window,bool protect){
            return window==IntPtr.Zero?Remove:protect?NoLegacy|NoHotkeys:0u;
        }
        internal static bool Start(IntPtr window,bool protect=false){
            var r=new Registration{Page=1,Usage=6,Flags=Flags(window,protect),Window=window};
            return RegisterRawInputDevices(new[]{r},1,(uint)Marshal.SizeOf(r));
        }
        internal static bool Stop(){
            if(Start(IntPtr.Zero))return true;
            // If removal failed, first return this process to ordinary keyboard delivery.
            var normal=new Registration{Page=1,Usage=6,Flags=0,Window=IntPtr.Zero};
            RegisterRawInputDevices(new[]{normal},1,(uint)Marshal.SizeOf(normal));
            return Start(IntPtr.Zero);
        }
        internal static bool ConsumeCommand(int message,long wp,long lp){
            if(message==0x112)return (wp&0xfff0)==0xf100; // keyboard menu, e.g. F10
            if(message==0x319)return ((lp>>16)&0xf000)==0; // keyboard, not a mouse button
            return message==0x100||message==0x101||message==0x102||message==0x104||message==0x105||message==0x106;
        }
        static readonly int[] Scan={0,41,30,31,32,33,34,35,36,37,38,39,45,46,42,43,
            20,26,8,21,23,28,24,12,18,19,47,48,40,224,4,22,7,9,10,11,13,14,15,51,52,53,225,49,29,27,6,25,5,17,16,54,55,56,229,85,226,44,57,
            58,59,60,61,62,63,64,65,66,67,83,71,95,96,97,86,92,93,94,87,89,90,91,98,99,0,0,100,68,69};
        static readonly HashSet<int> supported=new HashSet<int>();
        static Meter(){
            for(int scan=1;scan<=127;scan++)foreach(int flags in new[]{0,2}){
                int code=Code(scan,flags);
                if(code!=0)supported.Add(code);
            }
        }
        internal static bool Supported(int code){return supported.Contains(code);}
        [DllImport("user32.dll")] internal static extern int GetMessageTime();
        internal static int Code(int scan,int flags) {
            if(scan<=0||scan>=255||(flags&4)!=0)return 0;
            if((flags&2)==0)return scan<Scan.Length?Scan[scan]:0;
            switch(scan){
                case 28:return 88;case 29:return 228;case 53:return 84;case 55:return 70;case 56:return 230;
                case 71:return 74;case 72:return 82;case 73:return 75;case 75:return 80;case 77:return 79;
                case 79:return 77;case 80:return 81;case 81:return 78;case 82:return 73;case 83:return 76;
                case 91:return 227;case 92:return 231;default:return 0;
            }
        }
        internal static bool IsB98(string id){
            if(String.IsNullOrEmpty(id))return false;
            string name=id.ToUpperInvariant();
            string stem=@"\\?\HID#VID_342D&PID_E494&MI_";
            if(!name.StartsWith(stem,StringComparison.Ordinal)||name.Length<stem.Length+3)return false;
            string suffix=name.Substring(stem.Length);
            return (suffix.StartsWith("02")||suffix.StartsWith("03"))&&(suffix[2]=='#'||suffix[2]=='&');
        }
        internal static void Decode(string id,byte[] bytes,int offset,Action<int,bool> onKey){
            if(offset<0||bytes.Length-offset<16||!IsB98(id))return;
            int flags=BitConverter.ToUInt16(bytes,offset+2);
            int vk=BitConverter.ToUInt16(bytes,offset+6);
            int scan=BitConverter.ToUInt16(bytes,offset);
            if(vk>=255||scan>=255||(flags&4)!=0)return;
            scan&=0x7f;
            // Ignore the synthetic extended Shift prefix of the Print Screen sequence.
            if((flags&2)!=0&&(scan==0x2a||scan==0x36))return;
            // VK_SNAPSHOT can arrive without E0, with no scan code, or as SysRq.
            // Plain 0x37 is keypad multiply. Never give it Print Screen's identity.
            int code=vk==0x2c?70:Code(scan,flags);
            if(code==0&&scan==0&&vk>=0x70&&vk<=0x7b)code=58+vk-0x70;
            if(code!=0)onKey(code,(flags&1)==0);
        }
        internal static void Input(IntPtr message,Action<int,bool> onKey){
            uint head=(uint)(8+2*IntPtr.Size),size=64;
            var bytes=new byte[size];
            uint n=GetRawInputData(message,0x10000003,bytes,ref size,head);
            if(n==uint.MaxValue||n<head+16||BitConverter.ToUInt32(bytes,0)!=1)return;
            var device=IntPtr.Size==8?new IntPtr(BitConverter.ToInt64(bytes,8)):new IntPtr(BitConverter.ToInt32(bytes,8));
            var path=new StringBuilder(512);uint len=512;
            if(GetRawInputDeviceInfoW(device,0x20000007,path,ref len)==uint.MaxValue)return;
            Decode(path.ToString(),bytes,(int)head,onKey);
        }
    }

}
