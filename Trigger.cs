using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Bee {
    internal partial class Studio {
        readonly TriggerRun allKeys=new TriggerRun(false),oneKey=new TriggerRun(true);
        TriggerRun run;
        readonly int[] targets={1,5,10,20,50,100};
        readonly int[] thresholds={10,20,30,50};
        Canvas triggerFooter;
        Button scanAll,scanOne,runButton,viewDetails,clean;
        ComboBox goalList,thresholdList;
        TextBlock goalTitle,tally,tallyTitle,tallyHint,keyTitle,keyCount,keyHint;
        TextBlock gapCount,gapTitle,gapHint,detailLine;
        Border progress;
        bool updateOptions;
        void MakeTrigger(){
            SetupTriggerInput();
            run=allKeys;
            var p=pages[TriggerPage];
            Box(p,36,86,320,42,"#1C222E",11,edge);
            scanAll=Btn(p,"全键检查",40,90,103,34,delegate{SetTriggerMode(false);});
            scanOne=Btn(p,"单键连按",144,90,103,34,delegate{SetTriggerMode(true);});
            normalHeader=Put(p,new Canvas(),0,0);
            string[] labels={"按住","完成","短间隔","跳过"};
            string[] colors={gold,mint,red,"#778195"};
            double[] xs={370,430,490,566};
            for(int i=0;i<4;i++){
                Box(normalHeader,xs[i],103,9,9,colors[i],5);
                var tag=Label(normalHeader,labels[i],xs[i]+14,97,13,soft);
                tag.ToolTip=new[]{"正在按住","已收到一次完整的按下和松开","松开后短时间内再次按下","当前映射无法单独识别此键"}[i];
            }
            thresholdLabel=Label(p,"短间隔 ≤",627,97,13,muted);
            fnButton=Btn(p,"Fn 独立检测",802,87,142,40,PickFn);
            thresholdList=Picker(p,690,87,96,thresholds.Select(x=>x+" ms").ToArray());
            thresholdList.ToolTip="同一键松开后，在设定时间内再次按下会标红。";
            thresholdList.SelectionChanged+=delegate{
                if(updateOptions||thresholdList.SelectedIndex<0)return;
                run.Threshold=thresholds[thresholdList.SelectedIndex];
                UpdateTrigger();DrawBoard();
            };
            goalTitle=Label(p,"目标",804,97,13,muted);
            goalList=Picker(p,842,87,102,targets.Select(x=>x+" 次").ToArray());
            goalList.SelectionChanged+=delegate{
                if(updateOptions||goalList.SelectedIndex<0)return;
                oneKey.Goal=targets[goalList.SelectedIndex];oneKey.Reset();UpdateTrigger();DrawBoard();
            };
            runButton=Btn(p,"开始测试",962,87,162,40,ToggleTrigger,gold,ink);
            runButton.FontWeight=FontWeights.SemiBold;

            var main=p;
            p=regularStats=Put(main,new Canvas(),0,0);
            Box(p,36,522,324,152,panel,15,edge);
            tallyTitle=Label(p,"全键进度",58,539,14,muted,false,279);
            tally=Label(p,"",58,563,26,white,true,280);
            Box(p,59,608,277,6,"#333C4C",3);
            progress=Box(p,59,608,1,6,mint,3);
            tallyHint=Label(p,"",58,630,13,soft,false,280);

            Box(p,374,522,370,152,panel,15,edge);
            keyTitle=Label(p,"",397,539,14,muted,false,319);
            keyCount=Label(p,"",396,564,23,white,true,325);
            keyHint=Label(p,"",397,603,14,soft,false,318);
            detailLine=Label(p,"",397,631,13,muted,false,321);

            Box(p,758,522,366,152,panel,15,edge);
            gapTitle=Label(p,"",780,539,14,muted,false,319);
            gapCount=Label(p,"",780,564,23,white,true,320);
            gapHint=Label(p,"",780,605,13,soft,false,321);
            gapNote=Label(p,"红色标记表示短间隔重按。",780,631,13,muted);
            triggerFooter=Put(root,new Canvas(),812,705,312,41);
            viewDetails=Btn(triggerFooter,"查看未测",0,0,156,41,TriggerDetails,"#262E3C",soft);
            clean=Btn(triggerFooter,"清空本轮",168,0,144,41,delegate{
                if(testing)StopTest();if(InDial)ClearDial();else run.Reset();UpdateTrigger();DrawBoard();
            },"#2C3543",soft);
            MakeDial(main);
        }
        void SetTriggerMode(bool single){
            if(!InDial&&run.Single==single)return;
            if(testing)StopTest();
            if(single&&oneKey.TotalDown==0&&oneKey.Current!=null){
                bool wasFn=oneKey.UsesSwitches;
                if(oneKey.Select(allKeys.Selected)){
                    if(oneKey.UsesSwitches)oneKey.Goal=1;
                    else if(wasFn&&oneKey.Goal==1)oneKey.Goal=10;
                }
            }
            run=single?oneKey:allKeys;
            RefreshTrigger();DrawBoard();
        }
        void RefreshTrigger(){
            if(run==null)return;
            if(saved!=null){
                allKeys.Configure(saved.Map,encoder);oneKey.Configure(saved.Map,encoder);
                SetupDial();
            }
            if(page!=TriggerPage)return;
            updateOptions=true;
            thresholdList.SelectedIndex=Array.IndexOf(thresholds,run.Threshold);
            goalList.SelectedIndex=Array.IndexOf(targets,oneKey.Goal);
            updateOptions=false;
            UpdateTrigger();
        }
        void ToggleTrigger(){
            if(!online||busy||page!=TriggerPage)return;
            if(testing){
                if(run.Single&&!InDial)run.Stop(true);
                StopTest();return;
            }
            if(run.Current==null)return;
            if(!BeginTest())return;
            if(InDial)StartDialInputs();
            run.Start();UpdateTrigger();DrawBoard();StartFnReader();
        }
        void InspectKey(int slot){
            bool wasFn=run!=null&&run.Single&&run.UsesSwitches;
            if(run==null||page!=TriggerPage||!online||!run.Select(slot))return;
            if(run.Single&&run.UsesSwitches)run.Goal=1;
            else if(wasFn&&run.Goal==1)run.Goal=10;
            RefreshTrigger();DrawBoard();
        }
        void TriggerInput(int code,bool pressed,uint now){
            if(!testing||page!=TriggerPage||!online||busy)return;
            int prev=run.Selected;
            int slot=run.Accept(code,pressed,now);
            if(slot<0)return;
            foreach(var c in caps)if(c.Key.Id==slot||c.Key.Id==prev)DrawTriggerCap(c);
            UpdateTrigger();
        }
        string TriggerHelp(){
            if(InDial)return DialHelp();
            if(run==null||run.Size==0)return "当前布局没有可单独识别的按键。";
            if(run.UsesDial&&run.DialFailed)return "旋钮按压读取中断，已保留进度。请检查连接后重试。";
            if(run.UsesDial&&run.DialPreheld)return "请先松开旋钮，再按住约半秒并松开。";
            if(InspectingDial&&run.Single){
                if(run.Running&&!run.DialReady)return "正在连接，请先松开旋钮。";
                if(run.Running&&run.Current.Held)return "旋钮已按下，请松开。";
                if(run.Running)return run.Goal==1?"请按住旋钮约半秒再松开，确认后自动结束。":"请慢按旋钮 "+run.Goal+" 次，松开后点「结束并对比」。";
                if(!run.Finished)return "点「开始测试」后按压旋钮。左右转动请使用「旋钮测试」。";
            }
            var fnMessage=FnMessage();if(fnMessage!=null)return fnMessage;
            if(run.Single){
                if(run.Running)return "只按 "+Codes.Pos(run.Selected)+" 共 "+run.Goal+" 次，松开后点「结束并对比」。系统长按重复不计数。";
                if(run.Finished)return "本轮已结束。点击键帽可更换目标，点「重新测试」开始新一轮。";
                if(run.TotalDown>0)return "测试已暂停。松开按键后继续，或清空本轮重新测试。";
                return "先点键帽选定目标，再点「开始测试」。按指定次数后手动结束，核对实收次数。";
            }
            if(run.Running)return "逐键按下再松开，绿色表示完成。点击键帽查看统计，切出窗口自动暂停。";
            if(run.Completed==run.Size)return "已完成全部可识别按键。可查看标记并用单键连按复测。";
            if(run.TotalDown>0)return "已暂停并保留进度。请松开按键后继续，或查看未测按键。";
            return "点击「开始测试」后逐个按键。灰色位置无法单独识别，不计入进度。";
        }
        static string Elapsed(uint ms){return ms<1000?ms+" ms":(ms/1000.0).ToString("0.00")+" 秒";}
        void TickTrigger(){
            if(InDial){TickDial();return;}
            if(page!=TriggerPage||!testing||run.Current==null||!run.Current.Held)return;
            uint age=unchecked((uint)Environment.TickCount-run.Current.Started);
            if(age>0x7fffffff)age=0;
            keyHint.Text="正在按住    "+(run.Current.Sampled?"约 ":"")+Elapsed(age);
        }
        void UpdateTrigger(){
            if(page!=TriggerPage||run==null)return;
            UpdateDialLayout();
            if(InDial){UpdateDial();return;}
            bool single=run.Single,live=run.Running;
            var s=run.Current;
            Paint(scanAll,!single);Paint(scanOne,single);
            Show(goalTitle,single);Show(goalList,single);
            goalList.IsEnabled=!live;thresholdList.IsEnabled=!live;
            clean.IsEnabled=!busy&&!live&&(run.TotalDown>0||run.Finished);
            viewDetails.IsEnabled=saved!=null&&!busy&&!live;
            viewDetails.Content=single?"本轮详情":"未测与复测";
            runButton.Content=live?(single?"结束并对比":"暂停测试"):run.Finished?"重新测试":run.TotalDown>0?"继续测试":"开始测试";
            runButton.IsEnabled=online&&!busy&&s!=null;
            runButton.Background=C(live?"#334054":gold);runButton.Foreground=C(live?white:ink);
            tallyTitle.Text=single?"完整触发    /    目标次数":"已测按键    /    可识别键";
            int done=single?run.TotalUp:run.Completed,goal=single?run.Goal:run.Size;
            tally.Text=done+"   /   "+goal;
            bool full=done==goal&&goal>0;
            bool mismatch=single&&run.Finished&&(!full||run.Interrupted!=0);
            tally.Foreground=progress.Background=C(mismatch?red:full?mint:live?gold:white);
            progress.Width=Math.Max(1,Math.Min(277,277.0*done/Math.Max(1,goal)));
            Show(progress,done>0);
            if(single&&run.Finished){
                int diff=done-goal;
                tallyHint.Text=run.Interrupted!=0?"有未配对的按下，请松开后重测":diff==0?"实收次数与目标一致":diff<0?"比目标少 "+(-diff)+" 次，请复测":"比目标多 "+diff+" 次，请复测";
            }else if(single)tallyHint.Text=live?"按完 "+goal+" 次后手动结束":"点键帽选择要测试的按键";
            else tallyHint.Text="未测 "+(goal-done)+" 键     ·     已完成 "+run.TotalUp+" 次按放";
            string name=s==null?"—":Codes.Pos(run.Selected);
            keyTitle.Text=(single?"目标键    ":"当前键    ")+name+(s!=null&&s.Held?"     ·     按住中":"");
            keyTitle.Foreground=C(s!=null&&s.Held?gold:muted);
            keyCount.Text="按下  "+(s==null?0:s.Presses)+"      松开  "+(s==null?0:s.Releases);
            keyHint.Text="上次按住    "+(s!=null&&s.HasHold?Elapsed(s.LastHold):"—");
            if(s!=null&&s.Held)TickTrigger();
            detailLine.Text=s!=null&&s.Interrupted>0?"中断时有 "+s.Interrupted+" 次按下未收到松开":"平均按住    "+(s!=null&&s.HasHold?Elapsed((uint)Math.Round((double)s.TotalHold/s.Releases)):"—");
            gapTitle.Text="短间隔重按    /    同键松开后 ≤ "+run.Threshold+" ms";
            int flagged=run.FastCount;
            gapCount.Text=flagged+" 次"+(single?"":"       当前键  "+(s==null?0:s.Fast(run.Threshold))+" 次");
            gapCount.Foreground=C(flagged==0?white:red);
            gapHint.Text="当前键最近间隔   "+(s!=null&&s.HasGap?Elapsed(s.LastGap):"—")+"      最短   "+(s!=null&&s.HasGap?Elapsed(s.MinGap):"—");
            FnPanel();
            DialPanelForKey();
            if(online&&!busy){status.Text=TriggerHelp();status.ToolTip=status.Text;}
        }
        void DrawTriggerCap(Cap c){
            int id=c.Key.Id;
            var s=run.Stats(id);
            int code=saved==null?c.Key.Code:saved.Map[id];
            bool selected=run.Selected==id,active=s!=null&&s.Held,fast=s!=null&&s.Fast(run.Threshold)>0;
            bool completed=s!=null&&s.Releases>0;
            PaintCap(c,false,id==18,code);
            c.Button.Cursor=s!=null&&(!run.Single||!run.Running)?Cursors.Hand:Cursors.Arrow;
            c.Button.Opacity=run.Single&&!selected?.47:1;
            Show(c.Mark,fast);
            c.Mark.Background=C("#FF655F");
            if(s==null){
                c.Face.Background=C("#818997");c.Body.Background=C("#676F7C");c.Body.BorderBrush=C("#727987");
                c.Title.Foreground=c.Legend.Foreground=C("#D7DCE5");
                c.Button.ToolTip=Codes.Pos(id)+"   ·   输出无法单独识别，跳过此键";return;
            }
            if(active||fast||completed){
                string front=active?"#FFCC63":fast?"#FFA49C":"#74DFC0";
                string back=active?"#C18A2C":fast?"#C85F56":"#309C80";
                c.Face.Background=Gradient(active?"#FFE2A1":fast?"#FFC4BA":"#A4F1D8",front);
                c.Body.Background=C(back);c.Body.BorderBrush=C(back);c.Title.Foreground=c.Legend.Foreground=C(ink);
            }
            if(selected){
                c.Bezel.Background=C("#438CEA");c.Body.BorderBrush=C("#2E65B4");
            }
            c.Button.ToolTip=s.Sampled?Codes.Pos(id)+"   ·   按住约半秒后松开\n按下 "+s.Presses+"    松开 "+s.Releases:
                Codes.Pos(id)+"    ·    "+Codes.Name(code)+"\n按下 "+s.Presses+"    松开 "+s.Releases+"    短间隔 "+s.Fast(run.Threshold);
        }
        void TriggerDetails(){
            if(testing||saved==null)return;
            if(run.Single){
                if(run.Current==null)return;
                if(run.UsesSwitches){
                    Notice(Codes.Pos(run.Selected)+"物理开关\n\n目标 "+run.Goal+" 次，完整按放 "+run.TotalUp+" 次。\n"+keyCount.Text+"\n"+keyHint.Text+"\n"+detailLine.Text+"\n\n复测时按住半秒再松开。");
                    return;
                }
                Notice("单键连按    "+Codes.Pos(run.Selected)+"\n\n目标 "+run.Goal+" 次，完整按放 "+run.TotalUp+" 次。\n"+keyCount.Text+"\n"+keyHint.Text+"\n"+detailLine.Text+"\n"+gapHint.Text+"\n短间隔重按 "+run.FastCount+" 次（≤ "+run.Threshold+" ms）。");
            }else{
                var keys=Codes.Layout.Where(k=>k.Id!=(encoder?17:18)).Select(k=>k.Id).ToArray();
                Func<Func<KeyStats,bool>,string> list=match=>{
                    var names=keys.Where(k=>match(run.Stats(k))).Select(Codes.Pos).ToArray();
                    return names.Length>0?String.Join("、",names):"无";
                };
                Notice("未完成按下和松开\n"+list(v=>v!=null&&v.Releases==0)+"\n\n短间隔重按\n"+list(v=>v!=null&&v.Fast(run.Threshold)>0)+"\n\n中断时仍按住\n"+list(v=>v!=null&&v.Interrupted>0)+"\n\n已跳过（无法单独识别）\n"+list(v=>v==null));
            }
        }
    }
}
