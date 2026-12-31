using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Security.Cryptography;

namespace Bee {
    internal class Key {
        internal int Id, Code;
        internal double X,Y,W,H;
        internal Key(int row,int col,int code,double x,double w,double h) {
            Id=row*19+col; Code=code; X=x; Y=row==0?0:row+.24; W=w; H=h;
        }
    }
    internal class Codes {
        internal static bool FlipDial;
        internal static int RightSlot {get{return FlipDial?115:114;}}
        internal static int LeftSlot {get{return FlipDial?114:115;}}
        internal static readonly Dictionary<int,string> Names=new Dictionary<int,string>();
        internal static readonly List<Key> Layout=new List<Key>();
        internal static readonly string[] Layers={"Windows","Win · Fn","Mac","Mac · Fn","扩展层"};
        internal static readonly byte[] EffectIds={0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45};
        internal static readonly string[] Effects={
            "关闭背光",
            "单色常亮",
            "分区双色",
            "纵向渐变",
            "横向渐变",
            "单色呼吸",
            "横向光带 · 饱和度",
            "横向光带 · 明度",
            "风车 · 饱和度",
            "风车 · 明度",
            "螺旋 · 饱和度",
            "螺旋 · 明度",
            "全色循环",
            "水平流光",
            "垂直流光",
            "彩虹箭头",
            "向心循环",
            "双中心循环",
            "彩虹风车",
            "彩虹螺旋",
            "双光束",
            "彩虹光束",
            "双彩虹风车",
            "雨滴",
            "彩色雨滴",
            "色相呼吸",
            "色相摆动",
            "色相波浪",
            "像素雨",
            "像素流",
            "像素分形",
            "敲击热图",
            "数字雨",
            "单键渐灭",
            "单键变色",
            "光晕扩散",
            "多点光晕",
            "十字亮起",
            "多点十字",
            "十字扩散",
            "多点十字扩散",
            "彩色涟漪",
            "多重彩色涟漪",
            "单色涟漪",
            "多重单色涟漪",
            "自定义灯效"
        };
        internal static readonly string[] Descriptions={
            "关闭按键背光，键盘状态指示灯由固件单独控制。",
            "全键统一颜色，亮度保持不变。",
            "修饰键与其余按键分色，可调两组颜色的差值。",
            "从上到下静态渐变，可调颜色跨度。",
            "从左到右静态渐变，可调颜色跨度。",
            "所有按键同步明暗变化。",
            "横向移动的光带改变颜色浓度。",
            "横向移动的光带改变亮度。",
            "旋转扇叶改变颜色浓度。",
            "旋转扇叶改变亮度。",
            "螺旋光带改变颜色浓度。",
            "螺旋光带改变亮度。",
            "全键同步变色，色相自动循环。",
            "彩虹向右移动，色相自动循环。",
            "彩虹向下移动，色相自动循环。",
            "V 形光带水平移动。",
            "同心彩色光环向中心移动。",
            "左右两组同心光环同时变化。",
            "围绕中心旋转的彩色色带。",
            "旋转的彩色螺旋光带。",
            "一对相向的色带围绕中心旋转。",
            "多彩色带沿旋转方向变化。",
            "左右两组镜像风车。",
            "按键随机切换与基色相关的几种颜色。",
            "随机更新各键的颜色。",
            "亮度恒定，整板色相在基色附近轻微变化。",
            "色相在基色附近左右往返。",
            "色相在基色附近小幅变化，波形向右移动。",
            "散落的彩色像素随机明灭。",
            "随机彩色像素沿灯珠次序流动。",
            "单色像素从中间向两侧对称扩展。",
            "点击屏幕键帽模拟敲击，连点可累积热度。",
            "绿色光点带着余辉从上向下落。",
            "点击屏幕键帽，单个按键点亮后渐灭。",
            "点击屏幕键帽，单键变色后回到常亮底色。",
            "点击屏幕键帽，最后一次点击产生光晕。",
            "连续点击屏幕键帽，多个光晕叠加。",
            "点击屏幕键帽，最近一次点击产生十字光。",
            "连续点击屏幕键帽，多个十字光叠加。",
            "点击屏幕键帽，光线沿十字向外扩展。",
            "连续点击屏幕键帽，叠加多个扩散十字。",
            "点击屏幕键帽，彩色波纹向四周扩散。",
            "连续点击屏幕键帽，彩色波纹叠加。",
            "点击屏幕键帽，单色波纹向四周扩散。",
            "连续点击屏幕键帽，单色波纹叠加。",
            "按键盘存储的逐键配色显示。"
        };
        internal static string Effect(int mode){
            return mode.ToString("00")+"   "+(mode<Effects.Length?Effects[mode]:"固件扩展");
        }
        internal const int DeviceGroup=11,MaintenanceGroup=12;
        internal static readonly string[] Groups={"字母与数字","常用按键","功能键","编辑与导航","修饰键","数字键盘","多媒体","组合快捷键","分层与无冲","背光","原有宏槽","B98 专用","固件维护"};
        internal static readonly List<int>[] Items=Groups.Select(s=>new List<int>()).ToArray();
        static void Set(int group,int id,string names) {
            foreach(string n in names.Split('|')){Names.Add(id,n);Items[group].Add(id);id++;}
        }
        static Codes(){
            for(int i=0;i<26;i++)Set(0,i+4,((char)(65+i)).ToString());
            Set(0,30,"1|2|3|4|5|6|7|8|9|0");
            Set(1,40,@"Enter|Esc|Backspace|Tab|Space|-|=|[|]|\|非美式 #|;|'|~|,|.|/|Caps");
            Names[53]=((char)96).ToString();
            for(int i=0;i<24;i++) Set(2,i<12?58+i:104+i-12,"F"+(i+1));
            Set(3,70,"PrtSc|ScrLk|Pause|Ins|Home|PgUp|Del|End|PgDn|→|←|↓|↑");
            Set(3,101,"菜单");
            Set(4,224,"左 Ctrl|左 Shift|左 Alt|左 Win");
            Set(4,228,"右 Ctrl|右 Shift|右 Alt|右 Win");
            Set(5,83,"Num|Num /|Num *|Num -|Num +|Num Enter|Num 1|Num 2|Num 3|Num 4|Num 5|Num 6|Num 7|Num 8|Num 9|Num 0|Num .");
            Set(6,168,"静音|音量 +|音量 −|下一曲|上一曲|停止|播放 / 暂停|播放器");
            Set(6,177,"邮件|计算器|此电脑|搜索|浏览器|后退|前进|停止加载|刷新|收藏夹|快进|快退|屏幕亮 +|屏幕亮 −");
            int[] shortcuts={0x106,0x119,0x11b,0x11d,0x11c,0x104,0x116,0x109,0x11a,0x82b,0x808,0x807,0xa16,0x42b,0x329};
            foreach(int x in shortcuts)Items[7].Add(x);
            Set(8,0x7013,"切换全键无冲"); Set(8,0x7011,"开启全键无冲|关闭全键无冲");
            Set(8,0x700B,"锁定 / 解锁 Win");
            Set(8,1,"透传下层"); Set(8,0,"禁用");
            for(int i=0;i<5;i++)Set(8,0x5220+i,"按住进入 "+Layers[i]);
            Set(9,0x7820,"背光开关|下一灯效|上一灯效|色相 +|色相 −|饱和度 +|饱和度 −|亮度 +|亮度 −|速度 +|速度 −");
            for(int i=0;i<16;i++)Set(10,0x7700+i,"宏 "+(i+1));
            Set(DeviceGroup,0x7E00,"蓝牙 1|蓝牙 2|蓝牙 3");Set(DeviceGroup,0x7E05,"2.4 G");
            Set(DeviceGroup,0x5200,"切到 Win");Set(DeviceGroup,0x5202,"切到 Mac");
            Set(DeviceGroup,0x7E07,"电量");Set(DeviceGroup,0x7E0B,"侧灯");
            Set(DeviceGroup,0x7E4A,"自定 1|自定 2|自定 3");Set(DeviceGroup,0x7E53,"录制灯光");
            Set(DeviceGroup,0x7E08,"全键白光测试");
            Set(DeviceGroup,0x7E09,"未知功能 0x7E09");
            Set(DeviceGroup,0x7E56,"未知功能 0x7E56");
            Set(MaintenanceGroup,0x7C00,"引导模式");Set(MaintenanceGroup,0x7C03,"出厂重置");
            Row(0,new[]{41,58,59,60,61,62,63,64,65,66,67,68,69,76,70,71,73,77,168});
            Row(1,new[]{53,30,31,32,33,34,35,36,37,38,39,45,46,42,74,83,84,85,86});
            Row(2,new[]{43,20,26,8,21,23,28,24,12,18,19,47,48,49,75,95,96,97,87});
            Row(3,new[]{57,4,22,7,9,10,11,13,14,15,51,52,-1,40,78,92,93,94,-1});
            Row(4,new[]{225,-1,29,27,6,25,5,17,16,54,55,56,229,82,-1,89,90,91,88});
            Row(5,new[]{224,227,226,-1,-1,-1,44,-1,-1,-1,0x5221,228,80,81,79,-1,98,99,-1});
        }
        static void Row(int r,int[] codes) {
            double x=0;
            for(int c=0;c<19;c++){
                if(codes[c]<0)continue;
                double w=1,h=1;
                if(r==0){if(c==1)x=2;if(c==5||c==9)x+=.25;if(c==13)x=15;if(c>=14)x=16.25+Math.Min(c-14,3);}
                else {
                    if(c==15)x=16.25;
                    if(r==1&&c==13)w=2;
                    if(r==2&&(c==0||c==13))w=1.5;
                    if(r==3&&c==0)w=1.75;
                    if(r==3&&c==13)w=2.25;
                    if(r==4&&c==0)w=2.25;
                    if(r==4&&c==12)w=1.75;
                    if(r==4&&c==13)x=14;
                    if(r==5){ if(c<=11)w=c==6?6.25:1.25; if(c==12)x=13;if(c==16){x=16.25;w=2;} }
                    if(c==18&&(r==2||r==4))h=2;
                }
                Layout.Add(new Key(r,c,codes[c],x,w,h));x+=w;
            }
        }
        internal static bool Basic(int code){return code>=4&&code<=101&&Names.ContainsKey(code)||code>=104&&code<=115;}
        // Assignment permissions follow the physical layout. A previous
        // binding, including an opaque OEM code, can always be replaced.
        internal static bool Editable(int pos){
            if(pos<0||pos>=580)return false;
            int slot=pos%116;
            return slot>=114||Layout.Any(k=>k.Id==slot);
        }
        internal static bool ValidKeycode(int code){
            return code>=0&&code<=ushort.MaxValue;
        }
        internal static bool UnknownFunction(int code){return code==0x7E09||code==0x7E56;}
        internal static string UnknownHint(IEnumerable<int> codes){
            var ids=codes.Where(UnknownFunction).Distinct().Select(x=>"0x"+x.ToString("X4")).ToArray();
            return ids.Length==0?"":String.Join("、",ids)+" 的功能尚未确认，建议保留原绑定。";
        }
        internal static string MaintenanceHint(int code){
            if(code==0x7C03)return "触发「出厂重置」会清除键盘自定义设置。";
            if(code==0x7C00)return "触发「引导模式」会进入固件更新模式。";
            return "";
        }
        internal static string Name(int code){
            string s;
            if(Names.TryGetValue(code,out s))return s;
            if(code>=256&&code<4096&&Basic(code&255))return ((code&256)!=0?"Ctrl+":"")+((code&512)!=0?"Shift+":"")+((code&1024)!=0?"Alt+":"")+((code&2048)!=0?"Win+":"")+Name(code&255);
            return "0x"+code.ToString("X4");
        }
        internal static string Pos(int slot){
            if(slot>=114)return slot==RightSlot?"顺时针":"逆时针";
            if(slot==18)return "旋钮按下";
            var k=Layout.FirstOrDefault(z=>z.Id==slot);
            if(slot==105)return "Fn";
            return k==null?"保留位":Name(k.Code);
        }
        internal static string Short(int code){
            if(UnknownFunction(code))return "未知";
            if(code==0x7E08)return "白光测试";
            if(code==0)return "×"; if(code==1)return "▽";
            if(code>=0x5220&&code<=0x5224)return "Fn"+(code-0x5220);
            if(code>=0x7011&&code<=0x7013)return code==0x7013?"NKRO":(code==0x7011?"NK+":"NK−");
            if(code==0x700B)return "锁 Win";
            if(code==174)return "播放";
            if(code==42)return "Backspace";
            if(code==88)return "Enter";
            return Name(code).Replace("Num ","").Replace("左 ","").Replace("右 ","").Replace("0x","");
        }
    }

