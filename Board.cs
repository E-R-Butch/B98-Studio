using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Media.Effects;
using System.Collections.Generic;
namespace Bee {
    internal partial class Studio : Window {
        const string ink="#10131B", panel="#1B202B", edge="#2B3341", muted="#A3ADBF", soft="#D6DEEB", gold="#FFC459", white="#F5F7FA", mint="#61DDB7", red="#FD938B";
        static readonly Dictionary<string,Brush> inks=new Dictionary<string,Brush>();
        static Brush C(string color) {
            Brush b;if(inks.TryGetValue(color,out b))return b;
            b=(Brush)new BrushConverter().ConvertFromString(color);b.Freeze();inks[color]=b;return b;
        }
        static Color Col(string s){return ((SolidColorBrush)C(s)).Color;}
        static Brush Gradient(string a,string b,double angle=90){
            var g=new LinearGradientBrush(Col(a),Col(b),angle);g.Freeze();return g;
        }
        static T Put<T>(Panel parent,T child,double x,double y,double w=0,double h=0) where T:FrameworkElement {
            Canvas.SetLeft(child,x);Canvas.SetTop(child,y);
            if(w>0)child.Width=w;if(h>0)child.Height=h;
            if(parent!=null)parent.Children.Add(child);return child;
        }
        static Border Box(Panel p,double x,double y,double w,double h,string fill=panel,double radius=14,string stroke=null){
            var b=new Border{Background=C(fill),CornerRadius=new CornerRadius(radius)};
            if(stroke!=null){b.BorderBrush=C(stroke);b.BorderThickness=new Thickness(1);}
            return Put(p,b,x,y,w,h);
        }
        static readonly FontFamily UI=new FontFamily("Segoe UI, Microsoft YaHei UI");
        static readonly FontFamily Icons=new FontFamily("Segoe MDL2 Assets");
        static TextBlock Label(Panel p,string s,double x,double y,double size=14,string color=white,bool strong=false,double width=0) {
            var t=new TextBlock{Text=s,FontFamily=UI,FontSize=size,Foreground=C(color),FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis};
            return Put(p,t,x,y,width);
        }
        static TextBlock Glyph(Panel p,string s,double x,double y,double size,string color) {
            var t=Label(p,s,x,y,size,color);t.FontFamily=Icons;return t;
        }
        static Button Btn(Panel p,string s,double x,double y,double w,double h,Action click,string bg="#2B3341",string fg=white){
            var b=new Button{Content=s,Background=C(bg),Foreground=C(fg),FontFamily=UI};
            b.Click+=delegate{click();};return Put(p,b,x,y,w,h);
        }
        static ComboBox Picker(Panel p,double x,double y,double w,string[] items){
            var d=new ComboBox{ItemsSource=items,FontFamily=UI};
            return Put(p,d,x,y,w,39);
        }
        static void Paint(Button b,bool on,string bg="Transparent"){
            b.Background=C(on?gold:bg);b.Foreground=C(on?ink:soft);b.FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;
        }
        static void Show(UIElement x,bool yes){x.Visibility=yes?Visibility.Visible:Visibility.Collapsed;}
        static SolidColorBrush ColorAt(double angle,double sat,double value){
            double h=(angle%1+1)%1*6;
            double c=sat*value, d=c*(1-Math.Abs(h%2-1)),v=value-c;
            double[] vals={c,d,0,0,d,c},gs={d,c,c,d,0,0},bs={0,0,d,c,c,d};int i=(int)h%6;
            return new SolidColorBrush(Color.FromRgb((byte)((vals[i]+v)*255),(byte)((gs[i]+v)*255),(byte)((bs[i]+v)*255)));
        }

