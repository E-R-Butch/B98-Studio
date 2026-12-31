using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Bee {
    internal partial class Studio {
        Button winLock;
        TextBlock lockState,lockIcon;
        Border lockTrack,lockThumb;
        bool changingWin;
        bool WinLayer {get{return page==0&&(layer==0||layer==1);}}

        void MakeWinLock(){
            winLock=Btn(root,"",430,705,169,41,ToggleWinKey);
            var panel=new Canvas{Width=169,Height=41};
            winLock.Content=panel;
            lockIcon=Glyph(panel,"\uE785",13,13,15,soft);
            Label(panel,"Win 键锁",36,10,14,white,true);
            lockState=Label(panel,"",101,11,13,muted,true);
            lockTrack=Box(panel,121,11,36,19,"#4A566A",10);
            lockThumb=Box(panel,124,14,13,13,white,7);
            ToolTipService.SetShowOnDisabled(winLock,true);
        }
        void RefreshWinLock(){
            Show(winLock,WinLayer);
            if(!WinLayer)return;
            status.Width=status2.Width=378;
            string problem=WinKeyLock.Conflict(saved,draft);
            bool known=online&&saved!=null&&!changingWin;
            bool assigned=known&&saved.Map[WinKeyLock.Slot]!=WinKeyLock.LeftWin&&saved.Map[WinKeyLock.Slot]!=WinKeyLock.Disabled;
            bool locked=known&&saved.Map[WinKeyLock.Slot]==WinKeyLock.Disabled;
            bool pending=known&&saved.Map[WinKeyLock.Slot]!=draft.Map[WinKeyLock.Slot];
            bool normal=known&&!assigned&&!pending;
            winLock.IsEnabled=normal&&!busy&&!testing&&!paletteBusy&&!rollOpen&&!rollRecovery;
            string state=changingWin?"写入中":!known?"未连接":pending?"待写入":assigned?"已改绑":locked?"开":"关";
            lockState.Text=state;
            lockState.Foreground=lockIcon.Foreground=C(locked?gold:soft);
            lockIcon.Text=locked?"\uE72E":"\uE785";
            winLock.Background=C(locked?"#43331F":"#262F40");
            Show(lockTrack,normal);Show(lockThumb,normal);
            lockTrack.Background=C(locked?gold:"#58657B");
            lockThumb.Background=C(locked?ink:white);
            Canvas.SetLeft(lockThumb,locked?141:124);
            AutomationProperties.SetName(winLock,"Windows 层左 Win 键锁，"+state);
            string tip=changingWin?"正在写入并核对左 Win 键。":!known?"请先连接 B98。":
                rollRecovery?"请先恢复 ScrLk 键位。":problem.Length!=0?problem:
                "点击立即"+(locked?"恢复":"禁用")+" Windows 层的左 Win 键，关闭软件后仍然生效。";
            if(normal&&saved.Map[105]==0x5221&&saved.Map[116+WinKeyLock.Slot]==0x700B)
                tip+="\nFn + Win 单独控制键盘原生锁。";
            winLock.ToolTip=tip;
        }
        async void ToggleWinKey(){
            if(!WinLayer||!online||busy||testing||paletteBusy||rollOpen||rollRecovery||
               WinKeyLock.Conflict(saved,draft)!="")return;
            var original=saved.Copy();
            var target=WinKeyLock.Target(original,draft);
            bool disable=target.Map[WinKeyLock.Slot]==WinKeyLock.Disabled;
            string path=lastPath;
            var timing=System.Diagnostics.Stopwatch.StartNew();
            Diagnostics.Log("Win 键锁  开始"+(disable?"锁定":"解锁"));
            busy=changingWin=true;
            message=disable?"正在禁用左 Win 键…":"正在恢复左 Win 键…";
            State();
            try{
                var result=await Task.Run(delegate{
                    lock(Hid.Transaction){
                        if(Hid.Paths().SingleOrDefault()!=path)throw new IOException("连接已改变，请刷新后重试。");
                        using(var h=new Hid())return WinKeyLock.Apply(new Protocol(h),original,target,Profile.Folder);
                    }
                });
                AcceptWinLock(result);
                if(result.Map[WinKeyLock.Slot]!=target.Map[WinKeyLock.Slot]){
                    message=disable?"左 Win 键仍可用，点击开关重试。":"左 Win 键仍处于禁用状态，点击开关重试。";
                    Notice(message);
                }
            }catch(Exception ex){
                Diagnostics.Log("Win 键锁  操作中断  "+Diagnostics.Error(ex));
                online=false;message=ex.Message.Split('\n')[0];
                Notice(ex.Message+"\n点右上角刷新，核对左 Win 键。详情见「配置管理 → 查看日志」。");
            }finally{
                Diagnostics.Log("Win 键锁  结束  用时 "+timing.ElapsedMilliseconds+" ms");
                busy=changingWin=false;RefreshAll();
            }
        }
        void AcceptWinLock(Profile result){
            // Keep all other edits, including Fn-layer bindings and RGB drafts.
            saved=result;
            draft.Map[WinKeyLock.Slot]=result.Map[WinKeyLock.Slot];
            bool locked=result.Map[WinKeyLock.Slot]==WinKeyLock.Disabled;
            message=locked?"左 Win 键已禁用，点击开关即可恢复。":"已恢复 Windows 层的左 Win 键。";
            if(!locked&&saved.Map[105]==0x5221&&saved.Map[116+WinKeyLock.Slot]==0x700B)
                message+=" 若仍亮白灯，按 Fn + Win 解锁。";
        }
    }
}
