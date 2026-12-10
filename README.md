# CG-PU Temperature Widget (PowerToys Command Palette + Dock Extension)

**Author:** Gemini

A native C#/.NET extension for **Windows PowerToys Command Palette** and **PowerToys Dock** that displays live CPU and GPU temperatures using **PawnIO** via `LibreHardwareMonitorLib`.

## Features

- **Side-by-Side Dock Readouts:** Displays `CPU XX°C` and `GPU XX°C` as clean Title buttons in the PowerToys Dock (`2s` polling).
- **Command Palette Overview:** Click either Dock button (or open **CG-PU Temperature Widget** in Command Palette) to view full CPU/GPU hardware names, force a refresh, or toggle **°C / °F**.
- **Automatic PawnIO CPU Helper:** Registers a Windows Task Scheduler job (`CG-PU Temperature Sensor Helper`) that starts automatically at logon with elevated privileges (no UAC prompt) so CPU MSR temperatures stay live even though MSIX COM extensions run non-elevated.

## Prerequisites

- **Windows 11** with **PowerToys** (Command Palette + Dock enabled)
- **PawnIO** installed (`winget install namazso.PawnIO`)
- **.NET 9.0 SDK** (or newer .NET SDK with .NET 9 targeting pack)
- **Windows 11 SDK** (`winget install Microsoft.WindowsSDK.10.0.26100` if not already installed via Visual Studio)
- **Windows Developer Mode** enabled (*Settings → System → For developers*) for local registration

## Build & Install

1. Open PowerShell in the extracted folder and run:
   ```powershell
   .\install.ps1
   ```
   This auto-detects your installed Windows SDK, builds and publishes the extension, removes any previous registration, registers the package, and reloads Command Palette.
2. Run the one-time CPU sensor helper installer (prompts once for Administrator):
   ```powershell
   .\install-cpu-helper.ps1
   ```
   This registers **CG-PU Temperature Sensor Helper** to run automatically at every Windows sign-in (`AtLogOn`) and starts it immediately. You only need to re-run this script if you move the folder or re-run `install.ps1`.

## Pinning to the PowerToys Dock

1. Open **PowerToys Settings → Command Palette** and enable **Command Palette** and **Dock**.
2. Add **CG-PU Temperature Widget** to your Dock.
3. Both `CPU XX°C` and `GPU XX°C` appear side-by-side in the Dock. Click either button to view full hardware names, refresh, or switch between **°C** and **°F**.

## Updating or Uninstalling

- **Updating:** Extract the new files and run `.\install.ps1` followed by `.\install-cpu-helper.ps1`. `install.ps1` automatically removes the previous package registration before installing.
- **Complete Uninstall:**
  ```powershell
  Stop-Process -Name "CGPUTemperatureWidget" -Force -ErrorAction SilentlyContinue
  Get-AppxPackage -Name "Gemini.CGPUTemperatureWidget" | Remove-AppxPackage
  Unregister-ScheduledTask -TaskName "CG-PU Temperature Sensor Helper" -Confirm:$false -ErrorAction SilentlyContinue
  ```

## Troubleshooting

- **Extension log:** `%TEMP%\cgpu_cmdpal_ext.log`
- **CPU helper bridge output:** `C:\ProgramData\CGPUTemperatureWidget	emps.json`
- **Check helper task status:**
  ```powershell
  Get-ScheduledTask -TaskName "CG-PU Temperature Sensor Helper" | Select-Object State
  ```