        sealed class Cap {
            internal Key Key;internal Grid Button;
            internal Border Body,Face,Mark,Bezel;
            internal TextBlock Title,Legend;internal Viewbox TextFrame;
        }
        readonly List<Cap> caps=new List<Cap>();
        Canvas board;
        void MakeBoard(){
            Housing();
            foreach(var k in Codes.Layout){
                var c=new Cap{Key=k};
                double w=k.W*52-2,h=k.H*52-2;
                c.Button=Put(board,new Grid{Background=Brushes.Transparent,Cursor=Cursors.Hand},k.X*52+1,k.Y*52+1,w,h);
                var g=c.Button;
                var knob=k.Id==18;
                c.Bezel=new Border{CornerRadius=new CornerRadius(knob?26:7),Margin=new Thickness(-2)};
                g.Children.Add(c.Bezel);
                c.Body=new Border{CornerRadius=new CornerRadius(knob?26:5),BorderThickness=new Thickness(1)};
                g.Children.Add(c.Body);
                c.Face=new Border{CornerRadius=new CornerRadius(knob?23:4),Margin=knob?new Thickness(9):new Thickness(4,2,4,8),BorderThickness=new Thickness(.8),BorderBrush=C("#30FFFFFF")};
                g.Children.Add(c.Face);
                c.Title=new TextBlock{FontFamily=UI,FontWeight=FontWeights.SemiBold,FontSize=15,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
                g.Children.Add(c.TextFrame=new Viewbox{Child=c.Title,StretchDirection=StretchDirection.DownOnly,Margin=knob?new Thickness(7,4,7,4):new Thickness(6,3,6,7)});
                c.Legend=new TextBlock{FontFamily=UI,FontSize=10.5,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,10)};
                g.Children.Add(c.Legend);
                c.Mark=new Border{Width=5,Height=5,CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,5,6,0),Background=C("#E78A00")};
                g.Children.Add(c.Mark);

                g.MouseEnter+=delegate{if(page==0)g.Opacity=.8;};
                g.MouseLeave+=delegate{g.Opacity=1;};
                g.MouseLeftButtonDown+=(o,e)=>{if(page==TriggerPage&&online){InspectKey(k.Id);e.Handled=true;return;}if(page==1){Tap(k);return;}if(page==0&&draft!=null&&online){selected=k.Id;RefreshEditor();DrawBoard();e.Handled=true;}};
                caps.Add(c);
            }
            DrawBoard();
        }
        void DrawBoard(){
            if(board==null)return; HousingTheme(); if(page==StoragePage||InDial)return;
            foreach(var c in caps){
                var k=c.Key;bool knob=k.Id==18;
                if(knob||k.Id==17)Show(c.Button,knob==encoder);
                if(page==TriggerPage){DrawTriggerCap(c);continue;}
                c.Button.Opacity=1;
                c.Mark.Background=C("#E78A00");
                int shown=page==0?layer:0;
                int pos=shown*116+k.Id,code=draft==null?LayerKeys.FactoryCode(shown,k):draft.Map[pos];
                bool chosen=page==0&&k.Id==selected&&draft!=null;
                c.Button.Cursor=(page==0||page==1&&draft!=null&&Reactive(draft.RGB[1]))&&online?Cursors.Hand:Cursors.Arrow;
                PaintCap(c,chosen,knob,code);
                string name=LayerKeys.Name(shown,code);
                string tip=LayerKeys.Position(shown,k.Id)+"   ·   "+name+(name.Contains("0x")?"":"   /   0x"+code.ToString("X4"));
                if(shown==2&&MacFnLegend(k.Id)!="")
                    tip+="\nFn + F"+k.Id+"   ·   "+LayerKeys.Name(3,draft.Map[3*116+k.Id]);
                if(page==0&&draft!=null&&(Codes.UnknownFunction(code)||Codes.UnknownFunction(saved.Map[pos])))
                    tip+="\n建议保留原绑定。";
                c.Button.ToolTip=draft==null?null:tip;
                Show(c.Mark,page==0&&draft!=null&&code!=saved.Map[pos]);
                if(page==1){
                    c.Body.Background=C("#282E39");c.Face.Background=Gradient("#3B4252","#242A35");
                    c.Body.BorderBrush=C("#444B59");
                }
            }
            if(page==1)PreviewLight();
        }
    }
}
