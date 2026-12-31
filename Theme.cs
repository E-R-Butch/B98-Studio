using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
namespace Bee {
    internal partial class Studio {
        int theme;
        ComboBox styles;
        readonly string[] styleNames={"复古红白","雾蓝米白","石墨黑"};
        internal static string Settings {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"B98 Studio","appearance.txt");}}
        void ReadTheme(){
            try{
                var a=File.ReadAllLines(Settings);
                int idx;
                if(a.Length>=2&&Int32.TryParse(a[0],out idx)&&idx>=0&&idx<styleNames.Length){
                    theme=idx;encoder=a[1]!="end";
                    Codes.FlipDial=a.Length>=3&&a[2]=="flip";
                }
            }catch{}
        }
        void SaveTheme(){
            if(!IsLoaded)return;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(Settings));
                File.WriteAllLines(Settings,new[]{theme.ToString(),encoder?"knob":"end",Codes.FlipDial?"flip":"normal"});
            }catch{Notice("外观已切换，但本机未能保存偏好。");}
        }
        void MakeStyles(Canvas p){
            ReadTheme();
            styles=Picker(p,523,92,128,styleNames);styles.SelectedIndex=theme;
            styles.ToolTip="更换键盘外观";
            styles.SelectionChanged+=delegate{
                if(styles.SelectedIndex<0)return;
                theme=styles.SelectedIndex;SaveTheme();DrawBoard();
            };
        }
        Border shell,rim,indicators,plate,lip;
        TextBlock branding;
        void Housing(){
            var deck=Put(root,new Canvas(),36,140,1088,370);
            shell=Box(deck,0,0,1088,370,"#CCBCAE",17,"#BCB0A4");
            shell.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=20,ShadowDepth=5,Color=Colors.Black,Opacity=.37};
            rim=Box(deck,1,1,1086,364,"#F8F2EF",16,"#FEFDF9");
            lip=Box(deck,899,3,143,5,"#D5BCB5",3);
            plate=Box(deck,19,4,47,12,"#BDB3AE",2);
            branding=Label(deck,"ilovbee",27,3,9,"#372A2E",true);
            board=Put(deck,new Canvas(),17.5,20,1053,325);
            indicators=Box(board,53,3,47,46,"#D5C9C0",4);
            foreach(int i in new[]{0,1,2}){
                var light=Box(board,63,10+13*i,6,6,i==0?"#8ECBB4":"#B8A8A3",4,"#A89990");
                light.ToolTip="指示灯装饰";
                Label(board,new[]{"1","A","↓"}[i],79,6+13*i,9,"#827471",true);
            }
        }
        void HousingTheme(){
            bool night=theme==2||page==1;
            shell.Background=night?Gradient("#414857","#181D27"):Gradient("#F0E3D8","#B9A899");
            shell.BorderBrush=C(night?"#444D5B":"#DBCEC0");
            rim.Background=night?Gradient("#343A45","#262A35"):Gradient("#FFFAF6","#E6DCD1");
            rim.BorderBrush=C(night?"#444D5B":"#FFFAFA");
            indicators.Background=night?C("#252937"):C("#E9DED4");
            plate.Background=night?C("#555C66"):Gradient("#ABA09B","#E4DFD3");
            branding.Foreground=C(night?"#F0F3FB":"#393338");
            lip.Background=C(night?"#575966":theme==0?"#C79699":"#A7B2BE");
            Show((Canvas)board.Parent,page!=StoragePage&&!InDial);
        }
        static string Sub(int code){
            if(code>=30&&code<=39)return "!@#$%^&*()"[code-30].ToString();
            if(code>=89&&code<=99)return new[]{"End","↓","PgDn","←","","→","Home","↑","PgUp","Ins","Del"}[code-89];
            switch(code){
                case 45:return "_";case 46:return "+";case 47:return "{";case 48:return "}";case 49:return "|";
                case 51:return ":";case 52:return "\"";case 53:return "~";case 54:return "<";case 55:return ">";case 56:return "?";
                default:return "";
            }
        }
        string MacFnLegend(int id){
            if(draft==null||id<1||id>12||draft.Map[2*116+105]!=0x5223)return "";
            int code=draft.Map[3*116+id];
            if(code==1)return "";
            string label=LayerKeys.Cap(3,code);
            return label.Length<=5?label:"Fn";
        }
        string MacLegend(int id,int code){
            switch(code){
                case 224:case 228:return "control";
                case 225:case 229:return "shift";
                case 226:case 230:return "option";
                case 227:case 231:return "command";
            }
            if(layer==2&&id>=1&&id<=12&&code==57+id)return MacFnLegend(id);
            return code>=89&&code<=99?"":Sub(code);
        }
        void PaintCap(Cap c,bool chosen,bool knob,int code){
            int id=c.Key.Id;
            bool accent=id==0||knob||id==70||id==94||id==101||id>=107&&id<=109;
            int basic=c.Key.Code;
            bool mod=basic>=224||basic>=62&&basic<=65||basic>=70&&basic<=87&&basic!=82||basic==42||basic==43||basic==57;
            bool dark=theme==2;
            c.Bezel.Opacity=1;
            c.Bezel.Background=chosen?C("#FFB646"):Brushes.Transparent;
            string baseColor=dark?"#282D36":"#C2B5AD",txt=dark?"#FCFCFD":theme==0?"#7C213C":"#323B4B";
            string top=dark?"#484E5B":"#FFFFFE",bottom=dark?"#343947":"#F6F1EA",stroke=dark?"#141821":"#9C9089";
            if(mod){
                baseColor=dark?"#222634":theme==0?"#A28A77":"#666D7C";
                top=dark?"#303340":theme==0?"#F1DFCA":"#8A98AE";
                bottom=dark?"#282B34":theme==0?"#E1CFBA":"#737F93";
                if(theme==1)txt=white;
            }
            if(accent){
                top=theme==0?"#B44162":dark?"#F3F4F7":"#626F85";
                bottom=theme==0?"#962E4C":dark?"#C9CFD9":"#515C71";
                baseColor=theme==0?"#661B37":dark?"#878F9C":"#374153";
                stroke=theme==0?"#672339":dark?"#545966":"#344150";
                txt=dark?"#222839":"#FFF6EE";
            }
            if(chosen&&!knob){top="#FFF1CD";bottom="#FFDA97";baseColor="#CD8D32";txt="#452909";stroke="#BD741E";}
            c.Body.Background=Gradient(top,baseColor);
            c.Body.BorderBrush=C(stroke);c.Face.Background=Gradient(top,bottom);
            if(knob){
                var ring=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.45)};
                double[] offsets={0,.18,.37,.62,.85,1};string[] colors={baseColor,top,bottom,baseColor,top,bottom};
                for(int i=0;i<6;i++)ring.GradientStops.Add(new GradientStop(Col(colors[i]),offsets[i]));
                c.Body.Background=ring;c.Face.Background=Gradient("#EAE6E4","#FFFFFF",25);
                txt=theme==0?"#872740":"#464D5D";
            }
            c.Title.Foreground=C(txt);
            int shown=page==0?layer:0;
            bool mac=LayerKeys.IsMac(shown);
            string s=LayerKeys.Cap(shown,code);
            if(code==44&&id==101)s="——";
            if(code==40&&id==70&&!mac)s="Enter  ↵";
            if(code==168&&knob)s="◉";
            if(id==105&&(code==0x5221||code==0x5223))s="Fn";
            if(id==96&&code==227&&!mac)s="⊞";
            bool disabledWin=page==0&&layer==0&&id==WinKeyLock.Slot&&code==WinKeyLock.Disabled&&
                saved!=null&&saved.Map[id]==WinKeyLock.Disabled;
            if(disabledWin)s="⊞";
            c.Title.Text=s;c.Title.TextAlignment=TextAlignment.Center;
            c.Title.FontSize=s.Length<=1?16:s.Length==2?14:s.Length>=5&&c.Key.W==1?10:12;
            c.Title.FontWeight=s.Length==1?FontWeights.Bold:FontWeights.SemiBold;
            c.Legend.Text=disabledWin?"已禁用":Codes.UnknownFunction(code)&&!knob?code.ToString("X4"):mac?MacLegend(id,code):Sub(code);
            c.Legend.Foreground=C(txt);
            c.Legend.FontSize=mac&&c.Legend.Text.Length>=6?9.5:10.5;
            bool two=c.Legend.Text!=""&&page!=1&&!knob;
            Show(c.Legend,two);
            c.TextFrame.Margin=knob?new Thickness(10):new Thickness(6,3,6,two?20:10);
            c.Title.InvalidateMeasure();c.TextFrame.InvalidateMeasure();c.Button.InvalidateMeasure();
        }
    }
}
