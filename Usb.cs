using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.ComponentModel;
using Microsoft.Win32.SafeHandles;
namespace Bee {
    // Query only the parent hub for this device's current connection and configuration.
    internal static class Usb {
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node,string id,int flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Parent(out uint parent,uint node,int flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_IDW(uint node,StringBuilder buf,int n,int flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_DevNode_Registry_PropertyW(uint node,int prop,out uint kind,out uint data,ref uint len,int flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out int n,ref Guid guid,string dev,int flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid guid,string dev,[Out] char[] list,int n,int flags);
        [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)] static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr sa,uint mode,uint flags,IntPtr template);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool DeviceIoControl(SafeFileHandle h,uint op,byte[] q,int n,[Out] byte[] data,int m,out int ret,IntPtr unused);
        static void Check(int rc){ if(rc!=0) throw new IOException("CM "+rc); }
        static string Id(uint node) {
            var s=new StringBuilder(1024); Check(CM_Get_Device_IDW(node,s,s.Capacity,0)); return s.ToString();
        }
        static byte[] Get(SafeFileHandle h, uint port, uint code) {
            byte[] b=new byte[4096],a=new byte[b.Length];
            BitConverter.GetBytes(port).CopyTo(a,0);
            if(code==0x220410){a[4]=128; a[5]=6; a[7]=2; a[10]=244; a[11]=15;}
            int n;
            if(!DeviceIoControl(h,code,a,a.Length,b,b.Length,out n,IntPtr.Zero)) throw new Win32Exception();
            Array.Resize(ref b,n); return b;
        }
        internal static string Rate(){
            var p=Hid.Paths()[0]; uint node;
            Check(CM_Locate_DevNodeW(out node,p.Substring(4,p.LastIndexOf('#')-4).Replace('#','\\'),0));
            for(int i=0;i<5&&!Id(node).StartsWith(@"USB\VID_342D&PID_E494\",StringComparison.OrdinalIgnoreCase);i++) Check(CM_Get_Parent(out node,node,0));
            if(!Id(node).StartsWith(@"USB\VID_342D&PID_E494\",StringComparison.OrdinalIgnoreCase)) return null;
            uint port,len=4,kind,hub; Check(CM_Get_DevNode_Registry_PropertyW(node,0x1D,out kind,out port,ref len,0));
            Check(CM_Get_Parent(out hub,node,0));
            var g=new Guid("f18a0e88-c30c-11d0-8815-00a0c906bed8");
            string id=Id(hub); int n;
            Check(CM_Get_Device_Interface_List_SizeW(out n,ref g,id,0)); var list=new char[n];
            Check(CM_Get_Device_Interface_ListW(ref g,id,list,n,0));
            var path=new string(list).Split('\0')[0];
            using(var h=CreateFileW(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)){
                if(h.IsInvalid)throw new Win32Exception();
                byte[] info=Get(h,port,0x220448),conf=Get(h,port,0x220410);
                if(info.Length<35||BitConverter.ToUInt16(info,12)!=0x342D||BitConverter.ToUInt16(info,14)!=0xE494||conf.Length<21||conf[13]!=2||conf[17]!=info[22])return null;
                int iface=-1,mask=0,period=0;
                for(int i=12;i+1<conf.Length && conf[i]>=2 && i+conf[i]<=conf.Length;i+=conf[i]){
                    if(conf[i+1]==4&&conf[i]>=9)iface=conf[i+2];
                    if((iface==2||iface==3)&&conf[i+1]==5&&conf[i]>=7&&(conf[i+2]&128)!=0&&(conf[i+3]&3)==3){
                        int value=conf[i+6];
                        Console.WriteLine("USB speed={0} MI_{1:00} IN={2:X2} bInterval={3}",info[23],iface,conf[i+2],value);
                        if(value==0||value!=period&&mask!=0)return null;
                        period=value;mask|=1<<iface;
                    }
                }
                if(mask!=12 || info[23]!=1 || period>32)return null;
                int ms=1;while(ms*2<=period)ms*=2;
                return (1000.0/ms).ToString("0.##")+" Hz  /  "+ms+" ms";
            }
        }
        internal static string ReadRate(){try{return Rate()??"未识别";}catch{return "未读取";}}
    }
}
