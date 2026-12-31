using System;
using System.Linq;
using System.IO;
namespace Bee {
    internal static class DialTests {
        const string device=@"\\?\HID#VID_342D&PID_E494&MI_03&Col02#test";
        static void Pass(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
        static byte[] Packet(params int[] reports){
            byte[] v=new byte[8+reports.Length*3];v[0]=3;v[4]=(byte)reports.Length;
            for(int i=0;i<reports.Length;i++){
                v[8+i*3]=3;v[9+i*3]=(byte)reports[i];v[10+i*3]=(byte)(reports[i]>>8);
            }
            return v;
        }
        internal static void Verify(){
            var map=new int[580];foreach(var k in Codes.Layout)map[k.Id]=k.Code;map[114]=169;map[115]=170;
            var dial=new DialStats();dial.Configure(map,true);
            var input=new DialInput();
            Action<int,bool> count=(key,down)=>dial.Input(key,down,true);
            Action<int[]> emit=usages=>{
                byte[] batch=Packet(usages);input.Decode(device,batch,0,batch.Length,count);
            };
            emit(new[]{0xea,0xea,0,0xea,0,0xe9,0,0xe2,0});
            Pass(dial.Count(115)==2&&dial.Count(114)==1&&dial.Total==3,"two distinct identical pulses, mixed batch, press not counted as turn");
            emit(new[]{0xea,0xe9,0xea,0xe9,0});
            Pass(dial.Total==7&&dial.Last==114,"direct reversals without intervening zero report");
            var batch0=Packet(0xe9,0);
            input.Decode(device.Replace("342D","1234"),batch0,0,batch0.Length,count);
            input.Decode(device.Replace("Col02","Col03"),batch0,0,batch0.Length,count);
            input.Decode(device,batch0,0,batch0.Length-1,count);
            batch0[8]=2;input.Decode(device,batch0,0,batch0.Length,count);
            Pass(dial.Total==7,"other keyboard and truncated or unrelated reports filtered");
            dial.FnHeld=true;emit(new[]{0xe9,0});dial.FnHeld=false;
            Pass(dial.Total==7,"Fn layer shortcuts suppressed while Fn is detected");
            dial.Clear();emit(new[]{0xea});input.End();dial.Pause();emit(new[]{0xea,0});
            Pass(dial.Total==2,"fresh edge on restart after interrupted pulse");
            map[114]=170;map[115]=169;dial.Configure(map,true);emit(new[]{0xe9,0});
            Pass(dial.Count(115)==1&&dial.Count(114)==0,"changed binding follows firmware slot");
            Codes.FlipDial=true;
            Pass(Codes.LeftSlot==114&&Codes.RightSlot==115&&Codes.Pos(114)=="逆时针"&&dial.Count(Codes.RightSlot)==1,"calibration changes labels without rewriting raw slots");
            Codes.FlipDial=false;
            map[115]=170;dial.Configure(map,true);emit(new[]{0xea,0});
            Pass(dial.Total==0&&dial.Issue(115)!=null&&dial.Issue(114)!=null,"same bindings ambiguous");
            map[114]=4;map[115]=0;dial.Configure(map,true);
            Pass(dial.Input(4,true,false)<0&&dial.Issue(115)!=null,"key collision and disabled direction");
            map[114]=0x109;map[115]=174;dial.Configure(map,true);emit(new[]{0xcd,0});
            Pass(dial.Issue(114)!=null&&dial.Count(115)==1,"unsupported shortcut, supported media play/pause");
            map[114]=101;map[115]=231;dial.Configure(map,true);
            Pass(dial.Input(231,true,false)==115&&dial.Input(231,true,false)<0&&dial.Count(115)==1,"unique keyboard binding and repeat filtering");
            dial.Configure(map,false);
            Pass(dial.Issue(114)!=null&&dial.Total==0&&dial.Input(231,true,false)<0,"End layout ignores turns");
            map[114]=169;map[115]=170;
            var run=new TriggerRun(false);run.Configure(map,true);run.Start();
            run.ObserveDial(true,0);run.ObserveDial(false,100);
            Pass(run.DialReady&&run.TotalUp==0&&run.TotalDown==0,"ignore button held at start");
            run.ObserveDial(true,110);run.ObserveDial(true,150);run.ObserveDial(false,831);
            Pass(run.Stats(18).LastHold==721&&run.TotalUp==1&&run.TotalDown==1&&run.Completed==1,"physical press, hold and release");
            run.ObserveDial(true,835);run.ObserveDial(false,1400);
            Pass(run.FastCount==0&&run.Stats(18).Releases==2,"no chatter judgment from sampled switch");
            run.ObserveDial(true,1402);run.Stop(false);
            Pass(!run.ObserveDial(false,1500)&&run.Interrupted==1&&!run.Stats(18).Held,"pause while held");
            run.Start();run.ObserveDial(false,1600);run.ObserveDial(true,2000);run.FailDial();
            Pass(!run.Stats(18).Held&&run.DialFailed&&run.Stats(18).Releases==2,"read failure preserves completed events");
            run.Stop(false);run.Configure(map,false);run.Start();
            Pass(!run.UsesDial&&!run.ObserveDial(true,3000)&&run.Stats(18)==null&&run.Stats(17)!=null,"end and knob are distinct switches");
            var response=new byte[32]; response[0]=2;response[1]=3;
            var proto=new Protocol(q=>{if(!q.SequenceEqual(new byte[]{2,3,0}))throw new Exception("bad offset");return (byte[])response.Clone();});
            response[3]=4;response[19]=4;
            Pass(proto.ReadControls(false)==2&&proto.ReadControls(true)==3,"encoder and Fn in one device transaction");
            response[3]=3;response[19]=0xfb;response[4]=255;response[5]=255;
            Pass(proto.ReadControls(true)==0,"nearby End and other bits ignored");
            response[2]=5;
            try{proto.ReadControls(true);throw new Exception("wrong row accepted");}catch(IOException){Pass(true,"malformed header rejected");}
        }
    }
}
