# Flow & Pressure Monitor (AquaTest)

A Windows desktop application that monitors the **flow rate and pressure of a water line** connected to a
**Siemens S7-1200 PLC** in real time. It talks to the PLC directly over the native S7 protocol, shows live gauges and
charts, starts and stops measurements, sends setpoints, and prints the charts.

> 🇹🇷 Siemens S7-1200 PLC'ye bağlı bir su hattının **debisini ve basıncını** canlı izleyen Windows masaüstü
> uygulaması. PLC ile doğrudan S7 protokolüyle haberleşir; canlı göstergeler ve grafikler sunar, ölçümü başlatıp
> durdurur, setpoint gönderir ve grafikleri yazıcıya bastırır.

![C#](https://img.shields.io/badge/C%23-.NET%20Framework%204.8-512BD4) ![WinForms](https://img.shields.io/badge/host-WinForms-0078D6) ![WebView2](https://img.shields.io/badge/UI-WebView2-0A7CFF) ![Siemens S7](https://img.shields.io/badge/PLC-Siemens%20S7--1200-009999)

<img width="1899" height="918" alt="Flow & Pressure Monitor interface" src="https://github.com/user-attachments/assets/1634e86b-77f9-4a23-aaa0-957352359c8e" />

## Features

- Connects to an S7-1200 and polls flow, pressure and total volume from the PLC's memory area
- LED-style 7-segment displays and live charts for three channels: flow (L/s), pressure (bar) and
  flushing / filling time
- Start / stop measurement and reset, written to the PLC as a command flag
- Sends Min / Max / Bar setpoints from the interface
- Choose which channels (chart 1/2/3) are visible
- **Auto connect**: retries in the background every 3 seconds when the connection drops
- Prints the charts to a selected printer
- PLC IP address can be changed in **Settings** and is saved next to the app (`plc-ip.txt`)

## PLC connection

| | |
|---|---|
| Device | Siemens **S7-1200** |
| Protocol | Native S7 over ISO-on-TCP (RFC 1006), **TCP port 102** |
| Default | IP `192.168.0.1`, rack `0`, slot `1` |

No external PLC package is used: the S7 driver is part of the project (`AquaTest.Profinet`). It opens a raw socket
to port 102 and builds the S7 telegrams itself; `AquaTest.Types` converts between S7 data types and .NET values.

Values are read from the PLC's marker (M) area:

| Address | Meaning |
|---|---|
| `MW100` | Flow rate (L/s) |
| `MW200` | Pressure (÷10 → bar) |
| `MW300` | Total volume (m³) |
| `MW400` | Status / command flag (0 idle, 1 measuring, 2 reset) |
| `MD1004` / `MD1018` | Flushing / filling time (ms) |
| `MW420` / `MW422` | Flow max / pressure max |
| `MW414` / `MW416` / `MW424` | Setpoints (written from the interface) |

## Architecture

The first version was WinForms with chart controls. The look I wanted (chrome and glass panels, neon LEDs,
oscilloscope-style charts) was slow to build control by control, so the interface was rewritten in HTML/CSS and
hosted inside the app in a full-window **WebView2** control.

```
S7-1200 ──TCP 102──► C# (WinForms host)                     WebView2 page (aquatest.html)
                     ├─ S7 driver: read / write M area  ──►  JSON  ──► LEDs, charts, status
                     ├─ timers, auto connect, printing  ◄──  postMessage ◄── Connect, Start, Send
                     └─ settings (plc-ip.txt)
```

- **C#** owns all communication and logic: it reads the PLC, pushes values with `PostWebMessageAsJson`, and handles
  commands coming back from the page.
- **The web page** only renders data and sends button actions; it has no network access of its own.
- The page, logo and fonts (Michroma, Rajdhani) are embedded resources. At startup the app inlines the logo and fonts
  into the page as data URIs, so it runs offline with no CDN.

## Build and run

Requirements:
- .NET SDK (the project targets `net48`, .NET Framework 4.8)
- [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) (already installed with Edge on
  current Windows versions)

```bash
git clone https://github.com/alperinc/flow-pressure-monitor.git
cd flow-pressure-monitor
dotnet build -c Release
```

Output: `bin/Release/net48/AquaTest.exe`. The app opens full screen; **Connect** tries the IP from Settings
(without a PLC on the network it reports that the device was not found, which is expected).

## Project structure

```
AquaTest/             Main window (Form1), web interface (aquatest.html) and its assets (logo, fonts)
AquaTest.Profinet/    S7-1200 communication driver (PLC, CPU_Type, VarType ...)
AquaTest.Types/       S7 data type conversions (Word, DWord, Int, Real ...)
AquaTest.Entity/      Simple data model
AquaTest.Properties/  Settings and resources
Favicon/              Application icon
```

## Tech stack

C# · .NET Framework 4.8 · WinForms (host) · WebView2 · HTML/CSS/JavaScript interface ·
System.Windows.Forms.DataVisualization (printing) · Siemens S7 protocol over TCP
