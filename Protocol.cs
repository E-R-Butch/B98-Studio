using System;
using System.Linq;
using System.IO;
namespace Bee {
    // The receiver can deliver the preceding transaction's report twice.
    // Keep request headers only, never a previous matrix or its key data.
    internal sealed class ViaReplies {
        byte[] previous;
        internal int Skipped {get;private set;}
        static byte[] Header(byte[] q){
            int n=q.Length;
            if(n>0)switch(q[0]){
                case 5:case 21:n=4;break;
                case 7:n=3;break;
                case 9:n=2;break;
            }
            return q.Take(n).ToArray();
        }
        static bool Matches(byte[] report,byte[] head){
            return head!=null&&head.Length!=0&&report.Take(head.Length).SequenceEqual(head);
        }
        internal byte[] Receive(byte[] request,Func<uint,byte[]> read){
            var expected=Header(request);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            for(int attempt=0;attempt<7;attempt++){
                long left=1200-timer.ElapsedMilliseconds;
                if(left<=0)throw new TimeoutException("等待 B98 当前命令的应答超时。");
                byte[] r=read((uint)left);
                if(r==null||r.Length!=32)throw new IOException("HID 报告长度异常。");
                // Repeated requests for the same key or switch are legitimate.
                if(Matches(r,expected)){
                    previous=expected;return r;
                }
                if(r[0]==0xFF||!Matches(r,previous)){
                    Diagnostics.Log("通信  应答不匹配  请求 "+Describe(expected)+"  收到 "+Describe(r));
                    return r;
                }
                if(attempt==0)Diagnostics.Log("通信  已过滤重复应答 "+Describe(previous)+"  等待 "+Describe(expected));
                Array.Clear(r,0,r.Length);Skipped++;
            }
            throw new IOException("B98 连续返回上一条命令的应答。");
        }
        internal static string Describe(byte[] packet){
            if(packet==null||packet.Length==0)return "空";
            int n=packet[0]==4||packet[0]==5||packet[0]==18||packet[0]==20||packet[0]==21?4:1;
            return BitConverter.ToString(packet,0,Math.Min(n,packet.Length));
        }
    }
    internal sealed class Protocol {
        internal delegate byte[] Transport(params byte[] payload);
        readonly Transport send;
        internal Protocol(Hid h):this(h.Exchange) {
            if(h.Caps[0]!=0x61||h.Caps[1]!=0xFF60||h.Caps[2]!=33||h.Caps[3]!=33||h.Name.IndexOf("B98",StringComparison.OrdinalIgnoreCase)<0)
                throw new IOException("设备不是支持的 B98 配置接口。");
        }
        internal Protocol(Transport transport) {send=transport;}
        byte[] Cmd(int prefix,params byte[] data){
            var r=send(data);
            if(r==null||r.Length!=32)throw new IOException("B98 应答长度异常。");
            if(!r.Take(prefix).SequenceEqual(data.Take(prefix)))throw new IOException("B98 应答不匹配。请求 "+ViaReplies.Describe(data)+"，收到 "+ViaReplies.Describe(r)+"。");
            return r;
        }
        internal void Identify(){
            var r=Cmd(1,1);
            if(r[1]!=0||r[2]!=12||Cmd(1,17)[1]!=5)throw new IOException("此版本适配 VIA 12、五层布局的 B98。设备协议或层数不匹配。");
        }
        // Fixed physical Fn, row 5 column 10. Request just the last row.
        internal bool ReadFn(){
            var r=send(2,3,5);
            try{
                if(r.Length==32&&r[0]==255)throw new NotSupportedException("键盘未开放 Fn 开关查询。");
                if(r.Length!=32||r[0]!=2||r[1]!=3||r[2]!=5||(r[3]&0xf8)!=0)throw new IOException("Fn 开关应答格式不符。");
                return (r[4]&4)!=0;
            }finally{Array.Clear(r,0,r.Length);}
        }
        // Only keep the two switch positions used by the tester. Neither
        // direction of a rotation is a physical switch in this matrix.
        internal int ReadControls(bool includeFn){
            var r=send(2,3,0);
            try{
                if(r.Length==32&&r[0]==255)throw new NotSupportedException("键盘未开放旋钮开关查询。");
                if(r.Length!=32||r[0]!=2||r[1]!=3||r[2]!=0||(r[3]&0xf8)!=0||
                   (includeFn&&(r[18]&0xf8)!=0))throw new IOException("物理开关应答格式不符。");
                // Encoder push r0 c18, Fn r5 c10.
                return ((r[3]&4)!=0?2:0)|(includeFn&&(r[19]&4)!=0?1:0);
            }finally{Array.Clear(r,0,r.Length);}
        }
        // Only expose ScrLk, the seven check positions and an "other" bit.
        // VIA encodes each row most significant byte first, column 0 in bit 0.
        internal int ReadRollover(){
            var r=send(2,3,0);
            if(r==null)throw new IOException("未收到开关状态。");
            try{
                if(r.Length!=32||r[0]!=2||r[1]!=3||r[2]!=0)
                    throw new IOException("键盘未返回有效的开关状态。");
                int mask=0;
                for(int row=0;row<6;row++){
                    int off=row*3+3;
                    if(r[off]>7)throw new IOException("开关矩阵格式异常。");
                    int bits=(r[off]<<16)|(r[off+1]<<8)|r[off+2];
                    if(row==0 && (bits&0x8000)!=0){mask|=256;bits&=~0x8000;}
                    if(row==3){
                        mask|=((bits>>1)&15)|((bits>>3)&112);
                        bits&=~0x39E;  // columns 1..4 and 7..9
                    }
                    if(bits!=0)mask|=128;
                }
                return mask;
            }finally{Array.Clear(r,0,r.Length);}
        }
        internal byte[] ReadLight(){
            var color=Cmd(3,8,3,4);
            return new byte[]{Cmd(3,8,3,1)[3],Cmd(3,8,3,2)[3],Cmd(3,8,3,3)[3],color[3],color[4]};
        }
        // B98 HS custom layer. Each cell is [saturation, hue]. Both zero means unlit.
        internal ushort[] ReadPalette(){
            var cells=new ushort[114];
            for(byte row=0;row<6;row++)for(byte col=0;col<19;col++){
                var r=Cmd(6,8,0,3,0,row,col);
                cells[row*19+col]=(ushort)((r[6]<<8)|r[7]);
            }
            return cells;
        }
        internal ushort[] OptionalPalette(){
            try{return ReadPalette();}catch{return null;}
        }
        internal void Light(byte id,byte[] vals){
            if(id==4) Cmd(3,7,3,4,vals[3],vals[4]);
            else if(id>=1&&id<=3) Cmd(3,7,3,id,vals[id-1]);
            else throw new ArgumentOutOfRangeException();
        }
        internal void SaveLight(){Cmd(2,9,3);}
        internal int ReadKey(int index){
            byte l=(byte)(index/116),k=(byte)(index%116);
            var r=k>=114?Cmd(4,20,l,0,(byte)(k-114)):Cmd(4,4,l,(byte)(k/19),(byte)(k%19));
            return r[4]*256+r[5];
        }
        internal void WriteKey(int index,int code) {
            if(index<0||index>=580||code<0||code>65535)throw new ArgumentOutOfRangeException();
            byte l=(byte)(index/116),k=(byte)(index%116);
            if(k>=114) Cmd(4,21,l,0,(byte)(k-114),(byte)(code>>8),(byte)code);
            else Cmd(4,5,l,(byte)(k/19),(byte)(k%19),(byte)(code>>8),(byte)code);
            if(ReadKey(index)!=code) throw new IOException("键位回读与预期不符。");
        }
        internal int[] ReadMap(){
            var m=new int[580];
            for(int l=0;l<5;l++){
                for(int j=0;j<228;j+=28){
                    int off=l*228+j; byte len=(byte)Math.Min(28,228-j);
                    var r=Cmd(4,18,(byte)(off>>8),(byte)off,len);
                    for(int k=0;k<len;k+=2)m[l*116+(j+k)/2]=r[4+k]*256+r[5+k];
                }
                for(int d=114;d<116;d++)m[l*116+d]=ReadKey(l*116+d);
                foreach(int k in new int[]{0,89,108,113}) if(ReadKey(l*116+k)!=m[l*116+k])throw new IOException("键位矩阵校验失败。");
            }
            return m;
        }
    }
}
