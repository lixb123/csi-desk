# ESPectre CSI 桌面端

**简体中文** · [English](README.en.md)

双击 `ESPectre-CSI.exe`，在“设备串口”下拉框选择板子的 COM 口，再点“实时预览”。刚插入 USB 时可点“刷新”。每次启动采集，程序都会通过所选串口的 Improv 接口读取板子当前地址，随后释放串口，并通过 Wi-Fi 接收 CSI。只用网络连接时，可在下拉框选择“手动 IP”，输入局域网 IPv4 地址或 IP:端口，默认网络端口为 62587。电脑和 ESP32 必须网络互通，固件须支持 ESPectre Direct HTTP 的 CSI V8 原始流。程序内嵌界面、解码器和特征计算库，可独立于 Python 和网页服务器运行。

顶部的“中文 / English”可以在接收过程中切换。上次使用的串口、设备地址和语言保存在当前用户的 LocalAppData/ESPectre/CSI Desktop 下。点击“停止预览”会断开本窗口的数据流。

## 无需 ESP32，回放内置示例

1. 完整解压桌面端 ZIP。示例记录已在 `ESPectre-CSI.exe` 旁的 `CSI-Replay-Sample` 文件夹中，请将其中四个文件保存在一起。
2. 双击 `ESPectre-CSI.exe`，点击「打开采集记录」，选择 `CSI-Replay-Sample/session.csi.json`。
3. 点击「播放」即可离线查看这段 4.944 秒的真实 CSI 记录。可暂停或拖动时间轴查看指定时刻。

## 首次使用和固件烧录

