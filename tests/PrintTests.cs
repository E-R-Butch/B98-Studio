using System;
using System.Linq;

namespace Bee {
    internal static class PrintTests {
        sealed class Fake : ShortcutGuard.Backend {
            internal int taken,released,opened,removed,conflict;
            internal bool inputFail,releaseFail;
            public int Reserve(IntPtr window){taken++;return conflict;}
            public int Release(IntPtr window){released++;return releaseFail?5:0;}
            public bool RegisterInput(IntPtr window,bool protect){opened++;return !inputFail;}
            public bool RemoveInput(){removed++;return true;}
        }
        static void Expect(bool yes,string name){
            if(!yes)throw new Exception(name);
            Console.WriteLine("PASS "+name);
        }
        internal static void Verify(){
            var window=new IntPtr(25);
            var api=new Fake();
            var guard=new ShortcutGuard(api);
            Expect(Meter.Flags(window,true)==0x230&&Meter.Flags(window,false)==0&&Meter.Flags(IntPtr.Zero,true)==1,"foreground-only input flags");
            Expect(guard.Begin(window,true)&&guard.Reserved&&guard.Registered,"Print Screen covered only in active test");
            Expect(guard.End()&&guard.End()&&api.released==1&&api.removed==1,"idempotent end");
            Expect(guard.Begin(window,false)&&!guard.Reserved&&api.taken==1&&guard.End()&&api.released==1,"opt out of protection");
            api.conflict=1409;
            Expect(guard.Begin(window,true)&&!guard.Reserved&&guard.Conflict==1409&&guard.End()&&api.released==1,"another owner's binding is never released");
            api.conflict=0;api.inputFail=true;
            Expect(!guard.Begin(window,true)&&!guard.NeedsCleanup&&api.released==2,"registration rollback on Raw Input failure");
            api.inputFail=false;api.releaseFail=true;
            Expect(guard.Begin(window,true)&&!guard.End()&&guard.NeedsCleanup&&!guard.Registered,"deferred release correctly signalled");
            api.releaseFail=false;
            Expect(guard.End()&&!guard.NeedsCleanup,"release retry");
            Expect(ShortcutGuard.IsPrintHotkey(0x312,0x4B98,0x2c0000)&&!ShortcutGuard.IsPrintHotkey(0x312,0x4B98,0x700000)&&!ShortcutGuard.IsPrintHotkey(0x312,12,0x2c0000),"recognize owned snapshot notification only");
            Expect(ShortcutGuard.LostForeground(0x1c,0)&&ShortcutGuard.LostForeground(6,0x10000)&&ShortcutGuard.LostForeground(5,1)&&ShortcutGuard.LostForeground(8,9)&&!ShortcutGuard.LostForeground(6,1),"deactivation, minimization and focus loss");
            Expect(Meter.ConsumeCommand(0x112,0xf100,0)&&!Meter.ConsumeCommand(0x112,0xf060,0)&&!Meter.ConsumeCommand(255,0,0)&&Meter.ConsumeCommand(0x319,0,0x80000)&&!Meter.ConsumeCommand(0x319,0,0x80080000),"menu and application shortcuts, preserve close, mouse and WM_INPUT");
            var keys=new int[580];
            foreach(var k in Codes.Layout)keys[k.Id]=k.Code;
            var r=new TriggerRun(false);r.Configure(keys,true);r.Start();
            uint now=0;
            Action<int,int,int> emit=(scan,flags,vk)=>{
                var buf=new byte[40];buf[24]=(byte)scan;buf[26]=(byte)flags;buf[30]=(byte)vk;
                Meter.Decode(@"\\?\HID#VID_342D&PID_E494&MI_02#mock",buf,24,(key,down)=>r.Accept(key,down,now));
                now+=40;
            };
            emit(0x2a,2,0xff);emit(0x37,2,0x2c);emit(0x37,2,0x2c);emit(0xb7,3,0x2c);emit(0xaa,3,0x2c);
            Expect(r.TotalDown==1&&r.TotalUp==1&&r.Stats(14).Releases==1,"PrtSc standard packet, ignore pseudo-shift and key repeats");
            foreach(int scan in new[]{0,0x37,0x54}){emit(scan,0,0x2c);emit(scan,1,0x2c);}
            emit(0x37,0,0x6a);emit(0x37,1,0x6a);
            Expect(r.Stats(14).Releases==4&&r.Stats(36).Releases==1&&r.TotalUp==5,"PrtSc variants and separate numpad multiply");
            for(int vk=0x70;vk<=0x7b;vk++){emit(0,0,vk);emit(0,1,vk);}
            Expect(Enumerable.Range(1,12).All(i=>r.Stats(i).Releases==1),"F1 to F12 virtual-key fallback");
        }
    }
}
