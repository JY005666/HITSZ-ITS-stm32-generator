# 南工其境 STM32 工程生成器交接文档

更新于 2026 年 12 月 7 日。当前可用版本为 **v3.4.0**，源码、Windows EXE 和使用教程都在桌面 `123` 文件夹。用户已从另一份本地工作副本把 `main` 成功推送到 GitHub。接下来主要是选定后续开发使用的工作副本，并在每次修改和验证后提交、推送。

## 项目和交付文件

这是南工其境队的 Windows 单文件 STM32 离线工程生成器。输入工程名和保存位置，选择芯片、晶振及所需外设，即可生成 CubeMX `.ioc`、HAL 初始化代码、引脚说明 `PINOUT.md`、VS Code 工作区、EIDE 配置和 Makefile。烧录使用 ST-Link / SWD，调试使用 VS Code 的 Cortex-Debug 和 OpenOCD。

- [程序 ITS-STM32.exe](C:/Users/32839/Desktop/123/ITS-STM32.exe)
- [源码目录](C:/Users/32839/Desktop/123/src)
- [使用教程 README.md](C:/Users/32839/Desktop/123/README.md)
- [后续提交约定 AGENTS.md](C:/Users/32839/Desktop/123/AGENTS.md)
- [主界面预览](C:/Users/32839/Desktop/123/src/assets/ui-preview.png) · [生成成功弹窗预览](C:/Users/32839/Desktop/codex_worksapce/tmp/its-success-dialog/generation-success.png)

最初的 EXE 位于 `Z:\ITS-STM32.exe`。用户提供的对照课件位于 `Z:\ITS\ITS-2025\课件`，文件包括 `CubeMx+Vscode.pdf`、`EIDE多文件编程指南.pdf`、`EIDE工作流配置.pdf` 和 `VSCode调试及git使用教程.pdf`。

## 已完成的功能

- **芯片与时钟。** 支持 STM32F103C8T6（64 KB Flash、8 MHz HSE）、STM32F407VET6（512 KB Flash）和 STM32F407VGT6（1 MB Flash）。两个 F407 型号都可选 8 MHz 或 25 MHz HSE，各自记住本次会话中的选择，初始选中 25 MHz。VGT6 的 CubeMX 型号标识和链接配置已按对应芯片设置。
- **外设选择。** USART / UART、TIM、PWM、CAN、I²C 和 SPI 支持按实例多选。界面提供本组全选和全选兼容项。生成器会分配引脚并提示冲突，引脚以生成的 `PINOUT.md` 和 `.ioc` 为准。
- **界面。** 主界面使用深蓝顶栏、冰蓝工作区和青蓝高亮。顶部左侧是「南工其境」及低亮度小字「STM32 工程生成程序」。队名使用用户选中的第一款马善政毛笔楷书字标，右上角是根据队标重绘的线条图形。
- **保存位置。** 首次使用启动时的当前目录，之后恢复上次选过或用于生成工程的目录。旧位置无法访问时回到当前目录。
- **生成确认。** 生成成功后弹出同风格窗口，显示工程名和可复制的完整目录。「打开目录」打开工程文件夹后关闭弹窗，「关闭」返回主界面。目录打开失败时在弹窗内提示。

### 已确认的外设默认值

| 外设 | 生成时的初始配置 |
| --- | --- |
| USART / UART | 115200 baud、8N1、双向收发、无硬件流控 |
| TIM | 内部时钟，1 MHz 计数频率，单独勾选时为 1 ms 周期 |
| PWM | 舵机信号，50 Hz、20 ms 周期、1.5 ms 中位脉宽、高电平有效 |
| CAN | 正常模式，1 Mbit/s，匹配队里使用的 RoboMaster C610 和 C620 |
| I²C | 100 kHz、7 位地址 |
| SPI | 主机、全双工、Mode 0、8 位、MSB 先发、软件 NSS。SPI1 为 128 分频，其余 SPI 为 64 分频，SCK 低于 1 MHz |

