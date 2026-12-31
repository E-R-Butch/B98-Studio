using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace Bee {
    internal partial class Studio {
        // The item contains the firmware byte; never derive the byte from a row number.
        internal sealed class ModeItem {
            internal readonly byte Id;
            internal ModeItem(byte id){Id=id;}
            public override string ToString(){return Codes.Effect(Id);}
        }
        readonly ModeItem[] choices=Codes.EffectIds.Select(id=>new ModeItem(id)).ToArray();
        readonly List<Button> samples=new List<Button>();
        readonly List<double[]> taps=new List<double[]>();
        readonly Slider[] sliders=new Slider[5];
        readonly TextBlock[] levels=new TextBlock[5];
        readonly TextBlock[] categories=new TextBlock[5];
        ComboBox modes;
        TextBlock modeHint,readback;
        Button audition,switchOff,undoRGB;
        Border sample;
        ushort[] palette;
        bool paletteBusy,paletteFailed;
        double phase;
        int previewId=-1;
        static bool Reactive(int id){return id==31||id>=33&&id<=44;}
        static bool IgnoreHue(int id){return id==12||id==13||id==14||id>=16&&id<=19||id==31;}
        static bool FixedColors(int id){return id==24||id==28||id==29||id==32||id==45||id==0;}
        void MakeLight(){
            var p=pages[1];
            Label(p,"背光",36,96,16,white,true);
            modes=Picker(p,89,87,236,null);
            modes.ItemsSource=choices;
            modes.SelectionChanged+=delegate{
                var current=modes.SelectedItem as ModeItem;
                if(sync||draft==null||current==null)return;
                draft.RGB[1]=current.Id;RefreshLight();State();
            };
            readback=Label(p,"",347,85,13,mint,true,390);
            modeHint=Label(p,"",347,105,13,muted,false,395);
            switchOff=Btn(p,"关闭背光",748,88,104,38,delegate{
                if(draft==null)return;
                draft.RGB=(byte[])saved.RGB.Clone();
                draft.RGB[1]=0;RefreshLight();State();
            },"#2C3543");
            switchOff.ToolTip="放弃灯光草稿，按键盘原参数关闭背光。点「写入键盘」保存。";
            undoRGB=Btn(p,"还原灯光",861,88,104,38,delegate{draft.RGB=(byte[])saved.RGB.Clone();RefreshLight();State();});
            audition=Btn(p,"实机试灯 5 秒",974,88,150,38,TryLighting,gold,ink);
            ToolTipService.SetShowOnDisabled(audition,true);
            Box(p,36,522,1088,152,panel,15,edge);
            Box(p,547,545,1,105,edge,0);
            string[] columns={"亮度","","速度","色相","饱和度"};
            foreach(int i in new[]{0,2,3,4}){
                double x=i<3?61:574,y=i==0||i==3?551:608;int n=i;
                categories[i]=Label(p,columns[i],x,y,14,soft);
                var s=sliders[i]=Put(p,new Slider{Minimum=0,Maximum=255,IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,TickFrequency=1,Background=C("#384150"),Foreground=C(gold),Cursor=Cursors.Hand},x+69,y-4,i<3?320:277,28);
                levels[i]=Label(p,"",x+(i<3?398:355),y,14,white,true,54);levels[i].TextAlignment=TextAlignment.Right;
                s.ValueChanged+=delegate{if(!sync&&draft!=null&&s.IsEnabled){draft.RGB[n]=(byte)s.Value;UpdateNumbers();PreviewLight();State();}};
            }
            var hue=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
            for(int i=0;i<=12;i++)hue.GradientStops.Add(new GradientStop(ColorAt(i/12.0,1,1).Color,i/12.0));
            sliders[3].Background=hue;sliders[3].Foreground=Brushes.Transparent;
            sample=Box(p,1017,544,80,51,gold,10);
            for(int i=0;i<4;i++){
                int n=i;
                var b=Btn(p,"",1017+21*i,612,17,17,delegate{
                    draft.RGB[3]=(byte)(n==3?0:n*85);draft.RGB[4]=(byte)(n==3?0:255);RefreshLight();State();
                });
                b.Background=ColorAt(i/3.0,i==3?0:.78,1);
                b.ToolTip=new[]{"红色","绿色","蓝色","白色"}[n];samples.Add(b);
            }
        }
        void UpdateNumbers(){
            foreach(int i in new[]{0,2,3,4}){
                levels[i].Text=draft.RGB[i].ToString();
                sliders[i].ToolTip=draft.RGB[i]+" / 255";
            }
            sample.Background=ColorAt(draft.RGB[3]/255.0,draft.RGB[4]/255.0,draft.RGB[0]/255.0);
        }
        void UpdateLightButtons(){
            bool changed=saved!=null&&saved.LedDiff(draft).Any();
            bool canTry=changed&&saved.RGB[1]!=0&&saved.RGB[1]<=45;
            audition.IsEnabled=canTry&&online&&!busy&&!paletteBusy;
            audition.ToolTip=saved!=null&&saved.RGB[1]==0?"先用键盘打开背光，再点右上角刷新。":
                !changed?"先选择与实机不同的灯效或参数。":"临时切换实机灯效，5 秒后自动恢复。试灯时保持连接，勿按灯光快捷键。";
            undoRGB.IsEnabled=changed;switchOff.IsEnabled=draft!=null&&draft.RGB[1]!=0;
        }
        void RefreshLight(){
            if(draft==null)return;
            sync=true;
            int mode=draft.RGB[1];
            modes.SelectedItem=choices.FirstOrDefault(choice=>choice.Id==mode);
            if(previewId!=mode){
                previewId=mode;phase=mode==5?.5:0;taps.Clear();
                if(Reactive(mode)){
                    var tap=Codes.Layout.First(k=>k.Id==82);
                    taps.Add(new[]{X(tap),Y(tap),-.04});
                }
            }
            bool custom=mode==45,on=mode!=0&&mode<=45;
            bool tunable=on&&!FixedColors(mode),adjustHue=tunable&&!IgnoreHue(mode);
            categories[2].Text=mode==2?"色差":mode==3||mode==4?"跨度":"速度";
            foreach(int i in new[]{0,2,3,4}){
                sliders[i].Value=draft.RGB[i];
                bool enabled=i==0?on:i==2?on&&mode!=1&&mode!=31&&mode!=32&&!custom:i==3?adjustHue:tunable;
                sliders[i].IsEnabled=enabled;
                sliders[i].Opacity=categories[i].Opacity=levels[i].Opacity=enabled?1:.34;
            }
            foreach(var b in samples)b.IsEnabled=adjustHue;
            sample.Opacity=adjustHue?1:.25;
            readback.Text="上次回读   "+Codes.Effect(saved.RGB[1])+(mode!=saved.RGB[1]?"     /     预选 "+mode.ToString("00"):"");
            modeHint.Text=mode<Codes.Descriptions.Length?Codes.Descriptions[mode]:"当前模式编号 "+mode+"。";
            if(custom){
                if(palette!=null)modeHint.Text="已读取板载配色  ·  "+palette.Count(v=>v!=0)+" 个位置有颜色。";
                else modeHint.Text=paletteFailed?"未读到板载配色。请刷新后重试。":"正在读取板载逐键配色…";
            }
            modeHint.ToolTip=modeHint.Text;
            sync=false;UpdateNumbers();UpdateLightButtons();
            if(page==1){
                foreach(var c in caps)c.Button.Cursor=Reactive(mode)?Cursors.Hand:Cursors.Arrow;
                PreviewLight();
                if(custom&&IsLoaded&&online&&!busy&&!paletteBusy&&!paletteFailed&&palette==null)LoadPalette();
            }
        }
        async void LoadPalette(){
            paletteBusy=true;State();
            try{
                palette=await Task.Run(delegate{
                    lock(Hid.Transaction)using(var h=new Hid()){var p=new Protocol(h);p.Identify();return p.OptionalPalette();}
                });
            }catch{palette=null;}
            finally{
                paletteBusy=false;paletteFailed=palette==null;
                RefreshLight();State();
            }
        }
        async void TryLighting(){
            if(!online||busy||paletteBusy||!audition.IsEnabled)return;
            var orig=saved.Copy();var target=draft.Copy();
            message="正在试灯   "+Codes.Effect(target.RGB[1])+"     ·     5 秒后自动恢复，请保持连接";
            Diagnostics.Log("试灯  开始  模式 "+target.RGB[1]);
            busy=true;State();
            try{
                await Task.Run(delegate{
                    lock(Hid.Transaction)using(var h=new Hid())Profile.Audition(new Protocol(h),orig,target,delegate{System.Threading.Thread.Sleep(5000);});
                });
                message="试灯结束，原灯效已恢复。";
                Diagnostics.Log("试灯  已恢复原灯效");
            }catch(Exception ex){
                Diagnostics.Log("试灯  中断  "+Diagnostics.Error(ex));
                online=false;message=ex.Message.Split('\n')[0];Notice(ex.Message);
            }finally{busy=false;RefreshAll();}
        }
        static double X(Key k){return (k.X+k.W*.5)/20.25;}
        static double Y(Key k){return (k.Y+k.H*.5)/6.24;}
        void Tap(Key k){
            if(page!=1||draft==null||!Reactive(draft.RGB[1]))return;
            if(taps.Count>=30)taps.RemoveAt(0);
            taps.Add(new[]{X(k),Y(k),phase});
            PreviewLight();
        }
        void TickLighting(){
            if(page!=1||!online||draft==null||!IsActive||WindowState==WindowState.Minimized)return;
            int mode=draft.RGB[1];
            if(mode<5||mode>44||Reactive(mode)&&taps.Count==0)return;
            phase+=mode==31||mode==32?.031:.004+draft.RGB[2]*.000235;
            double history=mode==31?2.51:.65;
            taps.RemoveAll(t=>phase-t[2]>history);
            PreviewLight();
        }
        void PreviewLight(){
            if(draft==null||page!=1)return;
            byte[] rgb=draft.RGB;
            int mode=rgb[1];
            var recent=taps.ToArray();
            foreach(var c in caps){
                var k=c.Key;
                bool modifier=k.Code>=224||k.Code==57||k.Code==43||k.Code==40||k.Code==42||k.Code==41||k.Id==105;
                Color pixel;
                if(mode==45){
                    int cell=palette==null?0:palette[k.Id];
                    pixel=cell==0?Colors.Black:ColorAt((cell&255)/255.0,(cell>>8)/255.0,rgb[0]/255.0).Color;
                }else pixel=RgbPreview.Pixel(mode,X(k),Y(k),k.Id,modifier,rgb,phase,recent);
                int top=Math.Max(pixel.R,Math.Max(pixel.G,pixel.B));
                bool lit=top>1;
                var brush=lit?new SolidColorBrush(pixel):C("#424957");
                c.Bezel.Background=lit?brush:Brushes.Transparent;c.Bezel.Opacity=.33;
                c.Body.BorderBrush=brush;
                if(lit){
                    // Leave legends readable even with low brightness or a deep blue selection.
                    c.Title.Foreground=new SolidColorBrush(Color.FromRgb((byte)(90+pixel.R*.64),(byte)(90+pixel.G*.64),(byte)(90+pixel.B*.64)));
                }else c.Title.Foreground=C("#8D96A6");
            }
        }
    }
}
