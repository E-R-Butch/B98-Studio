using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
namespace Bee {
    internal class Sim {
        internal Profile active;
        internal int writes,saves;
        internal bool failLed,unplug,wrong,ack,err;
        internal int requested=-1;
        internal Sim(Profile orig){active=orig.Copy();}
        internal byte[] Packet(params byte[] q){
            var r=new byte[32];Array.Copy(q,r,q.Length);
            int key=r[1]*116+((q[0]==20||q[0]==21)?114+r[3]:r[2]*19+r[3]);
            if(unplug&&writes>0)throw new IOException("unplug");
            switch(q[0]){
                case 1:r[2]=(byte)(wrong?13:12);break;
                case 17:r[1]=5;break;
                case 18:
                    for(int j=0;j<r[3];j+=2){
                        int x=(r[1]*256+r[2]+j)/2;
                        int code=active.Map[x/114*116+x%114];
                        r[j+4]=(byte)(code>>8);r[j+5]=(byte)code;
                    }
                    break;
                case 20:case 4:
                    r[4]=(byte)(active.Map[key]>>8);r[5]=(byte)active.Map[key];break;
                case 5:case 21:
                    writes++;if(!ack)active.Map[key]=r[4]*256+r[5];else ack=false;
                    if(err){err=false;r[0]=255;}
                    break;
                case 8:
                    if(r[1]==0&&r[2]==3){
                        if(r[4]==2&&r[5]==2){r[6]=255;r[7]=85;}
                        break;
                    }
                    r[3]=active.RGB[r[2]-1];if(r[2]==4)r[4]=active.RGB[4];break;
                case 7:
                    if(r[2]==2)requested=q[3];
                    if((r[2]==1||r[2]==4)&&active.RGB[1]==0)throw new IOException("HSV while disabled");
                    writes++;active.RGB[r[2]-1]=r[3];
                    if(r[2]==4)active.RGB[4]=r[4];
                    if(failLed){failLed=false;active.RGB[r[2]-1]=17;}
                    break;
                case 9:saves++;break;
                default:throw new Exception("unexpected packet");
            }
            return r;
        }
    }
    internal class TestCases {
        static void Check(bool yes,string what){if(!yes)throw new Exception(what);Console.WriteLine("PASS "+what);}
        static bool Reject(Action a){try{a();return false;}catch(IOException e){Console.WriteLine("Expected: "+e.Message.Split('\n')[0]);return true;}}
        static byte[] Reply(params byte[] header){
            var r=new byte[32];Array.Copy(header,r,header.Length);return r;
        }
        static void TestReplies(){
            var reader=new ViaReplies();
            var enc=new byte[]{20,0,0,1};var key=new byte[]{4,0,5,1};
            reader.Receive(enc,t=>Reply(20,0,0,1,0,170));
            int n=0;uint prior=1200;
            var correct=reader.Receive(key,t=>{
                if(t>prior||t==0)throw new Exception("reply budget");
                prior=t;n++;return n<3?Reply(20,0,0,1,0,170):Reply(4,0,5,1,0,227);
            });
            Check(n==3&&correct[5]==227&&reader.Skipped==2,"late duplicate encoder responses skipped within one request");
            n=0;
            var next=reader.Receive(new byte[]{4,0,5,2},t=>++n==1?Reply(4,0,5,1,0,227):Reply(4,0,5,2,0,226));
            Check(n==2&&next[5]==226,"same command with different key address");
            n=0;
            var matrix=new byte[]{2,3,0};
            reader.Receive(matrix,t=>Reply(2,3,0));
            reader.Receive(matrix,t=>{n++;return Reply(2,3,0);});
            Check(n==1,"consecutive equal switch reports remain valid");
            n=0;
            Check(Reject(()=>reader.Receive(enc,t=>{n++;return Reply(2,3,0);}))&&n==7,"persistent stale replies stop at bound");
            n=0;
            Check(reader.Receive(enc,t=>{n++;return Reply(255);})[0]==255&&n==1,"explicit firmware errors not swallowed");
            Check(Reject(()=>reader.Receive(key,t=>new byte[31])),"short reply rejected");
            n=0;
            Check(reader.Receive(key,t=>{n++;return Reply(9,3);})[0]==9&&n==1,"foreign response left to protocol validation");
        }
        static void TestWinLock(string folder){
            var p=new Profile(new int[580],new byte[]{177,23,102,0,255});
            foreach(var k in Codes.Layout)p.Map[k.Id]=k.Code;
            p.Map[212]=0x700B;p.Map[328]=226;p.Map[329]=227;p.Map[444]=0x7201;
            var draft=p.Copy();
            draft.Map[82]=0x106;draft.Map[198]=0x7011;draft.RGB[2]=55;
            var beforeDraft=draft.Copy();
            var locked=WinKeyLock.Target(p,draft);
            Check(p.KeyDiff(locked).SequenceEqual(new[]{96})&&locked.Map[96]==0&&p.Map[96]==227&&
                locked.RGB.SequenceEqual(p.RGB)&&draft.Diff(beforeDraft)==0,"Win lock changes only the Windows left GUI slot");
            var device=new Sim(p);
            int exchanges=0;
            Protocol channel=new Protocol(q=>{
                exchanges++;
                if(!(new byte[]{1,17,4,5}).Contains(q[0]))throw new Exception("unnecessary full configuration query");
                if(q[0]==5&&(q[1]!=0||q[2]!=5||q[3]!=1))throw new Exception("wrong Win key address");
                if(q[0]==7||q[0]==9||q[0]==21)throw new Exception("unrelated write");
                return device.Packet(q);
            });
            string backups=Path.Combine(folder,"lock");
            var installed=WinKeyLock.Apply(channel,p,locked,backups);
            Check(exchanges==14,"Win switch uses 14 transactions without a full scan");
            Check(device.writes==1&&installed.Map[96]==0&&installed.Map[212]==0x700B&&
                installed.Map[328]==226&&installed.Map[329]==227,"Win lock preserves Fn + Win and Mac modifiers");
            Check(Profile.Load(Directory.GetFiles(backups,"*.b98").Single()).Diff(p)==0,"pre-lock backup contains the original map");
            var reconnect=Profile.Read(new Protocol(device.Packet));
            Check(reconnect.Map[96]==0&&reconnect.Diff(locked)==0,"Win lock state derived on reconnect");
            var restore=WinKeyLock.Target(reconnect,reconnect.Copy());
            Check(WinKeyLock.Apply(channel,reconnect,restore,Path.Combine(folder,"unlock")).Diff(p)==0&&device.writes==2,
                "Win unlock restores original profile with one write");
            draft.Map[96]=4;
            Check(Reject(()=>WinKeyLock.Target(p,draft))&&draft.Map[96]==4,"Win draft conflict never overwritten");
            var custom=p.Copy();custom.Map[96]=0x806;
            Check(Reject(()=>WinKeyLock.Target(custom,custom.Copy()))&&custom.Map[96]==0x806,"custom binding preserved");
            var failed=new Sim(p);failed.err=true;
            Check(WinKeyLock.Apply(new Protocol(failed.Packet),p,locked,Path.Combine(folder,"failed")).Diff(locked)==0&&failed.writes==1,
                "lost acknowledgement after successful Win lock is reconciled without writing twice");
            var delayed=new Sim(p);int afterWrite=0;
            var flaky=new Protocol(q=>{
                var r=delayed.Packet(q);
                if(delayed.writes>0){
                    afterWrite++;
                    if(afterWrite==1)throw new TimeoutException();
                    if(afterWrite==2)return Reply(20,0,0,1);
                    if(afterWrite==5)return Reply(4,0,5,1,0,227);
                }
                return r;
            });
            Check(WinKeyLock.Apply(flaky,p,locked,Path.Combine(folder,"late")).Diff(locked)==0&&delayed.writes==1,
                "late read and stale first value after write timeout need two matching reads");
            var rejected=new Sim(p);rejected.ack=true;
            Check(WinKeyLock.Apply(new Protocol(rejected.Packet),p,locked,Path.Combine(folder,"denied")).Diff(p)==0&&rejected.writes==1,
                "unchanged Win state is reflected without blind retry");
            var lost=new Sim(p);lost.unplug=true;
            Check(Reject(()=>WinKeyLock.Apply(new Protocol(lost.Packet),p,locked,Path.Combine(folder,"unplug")))&&lost.writes==1,
                "lost connection never claims successful Win lock");
            var stale=new Sim(p);stale.active.Map[96]=225;
            Check(Reject(()=>WinKeyLock.Apply(new Protocol(stale.Packet),p,locked,Path.Combine(folder,"stale")))&&stale.writes==0,
                "recheck live Win binding before writing");
            var unrelated=locked.Copy();unrelated.Map[20]=4;
            Check(Reject(()=>WinKeyLock.Apply(channel,p,unrelated,folder))&&device.writes==2,"Win transaction rejects extra changes");
        }
        static void Main(string[] args){
            DiagnosticsTests.Verify(Path.Combine(Path.GetDirectoryName(args[0]),"log"));
            TriggerTests.Verify();
            DialTests.Verify();
            PrintTests.Verify();
            string folder=args[0];Directory.CreateDirectory(folder);
            TestReplies();
            RolloverProofTests.Verify();
            RolloverTests.Verify(Path.Combine(Path.GetDirectoryName(folder),"nk"));
            TestWinLock(Path.Combine(Path.GetDirectoryName(folder),"win"));
            Check(Diagnostics.Recent().Contains("已过滤重复应答")&&Diagnostics.Recent().Contains("写入应答异常")&&
                Diagnostics.Recent().Contains("已确认禁用"),"Win recovery and duplicate response logged");
            var lines=File.ReadAllLines(args[1]);
            var original=new Profile(lines[0].Split(',').Select(int.Parse).ToArray(),lines[1].Split(',').Select(byte.Parse).ToArray());
            var goal=original.Copy();goal.Map[4]=0x7013;goal.Map[114]=0xAA;goal.Map[3*116+82]=0x7011;goal.Map[579]=0xA9;
            goal.RGB=new byte[]{120,5,60,55,22};
            Sim sim=new Sim(original);
            Func<Profile> apply=()=>Profile.Apply(new Protocol(sim.Packet),original,goal,Path.Combine(folder,Guid.NewGuid().ToString("N")));
            var result=apply();
            Check(sim.saves==1&&sim.writes==8&&result.Diff(goal)==0,"key/encoder/brightness/mode/speed/colour and save");
            Check(Profile.Load(Directory.GetFiles(folder,"*.b98",SearchOption.AllDirectories).Single()).Diff(original)==0,"pre-write backup");
            string restoreFolder=Path.Combine(folder,"restore");
            Check(Profile.Apply(new Protocol(sim.Packet),goal,original,restoreFolder).Diff(original)==0,"restore");
            var bad=original.Pack();bad[42]^=4;File.WriteAllBytes(folder+"/bad.b98",bad);
            Check(Reject(()=>Profile.Load(folder+"/bad.b98")),"damaged backup");
            sim=new Sim(original);sim.wrong=true;
            Check(Reject(()=>apply())&&sim.writes==0,"wrong firmware");
            sim=new Sim(original);sim.active.RGB[0]=58;
            Check(Reject(()=>apply())&&sim.writes==0,"concurrent change");
            sim=new Sim(original);sim.ack=true;
            Check(Reject(()=>apply())&&sim.active.Diff(original)==0,"ack without change");
            sim=new Sim(original);sim.err=true;
            Check(Reject(()=>apply())&&sim.active.Diff(original)==0,"lost ack and rollback");
            sim=new Sim(original);sim.failLed=true;
            Check(Reject(()=>apply())&&sim.active.Diff(original)==0&&sim.saves==0,"bad lighting readback, rollback all");
            sim=new Sim(original);sim.unplug=true;int prev=Directory.GetFiles(folder,"*.b98",SearchOption.AllDirectories).Length;
            Check(Reject(()=>apply())&&Directory.GetFiles(folder,"*.b98",SearchOption.AllDirectories).Length==prev+1,"disconnect preserves backup");
            sim=new Sim(original);goal=original.Copy();goal.Map[4]=0x7C03;goal.Map[4*116]=0;
            Check(original.BindingNotes(goal).Contains("出厂重置")&&apply().Diff(goal)==0&&sim.writes==2,
                "bind reset and remove boot assignment using only key writes");
            Check(goal.BindingNotes(original).Contains("引导模式")&&
                Profile.Apply(new Protocol(sim.Packet),goal,original,Path.Combine(folder,"restore-boot")).Diff(original)==0,
                "restore original boot assignment from profile");
            var functions=new[]{0x7E00,0x7E01,0x7E02,0x7E05,0x5200,0x5202,0x7E07,0x7E0B,0x7E4A,
                0x7E4B,0x7E4C,0x7E53,0x7E08,0x7E09,0x7E56,0x7C00,0x7C03};
            Check(functions.All(c=>Codes.Items.SelectMany(g=>g).Count(x=>x==c)==1),"all 17 special functions selectable exactly once");
            Check(Codes.Name(0x7E08)=="全键白光测试"&&Codes.Short(0x7E08)=="白光测试"&&
                functions.Count(Codes.UnknownFunction)==2,"white test identified and two unknown functions");
            var factory=original.Copy();
            factory.Map[194]=factory.Map[426]=0x7E56;factory.Map[504]=0x7E09;
            var reassigned=factory.Copy();
            reassigned.Map[194]=4;reassigned.Map[426]=5;reassigned.Map[504]=0x7C03;
            factory.Validate(reassigned);reassigned.Validate(factory);
            var caution=factory.BindingNotes(reassigned);
            Check(caution.Contains("建议保留原绑定")&&caution.Contains("出厂重置")&&caution.Contains("0x7E09")&&
                caution.Contains("0x7E56")&&caution.IndexOf("0x7E56")==caution.LastIndexOf("0x7E56"),"original unknown mappings warned once alongside maintenance");
            Check(reassigned.BindingNotes(factory).Contains("建议保留原绑定")&&factory.Summary(reassigned).Contains("未知功能 0x7E56"),
                "reassigning unknown codes in backup preview and confirmation");
            var lighting=factory.Copy();lighting.Map[511]=0x7E08;
            Check(factory.BindingNotes(lighting)==""&&factory.BindingNotes(factory)=="","white test and unchanged unknown codes do not warn");
            var positions=Enumerable.Range(0,580).Where(Codes.Editable).ToArray();
            Check(positions.Length==520&&Enumerable.Range(0,5).All(l=>Codes.Layout.All(k=>Codes.Editable(116*l+k.Id))&&
                Codes.Editable(116*l+114)&&Codes.Editable(116*l+115))&&!Codes.Editable(-1)&&!Codes.Editable(580),
                "all five layers, both layouts and both encoder directions");
            var special=original.Copy();
            for(int i=0;i<positions.Length;i++)special.Map[positions[i]]=functions[i%functions.Length];
            special.Map[116+39]=0x7EFA;
            var ordinary=special.Copy();
            foreach(var i in positions)ordinary.Map[i]=4;
            var sim2=new Sim(special);
            var allBackup=Path.Combine(folder,"all-bindings");
            Check(Profile.Apply(new Protocol(sim2.Packet),special,ordinary,allBackup).Diff(ordinary)==0&&
                sim2.writes==positions.Length&&sim2.saves==0,"replace special and unknown assignments on every position");
            var previous=Profile.Load(Directory.GetFiles(allBackup,"*.b98").Single());
            Check(Profile.Apply(new Protocol(sim2.Packet),ordinary,previous,Path.Combine(folder,"restore-all")).Diff(special)==0&&
                sim2.writes==2*positions.Length&&sim2.saves==0,"backup restores all 520 bindings, including unknown OEM codes");
            var lost=new Sim(special);lost.err=true;
            Check(Reject(()=>Profile.Apply(new Protocol(lost.Packet),special,ordinary,Path.Combine(folder,"undo-special")))&&
                lost.active.Diff(special)==0,"lost acknowledgement restores original vendor binding");
            sim=new Sim(original);
            goal=original.Copy();goal.Map[69]=4;
            Check(Reject(()=>apply())&&sim.writes==0,"empty matrix cell is not a key");
            goal=original.Copy();goal.Map[15]=65536;
            Check(Reject(()=>apply())&&sim.writes==0&&!Codes.ValidKeycode(-1),"reject out-of-range keycodes");
            goal=original.Copy();goal.Map[82]=0x109;apply();
            Check(sim.saves==0&&sim.writes==1,"no lighting writes on key-only change");
            Check(Codes.Effects.Length==46&&Codes.Name(0x7013)=="切换全键无冲","mode/command catalog");
            Check(LayerKeys.Name(2,226)=="左 Option"&&LayerKeys.Name(3,227)=="左 Command"&&
                LayerKeys.Name(3,230)=="右 Option"&&LayerKeys.Name(2,231)=="右 Command","Mac HID modifier names");
            Check(LayerKeys.Name(2,0x106)=="Ctrl+C"&&LayerKeys.Name(2,0x806)=="Cmd+C"&&
                LayerKeys.Name(0,0x806)=="Win+C"&&LayerKeys.Name(3,0x700B).Contains("GUI"),"raw mappings retain actual modifiers");
            var presets=LayerKeys.Options(2,7);
            Check(presets.Contains(0x806)&&presets.Contains(0x819)&&presets.Contains(0xA21)&&presets.Contains(0x914)&&
                presets.Distinct().Count()==presets.Count&&presets.All(x=>Codes.Basic(x&255))&&
                LayerKeys.Options(1,7).Contains(0x106),"Mac preset list and independent Windows list");
            var macGoal=original.Copy();
            macGoal.Map[2*116+66]=LayerKeys.Copy;
            macGoal.Map[3*116+17]=LayerKeys.Paste;
            macGoal.Map[2*116+18]=LayerKeys.Capture;
            macGoal.Map[3*116+115]=LayerKeys.LockScreen;
            var macTest=new Sim(original);
            var macResult=Profile.Apply(new Protocol(macTest.Packet),original,macGoal,Path.Combine(folder,"mac"));
            Check(macTest.writes==4&&macTest.saves==0&&macResult.Map[298]==0x0806&&macResult.Map[365]==0x0819&&
                macResult.Map[250]==0x0A21&&macResult.Map[463]==0x0914&&macResult.Diff(macGoal)==0,"Mac and Mac Fn key, End, dial and encoder readback");
            Check(original.Summary(macGoal).Contains("Shift+Cmd+4")&&original.Summary(macGoal).Contains("Ctrl+Cmd+Q")&&
                !original.Summary(macGoal).Contains("Win+"),"Mac assignment confirmation matches the encoded action");
            Check(Profile.Apply(new Protocol(macTest.Packet),macResult,original,Path.Combine(folder,"mac-restore")).Diff(original)==0,"revert Mac assignments");
            Check(Codes.Effects[0]=="关闭背光"&&Codes.Effects[45]=="自定义灯效"&&Codes.Effects.Distinct().Count()==46,"independent off and custom mappings");
            Check(Codes.EffectIds.Select(v=>(int)v).SequenceEqual(Enumerable.Range(0,46))&&Codes.Descriptions.Length==46,"all 46 explicit firmware identifiers");
            sim=new Sim(original);
            var palette=new Protocol(sim.Packet).ReadPalette();
            Check(palette.Length==114&&palette[40]==0xFF55&&palette.Count(x=>x!=0)==1,"custom hue and saturation byte order");
            foreach(byte id in Codes.EffectIds){
                var start=original.Copy();start.RGB[1]=(byte)(id==45?1:45);
                var choice=start.Copy();choice.RGB[1]=id;
                sim=new Sim(start);
                Profile.Audition(new Protocol(sim.Packet),start,choice,delegate{
                    if(sim.requested!=id||sim.active.Diff(choice)!=0)throw new Exception("bad trial id "+id);
                });
                if(sim.writes!=2||sim.saves!=0||sim.active.Diff(start)!=0)throw new Exception("trial restoration "+id);
                sim=new Sim(start);
                Profile.Apply(new Protocol(sim.Packet),start,choice,Path.Combine(folder,"mode-"+id));
                if(sim.requested!=id||sim.saves!=1||sim.active.Diff(choice)!=0)throw new Exception("bad save id "+id);
            }
            Check(true,"46 trial writes, restores, 46 separate mode commits");
            sim=new Sim(original);goal=original.Copy();goal.RGB[1]=0;goal.RGB[0]=132;goal.RGB[3]=213;
            Profile.Audition(new Protocol(sim.Packet),original,goal,()=>{});
            Check(sim.saves==0&&sim.active.Diff(original)==0,"off is sent after HSV, restore turns on first");
            sim=new Sim(original);sim.failLed=true;
            Check(Reject(()=>Profile.Audition(new Protocol(sim.Packet),original,goal,()=>{}))&&sim.active.Diff(original)==0&&sim.saves==0,"failed audition restores before returning");
        }
    }
}
