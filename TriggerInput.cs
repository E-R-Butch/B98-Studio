using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
namespace Bee {
    internal partial class Studio {
        bool testing;
        Button cover;
        bool protectPrint=true;
        readonly ShortcutGuard shortcuts;
        void MakeCover(){
            cover=Btn(root,"",631,705,166,41,delegate{
                if(testing){StopTest();return;}
                if(shortcuts.NeedsCleanup){shortcuts.End();UpdateCover();return;}
                protectPrint=!protectPrint;UpdateCover();
            });
            cover.FontWeight=FontWeights.SemiBold;
            cover.BorderThickness=new Thickness(1);
        }
        void UpdateCover(){
            if(cover==null)return;
            bool onPage=page==TriggerPage;
            Show(cover,onPage);
            status.Width=onPage?581:777;
            status2.Width=onPage?581:777;
            if(!onPage)return;
            bool conflict=testing&&protectPrint&&!shortcuts.Reserved;
            bool cleanup=!testing&&shortcuts.NeedsCleanup;
            bool protectedNow=testing&&shortcuts.Reserved;
            cover.IsEnabled=!busy&&(online||cleanup);
            cover.Content=cleanup?"重试释放快捷键":conflict?"PrtSc 接管失败":protectedNow?"PrtSc 已接管":protectPrint?"PrtSc 覆盖   开":"PrtSc 覆盖   关";
            cover.Foreground=C(conflict||cleanup?red:protectedNow?mint:protectPrint?gold:muted);
            cover.BorderBrush=C(conflict||cleanup?"#98444E":protectedNow?"#307B68":protectPrint?"#745D31":edge);
            cover.Background=C(conflict||cleanup?"#351D26":protectedNow?"#15392F":protectPrint?"#2C261F":panel);
            cover.ToolTip=cleanup?"上次释放未完成，请点击重试或退出程序。":
                conflict?"Windows 未授予 PrtSc 热键（错误 "+shortcuts.Conflict+"）。暂停后关闭占用截图键的程序再试。":
                testing?"点击暂停测试，立即释放按键覆盖。":
                "测试期间接管所有键盘的单按 PrtSc，仅统计 B98。切出窗口自动释放。";
            if(conflict||cleanup){
                status2.Text=cleanup?"快捷键释放失败。点「重试释放快捷键」或退出程序。":"PrtSc 仍由系统或其他应用处理。暂停测试，关闭截图工具后重试。";
                status2.Foreground=C(red);
            }else{
                status2.Foreground=C(muted);
                if(protectedNow)status2.Text="单按 PrtSc 已接管  ·  仅 B98 计数  ·  暂停或切出窗口自动释放";
                else if(online&&!busy)status2.Text=DeviceInfo;
            }
        }
        bool BeginTest(){
            if(testing||!online||busy||!IsActive||page!=TriggerPage)return false;
            var hwnd=new WindowInteropHelper(this).Handle;
            if(hwnd==IntPtr.Zero||ShortcutGuard.GetForegroundWindow()!=hwnd)return false;
            if(!shortcuts.Begin(hwnd,protectPrint)){
                UpdateCover();
                Notice("无法启动 Windows 输入测试。请暂停其他键盘测试程序后重试。");return false;
            }
            if(!IsActive||ShortcutGuard.GetForegroundWindow()!=hwnd){
                shortcuts.End();UpdateCover();return false;
            }
            testing=true;UpdateCover();return true;
        }
        IntPtr TestMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(ShortcutGuard.IsPrintHotkey(msg,w.ToInt64(),l.ToInt64())){
                // The reservation consumes the shortcut. Raw Input supplies both
                // transitions and the source keyboard, preventing double counting.
                handled=true;
                return IntPtr.Zero;
            }
            if(rollOpen){
                if(ShortcutGuard.LostForeground(msg,w.ToInt64()))CancelRollover();
                else if(rollSampling&&msg==255&&w==IntPtr.Zero&&IsActive&&ShortcutGuard.GetForegroundWindow()==hwnd)
                    Meter.Input(l,proof.Input);
                return IntPtr.Zero;
            }
            if(!testing)return IntPtr.Zero;
            if(ShortcutGuard.LostForeground(msg,w.ToInt64())){
                StopTest();return IntPtr.Zero;
            }
            if(!online||busy||!IsActive)return IntPtr.Zero;
            if(msg==255&&w==IntPtr.Zero){
                uint at=unchecked((uint)Meter.GetMessageTime());
                if(InDial){
                    mediaInput.Read(l,DialMedia);
                    if(turns.KeyboardNeeded)Meter.Input(l,DialKeyboard);
                }else if(page==TriggerPage)Meter.Input(l,(code,pressed)=>TriggerInput(code,pressed,at));
            }else if((protectPrint||InDial&&msg==0x319)&&Meter.ConsumeCommand(msg,w.ToInt64(),l.ToInt64())){
                handled=true;
                if(msg==0x319)return new IntPtr(1);
            }
            return IntPtr.Zero;
        }
        void SetupTriggerInput(){
            Deactivated+=delegate{if(testing||shortcuts.NeedsCleanup)StopTest();};
            Closed+=delegate{StopFnReader();StopDialInputs();shortcuts.End();};
            StateChanged+=delegate{if(testing&&WindowState==WindowState.Minimized)StopTest();};
            PreviewKeyDown+=(o,e)=>{if(testing)e.Handled=true;};
            PreviewKeyUp+=(o,e)=>{if(testing)e.Handled=true;};
            SourceInitialized+=delegate{
                var source=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
                source.AddHook(TestMessage);
            };
        }
        void StopTest(){
            testing=false;
            StopFnReader();
            StopDialInputs();
            shortcuts.End();
            allKeys.Stop(false);oneKey.Stop(false);knobTest.Stop(false);
            UpdateCover();UpdateTrigger();DrawBoard();
        }
    }
}