    // Mac and Windows store the same HID usages. Choose legends and new
    // shortcut presets by layer without translating an existing assignment.
    internal static class LayerKeys {
        internal static bool IsMac(int layer){return layer==2||layer==3;}
        internal const int ComboGroup=7;
        internal const int Copy=0x806,Paste=0x819,Capture=0xA21,LockScreen=0x914;
        static readonly List<int> macCombos=new List<int>{
            Copy,Paste,0x81B,0x81D,0xA1D,0x804,0x816,0x809,0x82B,0x82C,
            Capture,0xA20,0xA22,LockScreen,0x81A,0x814
        };
        static readonly string[] macActions={
            "拷贝","粘贴","剪切","撤销","重做","全选","保存","查找","切换应用","聚焦搜索",
            "选区截屏","全屏截屏","截屏工具","锁定屏幕","关闭窗口","退出应用"
        };
        internal static List<int> Options(int layer,int group){
            return IsMac(layer)&&group==ComboGroup?macCombos:Codes.Items[group];
        }
        internal static string Name(int layer,int code){
            if(!IsMac(layer))return Codes.Name(code);
            if(code>=256&&code<4096&&Codes.Basic(code&255))
                return ((code&0x100)!=0?"Ctrl+":"")+((code&0x400)!=0?"Option+":"")+
                    ((code&0x200)!=0?"Shift+":"")+((code&0x800)!=0?"Cmd+":"")+Name(layer,code&255);
            switch(code){
                case 224:return "左 Control";case 228:return "右 Control";
                case 226:return "左 Option";case 230:return "右 Option";
                case 227:return "左 Command";case 231:return "右 Command";
                case 40:return "Return";case 42:return "Delete";
                case 76:return "向前删除";case 83:return "Clear";
                case 88:return "小键盘 Enter";
                case 179:return "文件管理器";
                case 189:return "屏幕亮度 +";case 190:return "屏幕亮度 −";
                case 0x7827:return "键盘背光亮度 +";case 0x7828:return "键盘背光亮度 −";
                case 0x700B:return "锁定 / 解锁 GUI 键";
            }
            return Codes.Name(code);
        }
        internal static int FactoryCode(int layer,Key key){
            if(!IsMac(layer))return key.Code;
            return key.Id==96?226:key.Id==97?227:key.Id==105?0x5223:key.Code;
        }
        internal static string Position(int layer,int slot){
            if(!IsMac(layer)||slot>=114||slot==18||slot==105)return Codes.Pos(slot);
            // Identify positions by the factory Mac layout, even after an edit.
            var key=Codes.Layout.FirstOrDefault(k=>k.Id==slot);
            return key==null?Codes.Pos(slot):Name(layer,FactoryCode(layer,key));
        }
        internal static string Cap(int layer,int code){
            if(!IsMac(layer))return Codes.Short(code);
            if(code>=256&&code<4096&&Codes.Basic(code&255))
                return ((code&0x100)!=0?"⌃":"")+((code&0x400)!=0?"⌥":"")+
                    ((code&0x200)!=0?"⇧":"")+((code&0x800)!=0?"⌘":"")+Cap(layer,code&255);
            switch(code){
                case 224:case 228:return "⌃";
                case 225:case 229:return "⇧";
                case 226:case 230:return "⌥";
                case 227:case 231:return "⌘";
                case 40:return "return  ↵";case 42:return "delete  ⌫";
                case 76:return "⌦";case 83:return "clear";case 88:return "enter";
                case 57:return "caps lock";case 43:return "tab";case 41:return "esc";
                case 0x700B:return "锁 GUI";
                case 179:return "文件";
                case 189:return "屏幕 +";case 190:return "屏幕 −";
                case 0x7827:return "背光 +";case 0x7828:return "背光 −";
            }
            return Codes.Short(code);
        }
        internal static string OptionLabel(int layer,int code){
            if(IsMac(layer)){
                int i=macCombos.IndexOf(code);
                if(i>=0)return macActions[i]+"    "+Cap(layer,code);
            }
            return Name(layer,code);
        }
    }

