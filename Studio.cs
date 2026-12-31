using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using Microsoft.Win32;

[assembly:AssemblyTitle("B98 Studio")]
[assembly:AssemblyProduct("B98 Studio")]
[assembly:AssemblyDescription("ilovbee B98 USB 键盘配置工具")]
[assembly:AssemblyVersion("1.10.1.0")]
namespace Bee {
    internal partial class Studio:Window {
        [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int len);
        [STAThread]static void Main(){
            try{
                using(var gate=new System.Threading.Mutex(false,@"Local\B98Studio_342D_E494_v1")){
                    bool owned;try{owned=gate.WaitOne(0);}catch(System.Threading.AbandonedMutexException){owned=true;}
                    if(!owned){MessageBox.Show("B98 Studio 正在运行。关闭原窗口后再打开新版。","B98 Studio 1.10.1");return;}
                    var app=new Application();app.Run(new Studio());gate.ReleaseMutex();
                }
            }catch(Exception e){
                Diagnostics.Log("程序异常  "+Diagnostics.Error(e));
                MessageBox.Show(e.GetBaseException().Message,"B98 Studio");
            }
        }
        readonly Canvas root=new Canvas{Width=1160,Height=756,Background=C(ink)};
        const int TriggerPage=2,StoragePage=3;
        readonly Canvas[] pages=new Canvas[4];
        readonly Button[] nav=new Button[4];
        int page=0;
        Border activeNav,led;
        TextBlock connected,status,status2,deviceText,storageSummary,changes;
        Button reload,apply,revert,openBackup,saveCopy,loadCopy;
        ScrollViewer changeList;
        bool busy,online;
        Profile draft,saved;
        string message="正在读取键盘…",lastPath="",nominalRate="未读取";
        const string DeviceInfo="ilovbee B98     /     342D:E494     /     VIA 12";
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
        readonly DispatcherTimer hotplug=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        internal Studio():this(new ShortcutGuard()){}
        internal Studio(ShortcutGuard inputGuard){
            shortcuts=inputGuard;
            Title="B98 Studio 1.10.1     ·     ilovbee B98";
            var area=SystemParameters.WorkArea;
            double scale=Math.Min(1,Math.Min((area.Width-18)/1160,(area.Height-48)/756));
            Width=1160*scale+12;Height=756*scale+38;
            MinWidth=Math.Min(858,Width);MinHeight=Math.Min(603,Height);
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Background=C(ink);FontFamily=UI;
            using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Styles.xaml"))
                Resources=(ResourceDictionary)XamlReader.Load(s);
            SourceInitialized+=delegate{
                try{var hw=new WindowInteropHelper(this).Handle;int yes=1,color=0x1B1310;DwmSetWindowAttribute(hw,20,ref yes,4);DwmSetWindowAttribute(hw,35,ref color,4);}catch{}
            };
            var frame=new Grid{Width=root.Width,Height=root.Height};
            frame.Children.Add(root);
            Content=new Viewbox{Child=frame,Stretch=Stretch.Uniform};
            Box(root,0,0,1160,73,"#161B25",0);
            Box(root,0,72,1160,1,edge,0);
            Box(root,36,16,41,41,gold,12);
            Put(root,new System.Windows.Shapes.Path{Data=Geometry.Parse("M 0,6 L 10,0 20,6 20,12 10,6 0,12 Z M 0,15 L 10,9 20,15 20,20 10,26 0,20 Z"),Fill=C(ink)},46.5,23.5);
            Label(root,"B98",89,17,25,white,true);
            Label(root,"Studio",141,19,23,gold);
            string[] tabs={"键位映射","RGB 灯效","触发测试","配置管理"};
            string[] glyphs={"\uE765","\uE790","\uE7C9","\uE8B7"};
            activeNav=Box(root,NavLeft(0)+25,69,100,3,gold,1.5);
            for(int i=0;i<pages.Length;i++){
                int n=i;double x=NavLeft(i);
                var wrap=new StackPanel{Orientation=Orientation.Horizontal};
                var icon=Glyph(wrap,glyphs[i],0,0,17,white);icon.VerticalAlignment=VerticalAlignment.Center;icon.Margin=new Thickness(0,0,9,0);
                Label(wrap,tabs[i],0,0,15,white,true);
                nav[i]=Btn(root,"",x,12,150,49,delegate{SwitchPage(n);},"Transparent");nav[i].Content=wrap;
                pages[i]=Put(root,new Canvas(),0,0);
            }
            led=Box(root,927,33,8,8,gold,5);
            connected=Label(root,"正在连接",946,26,14,soft,true,120);
            reload=Btn(root,"\uE72C",1084,17,40,39,delegate{Reload(true);});
            reload.FontFamily=Icons;reload.FontSize=17;reload.ToolTip="重新连接并读取键盘";
            MakeEditor();MakeLight();MakeTrigger();MakeStorage();MakeBoard();
            Box(root,36,694,1088,1,edge,0);
            status=Label(root,"",37,709,14,white,true,777);status2=Label(root,"",37,733,12,muted,false,777);
            revert=Btn(root,"放弃修改",821,705,115,41,delegate{draft=saved.Copy();message="已放弃未写入的修改";RefreshAll();},"#262E3C",soft);
            apply=Btn(root,"写入键盘",951,705,173,41,delegate{Commit();},gold,ink);apply.FontWeight=FontWeights.Bold;
            MakeCover();MakeRollover(frame);MakeWinLock();SwitchPage(0);
            Loaded+=delegate{
                Diagnostics.Log("程序启动");
                Reload(false);
                timer.Tick+=delegate{TickLighting();TickTrigger();};timer.Start();
                hotplug.Tick+=delegate{
                    if(rollOpen)return;
                    if(!testing&&shortcuts.NeedsCleanup){shortcuts.End();UpdateCover();}
                    if(!testing&&mediaInput.Registered)mediaInput.End();
                    if(busy||paletteBusy||!IsEnabled)return;
                    try {
                        var paths=Hid.Paths();string now=paths.Length==1?paths[0]:"";
                        if(now=="")lastPath="";
                        if(online&&(now==""||now!=lastPath)){
                            Diagnostics.Log("连接  B98 接口已断开或更换");
                            StopTest();online=false;message="连接已断开，请检查接收器或数据线";lastPath="";RefreshAll();
                        }
                        if(!online&&now!=""&&lastPath!=now)Reload(false);
                    }catch{if(testing)StopTest();}
                };hotplug.Start();
            };
            Closing+=(o,e)=>{
                if(rollSession!=null){e.Cancel=true;exitAfterRoll=true;CancelRollover();return;}
                if(busy){e.Cancel=true;return;}
                if(testing||shortcuts.NeedsCleanup)StopTest();
                if(Pending()>0&&!Ask("还有未写入的修改，确定放弃并退出吗？")){e.Cancel=true;return;}
                timer.Stop();hotplug.Stop();StopTest();Diagnostics.Log("程序退出");
            };
        }
        static double NavLeft(int id){return 259+158*id;}
        void SwitchPage(int id){
            if(id!=page&&logPanel!=null&&logPanel.Visibility==Visibility.Visible)OpenLog();
            if(testing&&page!=id)StopTest();page=id;
            for(int i=0;i<pages.Length;i++){
                Show(pages[i],i==id);
                foreach(TextBlock t in ((StackPanel)nav[i].Content).Children)t.Foreground=C(i==id?gold:muted);
            }
            Canvas.SetLeft(activeNav,NavLeft(id)+(nav[id].Width-activeNav.Width)/2);
            RefreshAll();
        }
        void RefreshAll(){
            RefreshEditor();RefreshLight();RefreshTrigger();DrawBoard();State();RefreshStorage();
        }
        int Pending(){return saved==null?0:saved.Diff(draft);}
        void State(){
            int n=Pending();
            connected.Text=busy?"正在通信":online?"B98 已连接":"未连接";
            led.Background=C(busy?gold:online?mint:red);connected.Foreground=led.Background;
            reload.IsEnabled=!busy&&!paletteBusy;
            UpdateLightButtons();
            apply.IsEnabled=online&&!busy&&!paletteBusy&&n>0&&!rollRecovery;revert.IsEnabled=!busy&&n>0;
            apply.Content=n==0?"写入键盘":"写入键盘   ("+n+")";
            for(int i=0;i<pages.Length;i++)pages[i].IsEnabled=!busy&&(online||i==StoragePage);
            Show(apply,page!=TriggerPage);Show(revert,page!=TriggerPage);Show(triggerFooter,page==TriggerPage);
            board.IsHitTestVisible=online&&!busy;
            status.Text=busy||!online||n==0?message:n+" 项修改待写入    ·    "+(page==1?"先试灯，确认后点「写入键盘」保存":"可在配置管理中查看明细");
            if(page==TriggerPage&&online&&!busy)status.Text=TriggerHelp();
            status.ToolTip=status.Text;
            status.Foreground=C(!busy&&!online?red:n>0&&page!=TriggerPage?gold:white);
            status2.Text=online?DeviceInfo:"ilovbee B98     /     接收器或数据线     /     342D:E494";
            UpdateCover();RefreshRollover();RefreshWinLock();
        }
        void Notice(string text){MessageBox.Show(this,text,"B98 Studio",MessageBoxButton.OK,MessageBoxImage.Information);}
        bool Ask(string text){return MessageBox.Show(this,text,"B98 Studio",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
        async void Reload(bool explicitReload){
            if(busy||paletteBusy||rollOpen)return;
            if(testing)StopTest();
            bool retain=Pending()>0;
            Diagnostics.Log(explicitReload?"连接  手动刷新":"连接  正在读取 B98");
            lastProof=0;busy=true;message="正在读取键位、旋钮和灯效…";State();
            try{
                var paths=Hid.Paths();lastPath=paths.Length==1?paths[0]:"";
                Diagnostics.Log("连接  检测到 "+paths.Length+" 个 B98 配置接口");
                string info="";
                var result=await Task.Run(delegate{
                    lock(Hid.Transaction)
                    using(var h=new Hid()){
                        var device=new Protocol(h);
                        var p=Profile.Read(device);info=Usb.ReadRate();return p;
                    }
                });
                rollRecovery=Rollover.Pending(Profile.Folder)!=0;
                if(retain&&saved.Diff(result)!=0&&!(rollRecovery&&saved.KeyDiff(result).All(i=>Rollover.Slots.Contains(i))&&!saved.LedDiff(result).Any())){
                    if(!Ask("键盘设置与上次读取时不同。放弃待写入的修改并重新读取吗？\n选“否”可先到配置管理中导出草稿。")){
                        online=false;message="当前草稿已保留，导出后请重新读取。";return;
                    }
                    retain=false;
                }
                palette=null;paletteFailed=false;
                nominalRate=info;saved=result;if(!retain)draft=result.Copy();
                online=true;message="已同步 5 层键位、旋钮和灯效";
                Diagnostics.Log("连接  已同步 5 层键位和灯效  左 Win "+(saved.Map[WinKeyLock.Slot]==0?"已禁用":saved.Map[WinKeyLock.Slot]==227?"已映射":"已改绑"));
            }catch(Exception ex){
                Diagnostics.Log("连接  读取失败  "+Diagnostics.Error(ex));
                online=false;message=ex.GetBaseException().Message;
                if(explicitReload)Notice(message);
            }finally{busy=false;RefreshAll();}
        }
        async void Commit(){
            if(!online||busy||paletteBusy||rollOpen||rollRecovery||Pending()==0)return;
            if(testing)StopTest();
            var changeset=saved.Summary(draft).Split('\n');
            string preview=String.Join("\n",changeset.Take(12));
            if(changeset.Length>12){SwitchPage(StoragePage);preview+="\n… 其余变更请在配置管理中核对。";}
            var notes=saved.BindingNotes(draft);
            if(notes.Length!=0)preview+="\n\n"+notes;
            if(!Ask("将以下 "+Pending()+" 项修改写入 B98 吗？\n\n"+preview+"\n\n写入前将自动备份。请保持连接，操作期间不要按键。"))return;
            lastProof=0;busy=true;message="正在备份、写入并校验，请保持连接…";State();
            var orig=saved.Copy();var target=draft.Copy();
            Diagnostics.Log("配置  写入 "+Pending()+" 项");
            try{
                saved=await Task.Run(delegate{lock(Hid.Transaction)using(var h=new Hid())return Profile.Apply(new Protocol(h),orig,target,Profile.Folder);});
                draft=saved.Copy();message="写入完成，回读校验通过     ·     "+Codes.Effect(saved.RGB[1]);
                Diagnostics.Log("配置  回读校验通过");
            }catch(Exception e){
                Diagnostics.Log("配置  写入中断  "+Diagnostics.Error(e));
                online=false;message=e.Message.Split('\n')[0];Notice(e.Message+"\n请点右上角重新读取。");
            }finally{busy=false;RefreshAll();}
        }
        Canvas storageBody,logPanel;
        Button logButton;
        TextBox logText;
        TextBlock logInfo;
        void OpenLog(){
            bool open=logPanel.Visibility!=Visibility.Visible;
            Show(storageBody,!open);Show(logPanel,open);
            logButton.Content=open?"返回配置":"查看日志";
            if(open)RefreshLog();
        }
        void RefreshLog(){
            string text=Diagnostics.Recent();
            if(logText.Text!=text){
                logText.Text=text;logText.ScrollToEnd();
            }
            logInfo.Text=Diagnostics.LastError.Length==0?"本地保存    ·    最近 200 条    ·    不记录打字内容":Diagnostics.LastError;
            logInfo.ToolTip=Diagnostics.FilePath;
        }
        void MakeStorage(){
            var main=pages[StoragePage];
            logButton=Btn(main,"查看日志",966,101,158,42,OpenLog,"#233B3A",mint);
            logPanel=Put(main,new Canvas(),0,0);
            Label(logPanel,"运行日志",36,100,24,white,true);
            logInfo=Label(logPanel,"",37,144,14,muted,false,758);
            Box(logPanel,36,188,1088,486,panel,16,edge);
            Label(logPanel,"设备通信与操作记录",59,211,17,white,true);
            Btn(logPanel,"打开文件夹",675,202,145,38,delegate{
                try{
                    if(!Directory.Exists(Diagnostics.Folder)){logInfo.Text="本地日志目录不可用。";return;}
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Diagnostics.Folder){UseShellExecute=true});
                }catch{logInfo.Text="打开日志目录失败。";}
            });
            Btn(logPanel,"刷新日志",831,202,122,38,RefreshLog);
            Btn(logPanel,"复制日志",964,202,136,38,delegate{
                RefreshLog();
                try{if(logText.Text.Length!=0){Clipboard.SetText(logText.Text);logInfo.Text="已复制窗口中的日志。";}}
                catch{logInfo.Text="剪贴板正忙，请重试。";}
            },"#20413C",mint);
            logText=Put(logPanel,new TextBox{
                IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
                FontSize=14,FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),
                Background=C("#101621"),Foreground=C(soft),CaretBrush=C(gold),Padding=new Thickness(15,11,15,11),
                BorderThickness=new Thickness(0),VerticalScrollBarVisibility=ScrollBarVisibility.Auto
            },58,255,1044,398);
            TextBlock.SetLineHeight(logText,23);
            Show(logPanel,false);
            var p=storageBody=Put(main,new Canvas(),0,0);
            Label(p,"配置管理",36,100,24,white,true);
            Label(p,"导出的配置包含五层键位、旋钮映射和背光参数。",37,144,14,muted);
            Box(p,36,192,530,482,panel,16,edge);
            Label(p,"本地备份",62,219,19,white,true);
            deviceText=Label(p,"",62,256,14,soft,false,475);
            saveCopy=Btn(p,"导出当前配置",62,309,220,44,Export,gold,ink);
            loadCopy=Btn(p,"载入配置文件",299,309,240,44,delegate{Import(false);});
            Label(p,"导出包含待写入的修改。载入后可先查看右侧差异。",62,374,13,muted);
            Box(p,62,420,477,1,edge,0);
            Label(p,"自动备份",62,450,18,white,true);
            Label(p,"每次写入前备份键盘原值。需要回退时，载入后再点写入。",62,495,13,soft);
            storageSummary=Label(p,"",62,533,13,muted,false,473);
            openBackup=Btn(p,"选择备份恢复",62,598,477,45,delegate{Import(true);});
            Box(p,587,192,537,482,panel,16,edge);
            Label(p,"待写入的修改",614,219,19,white,true);
            changeList=Put(p,new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto},614,266,490,376);
            changes=Label(null,"",0,0,14,soft);changes.LineHeight=28;changes.TextWrapping=TextWrapping.Wrap;
            changeList.Content=changes;
        }
        void RefreshStorage(){
            if(logPanel.Visibility==Visibility.Visible)RefreshLog();
            deviceText.Text=!online?"等待连接":"ilovbee B98    ·    USB    ·    5 层    ·    6 × 19 矩阵\nUSB 标称回报率    "+nominalRate;
            saveCopy.IsEnabled=draft!=null;loadCopy.IsEnabled=online;
            try{
                var files=Directory.Exists(Profile.Folder)?Directory.GetFiles(Profile.Folder,"*.b98"):new string[0];
                openBackup.IsEnabled=online&&files.Length>0;storageSummary.Text=files.Length==0?"尚无自动备份":"共 "+files.Length+" 份备份     最近     "+files.Max(f=>File.GetLastWriteTime(f)).ToString("g");
                storageSummary.ToolTip=Profile.Folder;
            }catch{openBackup.IsEnabled=false;storageSummary.Text="备份目录无法访问。";}
            changes.Text=Pending()==0?"暂无修改":saved.Summary(draft);
        }
        void Export(){
            try{
                var dlg=new SaveFileDialog{FileName="B98-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".b98",Filter="B98 Studio 配置|*.b98"};
                if(dlg.ShowDialog(this)==true){draft.Save(dlg.FileName,true);Notice("已导出并校验配置文件。");}
            }catch(Exception e){Diagnostics.Log("配置  导出失败  "+Diagnostics.Error(e));Notice(e.Message);}
        }
        void Import(bool backup){
            try{
                var dlg=new OpenFileDialog{Filter="B98 Studio 配置|*.b98",RestoreDirectory=true};
                if(backup){dlg.InitialDirectory=Profile.Folder;dlg.FileName=Path.GetFileName(Directory.GetFiles(Profile.Folder,"*.b98").OrderByDescending(f=>File.GetLastWriteTime(f)).First());}
                if(dlg.ShowDialog(this)!=true)return;
                var data=Profile.Load(dlg.FileName);saved.Validate(data);
                if(Pending()>0&&!Ask("载入将替换当前待写入的修改，确定继续吗？"))return;
                draft=data;message="已载入，当前配置与键盘一致";RefreshAll();
            }catch(Exception e){Diagnostics.Log("配置  载入失败  "+Diagnostics.Error(e));Notice(e.Message);}
        }
    }
}