1. 将 Windows x64 发布 ZIP 完整解压到本地文件夹，再双击 EXE。推荐 Windows 10/11 x64、.NET Framework 4.8 或更新版本，以及 Microsoft Edge WebView2 Runtime。缺少界面运行库时，安装 [Microsoft WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/#download)。程序已内嵌乐鑫 esptool 5.1.0，可离线烧录；使用者无需安装 Python、ESP-IDF、Arduino IDE 或命令行工具。

   ![CSI Desk 中文界面处于待连接状态，顶部可选择设备串口、烧录固件和配置 Wi-Fi，下一行可开始录制并选择保存目录](../docs/images/csi-desk-quick-start.png)

2. 用 USB 数据线接入板子，选择其 COM 口并点击顶部“烧录固件…”。若端口没有出现，检查数据线，并按开发板的 USB 转串口芯片安装驱动后点击“刷新”。[乐鑫串口连接说明](https://docs.espressif.com/projects/esp-idf/en/stable/esp32s3/get-started/establish-serial-connection.html)
3. 点击“选择固件文件夹…”，选择包含 `flasher_args.json` 和该清单引用的所有 `.bin` 的 ESP-IDF 构建目录。随包的 `firmware/ESP32-S3` 是本工程在 UART0、ESP32-S3 上验证的 ESPectre Native 固件。更换板型前，准备与该板芯片、闪存和串口配置匹配的固件目录。单独的应用 BIN 不含烧录地址，此入口需要配套清单。
4. 核对窗口中的 COM 口、芯片、镜像和地址，再点击“烧录至 COM…”并确认。烧录会覆盖列出的闪存区域，包括清单中指定的引导程序和分区表。完成后查看结果日志。如要比较板上内容，点击“校验板上固件”。校验也会使板子进入下载模式并复位。预览、录制和回放期间烧录入口会暂时禁用。

   ![ESP32-S3 固件烧录窗口，列出四个镜像、写入地址和目标串口](../docs/images/csi-desk-firmware-dialog.png)

5. 烧录成功后，程序会打开同一串口的 Wi-Fi 配网窗口。已刷好固件的板子也可直接在顶部选择 COM 口并点击“Wi-Fi 配网…”。输入 2.4 GHz Wi-Fi 名称与密码，开放网络的密码留空，然后点击“连接 Wi-Fi”。密码只通过选中的串口发送，不写入电脑上的偏好设置、日志或采集文件。

   ![串口配网窗口，包含 Wi-Fi 名称、密码输入框和连接按钮](../docs/images/csi-desk-wifi-dialog.png)

6. 板子确认连接后，点击“实时预览”或“采集并录制”。录制时可选择保存目录。实时 CSI 通过局域网传输，电脑需能访问板子的局域网地址。回放已有记录无需连接板子。

## 采集与回放

1. 在“采集并录制”旁填写设备、房间和人员信息，可按需留空。点击“选择目录”，选定保存位置。
2. 点击“采集并录制”。程序会连接设备，也可以在预览中途开始录制。点击“结束并保存”会保存本次记录并继续预览。停止预览或正常关闭窗口也会结束录制。

   ![ESP32-S3 正在录制 CSI，界面显示保存位置、本次记录的子文件夹和红色的结束并保存按钮](../docs/images/csi-desk-recording.png)

3. 点击“打开采集记录”，从任意磁盘选取该次采集目录中的 `session.csi.json`。离线回放支持播放、暂停和拖动时间轴定位。回放时可以切换五个分页、公共趋势和界面语言。

   ![真实 CSI 采集记录的回放界面，显示播放按钮、时间轴滑块、当前时间和总时长](../docs/images/csi-desk-replay.png)


每次录制在所选位置新建一个独立目录。请把以下四个文件一起保存或移动。

| 文件 | 内容 |
| --- | --- |
| `session.csi.json` | 回放入口，含采集开始时间、设备、房间、人员、串口和采集端点 |
| `frames.espr` | 录制期间接收并通过解析校验的完整 HTTP CSI 帧，含逐包时间戳、传输计数、V8 帧头与原始 I/Q |
| `metrics.csv` | 录制相对时间（毫秒）及 36 个数值字段，包含 7 项诊断、14 项公共趋势和 15 项分页指标；未满足计算条件时留空 |
| `timeline.bin` | 原始帧的回放时间、显示指标快照和每约 30 秒的绘图状态，用于还原主图与曲线并快速定位 |

五个分页都显示本页三个指标的最新数值。点击数字卡片或使用下拉框，下方只显示选中指标的曲线。横轴可选最近 10、30 或 60 秒，初始为 60 秒。本次打开期间，每页分别保留指标和时间范围。15 个分页指标各有独立的固定 Y 轴，可用“+”“−”缩放或通过“Y 轴范围”输入上下限并保存到本机。实时与回放使用相同刻度。后台仍记录全部五页的指标。若在预览中途开始录制，初始快照保留当时的信道基线和屏幕历史，原始帧文件从点击录制后收到的第一批数据开始。

## 公共趋势

14 项公共指标同时显示最新数值。点击任一数字卡片或使用下拉框，即可在下方查看该指标的时间曲线。右上角可独立选择最近 10、30 或 60 秒。实时模式以最新采样为右端，回放模式以当前播放位置为右端；切换时间范围会立即重绘，录制仍保存完整数据。每项指标使用独立的固定 Y 轴。“+”以当前有效读数为中心放大，“−”缩小；“Y 轴范围”可输入上下限或恢复该项默认值。手动设置保存在本机，适用于实时预览和回放。数值超出刻度时仍显示实际读数，并在图下提示。RSSI、噪声底和逐包估算的 SNR 以 1 秒均值显示。采样间隔来自设备时间戳，包速率按电脑实际接收计数和经过时间计算。平均 CSI 幅度使用窗口末包的有效子载波，为原始 I/Q 计数。窗口顶部还显示本次流的新包、丢包和背压累计值。背压计数表示发送端遭遇背压的次数。

另有八条公共特征曲线，按照 [FEATURES.md](https://github.com/francescopace/espectre/blob/main/docs/FEATURES.md) 的生产特征名称，使用本地项目的 C++ HighAccuracyDetector 和 TemporalCsiSampler 在电脑上计算。输入为 64 子载波的 20 MHz V8 记录。默认使用 100 槽、1 秒窗口，至少 70 槽有效；抓取有有效 Wi-Fi RX 时间戳时优先使用它，否则使用设备捕获时间。窗口未就绪显示“—”。这些量描述信道变化，均无物理单位。输入固件原始 CSI 的同时，桌面端独立计算特征。

| 中文显示 | 实现标识 |
| --- | --- |
| 聚合扰动相对四分位距 | turb_iqr_over_mean_aggr |
| 扰动一阶自相关 | turb_autocorr |
| 扰动中位数穿越率 | turb_zcr |
| 轮廓位移滞后比 | l1_delta_lag_ratio |
| 子带运动能量分布 | chan_shape_spread_subband |
| 相干创新能量 | chan_shape_coherent_innovation_energy |
| 超额轨迹长度 | chan_shape_excess_path |
| 子带秩序滞后差 | chan_shape_subband_kendall_lag_excess |

五个分页与官网 CSI Visualizer 使用同一套绘图函数。分页指标的定义在数值下方显示。轮廓偏差、相对相位两页都按原尺度给出数值。两页图中的 5 倍显示增益只用于绘图。

### 实时采集截图

点击视图名称，查看对应的实测数值和时间曲线。

<details>
<summary>公共测量趋势 · 14 项指标与平均 CSI 幅度曲线</summary>

上方同时显示 14 项公共指标的当前读数。图中选中「平均 CSI 幅度」，下方绿色曲线显示该指标最近 30 秒的变化。点击其他指标卡片即可切换曲线。

![ESP32-S3 实时采集中的 14 项公共指标读数及平均 CSI 幅度最近 30 秒的时间曲线](../docs/images/csi-desk-live-shared-trends.png)

</details>

<details>
<summary>子载波幅度</summary>

下图截自 ESP32-S3 实时采集时的「子载波幅度」页。上方三项读数分别为平均幅度、峰值幅度和频域变异系数。绿色曲线显示最近 10 秒的峰值幅度，底部每条彩色轨迹对应一个子载波。

![ESP32-S3 实时采集画面，显示三个幅度指标、峰值幅度随时间的变化和 56 个子载波的轨迹](../docs/images/csi-desk-live-subcarriers.png)

</details>

<details>
<summary>CSI 幅度曲面</summary>

三项读数分别为曲面高度差、时间变化均方根和频域粗糙度。绿色曲线显示最近 10 秒的时间变化均方根。下方曲面展示最近 96 个数据包在各子载波上的幅度。

![CSI 幅度曲面实时采集截图，包含三项指标、时间变化均方根趋势和分页主图](../docs/images/csi-desk-live-surface.png)

</details>

<details>
<summary>信道轮廓偏差</summary>

三项读数分别为均方根偏差、最大绝对偏差和超阈值频点占比。绿色曲线显示最近 10 秒的均方根偏差。下方主图展示各子载波相对近期基线的偏差，显示增益为 5 倍。

![信道轮廓偏差实时采集截图，包含三项指标、均方根偏差趋势和分页主图](../docs/images/csi-desk-live-profile.png)

</details>

<details>
<summary>I/Q 星座</summary>

三项读数分别为I 中心、Q 中心和点云离散半径。绿色曲线显示最近 10 秒的点云离散半径。下方星座图展示最近 1 秒的复数采样点。

![I/Q 星座实时采集截图，包含三项指标、点云离散半径趋势和分页主图](../docs/images/csi-desk-live-iq.png)

</details>

<details>
<summary>相对相位轨迹</summary>

三项读数分别为圆周集中度、圆周离散度和相邻帧相位变化。绿色曲线显示最近 10 秒的相邻帧相位变化。下方主图展示去除公共旋转和线性相位斜坡后的相位轨迹。

![相对相位轨迹实时采集截图，包含三项指标、相邻帧相位变化趋势和分页主图](../docs/images/csi-desk-live-phase.png)

</details>

## 构建

在 64 位 Windows 上，用 PowerShell 运行 `./build.ps1`。需要 x64 MinGW-w64 g++ 和 .NET Framework 4.x C# 编译器。首次构建获取固定版本的 WebView2 SDK 和乐鑫 esptool Windows 发行包，校验 esptool 发行包的 SHA-256；日后复用本机缓存。运行时仅使用已安装的 WebView2 Runtime 和内嵌资源。源码沿用工程的 GPL-3.0-only 许可，WebView2 SDK 的许可证及 NOTICE 一并嵌入 EXE。
