using System;
using System.Collections.Generic;
using System.Linq;

namespace Bee {
    // Ordinary keys use Windows event times. The physical Fn position uses USB
    // sample times, which cannot resolve the short intervals used for chatter.
    internal sealed class KeyStats {
        internal readonly bool Sampled;
        internal KeyStats(bool sampled=false){Sampled=sampled;}
        internal int Presses, Releases, Interrupted;
        internal bool Held, HasHold, HasGap;
        internal uint Started, LastHold, LastGap, MinGap;
        internal long TotalHold;
        private bool hasPrevious;
        private uint previousUp;
        private readonly int[] gaps=new int[51];
        internal int Fast(int threshold){
            int n=0;
            for(int i=0;i<=Math.Min(threshold,50);i++)n+=gaps[i];
            return n;
        }
        internal bool Feed(bool down,uint now){
            if(down==Held)return false; // ignore auto-repeat make and unpaired break
            Held=down;
            if(down){
                Started=now;Presses++;
                if(hasPrevious&&!Sampled){
                    LastGap=unchecked(now-previousUp);
                    if(!HasGap||LastGap<MinGap)MinGap=LastGap;
                    HasGap=true;
                    if(LastGap<=50)gaps[LastGap]++;
                }
            }else{
                LastHold=unchecked(now-Started);
                HasHold=true;TotalHold+=LastHold;Releases++;
                previousUp=now;hasPrevious=true;
            }
            return true;
        }
        internal void Pause(){
            if(Held)Interrupted++;
            Held=false;hasPrevious=false;
        }
    }

    internal sealed class TriggerRun {
        internal const int FnSlot=105; // B98 row 5, column 10
        internal const int DialSlot=18; // r0,c18. End occupies a different switch.
        internal bool PhysicalDial {get;private set;}
        internal bool UsesDial {get{return PhysicalDial&&(!Single||Selected==DialSlot);}}
        internal bool UsesSwitches {get{return UsesDial||UsesFn;}}
        internal bool DialReady {get;private set;}
        internal bool DialPreheld {get;private set;}
        internal bool DialFailed {get;private set;}
        internal bool PhysicalFn {get;private set;}
        internal bool UsesFn {get{return PhysicalFn&&(!Single||Selected==FnSlot);}}
        internal bool FnReady {get;private set;}
        internal bool FnPreheld {get;private set;}
        internal bool FnFailed {get;private set;}
        // Ordinary keys are uniquely identified by the saved Windows base layer.
        readonly Dictionary<int,int> byCode=new Dictionary<int,int>();
        readonly Dictionary<int,KeyStats> results=new Dictionary<int,KeyStats>();
        internal int Selected=-1;
        internal bool Running,Finished;
        internal readonly bool Single;
        internal int Goal=10;
        internal int Threshold=30;
        internal TriggerRun(bool single){Single=single;}
        internal int Size {get{return results.Count;}}
        internal int Completed {get{return results.Values.Count(v=>v.Releases>0);}}
        internal int TotalDown {get{return results.Values.Sum(v=>v.Presses);}}
        internal int TotalUp {get{return results.Values.Sum(v=>v.Releases);}}
        internal int FastCount {get{return results.Values.Sum(v=>v.Fast(Threshold));}}
        internal int Interrupted {get{return results.Values.Sum(v=>v.Interrupted);}}
        internal KeyStats Stats(int slot){
            KeyStats v;return results.TryGetValue(slot,out v)?v:null;
        }
        internal KeyStats Current {get{return Stats(Selected);}}
        internal bool Configure(int[] map,bool encoder){
            var next=Codes.Layout.Where(k=>k.Id!=(encoder?17:18)&&Meter.Supported(map[k.Id]))
                     .Where(k=>!encoder||k.Id!=DialSlot&&map[k.Id]!=map[DialSlot]&&map[k.Id]!=map[114]&&map[k.Id]!=map[115])
                     .GroupBy(k=>map[k.Id]).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.First().Id);
            bool physical=map[FnSlot]>=0x5220&&map[FnSlot]<=0x5224;
            if(PhysicalDial==encoder&&PhysicalFn==physical&&next.Count==byCode.Count&&next.All(p=>byCode.ContainsKey(p.Key)&&byCode[p.Key]==p.Value))return false;
            PhysicalDial=encoder;
            PhysicalFn=physical;
            byCode.Clear();
            foreach(var p in next)byCode.Add(p.Key,p.Value);
            if(!byCode.ContainsValue(Selected)&&!(PhysicalFn&&Selected==FnSlot)&&!(PhysicalDial&&Selected==DialSlot))
                Selected=byCode.ContainsValue(101)?101:(byCode.Count>0?byCode.Values.Min():(PhysicalFn?FnSlot:PhysicalDial?DialSlot:-1));
            Reset();return true;
        }
        internal void Reset(){
            results.Clear();
            foreach(int slot in byCode.Values)results.Add(slot,new KeyStats());
            if(PhysicalFn)results.Add(FnSlot,new KeyStats(true));
            if(PhysicalDial)results.Add(DialSlot,new KeyStats(true));
            DialReady=DialPreheld=DialFailed=false;
            FnReady=FnPreheld=FnFailed=false;
            Running=false;Finished=false;
        }
        internal void Start(){
            if(Current==null||Running)return;
            if(Finished)Reset();
            DialReady=DialPreheld=DialFailed=false;
            FnReady=FnPreheld=FnFailed=false;
            Running=true;
        }
        internal void Stop(bool finished){
            if(!Running)return;
            Running=false;Finished=finished;
            DialReady=DialPreheld=false;
            FnReady=FnPreheld=false;
            foreach(var s in results.Values)s.Pause();
        }
        internal bool ObserveFn(bool down,uint at){
            if(!Running||!UsesFn||FnFailed)return false;
            if(!FnReady){
                // Never infer a press if the user was already holding Fn at start.
                FnPreheld=down;FnReady=!down;return true;
            }
            if(!results[FnSlot].Feed(down,at))return false;
            if(down)Selected=FnSlot;
            return true;
        }
        internal void FailFn(){
            if(!Running||!UsesFn)return;
            results[FnSlot].Pause();FnReady=FnPreheld=false;FnFailed=true;
        }
        internal bool ObserveDial(bool pressed,uint at){
            if(!Running||!UsesDial||DialFailed)return false;
            if(!DialReady){DialPreheld=pressed;DialReady=!pressed;return true;}
            if(!results[DialSlot].Feed(pressed,at))return false;
            if(pressed)Selected=DialSlot;
            return true;
        }
        internal void FailDial(){
            if(!Running||!UsesDial)return;
            results[DialSlot].Pause();DialReady=DialPreheld=false;DialFailed=true;
        }
        internal bool Select(int slot){
            if(Stats(slot)==null||Selected==slot||Single&&Running)return false;
            if(Single)Reset();
            Selected=slot;return true;
        }
        internal int Accept(int code,bool pressed,uint now){
            int slot;
            if(!Running||!byCode.TryGetValue(code,out slot)||Single&&slot!=Selected)return -1;
            if(!results[slot].Feed(pressed,now))return -1;
            if(pressed)Selected=slot;
            return slot;
        }
    }
}
