# CSI Desk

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
