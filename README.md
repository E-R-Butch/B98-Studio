# B98 Studio

**ilovbee B98 的非官方 Windows 配置工具。** 支持五层改键、旋钮设置、RGB 试灯和按键测试。可通过 2.4G 接收器读写键盘配置。

An independent Windows x64 utility for the ilovbee B98 keyboard. Configure five keymap layers, the rotary encoder and RGB lighting, or test individual keys and rollover. The interface is in Simplified Chinese.

**[下载 Windows x64 版](https://github.com/E-R-Butch/B98-Studio/releases/latest/download/B98-Studio-win-x64.exe)** · [所有版本](https://github.com/E-R-Butch/B98-Studio/releases) · [使用手册](docs/guide.md) · [连接排查](#连接排查) · [MIT 许可证](LICENSE)

![复古红白配色的 B98 键位编辑器，底部可切换 Win 键锁与无冲模式](docs/images/keymap.png)

## 快速开始

1. 从 [Releases](https://github.com/E-R-Butch/B98-Studio/releases/latest) 下载 `B98-Studio-win-x64.exe`，双击运行。程序使用 Windows x64 和 .NET Framework 4.8，无需安装额外驱动。
2. 把键盘拨到 **G** 挡并接入 2.4G 接收器，或用 USB 数据线连接。按任意键唤醒，等右上角显示 **B98 已连接**。
3. 首次编辑前，在 **配置管理 → 导出当前配置** 保存一份 `.b98` 备份。
4. 选择要编辑的层和键帽，指定新功能，在 **配置管理** 查看差异，再点 **写入键盘**。

**Win 键锁** 点一下立即禁用 Windows 层的左 Win 键，再点恢复。关闭程序后设置仍然生效。键盘原有的 Fn + Win 也可单独使用。

## 可以做什么

| 功能 | 用法 |
| --- | --- |
| 五层改键 | 分别编辑 Windows、Win · Fn、Mac、Mac · Fn 和扩展层。Mac 层使用 ⌘、⌥ 等标识和对应快捷键。 |
| 旋钮 | 分别设置按压、左转和右转。右上角装了 End 键时可切换布局。 |
| RGB 灯效 | 预览模式和颜色，在实机上试灯 5 秒后自动恢复。00 关闭背光，45 读取键盘中已有的逐键配色。 |
| 触发测试 | 检查全键、单键连按、Fn、PrtSc 和旋钮。红色表示短时间内再次触发，点击键帽可查看间隔。 |
| 六键与全键无冲 | 按界面提示用 ScrLk 执行切换，再按住 A S D F J K L，比较键盘检测到的开关与 Windows 收到的输入。 |
| 备份和恢复 | 写入前自动备份，写入后回读核对。也可以载入旧配置，先查看差异再恢复。 |

| RGB 灯效 | 旋钮测试示例 |
| --- | --- |
| ![RGB 预览与试灯](docs/images/rgb.png) | ![旋钮按压和左右转动测试，使用模拟数据](docs/images/dial.png) |

切换无冲模式时，程序会临时借用 Windows 和 Mac 基础层的 ScrLk，随后恢复原绑定。若切换中途断开，重新连接后点 **恢复 ScrLk 键位**。[查看切换过程与恢复步骤](docs/guide.md#无冲模式)

## 兼容范围

- 实测设备为 **ilovbee B98**，USB VID/PID `342D:E494`，VIA 12，五层 6 × 19 矩阵，配置接口 `MI_01`，Usage Page / Usage `FF60:0061`。
- 配置工具运行在 Windows x64。Mac 层用于设置键盘在 macOS 下的按键。连接时请使用 2.4G 接收器或 USB 数据线。
- 同名键盘可能使用其他固件。设备 ID 或协议不同时，请在反馈中附上型号和 VID/PID。功能尚未确认的 `0x7E09`、`0x7E56` 建议保留原绑定。

## 连接排查

- **一直未连接**　先唤醒键盘，确认接收器或数据线已插好。关闭其他占用配置接口的键盘软件和网页，再点右上角刷新。
- **写入后状态不一致**　刷新读取实际设置，再到 **配置管理 → 查看日志**，查看对应时间的命令、异常应答和回读结果。断开连接后也能查看日志。
- **反馈问题**　在[问题反馈表](https://github.com/E-R-Butch/B98-Studio/issues/new?template=bug-report.yml)中填写版本、连接方式和复现步骤，附上故障前后的几行日志。日志保存在 `%LOCALAPPDATA%\B98 Studio\Logs`，自动备份保存在同级的 `Backups` 目录。日志只记录运行和通信事件，不保存打字内容。

## 从源码构建

在 Windows x64 上安装 .NET Framework 4.8，在仓库根目录打开 PowerShell 并运行以下命令。脚本使用系统自带的 C# 编译器和 WPF，无需还原 NuGet 包。

```powershell
.\build.ps1
.\tests\test.ps1
```

生成的程序位于 `bin\B98 Studio.exe`。测试使用模拟设备和合成配置，可在未连接键盘时运行。协议、快捷键、灯效和硬件资料见[参考来源](docs/guide.md#参考)。

## 版本与许可

项目采用 [MIT 许可证](LICENSE)。历次更新见[版本记录](CHANGELOG.md)。
