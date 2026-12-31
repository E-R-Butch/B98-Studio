using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Bee {
    internal sealed class Hid : IDisposable {
        // Serialize whole VIA transactions across edits, palette reads and Fn
        // checks. Acquired only inside background workers, never on the UI thread.
        internal static readonly object Transaction=new object();
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out int size, ref Guid guid, string instance, int flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid guid, string instance, [Out] char[] list, int len, int flags);
        [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)] static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr sa, uint mode, uint flags, IntPtr template);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle file, out IntPtr data);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, [Out] ushort[] caps);
        [DllImport("hid.dll")] static extern bool HidD_GetProductString(SafeFileHandle file, [Out] byte[] buf, int size);
        [DllImport("hid.dll")] static extern bool HidD_FlushQueue(SafeFileHandle file);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool ReadFile(SafeFileHandle h, IntPtr buf, int size, IntPtr n, IntPtr ov);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool WriteFile(SafeFileHandle h, IntPtr buf, int size, IntPtr n, IntPtr ov);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr ov, out int n, bool wait);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool CancelIoEx(SafeFileHandle h, IntPtr ov);
        [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr CreateEvent(IntPtr sa, bool manual, bool init, string name);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint ms);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        internal static string[] Paths() {
            Guid g; HidD_GetHidGuid(out g);
            for(int retry=0;retry<3;retry++) {
                int size;
                if(CM_Get_Device_Interface_List_SizeW(out size,ref g,null,0)!=0 || size<1) continue;
                var buf=new char[size];
                if(CM_Get_Device_Interface_ListW(ref g,null,buf,size,0)==0)
                    return new string(buf).Split('\0').Where(s=>s.StartsWith(@"\\?\hid#vid_342d&pid_e494&mi_01#",StringComparison.OrdinalIgnoreCase)).ToArray();
            }
            throw new IOException("Windows 无法枚举 HID 接口，请重试。");
        }
        internal readonly string Name;
        internal readonly ushort[] Caps=new ushort[64];
        readonly SafeFileHandle file;
        internal Hid() {
            var list=Paths();
            if(list.Length==0) throw new IOException("未找到 B98。请确认 2.4G 接收器或数据线已连接，唤醒键盘后重试。");
            if(list.Length!=1) throw new IOException("检测到多个 B98 接口，请只连接一把键盘。");
            file=CreateFileW(list[0],0xC0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
            try {
                if(file.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(),"无法打开 B98，请关闭占用设备的驱动或网页后重试。");
                IntPtr data;
                if(!HidD_GetPreparsedData(file,out data)) throw new IOException("读取 HID 描述失败。");
                try { if(HidP_GetCaps(data,Caps)!=0x110000) throw new IOException("无法读取 HID 报告长度。"); }
                finally { HidD_FreePreparsedData(data); }
                var bytes=new byte[256];
                Name=HidD_GetProductString(file,bytes,bytes.Length)?Encoding.Unicode.GetString(bytes).TrimEnd('\0'):"B98";
                HidD_FlushQueue(file);
            } catch { Dispose(); throw; }
        }
        public void Dispose() { if(file!=null) file.Dispose(); }
        void Transfer(byte[] bytes,bool write,uint timeout=1200) {
            IntPtr evt=CreateEvent(IntPtr.Zero,true,false,null);
            if(evt==IntPtr.Zero) throw new Win32Exception();
            IntPtr ov=Marshal.AllocHGlobal(32),buf=Marshal.AllocHGlobal(bytes.Length);
            try {
                Marshal.Copy(new byte[32],0,ov,32);
                Marshal.WriteIntPtr(ov,IntPtr.Size*2+8,evt);
                if(write) Marshal.Copy(bytes,0,buf,bytes.Length);
                bool ok=write?WriteFile(file,buf,bytes.Length,IntPtr.Zero,ov):ReadFile(file,buf,bytes.Length,IntPtr.Zero,ov);
                int error=Marshal.GetLastWin32Error(),n;
                if(!ok && error!=997) throw new Win32Exception(error);
                if(!ok && WaitForSingleObject(evt,timeout)!=0) {
                    CancelIoEx(file,ov);
                    GetOverlappedResult(file,ov,out n,true);
                    throw new TimeoutException("B98 响应超时，请唤醒键盘，检查接收器或数据线并关闭其他键盘驱动。");
                }
                if(!GetOverlappedResult(file,ov,out n,true)) throw new Win32Exception();
                if(n!=bytes.Length){
                    Diagnostics.Log("通信  HID 报告长度异常  预期 "+bytes.Length+" 字节  实际 "+n+" 字节");
                    throw new IOException("HID 报告长度异常。");
                }
                if(!write) Marshal.Copy(buf,bytes,0,n);
            } finally { Marshal.FreeHGlobal(buf); Marshal.FreeHGlobal(ov); CloseHandle(evt); }
        }
        readonly ViaReplies replies=new ViaReplies();
        internal int SkippedReplies {get{return replies.Skipped;}}
        byte[] ReadReport(uint remaining){
            var bytes=new byte[33];
            Transfer(bytes,false,remaining);
            if(bytes[0]!=0){
                Diagnostics.Log("通信  HID 报告 ID 异常  预期 00  实际 "+bytes[0].ToString("X2"));
                throw new IOException("报告 ID 异常。");
            }
            return bytes.Skip(1).ToArray();
        }
        internal byte[] Exchange(params byte[] payload) {
            if(Caps[2]!=33 || Caps[3]!=33 || payload.Length>32) throw new IOException("设备报告长度不符合 B98 协议。");
            var bytes=new byte[33]; Array.Copy(payload,0,bytes,1,payload.Length);
            // Only the VIA collection is open here. Never flush after sending:
            // a fast reply may already be waiting when WriteFile completes.
            bool sent=false;
            try{
                HidD_FlushQueue(file);
                Transfer(bytes,true);sent=true;
                return replies.Receive(payload,ReadReport);
            }catch(Exception e){
                Diagnostics.Log("通信  "+(sent?"接收":"发送")+"失败  命令 "+ViaReplies.Describe(payload)+"  "+Diagnostics.Error(e));
                throw;
            }
        }
    }
}
