using System;

namespace Bee {
    internal static class RolloverProofTests {
        static readonly int[] Keys={4,22,7,9,13,14,15};
        static int[] Layout(){
            var map=new int[580];
            foreach(var key in Codes.Layout)map[key.Id]=map[232+key.Id]=key.Code;
            return map;
        }
        static void Pass(bool ok,string label){
            if(!ok)throw new Exception(label);
            Console.WriteLine("PASS rollover "+label);
        }
        static void Set(RolloverProof p,int mask,bool pressed){
            for(int i=0;i<7;i++)if((mask&(1<<i))!=0)p.Input(Keys[i],pressed);
        }
        static void Hold(RolloverProof p,int mask,uint start){
            for(uint t=0;t<=300;t+=50)p.Sample(mask,unchecked(start+t));
        }
        static RolloverProof Start(int keys){
            var p=new RolloverProof(Layout());
            p.Sample(0,1);
            Set(p,keys,true);
            return p;
        }
        internal static void Verify(){
            var m=Layout();
            var p=new RolloverProof(m);
            Pass(p.Supported&&!p.Ready&&!new RolloverProof(null).Supported&&
                 !new RolloverProof(new int[300]).Supported,"requires a complete pair of base layers");
            foreach(int index in new[]{58,65,232+59,232+66,10,232+114}){
                m=Layout();m[index]=index==10||index==232+114?4:0;
                if(new RolloverProof(m).Supported)throw new Exception("ambiguous index "+index);
            }
            Pass(true,"remaps and duplicate outputs on either base layer blocked");
            Set(p,127,true);Hold(p,127,10);p.Sample(0,350);
            Pass(!p.Ready&&p.Result==0,"keys already held at launch are ignored");
            Set(p,127,false);p.Sample(0,370);
            Pass(p.Ready&&p.Down==0&&p.Physical==0,"both streams clear before arming");

            for(int mask=0;mask<128;mask++){
                p=Start(mask);Hold(p,127,10);
                int count=0;
                for(int bit=0;bit<7;bit++)if((mask&(1<<bit))!=0)count++;
                if(p.Down!=mask||p.Physical!=127||p.Result!=(count<6?0:count))
                    throw new Exception("bad mask "+mask);
            }
            Pass(true,"all 128 Windows masks, including every missing-key position");
            p=Start(127);Hold(p,63,10);
            Pass(p.Result==0&&p.Physical==63,"seven Windows outputs alone cannot prove the chord");
            p=Start(63);
            for(uint t=10;t<=260;t+=50){p.Input(4,true);p.Sample(127,t);}
            p.Sample(127,309);
            Pass(p.Result==0,"held under 300 ms");
            p.Input(4,true);p.Sample(127,310);p.Input(15,true);p.Sample(0,350);
            Pass(p.Result==6&&p.Physical==127&&p.Down==63,"repeats ignored and evidence frozen after result");
            p=Start(63);p.Sample(127,10);p.Sample(127,110);p.Sample(127,210);
            p.Input(15,true);p.Sample(127,310);
            Pass(p.Result==0,"late seventh event restarts the stability window");
            Hold(p,127,320);Pass(p.Result==7,"late event can resolve to seven");
            p=Start(127);p.Sample(127,1);p.Sample(127,101);p.Sample(127,201);
            p.Input(4,false);p.Input(4,true);p.Sample(127,301);
            Pass(p.Result==0,"intervening break and make cancel candidate");
            p.Sample(127,401);p.Sample(126,451);p.Sample(127,501);p.Sample(127,601);
            Pass(p.Result==0,"matrix change cancels candidate");
            p.Sample(127,702);p.Sample(127,802);
            Pass(p.Result==0,"long sampling gap cannot bridge the hold");
            Hold(p,127,850);Pass(p.Result==7,"fresh continuous samples complete a retry");

            p=Start(127);p.Sample(255,10);Hold(p,127,100);
            Pass(!p.Ready&&p.Physical==127&&p.Result==0,"non-target physical key blocks until a clean release");
            p=Start(127);p.Input(225,true);p.Input(225,true);p.Input(44,true);p.Input(225,false);
            Set(p,127,false);p.Sample(0,50);
            Pass(!p.Ready,"other Windows keys must all be released");
            p.Input(44,false);p.Sample(0,100);Set(p,127,true);Hold(p,127,120);
            Pass(p.Result==7,"modifiers and repeats do not contaminate retry");
            p=Start(63);p.Input(15,false);Hold(p,127,100);
            Pass(!p.Ready&&p.Result==0,"unpaired break never counted as a missed seventh key");
            p=Start(127);Hold(p,127,uint.MaxValue-164);
            Pass(p.Result==7,"unsigned sample time wraps cleanly");
        }
    }
}
