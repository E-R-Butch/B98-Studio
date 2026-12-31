using System;
using System.IO;
using System.Linq;

namespace Bee {
    internal static class RolloverTests {
        static void Pass(bool ok,string what){
            if(!ok)throw new Exception(what);
            Console.WriteLine("PASS "+what);
        }
        static bool Rejected(Action action){
            try{action();return false;}catch(IOException){return true;}
        }
        static byte[] Matrix(params int[] positions){
            var reply=new byte[32];reply[0]=2;reply[1]=3;
            foreach(int id in positions){
                int row=id/19,col=id%19;
                reply[5+3*row-col/8]|=(byte)(1<<(col%8));
            }
            return reply;
        }
        static int Decode(byte[] reply){
            var p=new Protocol(q=>{
                if(!q.SequenceEqual(new byte[]{2,3,0}))throw new Exception("wrong matrix command");
                return reply;
            });
            try{return p.ReadRollover();}
            finally{
                if(reply!=null&&reply.Any(b=>b!=0))throw new Exception("matrix buffer retained");
            }
        }
        static void CheckMatrix(){
            var letters=new[]{58,59,60,61,64,65,66};
            var idle=Matrix();idle[31]=255;
            Pass(Decode(idle)==0,"rollover ignores unused reply padding");
            for(int id=0;id<114;id++){
                int i=Array.IndexOf(letters,id);
                int expected=id==15?256:i>=0?1<<i:128;
                if(Decode(Matrix(id))!=expected)throw new Exception("matrix position "+id);
            }
            Pass(Decode(Matrix(letters))==127&&Decode(Matrix(15,105))==384&&
                 Decode(Matrix(letters.Concat(new[]{15,0,18,105}).ToArray()))==511,
                 "all 114 positions and simultaneous test letters, ScrLk and other switches");
            for(int i=0;i<3;i++){
                var bad=Matrix();bad[i]++;
                if(!Rejected(()=>Decode(bad)))throw new Exception("bad matrix header "+i);
            }
            for(int row=0;row<6;row++){
                var bad=Matrix();bad[3+row*3]=8;
                if(!Rejected(()=>Decode(bad)))throw new Exception("reserved bits in row "+row);
            }
            Pass(Rejected(()=>Decode(null))&&Rejected(()=>Decode(new byte[0]))&&
                 Rejected(()=>Decode(Matrix().Take(31).ToArray()))&&
                 Rejected(()=>Decode(Matrix().Concat(new byte[]{1}).ToArray())),
                 "invalid matrix lengths, headers and reserved bits rejected, buffers cleared");
            var confirm=new ScrollConfirmation();
            Pass(!confirm.Feed(0)&&!confirm.Pressed&&!confirm.Feed(256)&&confirm.Pressed&&
                 !confirm.Feed(256)&&confirm.Feed(0),"only a complete ScrLk press and release confirms");
            Pass(Rejected(()=>new ScrollConfirmation().Feed(128))&&
                 Rejected(()=>new ScrollConfirmation().Feed(257))&&
                 Rejected(()=>{var c=new ScrollConfirmation();c.Feed(256);c.Feed(384);}),
                 "other switches invalidate confirmation before or during a press");
        }

