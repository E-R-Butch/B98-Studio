using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Bee {
    internal partial class Studio {
        readonly TriggerRun knobTest=new TriggerRun(true);
        readonly DialStats turns=new DialStats();
        readonly DialInput mediaInput=new DialInput();
        bool InDial {get{return page==TriggerPage&&run==knobTest;}}
        bool InspectingDial {get{return run.PhysicalDial&&run.Selected==TriggerRun.DialSlot;}}
        Button scanDial,flipDial;
        Canvas normalHeader,regularStats,dialBody;
        TextBlock dialTip,ringCount,ringTitle,summaryCount,buttonTotals,buttonTime,dialStatus,buttonNote,infoMessage;
        readonly TextBlock[] stepNumbers=new TextBlock[2],stepNames=new TextBlock[2],stepHints=new TextBlock[2],arrows=new TextBlock[2];
        Border pointer,innerDisc,passBar;
        readonly Border[] marks=new Border[3];
        bool noMedia;
        int lastAction=-1;
        uint pulseAt;
        TextBlock Centered(Canvas p,string text,double x,double y,double width,double size,string color,bool strong=false){
            var t=Label(p,text,x,y,size,color,strong,width);t.TextAlignment=TextAlignment.Center;return t;
        }
        void MakeDial(Canvas p){
            scanDial=Btn(p,"旋钮测试",248,90,104,34,delegate{
                if(InDial)return;
                if(testing)StopTest();
                run=knobTest;RefreshTrigger();DrawBoard();
            });
            dialBody=Put(p,new Canvas(),0,0);
            var d=dialBody;
            dialTip=Label(d,"",380,97,14,soft,false,567);
            var panelTop=Box(d,36,140,1088,370,panel,19,edge);
            panelTop.Background=new RadialGradientBrush(Col("#2F3849"),Col("#171C26")){RadiusX=.55,RadiusY=1.32};
            for(int i=0;i<2;i++){
                int x=i==0?68:779;
                arrows[i]=Centered(d,i==0?"↶":"↷",x,178,313,48,muted);
                arrows[i].FontFamily=new FontFamily("Segoe UI Symbol");
                Centered(d,i==0?"左转  ·  逆时针":"右转  ·  顺时针",x,249,313,17,soft,true);
                stepNumbers[i]=Centered(d,"0",x,270,313,60,white,true);
                stepNames[i]=Centered(d,"",x,363,313,15,muted);
                stepHints[i]=Centered(d,"",x,405,313,13,muted,true);
            }
            Box(d,444,184,272,272,"#0F131B",136,"#394152");
            for(int i=0;i<60;i++){
                double rad=Math.PI*i/30;
                double length=i%5==0?12:6;
                var l=Box(d,579+153*Math.Sin(rad),320-153*Math.Cos(rad)-length/2,2,length,i%5==0?"#ADB7C6":"#606B7B",1);
                l.RenderTransformOrigin=new Point(.5,.5);l.RenderTransform=new RotateTransform(i*6);
            }
            var metal=Box(d,455,195,250,250,"#732139",125);
            var redRing=new LinearGradientBrush{StartPoint=new Point(0,.2),EndPoint=new Point(.95,.93)};
            string[] sheen={"#651B38","#DA6480","#8B2345","#B9425B","#621634","#C85872","#792446"};
            for(int i=0;i<sheen.Length;i++)redRing.GradientStops.Add(new GradientStop(Col(sheen[i]),i/(double)(sheen.Length-1)));
            metal.Background=redRing;
            Box(d,467,207,226,226,"#902845",113,"#DB8492");
            Box(d,483,223,194,194,"#662238",97,"#661B37");
            innerDisc=Box(d,488,228,184,184,"#F7F1ED",92,"#F0DAD2");
            pointer=Box(d,575,196,10,24,gold,5,"#FFE0A1");
            pointer.RenderTransformOrigin=new Point(.5,.5);
            ringTitle=Centered(d,"按压",499,265,162,15,"#765365",true);
            ringCount=Centered(d,"0",497,283,166,48,"#75223D",true);
            Centered(d,"完整按放",499,355,162,13,"#745969");
            int[] x0={36,404,772};
            for(int i=0;i<3;i++)Box(d,x0[i],522,352,152,panel,15,edge);
            Label(d,"检测进度",58,540,14,muted);
            summaryCount=Label(d,"",58,564,24,white,true,298);
            Box(d,59,610,301,5,"#343E4F",3);
            passBar=Box(d,59,610,1,5,mint,3);
            for(int i=0;i<3;i++){
                marks[i]=Box(d,60+i*104,636,8,8,"#536075",4);
                Label(d,new[]{"左转","按压","右转"}[i],76+i*104,630,13,soft);
            }
            Label(d,"旋钮开关  ·  USB 读取",426,540,14,muted);
            buttonTotals=Label(d,"",426,565,22,white,true,310);
            buttonTime=Label(d,"",426,605,14,soft,false,310);
            buttonNote=Label(d,"",426,631,13,muted,false,310);
            Label(d,"最近动作",795,540,14,muted);
            dialStatus=Label(d,"",795,565,21,white,true,304);
            infoMessage=Label(d,"",795,604,13,soft,false,306);
            Label(d,"测试时旋钮仍会执行已绑定的功能。",795,631,13,muted);
            flipDial=Btn(triggerFooter,"对调左右标注",0,0,156,41,delegate{
                if(testing||!InDial)return;
                Codes.FlipDial=!Codes.FlipDial;SaveTheme();RefreshAll();
            },"#262E3C",soft);
            flipDial.ToolTip="若左转时右边计数，暂停后点此项。仅对调本机测试和映射页的方向标注，键盘配置保持不变。";
        }
        void SetupDial(){
            if(saved==null)return;
            bool layoutChanged=knobTest.Configure(saved.Map,encoder);
            if(encoder)knobTest.Select(TriggerRun.DialSlot);
            if(turns.Configure(saved.Map,encoder)||layoutChanged){ClearDial();}
            if(run==knobTest&&!encoder)run=allKeys;
        }
        void ClearDial(){
            knobTest.Reset();turns.Clear();lastAction=-1;noMedia=false;
        }
        void UpdateDialLayout(){
            bool show=InDial;
            Show(normalHeader,!show);Show(regularStats,!show);Show(dialBody,show);
            scanDial.IsEnabled=encoder;ToolTipService.SetShowOnDisabled(scanDial,true);Show(flipDial,show);Show(viewDetails,!show);
            scanDial.ToolTip=encoder?"分别检查按下、左转和右转":"请在键位映射页将 End 布局切换为旋钮布局。";
            Paint(scanDial,show);
            if(show){
                Paint(scanOne,false);Paint(scanAll,false);
                Show(goalList,false);Show(goalTitle,false);Show(fnButton,false);
                Show(thresholdList,false);Show(thresholdLabel,false);
            }
        }
        void StartDialInputs(){
            noMedia=turns.MediaNeeded&&!mediaInput.Start(new WindowInteropHelper(this).Handle);
            turns.Pause();
        }
        void StopDialInputs(){
            mediaInput.End();turns.Pause();
        }
        void DialMedia(int code,bool down){DialOutput(code,down,true);}
        void DialKeyboard(int code,bool down){DialOutput(code,down,false);}
        void DialOutput(int code,bool down,bool media){
            if(!InDial||!testing||!online||!run.Running||busy)return;
            var direction=turns.Input(code,down,media);
            if(direction<0)return;
            lastAction=direction;pulseAt=unchecked((uint)Environment.TickCount);UpdateDial();
        }
        string DirectionIssue(int slot){
            if(turns.Issue(slot)!=null)return turns.Issue(slot);
            return noMedia&&DialInput.Supports(turns.Code(slot))?"多媒体输入不可用，请重试":null;
        }
        void TickDial(){
            if(!InDial||!testing||run.Current==null)return;
            if(run.Current.Held)
                buttonTime.Text="持续按住  ·  约 "+Elapsed(unchecked((uint)Environment.TickCount-run.Current.Started));
            if(pulseAt!=0&&unchecked((uint)Environment.TickCount-pulseAt)>220){
                pulseAt=0;UpdateDial();
            }
        }
        string DialHelp(){
            if(!encoder)return "在「键位映射」中切到旋钮布局。";
            if(run.DialFailed)return "旋钮开关读取中断，请检查 USB 连接后重试。";
            if(noMedia)return "多媒体输入启动失败，暂停后重试。";
            if(run.Running&&run.DialPreheld)return "请先松开旋钮，再重新按下。";
            if(run.Running&&turns.FnHeld)return "请松开 Fn，单独转动旋钮。";
            if(run.Running)return "测试时请单独操作旋钮。";
            return "方向相反时，点「对调左右标注」。";
        }
        void UpdateDial(){
            if(!InDial)return;
            bool live=run.Running;
            var s=run.Current;
            if(s==null)return;
            int left=Codes.LeftSlot,right=Codes.RightSlot;
            int n=0;
            for(int i=0;i<2;i++){
                int slot=i==0?left:right;
                int count=turns.Count(slot);
                bool recent=live&&pulseAt!=0&&lastAction==slot;
                string issue=DirectionIssue(slot);
                stepNumbers[i].Text=count.ToString();
                arrows[i].Foreground=stepNumbers[i].Foreground=C(recent?gold:count>0?mint:soft);
                stepNames[i].Text="绑定   "+Codes.Name(turns.Code(slot));
                stepHints[i].Text=issue??(count>0?"已检测":"等待旋转");
                stepHints[i].Foreground=C(issue!=null?red:count>0?mint:muted);
                marks[i*2].Background=C(count>0?mint:"#536075");if(count>0)n++;
            }
            if(s.Releases>0)n++;
            marks[1].Background=C(s.Releases>0?mint:"#536075");
            bool held=s.Held;
            ringTitle.Text=held?"已按下":"按压";
            ringCount.Text=s.Releases.ToString();
            innerDisc.Background=held?Gradient("#F5C670","#FFE9BC"):Gradient("#FFFCF7","#E1D6CC",56);
            pointer.RenderTransform=new RotateTransform((turns.Count(right)-turns.Count(left))*15,0,112);
            summaryCount.Text=n+" / 3   "+(n==3?"三项已检测":live?"检测中":"项已完成");
            summaryCount.Foreground=C(n==3?mint:white);
            passBar.Width=Math.Max(1,n*301.0/3);Show(passBar,n>0);
            buttonTotals.Text="按下  "+s.Presses+"      松开  "+s.Releases;
            buttonTime.Text=held?"正在按住":s.HasHold?"上次按住    约 "+Elapsed(s.LastHold):"上次按住    —";
            buttonNote.Text=run.DialFailed?"无法读取开关，请重试":s.Interrupted>0?"中断时未松开 "+s.Interrupted+" 次":"绑定   "+Codes.Name(saved.Map[18]);
            dialStatus.Text=held?"旋钮按下":lastAction==18?"旋钮已松开":lastAction==left?"左转  ·  逆时针":lastAction==right?"右转  ·  顺时针":"等待操作";
            dialStatus.Foreground=C(held?gold:lastAction==-1?white:mint);
            infoMessage.Text="旋转合计  "+turns.Total+" 次";
            dialTip.Text=live&&!run.DialReady&&!run.DialFailed?"正在连接，请先松开旋钮…":"左转一格、右转一格，再按住旋钮约半秒后松开。";
            runButton.Content=live?"暂停测试":s.Presses+turns.Total>0?"继续测试":"开始测试";
            runButton.IsEnabled=online&&!busy;
            runButton.Background=C(live?"#334054":gold);runButton.Foreground=C(live?white:ink);
            clean.IsEnabled=!live&&!busy&&(s.Presses+turns.Total>0||run.DialFailed);
            flipDial.IsEnabled=!live&&!busy;
            if(online&&!busy){status.Text=DialHelp();status.ToolTip=status.Text;}
        }
        void DialPanelForKey(){
            if(!InspectingDial)return;
            if(run.Single){Show(thresholdList,false);Show(thresholdLabel,false);}
            var s=run.Current;
            gapTitle.Text="旋钮按压    /    USB 读取";
            gapCount.Text=run.DialFailed?"读取中断":run.DialPreheld?"先松开旋钮":s.Held?"已按下":s.Releases>0?"按放已确认":run.Running?"等待按下":"等待测试";
            gapCount.Foreground=C(run.DialFailed?red:s.Held?gold:s.Releases>0?mint:white);
            gapHint.Text="按住半秒后松开。旋钮按压功能保持启用。";
            gapNote.Text="左右旋转请到「旋钮测试」查看。";
            if(!s.Held)keyHint.Text="上次按住    "+(s.HasHold?"约 "+Elapsed(s.LastHold):"—");
            if(s.Interrupted==0)detailLine.Text="平均按住    "+(s.HasHold?"约 "+Elapsed((uint)Math.Round((double)s.TotalHold/s.Releases)):"—");
        }
    }
}
