using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Bee {
    internal partial class Studio {
        Button fnButton;
        TextBlock gapNote,thresholdLabel;
        CancellationTokenSource fnSession;
        const int FnId=TriggerRun.FnSlot;
        bool InspectingFn {get{return run.PhysicalFn&&run.Selected==FnId;}}
        void PickFn(){
            if(page!=TriggerPage||!online||!run.PhysicalFn)return;
            if(testing){InspectKey(FnId);return;}
            if(oneKey.Selected!=FnId)oneKey.Select(FnId);
            if(oneKey.Goal!=1){oneKey.Goal=1;oneKey.Reset();}
            run=oneKey;RefreshTrigger();DrawBoard();
        }
        void StopFnReader(){
            var old=fnSession;
            fnSession=null;
            if(old!=null)old.Cancel();
        }
        bool CurrentFnSession(CancellationTokenSource source,TriggerRun owner,IntPtr window){
            return source==fnSession&&!source.IsCancellationRequested&&owner==run&&owner.Running&&owner.UsesSwitches&&
                   testing&&page==TriggerPage&&online&&!busy&&IsActive&&ShortcutGuard.GetForegroundWindow()==window;
        }

        async void StartFnReader(){
            if(!run.UsesSwitches||!run.Running||!testing||page!=TriggerPage||!online||!IsActive||busy)return;
            StopFnReader();
            var owner=run;
            bool pollKnob=owner.UsesDial,pollFn=owner.UsesFn,checkLayer=InDial;
            var hwnd=new WindowInteropHelper(this).Handle;
            var source=fnSession=new CancellationTokenSource();
            var token=source.Token;
            Func<bool> active=()=>!token.IsCancellationRequested&&ShortcutGuard.GetForegroundWindow()==hwnd;
            try{
                await Task.Run(delegate{
                    lock(Hid.Transaction){
                        if(!active())return;
                        using(var h=new Hid()){
                            var p=new Protocol(h);p.Identify();
                            int last=-1;
                            while(active()){
                                int sample=pollKnob?p.ReadControls(pollFn||checkLayer):(p.ReadFn()?1:0);
                                uint t=unchecked((uint)Environment.TickCount);
                                if(!active())break;
                                if(last!=sample){
                                    int changed=last<0?3:(last^sample);
                                    last=sample;
                                    Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate{
                                        if(!CurrentFnSession(source,owner,hwnd))return;
                                        SwitchSample(sample,changed,t);
                                    }));
                                }
                                if(token.WaitHandle.WaitOne(12))break;
                            }
                        }
                    }
                });
                if(fnSession==source&&testing)StopTest();
            }catch(Exception){
                if(CurrentFnSession(source,owner,hwnd)){
                    if(owner.UsesFn)owner.FailFn();
                    if(owner.UsesDial)owner.FailDial();
                    if(owner.Single)StopTest();
                    else {UpdateTrigger();DrawBoard();}
                }else if(source==fnSession&&testing)StopTest();
            }finally{
                if(source==fnSession)fnSession=null;
                source.Dispose();
            }
        }

        void SwitchSample(int sample,int changed,uint at){
            if(page!=TriggerPage||!testing||!online||busy||!run.Running)return;
            if(InDial)turns.FnHeld=(sample&1)!=0;
            if((changed&1)!=0&&run.UsesFn)FnInput((sample&1)!=0,at);
            if(!testing||!run.UsesDial)return;
            int prior=run.Selected;
            bool held=(sample&2)!=0;
            if((changed&2)!=0&&run.ObserveDial(held,at)){
                if(InDial){
                    if(run.DialReady&&(held||run.Current.Releases>0))lastAction=TriggerRun.DialSlot;
                }else{
                    if(run.Single&&run.Goal==1&&run.Current.Releases==1){
                        run.Stop(true);StopTest();return;
                    }
                    foreach(var cap in caps)if(cap.Key.Id==TriggerRun.DialSlot||cap.Key.Id==prior)DrawTriggerCap(cap);
                }
                UpdateTrigger();
            }else if(InDial)UpdateDial();
        }

        void FnInput(bool held,uint at){
            if(page!=TriggerPage||!testing||!online||busy)return;
            int prior=run.Selected;
            if(!run.ObserveFn(held,at))return;
            if(run.Single&&run.Goal==1&&run.Current.Releases==1){
                run.Stop(true);StopTest();return;
            }
            foreach(var cap in caps)if(cap.Key.Id==FnId||cap.Key.Id==prior)DrawTriggerCap(cap);
            UpdateTrigger();
        }
        void FnPanel(){
            bool use=run.PhysicalFn,enabled=run.UsesFn,live=enabled&&run.Running;
            var s=use?run.Stats(FnId):null;
            bool done=use&&s.Releases>0;
            bool wait=live&&!run.FnReady;
            bool down=live&&s.Held;
            bool fault=enabled&&run.FnFailed;
            Show(fnButton,use&&!run.Single);
            fnButton.Content=fault?"Fn 读取中断":!live?"Fn 独立检测":wait?(run.FnPreheld?"请先松开 Fn":"连接 Fn…"):down?"Fn 已按下":done?"Fn 已完成":"Fn 已就绪";
            fnButton.ToolTip=live?"点此查看 Fn 统计。请单独按住 Fn 约半秒再松开。":"进入单键连按，单独检查一次 Fn 按下和松开。";
            fnButton.Foreground=C(fault?red:down?gold:mint);
            fnButton.Background=C(fault?"#37232A":down?"#423523":"#163730");
            bool singleFn=run.Single&&enabled;
            Show(thresholdList,!singleFn);Show(thresholdLabel,!singleFn);
            gapNote.Text="红色标记表示短间隔重按。";
            if(!InspectingFn)return;
            gapTitle.Text="Fn 物理开关    /    USB 读取";
            gapCount.Text=fault?"读取中断":wait?(run.FnPreheld?"先松开 Fn":"正在连接"):down?"已按下":done?"按放已确认":live?"等待按下":"等待测试";
            gapCount.Foreground=C(fault?red:down?gold:done?mint:white);
            gapHint.Text=fault?"检查 USB 连接，暂停后重试。":done?"已完成 "+s.Releases+" 次独立按放。":"只按 Fn，保持约半秒再松开。";
            gapNote.Text="绿色键帽表示已完成按下和松开。";
            if(!s.Held)keyHint.Text="上次按住    "+(s.HasHold?"约 "+Elapsed(s.LastHold):"—");
            if(s.Interrupted==0)detailLine.Text="平均按住    "+(s.HasHold?"约 "+Elapsed((uint)Math.Round((double)s.TotalHold/s.Releases)):"—");
        }

        string FnMessage(){
            if(!run.UsesFn)return null;
            if(run.FnFailed)return "Fn 读取中断。请检查连接后重试，现有记录已保留。";
            if(run.Running&&run.FnPreheld)return "先松开 Fn，等就绪后再按一次。";
            if(run.Running&&!run.FnReady)return "正在连接 Fn 开关，请先松开 Fn。";
            if(run.Single){
                if(run.Running&&run.Current.Held)return "Fn 已按下，松开后键帽变绿。";
                if(run.Running)return run.Goal==1?"单独按住 Fn 约半秒后松开，检测通过后自动停止。":
                    "慢按 Fn 共 "+run.Goal+" 次。每次按住和松开各留半秒，完成后点「结束并对比」。";
                if(run.Finished&&run.Goal==1&&run.TotalUp==1&&run.Interrupted==0)return "Fn 检测完成。";
                if(!run.Finished&&run.TotalDown==0)return "点击「开始测试」，待就绪后单独按住 Fn 约半秒，再松开。";
            }else if(run.Running){
                if(run.Stats(FnId).Held)return "已检测到 Fn 按下，松开后再测试其他键。";
                if(run.Stats(FnId).Releases==0)return "请逐个按放。单独按住 Fn 半秒后松开。";
            }else if(run.TotalDown==0)return "点击「开始测试」逐个按放。也可点「Fn 独立检测」单独检查 Fn。";
            return null;
        }
    }
}