    // This switch controls the physical left Win position in the Windows
    // base map. The firmware's independent Fn + Win command stays intact.
    internal static class WinKeyLock {
        internal const int Slot=5*19+1,LeftWin=0xE3,Disabled=0;
        internal static string Conflict(Profile current,Profile draft){
            if(current==null||draft==null)return "请先连接 B98。";
            int code=current.Map[Slot];
            if(code!=draft.Map[Slot])return "左 Win 键有待写入的修改。先写入或撤销此键修改。";
            if(code!=LeftWin&&code!=Disabled)return "左 Win 键已绑定「"+Codes.Name(code)+"」。恢复为「左 Win」后可使用此开关。";
            return "";
        }
        internal static Profile Target(Profile current,Profile draft){
            var reason=Conflict(current,draft);
            if(reason.Length!=0)throw new IOException(reason);
            var target=current.Copy();
            target.Map[Slot]=current.Map[Slot]==LeftWin?Disabled:LeftWin;
            return target;
        }
        // Two reads separated by a different command avoid accepting a
        // delayed response to the pre-write query as proof of the result.
        internal static int ReadStable(Protocol dev){
            int previous=-1;
            string last="";
            for(int attempt=0;attempt<4;attempt++){
                try{
                    dev.Identify();
                    int value=dev.ReadKey(Slot);
                    Diagnostics.Log("Win 键锁  回读 04-00-05-01  第 "+(attempt+1)+" 次  0x"+value.ToString("X4"));
                    if(previous==value)return value;
                    previous=value;
                    last="两次读取结果不同。";
                }catch(IOException e){last=e.Message;Diagnostics.Log("Win 键锁  回读异常  第 "+(attempt+1)+" 次");}
                catch(TimeoutException e){last=e.Message;Diagnostics.Log("Win 键锁  回读超时  第 "+(attempt+1)+" 次");}
            }
            throw new IOException("左 Win 键状态未确认。"+last);
        }
        internal static Profile Apply(Protocol dev,Profile current,Profile target,string folder){
            // Only an E3 <-> NO transition at Windows row 5, column 1 is legal here.
            if(Target(current,current).Diff(target)!=0)throw new IOException("Win 键锁只能切换左 Win 键。");
            int old=current.Map[Slot],wanted=target.Map[Slot];
            if(ReadStable(dev)!=old)throw new IOException("左 Win 键已被改动，请刷新后再试。");
            Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-Win.b98");
            current.Save(path,false);
            // A missing ACK does not mean the device rejected the assignment.
            // Never repeat the write or send a blind rollback on this path.
            Exception fault=null;
            Diagnostics.Log("Win 键锁  写入 05-00-05-01  0x"+old.ToString("X4")+" → 0x"+wanted.ToString("X4"));
            try{dev.WriteKey(Slot,wanted);}
            catch(IOException ex){fault=ex;}
            catch(TimeoutException ex){fault=ex;}
            catch(System.ComponentModel.Win32Exception ex){fault=ex;}
            if(fault!=null)Diagnostics.Log("Win 键锁  写入应答异常  "+fault.GetType().Name+"  通过回读确认");
            int actual;
            try{actual=ReadStable(dev);}
            catch(Exception ex){throw new IOException("切换后未能核实左 Win 键，请重新读取。\n"+ex.Message+"\n备份："+path,ex);}
            if(actual==wanted){Diagnostics.Log("Win 键锁  已确认"+(wanted==Disabled?"禁用":"恢复"));return target;}
            if(actual==old){Diagnostics.Log("Win 键锁  回读仍为原值");return current;}
            throw new IOException("左 Win 键当前为「"+Codes.Name(actual)+"」，请刷新后核对。",fault);
        }
    }