同一 TIM 同时用于定时和 PWM 时，共用舵机的 20 ms 周期。独立的 1 ms 时基需要另选一个 TIM。生成器配置外设初始化。舵机输出由应用调用 `HAL_TIM_PWM_Start()` 启动，电调应用需配置 CAN 接收过滤器、启动 CAN 并实现 C610/C620 报文收发。

## 构建和验证

在 Windows PowerShell 中从当前项目根目录构建生成器。脚本使用系统 .NET Framework C# 编译器，输出根目录下的 EXE。

```powershell
Set-Location 'C:\Users\32839\Desktop\123'
.\src\Build.ps1
```

- 主要入口为 `src/Program.cs`。外设数据在 `src/Board.cs`，初始化代码和 `.ioc` 外设参数在 `src/PeripheralCode.cs`，模板解包和工程写入在 `src/ProjectGenerator.cs`。
- `src/StudioControls.cs` 绘制主界面控件，`src/GenerationResultDialog.cs` 管理成功弹窗，`src/SaveLocation.cs` 保存上次目录。嵌入的 `src/firmware.zip` 包含离线模板及 STM32CubeF1 v1.8.6 和 STM32CubeF4 v1.28.3 驱动。
- 代表性生成工程已通过 Arm GNU Toolchain 编译，CubeMX 已读回相关 `.ioc` 的型号和外设配置。F407VGT6 的 8 MHz 和 25 MHz 两种生成结果都验证了 1 MB Flash 链接区。
- v3.4.0 已通过实际界面生成和成功弹窗测试。两种按钮行为和目录打开失败处理均做了测试。实板烧录、舵机信号和电调通信尚未做实机验证。

## GitHub 仓库和当前工作

远程仓库为 [JY005666/HITSZ-ITS-stm32-generator](https://github.com/JY005666/HITSZ-ITS-stm32-generator)。用户发来的成功截图显示，`C:\Users\22417\Desktop\大三上\ITS\its-stm32-generator` 已将本地 `main` 推上 GitHub，并设置跟踪 `origin/main`。

本次 Codex 可操作的交付目录是 `C:\Users\32839\Desktop\123`。交接时该目录已经初始化 Git 并暂存初始文件，尚无首次提交，也没有配置远程。这两份工作副本的位置不同。接手时先在准备修改的副本运行 `git status --short --branch` 和 `git remote -v`，确认工作目录、提交历史和跟踪分支。若要在当前 Codex 工作区持续开发，可先从远程克隆一份，再核对桌面 `123` 中是否还有需要带入的本地内容。

用户的首次推送经 `http://127.0.0.1:7890` 代理成功。若该电脑以后还用这个端口，可在对应 Git 仓库中持久设置一次。平时可关闭代理，需要访问 GitHub 时再开启。

```powershell
git config --local remote.origin.proxy http://127.0.0.1:7890
```

用户明确要求后续每次改动完成并验证后提交到 GitHub。按仓库的 `AGENTS.md` 约定提交本次变更并推送到跟踪分支。根目录 EXE 已由 `.gitignore` 排除，下载用 EXE 按约定作为 GitHub Release 附件。现有记录确认了源码推送，v3.4.0 的 Release 附件状态待确认。

## 后续事项

当前开发任务已完成，最新讨论集中在 GitHub 推送和代理配置。下一次改动前，优先确认使用哪份工作副本。若用户接下来要求扩展功能，可从之前讨论过的每路外设独立参数与预设导入导出、串口和电控代码模板、工具链自检三个方向继续，当前版本尚未实现这些扩展。

## 新聊天开场提示

> 请读取这份交接文档，继续维护南工其境 STM32 工程生成器。桌面 `123` 中的交付版本为 v3.4.0，GitHub 仓库为 `JY005666/HITSZ-ITS-stm32-generator`。先确认实际工作副本和远程状态，再处理我接下来提出的改动。改完并验证后，将相关文件提交到 GitHub。
