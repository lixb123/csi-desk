# CSI Desk for Windows

[简体中文](README.md) · **English**

Extract the entire desktop ZIP into a local folder and open **ESPectre-CSI.exe**. Select **English** at the top of the window. Keep the `firmware` folder next to the EXE. Use Windows 10 or 11 x64 with the Microsoft Edge WebView2 Runtime. .NET Framework 4.8 is recommended. The app includes the flashing tool. If the interface cannot start because the WebView2 Runtime is missing, install the [Microsoft WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/#download).

## Try replay without an ESP32

1. Download the [sample recording ZIP](https://github.com/lixb123/csi-desk/releases/latest/download/CSI-Desk-Replay-Sample-v1.zip) and extract it. Keep its four files together in the `CSI-Replay-Sample` folder.
2. In the desktop app, click **Open recording** and select `CSI-Replay-Sample/session.csi.json`.
3. Click **Play**. Drag the timeline to seek, or click **Pause** to inspect a reading. Switch tabs to explore the same moment in different views. Click **Exit replay** to return to the capture interface.

   ![Real recording paused at 2.234 seconds with the play button, timeline, and duration visible](../docs/images/en/csi-desk-replay.png)


The sample contains 4.944 seconds of real ESP32-S3 CSI. Once extracted, it plays offline.

## Set up the board and capture live CSI

1. Connect the ESP32-S3 with a USB **data** cable. Under **Device port**, select the COM port for your board. Click **Refresh** if you just connected it. If Windows does not list the port, check the cable and the driver for the board’s USB-to-serial adapter.

   ![Desktop app before connection with controls for port selection, flashing, Wi-Fi setup, and recording](../docs/images/en/csi-desk-quick-start.png)

2. **Flash the matching firmware.** The bundled images target an ESP32-S3 with Octal Flash, UART0, and a 4 MB partition layout. Click **Flash firmware…** and check the target chip, COM port, and four image addresses. Click **Flash to** followed by the port number, then confirm. Flashing overwrites the listed regions. Keep USB connected throughout. If the board already has compatible firmware, go to step 3. For a custom build, use **Choose firmware folder…** and select the folder containing `flasher_args.json` and all images it lists.

   ![Firmware dialog showing the ESP32-S3 target, four image files, flash addresses, and selected port](../docs/images/en/csi-desk-firmware-dialog.png)

3. **Connect to Wi-Fi.** The Wi-Fi setup dialog opens after flashing. You can also open **Wi-Fi setup…** with the board’s port selected. Enter the 2.4 GHz network name and password, then click **Connect to Wi-Fi**. Leave the password blank for an open network. The app sends the credentials over USB. The PC must be able to reach the board on the local network to receive CSI.

   ![Serial Wi-Fi setup dialog with network name, password, and connect button](../docs/images/en/csi-desk-wifi-dialog.png)

4. **Preview.** Click **Live preview**. The app uses the selected port to discover the board’s address and receives CSI over Wi-Fi. If you already know the board’s LAN IPv4 address, you can select **Manual IP** instead. The default network port is 62587.
5. **Record.** Optionally fill in **Device**, **Room**, and **Participant**. Click **Browse** beside **Save location**, choose a destination, and click **Record CSI**. The status line shows the session folder being written. You can start a recording during live preview.

   ![Active CSI recording with the destination folder, current session path, and finish button](../docs/images/en/csi-desk-recording.png)

6. **Save.** Click **Finish recording** and wait for the saved status before copying the files. Live preview continues until you click **Stop stream**.

## Open or share your own recording

Click **Open recording**, browse to the destination from step 5, open the `CSI-…` folder for the session you want, and select `session.csi.json`. Use the same playback controls as for the sample.

| File | What it contains |
| --- | --- |
| `session.csi.json` | The replay entry point. It records the format version, UTC start time, device, room and participant fields, serial port, and board address. |
| `frames.espr` | Validated CSI frames in arrival order, including timestamps, headers, and raw subcarrier I/Q samples. |
| `metrics.csv` | A spreadsheet-readable table with elapsed milliseconds, seven stream diagnostics, 14 shared metrics, and 15 tab-specific metrics. Values are blank when there are insufficient data. |
| `timeline.bin` | Playback times, raw frame offsets, metric snapshots, and plot checkpoints used to restore the display when seeking. |

**Copy or ZIP the entire session folder** when sharing a recording. The recipient can extract it, keep the four files together under their original names, and open `session.csi.json` in CSI Desk.

## Read the plots

**Shared measurement history** shows 14 current values. Each of the five tabs shows three more metrics alongside its main plot. Click a metric card or use the list to choose the curve. Select **10 s**, **30 s**, or **60 s** to change the visible time window. Use **+**, **−**, or **Y range…** to adjust that metric’s fixed scale. These controls work during capture and replay. Recording stores metrics for all five tabs regardless of which one you are viewing.

| Tab | Main plot |
| --- | --- |
| Subcarrier amplitudes | One amplitude trace per active subcarrier. |
| CSI amplitude surface | Amplitudes across frequency for the latest 96 packets. |
| Channel profile deviation | The current channel profile compared with its recent baseline. The display magnifies deviations fivefold. Numeric metrics retain their original scale. |
| I/Q constellation | Complex samples from the latest second. |
| Relative phase trails | Phase trajectories after common rotation and the linear phase ramp have been removed. |

The seven diagnostics include packet rate, fresh packets, drops, backpressure, capture interval, RSSI, and SNR. RSSI, noise floor, and estimated SNR in the shared history use one-second averages. The app computes eight additional channel-change features from 20 MHz, 64-subcarrier V8 records. A dash indicates that the required measurement window is not ready.

### Live screenshots

Select a view to see its measured values and time series.

<details>
<summary>Shared measurement history</summary>

The cards show the current values of all 14 shared metrics. The green curve shows **Mean CSI magnitude** over the last 30 seconds. Select another card to change the curve.

![Fourteen shared measurements and a 30-second mean CSI magnitude trace](../docs/images/en/csi-desk-live-shared-trends.png)

</details>

<details>
<summary>Subcarrier amplitudes</summary>

The cards show mean amplitude, peak amplitude, and spectral coefficient of variation. The green curve tracks peak amplitude over 10 seconds. Each colored trace below follows one of the 56 subcarriers.

![Subcarrier metrics, peak amplitude history, and 56 individual amplitude traces](../docs/images/en/csi-desk-live-subcarriers.png)

</details>

<details>
<summary>CSI amplitude surface</summary>

The three metrics are surface range, temporal RMS change, and frequency roughness. The green curve tracks temporal RMS change over 10 seconds. The surface shows the amplitude across subcarriers for the latest 96 packets.

![Surface metrics, temporal RMS change, and the CSI amplitude surface](../docs/images/en/csi-desk-live-surface.png)

</details>

<details>
<summary>Channel profile deviation</summary>

The cards show RMS deviation, peak absolute deviation, and the percentage of tones above threshold. The green curve tracks RMS deviation over 10 seconds. The lower plot magnifies deviations from the recent baseline fivefold for visibility. The numeric metrics use the original scale.

![Channel profile metrics, RMS deviation history, and the current profile against its baseline](../docs/images/en/csi-desk-live-profile.png)

</details>

<details>
<summary>I/Q constellation</summary>

The cards show the I centroid, Q centroid, and RMS scatter radius. The green curve tracks scatter radius over 10 seconds. The constellation shows complex samples from the last second.

![I/Q centroids, scatter radius history, and the constellation](../docs/images/en/csi-desk-live-iq.png)

</details>

<details>
<summary>Relative phase trails</summary>

The cards show circular concentration, circular dispersion, and mean phase step. The green curve tracks mean phase step over 10 seconds. The lower plot shows phase trails after removing common rotation and the linear phase ramp.

![Phase metrics, mean phase step history, and relative phase trails](../docs/images/en/csi-desk-live-phase.png)

</details>