        // Use the shared simulated transport. Enforce the write allowlist even for
        // failed attempts and verify the recovery record exists before the first write.
        sealed class Board {
            internal readonly Profile start;
            internal readonly Sim sim;
            internal readonly Protocol dev;
            internal readonly string folder;
            internal readonly int target;
            internal int samples,restores,confirmations;
            internal Func<int,byte[]> sample=n=>Matrix();
            internal Board(string root,int mode=0x7011){
                target=mode;
                folder=Path.Combine(root,Guid.NewGuid().ToString("N"));
                var map=new int[580];
                foreach(var k in Codes.Layout)map[k.Id]=map[232+k.Id]=k.Code;
                map[114]=169;map[115]=170;map[116+82]=0x7013;map[464]=0x7C00;
                start=new Profile(map,new byte[]{145,28,102,50,255});
                sim=new Sim(start);dev=new Protocol(Exchange);
            }
            byte[] Exchange(params byte[] q){
                if(q[0]==2){
                    if(!q.SequenceEqual(new byte[]{2,3,0}))throw new Exception("unexpected read");
                    return sample(++samples);
                }
                if(q[0]==5){
                    int code=q[4]*256+q[5];
                    if((q[1]!=0&&q[1]!=2)||q[2]!=0||q[3]!=15||(code!=target&&code!=71))
                        throw new Exception("write outside ScrLk loan");
                    if(Rollover.Pending(folder)!=target||
                       Profile.Load(Directory.GetFiles(folder,"*.b98").Single()).Diff(start)!=0)
                        throw new Exception("missing or incorrect preimage during write");
                }else if(q[0]!=1&&q[0]!=17&&q[0]!=18&&q[0]!=20&&q[0]!=4&&q[0]!=8)
                    throw new Exception("unexpected command "+q[0]);
                return sim.Packet(q);
            }
            internal bool Run(Func<bool> active=null,Func<bool> confirm=null){
                return Rollover.Activate(dev,start,target,folder,active??(()=>true),()=>{
                    confirmations++;
                    if(sim.active.Diff(start)!=2||sim.active.Map[15]!=target||sim.active.Map[247]!=target)
                        throw new Exception("expected two assignments before confirmation");
                    return confirm==null||confirm();
                },()=>{restores++;});
            }
            internal bool Clean(int writes){
                return sim.writes==writes&&sim.saves==0&&sim.active.Diff(start)==0&&
                    Rollover.Pending(folder)==0&&(!Directory.Exists(folder)||Directory.GetFiles(folder).Length==0);
            }
            internal void Recover(){Rollover.Recover(dev,folder);}
        }
        internal static void Verify(string folder){
            CheckMatrix();
            string root=Path.Combine(folder,"rollover");
            foreach(int mode in new[]{0x7011,0x7012}){
                var b=new Board(root,mode);
                b.sample=n=>n==3?Matrix(15):Matrix();
                var c=new ScrollConfirmation();
                Pass(b.Run(null,()=>!c.Feed(b.dev.ReadRollover())&&c.Feed(b.dev.ReadRollover()))&&
                     b.confirmations==1&&b.restores==1&&b.Clean(4),
                     "mode "+mode.ToString("X4")+" lends and restores only Windows and Mac ScrLk");
            }
            var x=new Board(root);
            Pass(!x.Run(()=>false)&&x.Clean(0)&&x.confirmations==0,"cancel before first write");
            x=new Board(root);
            Pass(!x.Run(()=>x.sim.writes==0)&&x.Clean(2)&&x.confirmations==0&&x.restores==1,
                 "cancel between writes restores first slot");
            x=new Board(root);
            Pass(!x.Run(null,()=>false)&&x.Clean(4)&&x.restores==1,"cancel while awaiting confirmation");
            x=new Board(root);
            bool timeout=false;
            try{x.Run(null,()=>{throw new TimeoutException();});}catch(TimeoutException){timeout=true;}
            Pass(timeout&&x.Clean(4)&&x.restores==1,"confirmation timeout restores both bindings");
            x=new Board(root);x.sim.err=true;
            Pass(Rejected(()=>x.Run())&&x.Clean(2)&&x.confirmations==0,"lost write reply restores changed slot");
            x=new Board(root);x.sim.ack=true;
            Pass(Rejected(()=>x.Run())&&x.Clean(1)&&x.confirmations==0,"acknowledgement without write rejected");
            x=new Board(root);x.sample=n=>Matrix(15);
            Pass(Rejected(()=>x.Run())&&x.Clean(0),"preheld ScrLk blocks both writes");
            x=new Board(root);x.sample=n=>n==2?Matrix(105):Matrix();
            Pass(Rejected(()=>x.Run())&&x.Clean(4)&&x.confirmations==0,"press during setup aborts and restores");
            foreach(int slot in new[]{15,247}){
                x=new Board(root);x.sim.active.Map[slot]=x.start.Map[slot]=0x7C03;
                Pass(!Rollover.CanBorrow(x.start)&&Rejected(()=>x.Run())&&x.Clean(0),
                     "protected ScrLk mapping preserved at "+slot);
            }
            x=new Board(root);x.sim.active.Map[114]=4;
            Pass(Rejected(()=>x.Run())&&x.sim.active.Map[114]==4&&x.sim.writes==0,
                 "external configuration change blocks loan");
            x=new Board(root,0x7012);x.sim.unplug=true;
            Pass(Rejected(()=>x.Run())&&x.sim.writes==1&&Rollover.Pending(x.folder)==0x7012,
                 "unplug after first write preserves recovery record");
            x.sim.unplug=false;
            Pass(Rejected(()=>x.Run())&&x.sim.writes==1,"pending recovery blocks new loan");
            x.sim.active.Map[114]=4;
            Pass(Rejected(x.Recover)&&x.sim.writes==1&&Rollover.Pending(x.folder)==0x7012,
                 "different map blocks recovery");
            x.sim.active.Map[114]=x.start.Map[114];x.sample=n=>Matrix(58);
            Pass(Rejected(x.Recover)&&x.sim.writes==1,"held key blocks recovery");
            x.sample=n=>Matrix();x.Recover();
            Pass(x.Clean(2),"reconnected keyboard restores only the changed slot");
            x=new Board(root);
            Pass(Rejected(()=>x.Run(null,()=>{x.sim.unplug=true;return true;}))&&
                 x.sim.writes==2&&Rollover.Pending(x.folder)==0x7011,"unplug before restoration retains both slots");
            x.sim.unplug=false;x.Recover();
            Pass(x.Clean(4),"reconnect after confirmation restores both slots");
            x=new Board(root);
            Pass(Rejected(()=>x.Run(null,()=>{x.sim.active.Map[247]=4;return true;}))&&
                 x.sim.active.Map[247]==4&&x.sim.active.Map[15]==71&&Rollover.Pending(x.folder)==0x7011&&Rejected(x.Recover),
                 "foreign ScrLk edit is not overwritten during restore or recovery");
            x.sim.active.Map[247]=71;x.Recover();
            Pass(x.Clean(3),"user-restored slot is not rewritten");
            x=new Board(root);x.sim.unplug=true;
            if(!Rejected(()=>x.Run()))throw new Exception("disconnect simulation");
            Rollover.KeepBackup(x.folder);
            Pass(Rollover.Pending(x.folder)==0&&x.sim.writes==1&&
                Profile.Load(Directory.GetFiles(x.folder,"*.b98").Single()).Diff(x.start)==0,
                "manual recovery preserves the original backup and sends no extra command");
        }
    }
}
