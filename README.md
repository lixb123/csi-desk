# CSI Desk

**[下载 Windows x64 桌面端（ZIP，v1.0.3）](https://github.com/lixb123/csi-desk/releases/download/v1.0.3/CSI-Desk-v1.0.3-Windows-x64.zip)** · **[下载示例回放 ZIP](https://github.com/lixb123/csi-desk/releases/download/v1.0.3/CSI-Desk-Replay-Sample-v1.zip)** · [查看最新发布](https://github.com/lixb123/csi-desk/releases/latest)

没有 ESP32 也可以下载示例体验回放。桌面端 ZIP 已内置示例，只需下载这一个包。

**简体中文** · [English](README.en.md)

## 首次采集

1. **下载并解压。** 在 Windows 10/11 x64 上完整解压上方 ZIP，保留 EXE 旁的 `firmware` 文件夹，双击 `ESPectre-CSI.exe`。解压后可双击同目录的 `README.html`，离线对照中文截图操作。
2. **选串口并烧录。** 用 USB 数据线连接 ESP32-S3，在「设备串口」中选择对应的 COM 口，点击「烧录固件…」。程序会自动载入四个镜像。随包固件适用于 Octal Flash、UART0 配置的 ESP32-S3，核对板型和端口后确认烧录。

   <details>
   <summary>固件烧录界面</summary>

   图中以 COM11 为例。确认窗口标题是开发板对应的串口，列表中已载入四个镜像，再点击右下角的「烧录至」按钮。

   ![ESP32-S3 固件烧录窗口，列出四个镜像、写入地址和目标串口](docs/images/csi-desk-firmware-dialog.png)

   </details>

3. **配置 Wi-Fi。** 烧录成功后，在弹出的窗口输入 2.4 GHz Wi-Fi 名称和密码，点击「连接 Wi-Fi」。已刷好配套固件的板子可以选好串口后直接点击「Wi-Fi 配网…」。

   <details>
   <summary>Wi-Fi 配网界面</summary>

   在第一栏填写 2.4 GHz 网络名称，在第二栏填写密码，然后点击「连接 Wi-Fi」。开放网络的密码栏留空。

   ![串口配网窗口，包含 Wi-Fi 名称、密码输入框和连接按钮](docs/images/csi-desk-wifi-dialog.png)

   </details>

4. **开始采集。** 确认电脑与开发板局域网互通，点击「实时预览」查看曲线。要保存数据，点击「选择目录」，再点「采集并录制」，完成后点「结束并保存」。

   <details>
   <summary>采集与录制界面</summary>

   「保存位置」显示所选目录，下方的「正在录制」显示本次记录的子文件夹。点击左上角的「结束并保存」即可完成录制。

   ![ESP32-S3 正在录制 CSI，界面显示保存位置、本次记录的子文件夹和红色的结束并保存按钮](docs/images/csi-desk-recording.png)

   </details>

5. **回放采集记录。** 点击「打开采集记录」，进入第 4 步选择的保存目录，打开要回看的那次录制对应的 `CSI-…` 子文件夹，选择其中的 `session.csi.json`。点击「播放」开始回放，可随时暂停或拖动时间轴跳到指定时刻。离线回放无需连接 ESP32。

   **没有 ESP32 也可以试用。** 完整解压桌面端 ZIP，点击「打开采集记录」，进入 EXE 旁的 `CSI-Replay-Sample` 文件夹，选择 `session.csi.json`，再点击「播放」。这段 4.944 秒的[示例记录也可单独下载](https://github.com/lixb123/csi-desk/releases/download/v1.0.3/CSI-Desk-Replay-Sample-v1.zip)。

   <details>
   <summary>采集回放界面</summary>

   图中回放暂停在 2.234 秒，记录总长为 4.944 秒。点击时间轴左侧的「播放」即可从当前位置继续。

   ![真实 CSI 采集记录的回放界面，显示播放按钮、时间轴滑块、当前时间和总时长](docs/images/csi-desk-replay.png)

   </details>

   <details>
   <summary>采集记录文件说明</summary>

   每次录制会在所选保存位置创建一个 `CSI-…` 子文件夹，其中包含四个文件。

   | 文件 | 保存的内容与用途 |
   | --- | --- |
   | `session.csi.json` | 回放入口。记录格式版本、开始时间（UTC）、设备、房间、人员信息，以及采集使用的串口和设备网络地址。 |
   | `frames.espr` | 原始 CSI 数据。按接收顺序保存通过校验的数据帧，包括逐包时间戳、帧头和各子载波的原始 I/Q 采样值。 |
   | `metrics.csv` | 可用 Excel 打开的指标表。每行包含相对录制开始的时间（毫秒）、7 项诊断、14 项公共指标和 15 项分页指标。尚无法计算的指标留空。 |
   | `timeline.bin` | 回放时间轴。记录各批原始帧的回放时刻和文件位置、指标快照，以及录制开始时和之后约每 30 秒保存的绘图状态，供拖动时间轴时还原画面。 |

   **分享给别人回放时，请复制整个 `CSI-…` 记录文件夹。** 也可以将整个文件夹压缩成 ZIP 发送。对方完整解压后，保留四个文件的原名并放在同一文件夹，在桌面端点击「打开采集记录」，选择其中的 `session.csi.json` 即可回放。

   </details>

<details>
<summary>采集前的界面</summary>

![CSI Desk 中文界面处于待连接状态，顶部可选择设备串口、烧录固件和配置 Wi-Fi，下一行可开始录制并选择保存目录](docs/images/csi-desk-quick-start.png)

</details>

### 连接后的实时采集效果

点击条目可展开查看 ESP32-S3 实采截图。

<details>
<summary>公共测量趋势 · 14 项指标与平均 CSI 幅度曲线</summary>

上方同时显示 14 项公共指标的当前读数。图中选中「平均 CSI 幅度」，下方绿色曲线显示该指标最近 30 秒的变化。点击其他指标卡片即可切换曲线。

![ESP32-S3 实时采集中的 14 项公共指标读数及平均 CSI 幅度最近 30 秒的时间曲线](docs/images/csi-desk-live-shared-trends.png)

</details>

<details>
<summary>子载波幅度</summary>

下图截自 ESP32-S3 实时采集时的「子载波幅度」页。上方三项读数分别为平均幅度、峰值幅度和频域变异系数。绿色曲线显示最近 10 秒的峰值幅度，底部每条彩色轨迹对应一个子载波。

![ESP32-S3 实时采集画面，显示三个幅度指标、峰值幅度随时间的变化和 56 个子载波的轨迹](docs/images/csi-desk-live-subcarriers.png)

</details>

<details>
<summary>CSI 幅度曲面</summary>

三项读数分别为曲面高度差、时间变化均方根和频域粗糙度。绿色曲线显示最近 10 秒的时间变化均方根。下方曲面展示最近 96 个数据包在各子载波上的幅度。

![CSI 幅度曲面实时采集截图，包含三项指标、时间变化均方根趋势和分页主图](docs/images/csi-desk-live-surface.png)

</details>

<details>
<summary>信道轮廓偏差</summary>

三项读数分别为均方根偏差、最大绝对偏差和超阈值频点占比。绿色曲线显示最近 10 秒的均方根偏差。下方主图展示各子载波相对近期基线的偏差，显示增益为 5 倍。

![信道轮廓偏差实时采集截图，包含三项指标、均方根偏差趋势和分页主图](docs/images/csi-desk-live-profile.png)

</details>

<details>
<summary>I/Q 星座</summary>

三项读数分别为I 中心、Q 中心和点云离散半径。绿色曲线显示最近 10 秒的点云离散半径。下方星座图展示最近 1 秒的复数采样点。

![I/Q 星座实时采集截图，包含三项指标、点云离散半径趋势和分页主图](docs/images/csi-desk-live-iq.png)

</details>

<details>
<summary>相对相位轨迹</summary>

三项读数分别为圆周集中度、圆周离散度和相邻帧相位变化。绿色曲线显示最近 10 秒的相邻帧相位变化。下方主图展示去除公共旋转和线性相位斜坡后的相位轨迹。

![相对相位轨迹实时采集截图，包含三项指标、相邻帧相位变化趋势和分页主图](docs/images/csi-desk-live-phase.png)

</details>

用于 Windows x64 的中英文 Wi-Fi CSI 采集与回放工具，附配套 ESP32-S3 固件源码。桌面端通过 USB 串口烧录固件和配置 2.4 GHz Wi-Fi，通过局域网接收原始 CSI 帧。电脑与开发板需要网络互通。

## 源码入口

- [桌面端与使用说明](desktop/)包含串口发现、烧录、配网、录制、回放和 WebView2 界面。五个分页可查看子载波幅度、CSI 幅度曲面、信道轮廓偏差、I/Q 星座和相对相位轨迹。公共指标和各页指标支持数值读数、单指标趋势、手动 Y 轴缩放和 10、30、60 秒时间窗口。
- [固件应用入口](src/cpp/frontend/native/app/)包含 ESP-IDF 工程、分区表和 ESP32-S3 配置。[完整固件源码](src/cpp/)还包含信号处理、通信和运行时组件。
- [绘图与协议脚本](docs/web/assets/js/)供桌面构建脚本嵌入界面。

## 从源码构建

在 Windows x64 上安装带 ESP32-S3 工具链的 ESP-IDF **5.5.5**、x64 MinGW-w64 g++ 和 .NET Framework 4.x C# 编译器。首次构建需要联网下载依赖。打开已激活 ESP-IDF 环境的 PowerShell，在仓库根目录运行以下命令。

```powershell
idf.py -C src/cpp/frontend/native/app -B "$PWD/build/firmware" -DIDF_TARGET=esp32s3 -DESPECTRE_GIT_VERSION=0.0.0-local-s3 build
.\desktop\build.ps1
```

Windows 应用和配套固件会生成在 `desktop/dist/ESPectre-CSI-Trends-Windows-x64/`。分享给使用者时，请将整个输出目录一起打包。运行 EXE 需要 WebView2 Runtime，构建工具仅用于开发。详见[桌面端操作说明](desktop/README.md)。

固件配置使用 ESP32-S3、Octal Flash、4 MB 分区布局和 UART0（115200 baud）。使用其他开发板时，请先核对芯片、闪存模式和串口引脚。桌面端支持选择自定义固件目录，目录应包含 `flasher_args.json` 及其中引用的四个镜像。编译命令只生成文件，实际烧录由用户在界面中确认。

## 来源与许可

固件、信号处理与部分可视化脚本源自 Francesco Pace 的 [ESPectre](https://github.com/francescopace/espectre/tree/8d2a89c52ffa910f41b43b1d18a7ff4d27c225c4)。本仓库整理了与桌面端配套的原生固件，并在共享检测器中增加供桌面端读取特征的接口。

本仓库采用 [GPL-3.0-only](LICENSE)，第三方组件遵循各自的许可。上游项目的[许可说明](LICENSING.md)和[第三方声明](THIRD_PARTY_NOTICES.md)随源码保留。
