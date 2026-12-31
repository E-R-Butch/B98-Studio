using System;
using System.Collections.Generic;

namespace Bee {
    // One foreground verification attempt. Results describe this chord only.
    internal sealed class RolloverProof {
        const int All=0x7f,LayerSize=116;
        const uint StableMs=300,MaxGapMs=100;
        static readonly int[] Slots={58,59,60,61,64,65,66};
        static readonly int[] CodesInOrder={4,22,7,9,13,14,15}; // A S D F J K L
        readonly HashSet<int> others=new HashSet<int>();
        bool candidate;
        uint since,last;

        internal bool Supported {get;private set;}
        internal bool Ready {get;private set;}
        internal int Down {get;private set;}
        internal int Physical {get;private set;}
        internal int Result {get;private set;}

        internal RolloverProof(int[] map){
            // The active OS layer cannot be queried. Require unambiguous
            // outputs on both base layers, including the encoder bindings.
            if(map==null||map.Length<3*LayerSize)return;
            for(int layer=0;layer<=2;layer+=2){
                int offset=layer*LayerSize;
                for(int i=0;i<Slots.Length;i++){
                    int code=CodesInOrder[i];
                    if(map[offset+Slots[i]]!=code)return;
                    for(int k=0;k<LayerSize;k++)
                        if(k!=Slots[i]&&map[offset+k]==code)return;
                }
            }
            Supported=true;
        }

        internal void Input(int code,bool pressed){
            if(!Supported||Result!=0)return;
            int index=Array.IndexOf(CodesInOrder,code);
            if(index<0){
                if(pressed)others.Add(code);else others.Remove(code);
                Ready=candidate=false;
                return;
            }
            int bit=1<<index;
            if(pressed){
                if((Down&bit)!=0)return; // typematic repeats
                Down|=bit;
            }else{
                if((Down&bit)==0)Ready=false; // lost make, require a clean start
                Down&=~bit;
            }
            // Even a release and re-press between two samples breaks the hold.
            candidate=false;
        }

        internal void Sample(int mask,uint ms){
            if(!Supported||Result!=0)return;
            Physical=mask&All;
            if(mask!=Physical||others.Count!=0){
                Ready=candidate=false;
                return;
            }
            if(!Ready)Ready=mask==0&&Down==0;
            int missing=All^Down;
            // At most one of the seven physical keys may be missing in Windows.
            if(!Ready||Physical!=All||(missing&(missing-1))!=0){
                candidate=false;
                return;
            }
            // This requires at least four samples. Never bridge a stalled read.
            if(!candidate||unchecked(ms-last)>MaxGapMs){
                since=ms;
                candidate=true;
            }
            last=ms;
            if(unchecked(ms-since)>=StableMs)Result=missing==0?7:6;
        }
    }
}
