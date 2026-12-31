using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Bee {
    internal partial class Studio {
        Canvas rollOverlay,rollOptions,rollAction,rollKeys;
        Button rollButton,rollFull,rollSix,rollVerify,rollClose,rollBack,rollRestore;
        TextBlock rollTitle,rollNote,rollInfo,rollDetail,rollStep,rollCount,rollHint;
        readonly Border[] proofKeys=new Border[7];
        readonly TextBlock[] proofLetters=new TextBlock[7];
        CancellationTokenSource rollSession;
        RolloverProof proof;
        int lastProof;
        bool rollOpen,rollSampling,rollRecovery,exitAfterRoll,rollClosing;
        const string CheckLetters="ASDFJKL";

        Button ModeChoice(Canvas parent,double x,string title,string description,string color,string bg,int mode){
            var b=Btn(parent,"",x,0,282,91,delegate{RunRollover(mode);},bg,color);
            var c=new StackPanel{Orientation=Orientation.Vertical};
            var heading=Label(c,title,0,0,19,color,true);
            heading.HorizontalAlignment=HorizontalAlignment.Center;
            var note=Label(c,description,0,0,13,color);
            note.Margin=new Thickness(0,5,0,0);
            note.HorizontalAlignment=HorizontalAlignment.Center;
            b.Content=c;return b;
        }
        void MakeRollover(Grid frame){
            rollButton=Btn(root,"无冲模式    ⇄",612,705,185,41,OpenRollover,"#203A37",mint);
            rollButton.FontWeight=FontWeights.SemiBold;
            rollButton.ToolTip="选择全键或六键模式，也可验证当前同按表现。";
            rollOverlay=Put(frame,new Canvas{Background=C("#B2090C14")},0,0,1160,756);
            Show(rollOverlay,false);
            var card=Put(rollOverlay,new Canvas(),255,158,650,440);
            Box(card,0,0,650,440,"#1B212D",21,"#3B4659");
            Label(card,"无冲模式",34,23,24,white,true);
            rollStep=Label(card,"",154,31,14,mint,true,410);
            rollClose=Btn(card,"×",574,20,42,38,CloseRollover,"#28313E",soft);
            rollClose.FontSize=21;rollClose.ToolTip="关闭并结束本次操作";
            Box(card,34,78,582,1,edge,0);
            rollTitle=Label(card,"",34,100,21,white,true,582);
            rollNote=Label(card,"",35,140,14,soft,false,580);
            rollOptions=Put(card,new Canvas(),34,185,582,93);
            rollSix=ModeChoice(rollOptions,0,"切到六键","6KRO   /   兼容模式",soft,"#303B4D",Rollover.Six);
            rollFull=ModeChoice(rollOptions,300,"切到全键","NKRO   /   多键同时输入",ink,gold,Rollover.Full);
            rollAction=Put(card,new Canvas(),34,185,582,93);
            Box(rollAction,0,0,582,91,"#121822",13,edge);
            rollCount=Centered(rollAction,"",0,12,582,23,gold,true);
            rollHint=Centered(rollAction,"",0,53,582,14,soft);
            rollKeys=Put(card,new Canvas(),34,185,582,93);
            for(int i=0;i<7;i++){
                int x=8+82*i;
                proofKeys[i]=Box(rollKeys,x,6,72,76,"#2F3949",11,"#46546A");
                proofLetters[i]=Centered(rollKeys,CheckLetters[i].ToString(),x,24,72,25,soft,true);
            }
            rollInfo=Label(card,"",35,295,14,soft,true,582);
            rollDetail=Label(card,"",35,322,13,muted,false,582);
            Box(card,34,356,582,1,edge,0);
            rollBack=Btn(card,"返回",34,376,166,42,ShowRolloverChoices,"#2D3849",soft);
            rollRestore=Btn(card,"恢复 ScrLk 原键位",34,376,208,42,delegate{RunRollover(-1);},gold,ink);
            rollVerify=Btn(card,"验证当前模式",407,376,209,42,delegate{
                if(!rollRecovery){RunRollover(0);return;}
                if(!Ask("将恢复文件保留为普通备份，并停止自动提醒？\n\n此操作保留键盘当前键位。若 ScrLk 仍为临时功能，请在「配置管理」载入 ScrLk 备份，核对差异后手动恢复。"))return;
                try{
                    Rollover.KeepBackup(Profile.Folder);rollRecovery=false;
                    CloseRollover();Reload(false);
                }catch(Exception ex){Notice(ex.Message);}
            },"#20413C",mint);
            Deactivated+=delegate{CancelRollover();};
            PreviewKeyDown+=(o,e)=>{
                if(!rollOpen)return;
                if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;CloseRollover();}
                else if(rollSession!=null)e.Handled=true;
            };
        }
        void RefreshRollover(){
            Show(rollButton,page==0);
            rollButton.IsEnabled=online&&!busy&&!paletteBusy;
            if(!online)lastProof=0;
            rollButton.Content=rollRecovery?"恢复 ScrLk 键位":lastProof>0?"无冲模式  ·  上次 "+lastProof+" 键":"无冲模式    ⇄";
            rollButton.Foreground=C(rollRecovery?gold:mint);
            if(page==0)status.Width=status2.Width=557;
            if(rollRecovery&&online&&!busy&&page!=TriggerPage){
                status.Text="上次切换未完成，请到「键位映射」恢复 ScrLk。";
                status.ToolTip=status.Text;status.Foreground=C(gold);
            }
        }
        void OpenRollover(){
            if(rollOpen||busy||paletteBusy||testing||!online||page!=0||saved==null)return;
            rollRecovery=Rollover.Pending(Profile.Folder)!=0;
            rollOpen=true;rollClosing=false;root.IsEnabled=false;
            Show(rollOverlay,true);ShowRolloverChoices();rollClose.Focus();
        }
        void CloseRollover(){
            if(rollSession!=null){rollClosing=true;CancelRollover();return;}
            rollOpen=false;rollClosing=false;root.IsEnabled=true;Show(rollOverlay,false);
            proof=null;State();rollButton.Focus();
        }
        void CancelRollover(){
            if(rollSession==null)return;
            rollSession.Cancel();
            if(rollSampling){rollSampling=false;shortcuts.End();}
            rollClose.IsEnabled=false;
        }
        void RollView(Canvas view,string step,string title,string note,string info,string detail,string color=white){
            Show(rollOptions,view==rollOptions);Show(rollAction,view==rollAction);Show(rollKeys,view==rollKeys);
            rollStep.Text=step;rollTitle.Text=title;rollTitle.Foreground=C(color);rollNote.Text=note;
            rollInfo.Text=info;rollDetail.Text=detail;
            foreach(var t in new[]{rollTitle,rollNote,rollInfo,rollDetail})t.ToolTip=t.Text;
            RollButtons();
        }
        void RollButtons(){
            bool idle=rollSession==null,options=rollOptions.Visibility==Visibility.Visible;
            Show(rollBack,idle&&!options&&!rollRecovery);
            Show(rollVerify,idle);
            Show(rollRestore,idle&&rollRecovery);
            rollClose.IsEnabled=idle||!rollSession.IsCancellationRequested;
            rollVerify.Content=rollRecovery?"改为手动恢复…":options?"验证当前模式":"重新验证";
        }
        void ShowRolloverChoices(){
            if(rollSession!=null)return;
            if(rollRecovery){
                RollView(rollAction,"键位恢复","恢复 ScrLk 键位","连接原来的 B98，松开所有按键后点「恢复 ScrLk 原键位」。",
                    "程序会核对备份并还原 ScrLk。","恢复后可验证无冲模式。",gold);
                rollCount.Text="Scroll Lock";rollHint.Text="Windows 和 Mac 基础层";return;
            }
            bool can=Rollover.CanBorrow(saved);
            rollSix.IsEnabled=rollFull.IsEnabled=can;
            RollView(rollOptions,lastProof==0?"":"上次验证    ·    Windows 收到 "+lastProof+" 键","选择模式",
                can?"选好模式后，按提示用 ScrLk 确认。":"ScrLk 已自定义。将 Windows 和 Mac 层的 ScrLk 还原后即可切换。",
                "切换时临时改写 Windows 和 Mac 层的 ScrLk，结束后自动还原。",
                "还原完成前请保持键盘连接。");
        }
        static string ModeName(int mode){return mode==Rollover.Full?"全键":mode==Rollover.Six?"六键":"当前模式";}
        void ShowRollStep(int mode,int stage){
            string name=ModeName(mode);
            RollView(rollAction,"切到"+name,stage==2?"正在恢复原键位":stage==1?"按住 ScrLk 半秒后松开":"正在准备"+name+"模式",
                stage==1?"ScrLk 在键盘右上角，紧挨着 PrtSc。":"松开所有按键，保持键盘连接。",
                "还原 ScrLk 后自动开始七键验证。",stage==2?"":"关闭或切出窗口将结束切换并开始还原键位。");
            rollCount.Text=stage==1?"ScrLk":stage==2?"正在还原…":"正在核对…";
            rollHint.Text=stage==1?"等待按下    /    20 秒":"Windows  +  Mac";
        }
        void DrawProof(){
            for(int i=0;i<7;i++){
                int bit=1<<i;bool received=(proof.Down&bit)!=0,physical=(proof.Physical&bit)!=0;
                proofKeys[i].Background=C(received?mint:physical?gold:"#2F3949");
                proofLetters[i].Foreground=C(received||physical?ink:soft);
            }
        }
        void ShowProof(int mode){
            RollView(rollKeys,mode==0?"验证当前模式":"目标    /    "+ModeName(mode)+"    ·    ScrLk 已还原",
                "同时按住下方七个键半秒","先松开全部按键。",
                "等待按键","绿色表示 Windows 已收到，黄色表示键盘已按下、Windows 尚未收到。");
            DrawProof();
        }
        void FinishProof(int mode){
            int result=lastProof=proof.Result;
            bool mismatch=result==7&&mode==Rollover.Six||result==6&&mode==Rollover.Full;
            string title=result==0?"验证超时":mismatch?"目标为"+ModeName(mode)+"，实测 "+result+" 键":
                result==7?"七键同按通过":"同时识别到 6 键";
            string note=result==0?"松开所有按键，点「重新验证」后同时按住七个键半秒。":
                result==7?"Windows 已收到全部按键。":
                "Windows 未收到 "+CheckLetters[Enumerable.Range(0,7).First(i=>(proof.Down&(1<<i))==0)]+" 键。";
            string counts=result==0?"":"键盘检测到 7 键     ·     Windows 收到 "+result+" 键";
            RollView(rollKeys,mode==0?"验证当前模式":ModeName(mode)+"验证    ·    ScrLk 已还原",
                title,note,counts,mismatch?"点「返回」重新选择模式，或点「重新验证」再测一次。":"",
                result==0||mismatch?gold:mint);
            DrawProof();
        }
        bool AwaitScroll(Protocol dev,Func<bool> active,CancellationToken token,int mode){
            var confirm=new ScrollConfirmation();
            Dispatcher.Invoke(new Action(()=>ShowRollStep(mode,1)));
            var watch=Stopwatch.StartNew();
            string previous="";
            while(active()&&watch.ElapsedMilliseconds<20000){
                int switches=dev.ReadRollover();
                if(!active())return false;
                if(confirm.Feed(switches))return true;
                string text=(confirm.Pressed?"已按下，请松开":"等待按下")+"    /    "+
                    Math.Max(0,20-watch.ElapsedMilliseconds/1000)+" 秒";
                if(text!=previous){
                    previous=text;
                    Dispatcher.Invoke(new Action(()=>rollHint.Text=text));
                }
                if(token.WaitHandle.WaitOne(15))return false;
            }
            if(active())throw new TimeoutException("确认超时，未检测到完整的 ScrLk 按放。");
            return false;
        }
        static int KeyCount(int mask){
            int n=0;while(mask!=0){mask&=mask-1;n++;}return n;
        }
        void SampleProof(int mask,uint at,long left){
            proof.Sample(mask,at);
            DrawProof();
            rollInfo.Text=proof.Ready?"键盘  "+KeyCount(proof.Physical)+"  /  7       Windows  "+KeyCount(proof.Down)+"  /  7        ·        剩余 "+left+" 秒":
                "先松开所有按键，再开始验证。";
            rollInfo.ToolTip=rollInfo.Text;
            rollNote.Text=proof.Ready?"按住至结果出现，再松开。":"先松开全部按键。";
            rollNote.ToolTip=rollNote.Text;
        }
        void VerifyChord(Protocol dev,int mode,IntPtr hwnd,Func<bool> active,CancellationToken token){
            dev.Identify();
            var check=new RolloverProof(dev.ReadMap());
            if(!check.Supported)throw new IOException("在 Windows 和 Mac 层还原 A S D F J K L，移除重复绑定后再验证。");
            if(!active())return;
            Dispatcher.Invoke(new Action(()=>{
                if(!active()||!IsActive)return;
                if(!shortcuts.Begin(hwnd,false))throw new IOException("无法注册本次输入验证，请重新验证。");
                proof=check;rollSampling=true;ShowProof(mode);
            }));
            var watch=Stopwatch.StartNew();
            bool done=false;
            while(!done&&active()&&watch.ElapsedMilliseconds<30000){
                int mask=dev.ReadRollover();
                uint at=unchecked((uint)watch.ElapsedMilliseconds);
                if(!active())return;
                Dispatcher.Invoke(DispatcherPriority.Input,new Action(()=>{
                    if(!rollSampling||!active()||!IsActive){done=true;return;}
                    SampleProof(mask,at,Math.Max(0,30-at/1000));
                    done=proof.Result!=0;
                }));
                if(!done&&token.WaitHandle.WaitOne(20))return;
            }
        }
        void RollMessage(string title,string detail,bool error){
            RollView(rollAction,rollRecovery?"键位恢复":"",title,detail,
                rollRecovery?"连接原键盘，点「恢复 ScrLk 原键位」。":"",
                rollRecovery?"恢复文件在「配置管理 → 自动备份」中。":"",error?gold:white);
            rollCount.Text=rollRecovery?"ScrLk 待恢复":error?"验证已停止":"ScrLk 已还原";
            rollHint.Text=rollRecovery?"先恢复键位，再继续改键":error?"点「返回」重新选择模式":"Windows  +  Mac";
        }
        async void RunRollover(int mode){
            if(!rollOpen||rollSession!=null||!online||!IsActive||busy||testing)return;
            var hwnd=new WindowInteropHelper(this).Handle;
            if(hwnd==IntPtr.Zero||ShortcutGuard.GetForegroundWindow()!=hwnd)return;
            var source=rollSession=new CancellationTokenSource();
            var token=source.Token;
            Func<bool> active=()=>!token.IsCancellationRequested&&ShortcutGuard.GetForegroundWindow()==hwnd;
            var before=saved.Copy();
            Diagnostics.Log("无冲模式  开始"+(mode<0?"恢复 ScrLk":mode==0?"验证":"切换至"+ModeName(mode)));
            bool restored=false,confirmed=false;
            proof=null;lastProof=0;
            if(mode>0)ShowRollStep(mode,0);
            else{
                RollView(rollAction,"B98",mode<0?"正在恢复 ScrLk":"正在准备验证","先松开全部按键。","正在核对 B98 键位…","");
                rollCount.Text=mode<0?"正在还原…":"正在读取…";rollHint.Text="请保持连接";
            }
            Exception failure=null;
            try{
                await Task.Run(delegate{
                    lock(Hid.Transaction){
                        if(!active())return;
                        if(Hid.Paths().SingleOrDefault()!=lastPath)throw new IOException("连接已改变，请刷新后重试。");
                        using(var h=new Hid()){
                            var dev=new Protocol(h);
                            if(mode<0){
                                Rollover.Recover(dev,Profile.Folder);restored=true;
                                return;
                            }
                            if(mode>0){
                                confirmed=Rollover.Activate(dev,before,mode,Profile.Folder,active,
                                    ()=>AwaitScroll(dev,active,token,mode),
                                    ()=>Dispatcher.BeginInvoke(new Action(()=>{if(rollSession==source)ShowRollStep(mode,2);})));
                                if(!confirmed||!active())return;
                            }
                            VerifyChord(dev,mode,hwnd,active,token);
                        }
                    }
                });
            }catch(Exception ex){failure=ex.GetBaseException();}
            finally{
                rollSampling=false;shortcuts.End();
                rollRecovery=Rollover.Pending(Profile.Folder)!=0;
                bool cancelled=!active();
                Diagnostics.Log("无冲模式  "+(rollRecovery?"ScrLk 待恢复":failure!=null?"中断 "+failure.GetType().Name:cancelled?"取消":restored?"键位已恢复":"验证结束"));
                rollSession=null;source.Dispose();
                if(restored){
                    foreach(int i in Rollover.Slots){
                        if(draft.Map[i]==saved.Map[i])draft.Map[i]=Rollover.Scroll;
                        saved.Map[i]=Rollover.Scroll;
                    }
                    RefreshAll();
                    RollMessage("键位恢复完成","点「重新验证」检查无冲模式。",false);
                }else if(failure!=null||rollRecovery){
                    string title=rollRecovery?"检查 ScrLk 键位":confirmed?"ScrLk 已恢复，验证中断":mode==0?"验证中断":"切换中断";
                    RollMessage(title,failure==null?"需要恢复原键位。":failure.Message,true);
                }else if(cancelled||proof==null){
                    RollMessage("操作已取消","点「重新验证」检查当前模式。",true);
                }else FinishProof(mode);
                if(!rollRecovery&&(rollClosing||cancelled))CloseRollover();
                if(exitAfterRoll){
                    exitAfterRoll=false;
                    if(!rollRecovery)Close();
                }
            }
        }
    }
}