    internal sealed class Profile {
        internal int[] Map; internal byte[] RGB;
        internal Profile(int[] map,byte[] light){Map=map; RGB=light;}
        internal Profile Copy(){return new Profile((int[])Map.Clone(),(byte[])RGB.Clone());}
        internal static Profile Read(Protocol p){p.Identify(); return new Profile(p.ReadMap(),p.ReadLight());}
        // Send only volatile RGB Matrix commands. Never commit during an audition.
        internal static void Audition(Protocol dev,Profile orig,Profile goal,Action hold){
            dev.Identify();
            var before=new Profile(orig.Map,dev.ReadLight());
            if(!before.RGB.SequenceEqual(orig.RGB))throw new IOException("实机灯效已改变，请重新读取后再试。");
            if(before.RGB[1]==0)throw new IOException("请先用键盘打开背光，以便试灯后恢复原模式。");
            var temp=new Profile(orig.Map,goal.RGB);
            before.Validate(temp);
            bool sent=false;
            try{
                foreach(byte id in before.LedDiff(temp)){sent=true;dev.Light(id,temp.RGB);}
                var echo=new Profile(orig.Map,dev.ReadLight());
                if(!echo.RGB.SequenceEqual(temp.RGB))throw new IOException("试灯回读不符（目标 → 实际）\n"+temp.Summary(echo));
                hold();
            }finally{
                if(sent){
                    try{
                        dev.Identify();
                        var cur=new Profile(orig.Map,dev.ReadLight());
                        foreach(byte id in cur.LedDiff(before))dev.Light(id,before.RGB);
                        if(!dev.ReadLight().SequenceEqual(before.RGB))throw new IOException("恢复时读数有差异。");
                    }catch(Exception ex){
                        throw new IOException("试灯结束，未能确认原灯效已恢复。请检查连接并重新读取。\n"+ex.Message);
                    }
                }
            }
        }
        internal IEnumerable<int> KeyDiff(Profile b){return Enumerable.Range(0,580).Where(i=>Map[i]!=b.Map[i]);}
        internal IEnumerable<byte> LedDiff(Profile b){
            // Turn on first, turn off last. QMK may ignore HSV updates while disabled.
            foreach(byte id in b.RGB[1]==0?new byte[]{1,3,4,2}:new byte[]{2,1,3,4}) if(RGB[id-1]!=b.RGB[id-1]||id==4&&RGB[4]!=b.RGB[4])yield return id;
        }
        internal int Diff(Profile b){return KeyDiff(b).Count()+LedDiff(b).Count();}
        internal string Summary(Profile b){
            var changes=KeyDiff(b).Select(i=>Codes.Layers[i/116]+"   "+LayerKeys.Position(i/116,i%116)+"     "+LayerKeys.Name(i/116,Map[i])+"  →  "+LayerKeys.Name(i/116,b.Map[i])).ToList();
            foreach(byte id in LedDiff(b)){
                Func<byte[],string> fmt=rgb=>id==2?Codes.Effect(rgb[1]):id==4?rgb[3]+" / "+rgb[4]:rgb[id-1].ToString();
                changes.Add(new[]{"","亮度","灯效","速度","色相 / 饱和度"}[id]+"     "+fmt(RGB)+"  →  "+fmt(b.RGB));
            }
            return String.Join("\n",changes);
        }
        internal void Validate(Profile target) {
            foreach(int i in KeyDiff(target)){
                if(!Codes.Editable(i))throw new IOException("配置中包含没有实体按键的矩阵位置。");
                if(!Codes.ValidKeycode(target.Map[i]))throw new IOException("键码超出 16 位范围。");
            }
            if((target.RGB[1]>45||RGB[1]>45)&&RGB[1]!=target.RGB[1])throw new IOException("不支持的灯效。");
        }
        internal string BindingNotes(Profile target){
            var changed=KeyDiff(target).ToArray();
            var warnings=changed.Select(i=>target.Map[i]).Distinct().Select(Codes.MaintenanceHint);
            var unknown=Codes.UnknownHint(changed.SelectMany(i=>new[]{Map[i],target.Map[i]}));
            return String.Join("\n",warnings.Concat(new[]{unknown}).Where(s=>s.Length!=0));
        }
        internal static string Folder {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"B98 Studio","Backups");}}
        const string Magic="B98/342D:E494/V12/5/6x19+2/1";
        internal byte[] Pack(){
            var buf=new List<byte>(Encoding.ASCII.GetBytes(Magic));
            foreach(int x in Map){buf.Add((byte)(x>>8));buf.Add((byte)x);}
            buf.AddRange(RGB);
            using(var sha=SHA256.Create()) buf.AddRange(sha.ComputeHash(buf.ToArray()));
            return buf.ToArray();
        }
        internal void Save(string path,bool replace){
            var data=Pack();
            using(var f=new FileStream(path,replace?FileMode.Create:FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                f.Write(data,0,data.Length);f.Flush(true);
            }
            if(!File.ReadAllBytes(path).SequenceEqual(data))throw new IOException("备份校验失败。");
        }
        internal static Profile Load(string path){
            int n=Magic.Length;
            if(new FileInfo(path).Length!=n+1197)throw new IOException("配置文件格式错误。");
            var data=File.ReadAllBytes(path);
            var p=new Profile(Enumerable.Range(0,580).Select(i=>data[n+i*2]*256+data[n+i*2+1]).ToArray(),data.Skip(n+1160).Take(5).ToArray());
            if(!data.SequenceEqual(p.Pack()))throw new IOException("文件校验失败或型号不匹配。");
            return p;
        }
        internal static Profile Apply(Protocol dev,Profile orig,Profile goal,string folder){
            orig.Validate(goal);
            var actual=Read(dev);
            if(actual.Diff(orig)!=0)throw new IOException("键盘设置已经变化，请重新读取后编辑。");
            foreach(int i in orig.KeyDiff(goal))if(dev.ReadKey(i)!=orig.Map[i])throw new IOException("单键回读不一致，已停止。");
            Directory.CreateDirectory(folder);
            string backup=Path.Combine(folder,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".b98");
            orig.Save(backup,false);
            var done=new List<int>();bool lit=false,saving=false;
            try{
                foreach(int i in orig.KeyDiff(goal)){done.Add(i);dev.WriteKey(i,goal.Map[i]);}
                foreach(byte id in orig.LedDiff(goal)){lit=true;dev.Light(id,goal.RGB);}
                var result=Read(dev);
                if(result.Diff(goal)!=0)throw new IOException("回读不一致（目标 → 实际）\n"+goal.Summary(result));
                if(lit){
                    saving=true;dev.SaveLight();
                    var saved=dev.ReadLight();
                    if(!saved.SequenceEqual(goal.RGB))throw new IOException("保存后回读不一致（目标 → 实际）\n"+goal.Summary(new Profile(goal.Map,saved)));
                }
                return result;
            }catch(Exception e){
                bool ok=false;
                try{
                    dev.Identify();
                    if(lit){
                        var current=dev.ReadLight();
                        foreach(byte id in new Profile(orig.Map,current).LedDiff(orig))dev.Light(id,orig.RGB);
                        if(saving&&dev.ReadLight().SequenceEqual(orig.RGB))dev.SaveLight();
                    }
                    done.Reverse();
                    foreach(int i in done)if(dev.ReadKey(i)==goal.Map[i])dev.WriteKey(i,orig.Map[i]);
                    ok=Read(dev).Diff(orig)==0;
                }catch{}
                throw new IOException(e.Message+"\n"+(ok?"已回读确认原设置。":"原设置恢复未完成。重新连接后核对键位和灯效，按需载入备份。")+"\n"+backup);
            }
        }
    }
}
