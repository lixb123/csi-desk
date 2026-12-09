# CSI Desk

**[Download the Windows x64 desktop app (ZIP, v1.0.3)](https://github.com/lixb123/csi-desk/releases/download/v1.0.3/CSI-Desk-v1.0.3-Windows-x64.zip)** · **[Download the sample recording (ZIP)](https://github.com/lixb123/csi-desk/releases/download/v1.0.3/CSI-Desk-Replay-Sample-v1.zip)** · [Latest release](https://github.com/lixb123/csi-desk/releases/latest)

You can try offline replay without an ESP32. The desktop ZIP includes a sample recording. Download it and follow steps 1 and 5 below.

[简体中文](README.md) · **English**

CSI Desk is a bilingual Windows app for recording and replaying Wi-Fi channel state information (CSI). It uses USB serial to flash and configure the ESP32-S3, then receives raw CSI frames over the local network.

## Quick start

1. **Extract and launch the app.** On Windows 10 or 11 x64, extract the entire desktop ZIP, keep the `firmware` folder beside `ESPectre-CSI.exe`, and double-click the EXE. Select **English** at the top of the window. Open `README.en.html` beside the EXE for the illustrated offline guide.
2. **Select the port and flash the firmware.** Connect the ESP32-S3 with a USB data cable, select its COM port under **Device port**, and click **Flash firmware…**. The app loads all four images. The bundled firmware targets an ESP32-S3 with Octal Flash and UART0. Check the board and port before confirming the write.

   <details>
   <summary>Firmware flashing dialog</summary>

   The example uses COM11. Check the port in the window title and the four images and addresses in the list, then click **Flash to** followed by your port number.

   ![Firmware dialog showing the ESP32-S3 target, four image files, flash addresses, and selected port](docs/images/en/csi-desk-firmware-dialog.png)

   </details>

3. **Connect the board to Wi-Fi.** After flashing, enter the name and password of your 2.4 GHz Wi-Fi network in the setup dialog, then click **Connect to Wi-Fi**. If the board already runs the matching firmware, select its COM port and click **Wi-Fi setup…**.

   <details>
   <summary>Wi-Fi setup dialog</summary>

   Enter the network name (SSID) in the first field and the password in the second. Leave the password blank for an open network.

   ![Serial Wi-Fi setup dialog with network name, password, and connect button](docs/images/en/csi-desk-wifi-dialog.png)

   </details>

4. **Preview and record.** Make sure the PC can reach the board on the local network. Click **Live preview** to see incoming measurements. To save them, click **Browse**, choose a destination, and click **Record CSI**. Click **Finish recording** when you are done.

   <details>
   <summary>Recording in progress</summary>

   **Save location** shows the destination you selected. The status line below it shows the subfolder for the current recording. The red button at the upper left finishes and saves the session.

   ![Active CSI recording with the destination folder, current session path, and finish button](docs/images/en/csi-desk-recording.png)

   </details>

5. **Replay a recording.** Click **Open recording**, browse to the destination from step 4, open the `CSI-…` subfolder for the session you want, and select `session.csi.json`. Click **Play**, pause at any point, or drag the timeline to a particular moment. Replay works offline.

   **Try the included sample without hardware.** Extract the desktop ZIP. Click **Open recording**, open the `CSI-Replay-Sample` folder beside the EXE, select `session.csi.json`, and click **Play**. The [recording is also available separately](https://github.com/lixb123/csi-desk/releases/download/v1.0.3/CSI-Desk-Replay-Sample-v1.zip).

   <details>
   <summary>Recording playback</summary>

   Playback is paused at 2.234 seconds in a 4.944-second session. Click **Play** to the left of the timeline to resume.

   ![Real recording paused at 2.234 seconds with the play button, timeline, and duration visible](docs/images/en/csi-desk-replay.png)

   </details>

   <details>
   <summary>Recording files and sharing</summary>

   Each recording creates a `CSI-…` subfolder containing four files.

   | File | Contents and purpose |
   | --- | --- |
   | `session.csi.json` | The file to select for replay. It stores the format version, UTC start time, device, room and participant information, serial port, and device network address. |
   | `frames.espr` | Validated CSI frames in arrival order, including per-packet timestamps, headers, and raw I/Q samples for each subcarrier. |
   | `metrics.csv` | A table you can open in Excel. Each row contains elapsed milliseconds, seven diagnostics, 14 shared metrics, and 15 tab-specific metrics. Values are blank when there are insufficient data to calculate them. |
   | `timeline.bin` | Playback times, offsets into the raw frame file, metric snapshots, and plot state saved at the start and about every 30 seconds so the app can restore the view when you seek. |

   **To share a recording, copy or ZIP the entire `CSI-…` folder.** The recipient should extract all four files together, keep their original names, and open `session.csi.json` from the app.

   </details>

<details>
<summary>Before connecting</summary>

![Desktop app before connection with controls for port selection, flashing, Wi-Fi setup, and recording](docs/images/en/csi-desk-quick-start.png)

</details>

### Live measurements

Expand a view to see measurements captured from an ESP32-S3. The desktop app shows all metric values and plots the selected metric over the last 10, 30, or 60 seconds. You can adjust the Y-axis manually.

<details>
<summary>Shared measurement history</summary>

The cards show the current values of all 14 shared metrics. The green curve shows **Mean CSI magnitude** over the last 30 seconds. Select another card to change the curve.

![Fourteen shared measurements and a 30-second mean CSI magnitude trace](docs/images/en/csi-desk-live-shared-trends.png)

</details>

<details>
<summary>Subcarrier amplitudes</summary>

The cards show mean amplitude, peak amplitude, and spectral coefficient of variation. The green curve tracks peak amplitude over 10 seconds. Each colored trace below follows one of the 56 subcarriers.

![Subcarrier metrics, peak amplitude history, and 56 individual amplitude traces](docs/images/en/csi-desk-live-subcarriers.png)

</details>

<details>
<summary>CSI amplitude surface</summary>

The three metrics are surface range, temporal RMS change, and frequency roughness. The green curve tracks temporal RMS change over 10 seconds. The surface shows the amplitude across subcarriers for the latest 96 packets.

![Surface metrics, temporal RMS change, and the CSI amplitude surface](docs/images/en/csi-desk-live-surface.png)

</details>

<details>
<summary>Channel profile deviation</summary>

The cards show RMS deviation, peak absolute deviation, and the percentage of tones above threshold. The green curve tracks RMS deviation over 10 seconds. The lower plot magnifies deviations from the recent baseline fivefold for visibility. The numeric metrics use the original scale.

![Channel profile metrics, RMS deviation history, and the current profile against its baseline](docs/images/en/csi-desk-live-profile.png)

</details>

<details>
<summary>I/Q constellation</summary>

The cards show the I centroid, Q centroid, and RMS scatter radius. The green curve tracks scatter radius over 10 seconds. The constellation shows complex samples from the last second.

![I/Q centroids, scatter radius history, and the constellation](docs/images/en/csi-desk-live-iq.png)

</details>

<details>
<summary>Relative phase trails</summary>

The cards show circular concentration, circular dispersion, and mean phase step. The green curve tracks mean phase step over 10 seconds. The lower plot shows phase trails after removing common rotation and the linear phase ramp.

![Phase metrics, mean phase step history, and relative phase trails](docs/images/en/csi-desk-live-phase.png)

</details>

## Source layout

- The Windows client implements serial discovery, flashing, Wi-Fi setup, recording, replay, and the WebView2 interface. [Desktop source](desktop/)
- The native ESP-IDF project contains the application entry point, partition table, and board configuration. Signal processing and runtime components are in the shared firmware tree. [Native application](src/cpp/frontend/native/app/) · [Firmware source](src/cpp/)
- The desktop build embeds the plotting and protocol scripts. [JavaScript sources](docs/web/assets/js/)

## Build from source

On Windows x64, install ESP-IDF **5.5.5** with its ESP32-S3 toolchain, x64 MinGW-w64 g++, and the .NET Framework 4.x C# compiler. The first build downloads dependencies. Open PowerShell with the ESP-IDF environment activated and run these commands from the repository root.

```powershell
idf.py -C src/cpp/frontend/native/app -B "$PWD/build/firmware" -DIDF_TARGET=esp32s3 -DESPECTRE_GIT_VERSION=0.0.0-local-s3 build
.\desktop\build.ps1
```

The Windows app and firmware are written to `desktop/dist/ESPectre-CSI-Trends-Windows-x64/`. Distribute the entire output folder together. End users need the WebView2 Runtime to run the app. [Desktop user guide](desktop/README.en.md)

The bundled board profile uses Octal Flash, a 4 MB partition layout, and UART0 at 115200 baud. For other boards, check the chip, flash mode, and serial pins. To use another firmware build, select its folder containing `flasher_args.json` and the four images listed in it. Building produces the files. Writing them to the board requires confirmation in the flashing dialog.

## Credits and license

The firmware, signal processing, and parts of the visualization come from Francesco Pace’s ESPectre project. This repository packages the native firmware used by the desktop app and adds an interface for reading features from the shared detector. [Upstream ESPectre revision](https://github.com/francescopace/espectre/tree/8d2a89c52ffa910f41b43b1d18a7ff4d27c225c4)

CSI Desk is licensed under GPL-3.0-only. Third-party components retain their respective licenses. [License](LICENSE) · [Upstream licensing information](LICENSING.md) · [Third-party notices](THIRD_PARTY_NOTICES.md)
