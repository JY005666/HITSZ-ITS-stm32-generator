> 有人说这个程序一股AI味，事实上，这个程序从头到尾都是AI做的
>
> 做它是为了给队友省点配置 STM32 工程的时间。用的时候遇到问题，欢迎提 Issue，附上芯片型号和勾选的外设，方便复现。

# ITS STM32 工程生成器

一个 Windows 和 macOS 桌面工具，用来创建可在 STM32CubeMX 中继续配置、在 VS Code 和 Embedded IDE 中构建的工程。两端均可离线生成工程，芯片驱动、启动代码、链接脚本和项目配置随程序打包。

![STM32F407VGT6 的舵机 PWM 选择界面](src/assets/ui-preview.png)

## 快速开始

在 [GitHub Releases](https://github.com/JY005666/HITSZ-ITS-stm32-generator/releases) 选择设备对应的版本。macOS 版支持 macOS 14 及以上，解压后双击 `ITS-STM32.app`，无需另外安装 .NET。

| 平台 | 下载文件 |
| --- | --- |
| Windows 10 / 11 | `ITS-STM32.exe` |
| macOS（Apple 芯片） | `ITS-STM32-osx-arm64.zip` |
| macOS（Intel 芯片） | `ITS-STM32-osx-x64.zip` |

macOS 版使用临时签名，尚未经过 Apple 公证。若系统拦截，确认文件来自本仓库的 Release 后，在「系统设置 → 隐私与安全性」选择「仍要打开」。

1. 双击运行下载的程序。
2. 选择芯片型号和外部晶振。F103 固定采用 8 MHz，F407 可选 8 MHz 或 25 MHz。请按开发板实际的 **HSE 晶振频率**选择。
3. 输入工程名，再选择上一级保存文件夹。例如工程名填写 `MotorTest`，保存位置选择 `D:\STM32`，生成目录就是 `D:\STM32\MotorTest`。工程名可使用英文字母、数字、下划线和连字符，首字符不能为连字符。
4. 在左栏切换 **串口、定时器、PWM、CAN、I²C、SPI**，在中央勾选所需实例。**本组全选**尝试启用当前类别的所有实例，**全选兼容项**尝试在已有选择上添加其余外设。存在引脚冲突时，界面底部会显示无法加入的实例。全部留空会生成基础工程。
5. 选择 **生成工程**。成功弹窗中可选择 **打开目录** 或 **关闭**。在生成目录双击 `<工程名>.code-workspace`，或用 STM32CubeMX 打开同名 `.ioc`。

首次启动时，Windows 默认使用当前目录，macOS 默认使用「文稿」目录。之后会记住上次选择或使用过的保存位置。上次的目录无法访问时，恢复默认位置。

### 芯片和默认时钟

| 芯片 | Flash | 外部晶振 HSE | 系统主频 | 串口 | 定时器 | PWM |
| --- | --- | --- | --- | --- | --- | --- |
| STM32F103C8T6 | 64 KB | 8 MHz | 72 MHz | USART1–3 | TIM1–4 | TIM1–4 |
| STM32F407VET6 | 512 KB | 8 或 25 MHz | 168 MHz | USART1–3、USART6、UART4–5 | TIM1–14 | TIM1–5、TIM8–14 |
| STM32F407VGT6 | 1 MB | 8 或 25 MHz | 168 MHz | USART1–3、USART6、UART4–5 | TIM1–14 | TIM1–5、TIM8–14 |

F103 还可选 CAN、I²C1–2、SPI1–2。F407 还可选 CAN1–2、I²C1–3、SPI1–3。每个 PWM 选项为对应定时器分配一个输出通道。定时器与同名 PWM 同时勾选时，共用一个定时器，周期采用舵机 PWM 的 20 ms。需要独立的 1 ms 时基时请选择另一个定时器。

部分外设共享封装引脚。例如，F103 的 USART3 和 I²C2 都使用 PB10 / PB11。程序给已选外设寻找一组互不冲突的引脚。新增或移除外设可能改变引脚分配。接线请以生成目录中的 `PINOUT.md` 和 `.ioc` 为准。

### 初始参数

| 外设 | 默认值 |
| --- | --- |
| USART / UART | 115200 baud，8 数据位，无校验，1 停止位，关闭硬件流控 |
| TIM | 内部时钟，1 MHz 计数，单独启用时周期为 1 ms |
| PWM | 舵机模式，50 Hz（20 ms 周期），高电平有效，中位脉宽 1.5 ms |
| CAN | 正常模式，1 Mbit/s，适用于 RoboMaster C610 和 C620 的 CAN 通信 |
| I²C | 100 kHz，7 位地址 |
| SPI | 主机、全双工、Mode 0、8 位、MSB 先发、软件 NSS。SPI1 采用 128 分频，其余 SPI 采用 64 分频。F103 约为 0.56 MHz，F407 约为 0.66 MHz |

F407 的 CAN1 按往年 `Gantry_Trial` 工程配置，优先使用 PA11（RX）和 PA12（TX），采用 AF9 推挽、无上下拉、GPIO 速度 Very High。位时序为 Prescaler = 6、BS1 = 5 TQ、BS2 = 1 TQ、SJW = 1 TQ，FIFO0 接收中断优先级为 5，子优先级为 0。

生成代码会初始化勾选的外设。应用逻辑在 `USER CODE` 区域内添加。舵机输出可用 `HAL_TIM_PWM_Start()` 启动，通道号以 `PINOUT.md` 为准。CAN 通信需要按应用配置接收过滤器、调用 `HAL_CAN_Start()`，并添加 C610/C620 的报文收发逻辑。F407 的 CAN1 使用中断接收时，在启动后用 `HAL_CAN_ActivateNotification(&hcan1, CAN_IT_RX_FIFO0_MSG_PENDING)` 打开 FIFO0 消息通知。更改引脚、波特率、DMA 或中断等配置时，用 CubeMX 打开 `.ioc` 后调整并重新生成。

## 编译、烧录和调试

1. 在 VS Code 安装 **Embedded IDE**、**C/C++** 和 **Cortex-Debug**。在 EIDE 中配置 Arm GNU Toolchain。
2. 打开 `.code-workspace`，在 EIDE 中构建 `Debug` 目标。也可在配置了 GNU Make 和 Arm GNU Toolchain 的环境里运行 `make`。
3. 在 EIDE 中通过 **ST-Link / SWD** 烧录。需要设备驱动、烧录工具和 ST-Link 硬件连接。
4. 安装 OpenOCD 后，先用 EIDE 编译，再在 VS Code 中启动 **Debug: OpenOCD**。调试配置会按型号选择对应的 STM32F1 或 STM32F4 目标并停在 `main`。

每次生成会创建新工程目录。遇到同名文件或文件夹时，程序会提示并拒绝覆盖。

## 从源码构建

在 Windows 10 或 Windows 11 上打开 PowerShell，在仓库根目录运行下面的命令。

~~~powershell
.\src\Build.ps1
~~~

脚本使用系统的 .NET Framework C# 编译器，输出仓库根目录下的 `ITS-STM32.exe`。构建生成器无需启动 CubeMX，也无需下载编译依赖。

在 macOS 安装 .NET 10 SDK，在仓库根目录运行 `bash src/Mac/build.sh`，输出 `artifacts/` 下的应用 ZIP。可传入 `osx-arm64` 或 `osx-x64` 指定目标架构。

- `src/Board.cs` 定义型号、外设和引脚候选。
- `src/GeneratorSession.cs` 管理两端共用的芯片、晶振与外设选择逻辑。
- `src/PeripheralCode.cs` 生成外设初始化和 CubeMX 配置。
- `src/ProjectGenerator.cs` 生成工程文件并保护已有目录。
- `src/Program.cs` 实现 Windows 界面。
- `src/Mac/` 实现 macOS 界面和打包脚本。
- `src/StudioControls.cs` 绘制顶部队标、外设卡片、导航和时钟面板。
- `src/firmware.zip` 包含嵌入式工程基础文件，以及固定版本的 STM32CubeF1 和 STM32CubeF4 驱动源码。
- `src/assets/its-stm32.ico` 和 `src/assets/its-stm32.png` 为程序图标与原图。原图由内置 ImageGen 生成。
- `src/assets/its-team-mark.jpg` 是 ITS 提供的队标参考图，Windows 界面右上角使用程序重绘的青蓝线条队标。
- `src/assets/team-name.png` 是用[马善政毛笔楷书](https://fonts.google.com/specimen/Ma+Shan+Zheng)绘制的「南工其境」字标。字标随程序打包，运行时无需安装字体。

## 准备 GitHub 发布

GitHub Actions 在推送 `main` 和提交 Pull Request 时构建两端。发布时，更新 `src/AssemblyInfo.cs` 中的共同版本号，先推送 `main`，再单独推送对应的 `v主版本.次版本.修订号` 标签。三个构建全部通过后，工作流会把 Windows EXE 和两个 macOS ZIP 上传到同一个 GitHub Release。

STM32Cube 固件来自 [STM32CubeF1 v1.8.6](https://github.com/STMicroelectronics/STM32CubeF1/tree/v1.8.6) 和 [STM32CubeF4 v1.28.3](https://github.com/STMicroelectronics/STM32CubeF4/tree/v1.28.3)。第三方许可随固件打包，并会写入生成工程的 `Drivers/`。发布时保留相应许可，并为生成器源码添加你选定的许可文件。

<details>
<summary>图标生成提示词</summary>

内置 ImageGen 提示词

> Use case: logo-brand. Create an original Windows application icon for an STM32 embedded project generator. One compact rounded-square slate-black ceramic microcontroller package in a straight-on view, with clean short satin-silver pins on its four sides and a crisp cobalt-to-cyan abstract printed-circuit trace mark on the face. Industrial instrument aesthetic, controlled premium lighting, bold readable silhouette, subtle depth, simple geometry that reads at 16 pixels. The icon fills about 86% of the square canvas. Transparent background, no background shadow outside silhouette, no text, no letters, no digits, no brand marks, no decorative frame. Generate one square icon.

</details>
