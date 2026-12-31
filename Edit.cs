using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
namespace Bee {
    internal partial class Studio {
        readonly Button[] layers=new Button[5],mods=new Button[4],rot=new Button[2];
        readonly List<Button> quick=new List<Button>();
        int selected=82,layer=0;bool encoder=true,sync;
        Button layout,restoreKey;TextBlock chosenKey,currentValue,keyHelp;
        ComboBox group,value;
        int Pos {get{return layer*116+selected;}}
        bool MacEditor {get{return LayerKeys.IsMac(layer);}}
        static readonly int[] winQuick={0x106,0x119,0xA16,168,174,0x11B,0x7013,0};
        static readonly int[] macQuick={LayerKeys.Copy,LayerKeys.Paste,LayerKeys.Capture,168,174,LayerKeys.LockScreen,0x7013,0};
        static readonly string[] winLabels={"复制","粘贴","截图","静音","播放 / 暂停","剪切","绑定无冲键","禁用"};
        static readonly string[] macLabels={"拷贝","粘贴","截屏","静音","播放 / 暂停","锁屏","绑定无冲键","禁用"};
        static readonly string[] winMods={"Ctrl","Shift","Alt","Win"},macMods={"⌃ Ctrl","⇧ Shift","⌥ Opt","⌘ Cmd"};
        int QuickCode(int index){return (MacEditor?macQuick:winQuick)[index];}
        string KeyName(int code){return LayerKeys.Name(layer,code);}
        string[] Choices(int index){
            return LayerKeys.Options(layer,index).Select(code=>LayerKeys.OptionLabel(layer,code)).ToArray();
        }
        void MakeEditor(){
            var p=pages[0];
            Box(p,36,91,473,41,"#1C222E",11,edge);
            for(int i=0;i<5;i++){
                int n=i;
                layers[i]=Btn(p,Codes.Layers[i],40+i*93,95,93,33,delegate{layer=n;RefreshAll();});
                layers[i].ToolTip="编辑第 "+i+" 层";
            }
            MakeStyles(p);
            layout=Btn(p,"",658,94,100,35,delegate{
                encoder=!encoder;if(selected==17||selected>=114||selected==18)selected=encoder?18:17;
                SaveTheme();RefreshAll();
            },"Transparent",soft);
            layout.ToolTip="切换右上角的实物布局";
            for(int i=0;i<2;i++){
                int n=i;
                rot[i]=Btn(p,"",765+182*i,93,177,37,delegate{selected=n==0?Codes.RightSlot:Codes.LeftSlot;RefreshAll();});
            }
            Box(p,36,522,1088,152,panel,15,edge);
            Label(p,"已选按键",61,542,13,muted);
            chosenKey=Label(p,"—",60,565,23,gold,true,172);
            currentValue=Label(p,"",61,610,13,soft,false,181);
            Box(p,246,544,1,106,edge,0);
            group=Picker(p,270,545,154,Codes.Groups);value=Picker(p,435,545,201,new string[]{});
            group.SelectionChanged+=delegate{
                if(sync||group.SelectedIndex<0)return;
                sync=true;
                value.ItemsSource=Choices(group.SelectedIndex);
                value.SelectedIndex=-1;
                sync=false;
            };
            value.SelectionChanged+=delegate{
                if(sync||group.SelectedIndex<0||value.SelectedIndex<0)return;
                int code=LayerKeys.Options(layer,group.SelectedIndex)[value.SelectedIndex];
                if(Codes.Basic(code))code|=Mask();
                Stage(code);
            };
            for(int i=0;i<4;i++){
                int n=i;
                mods[i]=Btn(p,winMods[i],653+68*i,545,64,39,delegate{
                    int code=draft.Map[Pos];if(code<4096&&Codes.Basic(code&255)) Stage(code^(256<<n));
                });
                mods[i].ToolTip="与普通按键组合";
            }
            restoreKey=Btn(p,"撤销此键修改",948,545,149,39,delegate{Stage(saved.Map[Pos]);},"#2A313E",soft);
            restoreKey.ToolTip="恢复到键盘上次读出的绑定。已写入的旧配置可在「配置管理」中恢复。";
            double[] widths={78,78,78,78,127,99,117,95};
            double left=270;
            for(int i=0;i<winQuick.Length;i++){
                int index=i;
                var b=Btn(p,winLabels[i],left,596,widths[i],34,delegate{Stage(QuickCode(index));},"#272E3B",soft);
                b.FontSize=13;quick.Add(b);
                left+=widths[i]+11;
            }
            keyHelp=Label(p,"",271,639,12,muted,false,817);
        }
        int Mask(){
            int x=draft.Map[Pos];return x<4096&&Codes.Basic(x&255)?x&0xF00:0;
        }
        internal void Stage(int code) {
            if(draft==null||!online||busy||!Codes.Editable(Pos)||!Codes.ValidKeycode(code))return;
            draft.Map[Pos]=code;RefreshAll();
        }
        string BindingHelp(int code,string warning){
            if(!online)return "接好接收器或数据线，再点右上角重新连接。";
            if(warning.Length!=0)return warning;
            if(code==0x7E08)return "全键白光测试    ·    整板亮白光，单按 A 键退出。";
            string note=Codes.MaintenanceHint(code);
            if(note.Length!=0)return note+" 可从左侧分类中选择其他功能。";
            if(code==0x700B&&!MacEditor)return "按下这个键可切换键盘原生 Win 锁。";
            if(code>=0x7011&&code<=0x7013)return "点底部「无冲模式」切换六键或全键。";
            if(code>=0x7700&&code<0x7710)return "调用键盘内已录制的宏，配置文件只保存宏槽编号。";
            if(Codes.Items[Codes.DeviceGroup].Contains(code))
                return "从左侧选择分类，再选新功能。蓝牙、系统切换和灯光快捷键可在「B98 专用」中选回。";
            if(draft!=null&&saved.Map[Pos]!=code)
                return "待写入    "+KeyName(saved.Map[Pos])+"  →  "+KeyName(code)+"。点「写入键盘」保存。";
            if(Pos==WinKeyLock.Slot&&(code==WinKeyLock.LeftWin||code==WinKeyLock.Disabled))
                return "底部「Win 键锁」可立即禁用或恢复此键。其他修改会保留在草稿里。";
            if(MacEditor)return layer==2?"⌘ Command     ⌥ Option     ⌃ Control     ⇧ Shift     ·     F 键下方小字显示 Fn 组合功能。":
                "按住 Fn 使用这一层。▽ 表示沿用 Mac 层的按键。";
            return "点击键帽，再选择分类和功能。普通按键可以叠加修饰键，写入后生效。"+(layer==0?"":"    ▽  表示沿用下层功能。");
        }
        void RefreshEditor(){
            sync=true;
            for(int i=0;i<5;i++){
                Paint(layers[i],layer==i);
                layers[i].Content=Codes.Layers[i]+(draft!=null&&Enumerable.Range(i*116,116).Any(q=>draft.Map[q]!=saved.Map[q])?"  •":"");
            }
            layout.Content=encoder?"旋钮布局  ⇄":"End 布局  ⇄";
            for(int i=0;i<2;i++){
                int slot=i==0?Codes.RightSlot:Codes.LeftSlot,a=layer*116+slot;
                Show(rot[i],encoder);
                rot[i].Content=(i==0?"顺时针    ":"逆时针    ")+(draft==null?"—":KeyName(draft.Map[a]))+(draft!=null&&saved.Map[a]!=draft.Map[a]?" •":"");
                rot[i].ToolTip=draft==null?null:KeyName(draft.Map[a]);
                Paint(rot[i],selected==slot,"#222937");
            }
            bool can=draft!=null&&online&&Codes.Editable(Pos);
            int x=draft==null?0:draft.Map[Pos],mask=draft==null?0:Mask();
            chosenKey.Text=LayerKeys.Position(layer,selected);
            currentValue.Text=draft==null?"等待连接":"原映射   "+KeyName(saved.Map[Pos]);
            currentValue.ToolTip=currentValue.Text;
            restoreKey.IsEnabled=can&&saved.Map[Pos]!=x;
            group.IsEnabled=value.IsEnabled=can;
            for(int i=0;i<quick.Count;i++){
                quick[i].IsEnabled=can;
                quick[i].Content=(MacEditor?macLabels:winLabels)[i];
                quick[i].ToolTip=KeyName(QuickCode(i));
            }
            for(int i=0;i<4;i++){
                mods[i].Content=(MacEditor?macMods:winMods)[i];
                mods[i].ToolTip=KeyName(224+i)+"    ·    与普通按键组合";
                Paint(mods[i],(mask&(256<<i))!=0,"#2B3341");
                mods[i].IsEnabled=can&&x<4096&&Codes.Basic(x&255);
            }
            bool preset=MacEditor&&LayerKeys.Options(layer,LayerKeys.ComboGroup).Contains(x);
            int sel=mask!=0&&!preset?x&255:x,gi=preset?LayerKeys.ComboGroup:Array.FindIndex(Codes.Items,g=>g.Contains(sel));
            group.SelectedIndex=gi;
            value.ItemsSource=gi<0?new[]{KeyName(x)}:Choices(gi);
            value.SelectedIndex=draft==null?-1:gi<0?0:LayerKeys.Options(layer,gi).IndexOf(sel);
            string warning=can?Codes.UnknownHint(new[]{saved.Map[Pos],x}):"";
            if(warning.Length!=0&&saved.Map[Pos]!=x)
                warning+=Codes.MaintenanceHint(x).Length!=0?"  "+Codes.MaintenanceHint(x):"  点「撤销此键修改」可还原。";
            keyHelp.Text=BindingHelp(x,warning);
            keyHelp.Foreground=C(online&&(warning.Length!=0||Codes.MaintenanceHint(x).Length!=0)?gold:muted);
            sync=false;
        }

    }
}
