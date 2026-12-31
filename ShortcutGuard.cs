using System;
using System.Runtime.InteropServices;

namespace Bee {
    // A short-lived Print Screen reservation owned by the visible tester window.
    // WM_HOTKEY has no device identity. It is deliberately NOT a test input.
    internal sealed class ShortcutGuard {
        const int PrintId=0x4B98;
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool UnregisterHotKey(IntPtr window,int id);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();

        internal interface Backend {
            int Reserve(IntPtr handle);
            int Release(IntPtr handle);
            bool RegisterInput(IntPtr handle,bool protect);
            bool RemoveInput();
        }
        sealed class Native : Backend {
            public int Reserve(IntPtr handle){
                return RegisterHotKey(handle,PrintId,0x4000,0x2c)?0:Marshal.GetLastWin32Error();
            }
            public int Release(IntPtr handle){
                if(UnregisterHotKey(handle,PrintId))return 0;
                int error=Marshal.GetLastWin32Error();
                return error==1419?0:error;
            }
            public bool RegisterInput(IntPtr handle,bool protect){return Meter.Start(handle,protect);}
            public bool RemoveInput(){return Meter.Stop();}
        }
        readonly Backend api;
        IntPtr owner;
        bool raw;
        internal bool Reserved {get{return owner!=IntPtr.Zero;}}
        internal bool Registered {get{return raw;}}
        internal bool NeedsCleanup {get{return Reserved||raw;}}
        internal int Conflict {get;private set;}
        internal ShortcutGuard():this(new Native()){}
        internal ShortcutGuard(Backend backend){api=backend;}
        internal bool Begin(IntPtr hwnd,bool protect){
            if(hwnd==IntPtr.Zero||!End())return false;
            Conflict=0;
            if(protect){
                Conflict=api.Reserve(hwnd);
                if(Conflict==0)owner=hwnd;
            }
            // Keep tests usable on other keys even if another app has reserved PrtSc.
            try{
                raw=api.RegisterInput(hwnd,protect);
                return raw;
            }finally{if(!raw)End();}
        }
        internal bool End(){
            if(Reserved&&api.Release(owner)==0)owner=IntPtr.Zero;
            if(raw&&api.RemoveInput())raw=false;
            return !NeedsCleanup;
        }
        internal static bool IsPrintHotkey(int msg,long wp,long lp){
            return msg==0x312&&wp==PrintId&&((lp>>16)&0xffff)==0x2c;
        }
        internal static bool LostForeground(int msg,long wp){
            return msg==0x1c&&wp==0 || msg==6&&(wp&0xffff)==0 || msg==0x08 || msg==5&&wp==1;
        }
    }
}
