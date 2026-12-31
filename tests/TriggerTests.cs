using System;
using System.Linq;
namespace Bee {
    internal static class TriggerTests {
        static void Check(bool pass,string label){
            if(!pass)throw new Exception(label);
            Console.WriteLine("PASS "+label);
        }
        internal static void Verify(){
            var combo=new TriggerRun(false);
            int[] map=new int[580];
            foreach(var k in Codes.Layout)map[k.Id]=k.Code;
            Check(combo.Configure(map,true)&&combo.Size==101&&combo.Stats(105).Sampled&&combo.Stats(18).Sampled&&combo.Stats(17)==null,"knob: 99 Windows outputs plus Fn and encoder press");
            Check(combo.Configure(map,false)&&combo.Size==101&&combo.Stats(17)!=null,"End: 100 Windows outputs plus Fn");
            Check(Meter.Code(28,0)==40&&Meter.Code(28,2)==88&&Meter.Code(29,0)==224&&Meter.Code(29,2)==228&&Meter.Code(42,0)==225&&Meter.Code(54,0)==229,"Enter and modifiers");
            Check(Meter.Code(72,0)==96&&Meter.Code(72,2)==82&&Meter.Code(77,2)==79&&Meter.Code(53,2)==84&&Meter.Code(55,2)==70,"navigation keys and numpad");
            Check(Meter.Code(29,4)==0&&Meter.Code(255,0)==0&&Meter.Code(-1,0)==0&&Meter.Code(42,2)==0,"E1, fake shift and errors excluded");
            const string prefix=@"\\?\HID#VID_342D&PID_E494&MI_";
            Check(Meter.IsB98(prefix+"02#x")&&Meter.IsB98(prefix.ToLowerInvariant()+"03&Col01#x")&&!Meter.IsB98(prefix+"01#x")&&!Meter.IsB98(prefix+"030#x")&&!Meter.IsB98(prefix.Replace("E494","E495")+"02#x")&&!Meter.IsB98(""),"B98 keyboard collections only");
            int makes=0,breaks=0;
            Action<int,bool> sample=(code,down)=>{if(code!=88)throw new Exception("unexpected key");if(down)makes++;else breaks++;};
            var bytes=new byte[40];bytes[24]=28;bytes[26]=2;bytes[30]=13;
            Meter.Decode(prefix+"02#example",bytes,24,sample);
            bytes[26]=3;Meter.Decode(prefix+"03&Col01#example",bytes,24,sample);
            Meter.Decode(prefix+"01#other",bytes,24,sample);
            Meter.Decode(prefix+"03&Col01#example",bytes,25,sample);
            bytes[30]=255;Meter.Decode(prefix+"02#example",bytes,24,sample);
            Check(makes==1&&breaks==1,"raw packet offsets and flags");
            Check(combo.Accept(4,true,0)==-1,"idle input ignored");
            combo.Start();
            Check(combo.Accept(4,false,0)<0,"orphan release ignored");
            int a=combo.Accept(4,true,100);
            for(uint time=200;time<5000;time+=20)combo.Accept(4,true,time);
            Check(a==58&&combo.TotalDown==1&&combo.TotalUp==0&&combo.Completed==0&&combo.FastCount==0,"held key repeat filtered");
            combo.Accept(5,true,4000);combo.Accept(5,false,4100);combo.Accept(4,false,5000);
            Check(combo.Completed==2&&combo.Stats(a).LastHold==4900&&combo.Stats(82).LastHold==100,"independent chord timing");
            combo.Accept(4,true,5030);combo.Accept(4,false,5100);
            combo.Accept(4,true,5131);combo.Accept(4,false,5180);
            Check(combo.FastCount==1&&combo.Stats(a).MinGap==30&&combo.Stats(a).LastGap==31,"threshold boundary and last gap");
            combo.Threshold=20;Check(combo.FastCount==0,"recalculate at a different threshold");
            combo.Accept(4,true,5500);combo.Stop(false);combo.Accept(4,false,5510);
            Check(!combo.Stats(a).Held&&combo.Interrupted==1&&combo.TotalDown==5&&combo.TotalUp==4,"focus loss does not invent a key-up");
            combo.Start();combo.Accept(4,true,5511);combo.Accept(4,false,5555);
            Check(combo.FastCount==0&&combo.Completed==2,"pause clears timing continuity");
            Check(!combo.Configure(map,false)&&combo.Completed==2,"same mapping keeps progress");
            combo.Stop(false);combo.Reset();
            Check(!combo.Running&&combo.Completed==0&&combo.TotalDown==0&&combo.Interrupted==0&&combo.FastCount==0,"reset");
            map[58]=5;combo.Configure(map,true);
            Check(combo.Stats(58)==null&&combo.Stats(82)==null&&combo.Size==99,"duplicate binding not double credited");
            map[58]=4;map[82]=0x105;combo.Configure(map,true);
            Check(combo.Stats(58)!=null&&combo.Stats(82)==null&&combo.Size==100,"unsupported composite excluded");
            map[82]=5;
            var single=new TriggerRun(true);single.Configure(map,true);single.Select(58);
            single.Start();
            Check(!single.Select(82)&&single.Accept(5,true,1)<0,"fixed target rejects other keys");
            for(uint i=0;i<11;i++){single.Accept(4,true,200*i);single.Accept(4,false,200*i+100);}
            single.Stop(true);
            Check(single.Finished&&single.TotalUp==single.Goal+1,"over-target count retained");
            single.Start();Check(single.TotalUp==0&&!single.Finished,"restart after comparison");
            single.Accept(4,true,uint.MaxValue-3);single.Accept(4,false,10);
            Check(single.Current.LastHold==14,"millisecond timestamp wrap");
            single.Stop(true);single.Select(82);
            Check(single.TotalDown==0&&single.Selected==82,"switching target resets just the single run");
            var all=new TriggerRun(false);all.Configure(map,true);all.Start();uint tick=1;
            foreach(var k in Codes.Layout.Where(k=>k.Id!=17)){
                all.Accept(map[k.Id],true,tick++);all.Accept(map[k.Id],false,tick++);
            }
            Check(all.Completed==99&&all.TotalUp==99&&all.FastCount==0,"complete B98 base layout");
            Check(all.ObserveFn(true,500)&&all.FnPreheld,"Fn already held on start");
            Check(all.FnPreheld&&!all.FnReady&&all.TotalDown==99,"no synthetic Fn make");
            all.ObserveFn(false,600);
            Check(all.FnReady&&!all.FnPreheld&&all.Completed==99,"first Fn release arms input only");
            all.ObserveFn(true,700);all.ObserveFn(true,720);all.ObserveFn(false,1636);
            Check(all.Completed==100&&all.TotalUp==100&&all.Stats(105).LastHold==936,"Fn adds one full press alongside 99 other positions");
            all.ObserveFn(true,1638);all.ObserveFn(false,1682);
            Check(all.FastCount==0&&!all.Stats(105).HasGap,"Fn excluded from short gap scoring");
            all.ObserveFn(true,1780);all.Stop(false);
            Check(!all.ObserveFn(false,1820)&&all.Stats(105).Releases==2&&all.Interrupted==1,"late Fn release ignored on stop");
            all.Start();all.ObserveFn(false,2100);all.ObserveFn(true,2340);all.FailFn();
            Check(all.FnFailed&&!all.Stats(105).Held&&!all.ObserveFn(false,2450)&&all.Completed==100,"failure preserves existing completions");
            single.Start();Check(!single.UsesFn&&!single.ObserveFn(true,2700),"ordinary single key never polls Fn");
            single.Stop(true);single.Select(105);single.Start();
            Check(single.UsesFn&&single.Accept(4,true,2700)<0&&single.Accept(0x5221,true,2700)<0,"dedicated Fn ignores other keys and ordinary raw codes");
            for(uint i=1;i<20;i++)single.ObserveFn(false,30*i);
            Check(single.TotalUp==0&&single.Completed==0,"constant zero cannot pass");
            single.Stop(true);map[105]=58;single.Configure(map,true);
            Check(!single.PhysicalFn&&single.Stats(105)==null,"Fn remapped to a duplicate binding");
            map[105]=104;single.Configure(map,true);
            Check(!single.PhysicalFn,"non-Fn binding not double counted");
            byte[] packet=new byte[32];packet[0]=2;packet[1]=3;packet[2]=5;packet[4]=4;
            var protocol=new Protocol(request=>{
                if(!request.SequenceEqual(new byte[]{2,3,5}))throw new Exception("incorrect Fn row");
                return (byte[])packet.Clone();
            });
            Check(protocol.ReadFn(),"Fn fixed bit decoded");
            packet[4]=0xfb;packet[3]=7;packet[5]=255;
            Check(!protocol.ReadFn(),"all neighbouring bits ignored");
            packet[2]=0;bool bad=false;
            try{protocol.ReadFn();}catch(System.IO.IOException){bad=true;}
            Check(bad,"wrong row rejected");
            packet[0]=255;bad=false;
            try{protocol.ReadFn();}catch(NotSupportedException){bad=true;}
            Check(bad,"unavailable matrix not reported as released");
        }
    }
}
