# WinToolkit

WinToolkit is a portable, offline Windows service toolkit. Use it on a field laptop to check the Ethernet configuration before connecting to a PLC, find a USB–RS485 adapter in Device Manager, or save a diagnostic report before changing settings.

**Version 0.3.0 · Windows 10 and 11 (x64) · English and Polish**  
**Author:** tentypcic · [GitHub repository](https://github.com/tentypcic/WinToolkit)

![WinToolkit 0.2.2 dashboard in Polish, showing the Windows build, CPU, RAM, free disk space and diagnostic actions in dark mode](docs/images/dashboard.webp)

## Quick start

1. Extract `WinToolkit-0.3.0-win-x64.zip` to a local drive or service USB stick.
2. Run `WinToolkit.exe` as a standard user. The portable build includes the .NET runtime.
3. For the English interface, click **English** in the upper-right corner. On the dashboard, choose **Inspect network** and locate the Ethernet adapter's IPv4 address and subnet mask.
4. Choose **Export report** to keep a record of the configuration before making changes.

Version 0.3.0 is unsigned. When opened from a download, Windows SmartScreen may show **Unknown publisher**.

## Windows maintenance

Open **Windows maintenance** for Disk Cleanup, Windows Update, power plans, power button behavior, Print Screen settings and desktop icons. Windows handles the final selections in its own dialogs. Online updates require access to the configured update source.

Schedule a shutdown in 1–10,080 minutes or cancel the pending system shutdown. Confirm the local time before scheduling. Windows may forcibly close running applications when the countdown expires.

Inspect direct members of the local Administrators group, local password requirements and last-change dates. Use Windows sign-in options to change your own password. Password requirements describe policy rather than proof that a password is set.

Reveal the firmware OEM product key or explicitly save it to a new plain-text file. Digital licenses may have no firmware key. Key values stay out of WinToolkit reports and history.

Back up a selected folder to a new ZIP outside the source tree. Links and junctions are skipped and counted. A cancelled or failed backup does not publish an incomplete ZIP. Restore individual files by extracting the archive.

## Common service tasks

| Task | Where to go |
|---|---|
| Change the laptop's IP address for a PLC connection | **Windows shortcuts → Network Connections**. Right-click the Ethernet adapter connected to the PLC, choose **Properties**, then open **Internet Protocol Version 4 (TCP/IPv4)**. |
| Inspect a drive connected through a USB adapter | **Windows shortcuts → Disk Management**. Identify the drive by capacity, then check its partitions and assigned drive letters. |
| Find the COM port of a USB–RS485 adapter | **Windows shortcuts → Device Manager → Ports (COM & LPT)**. Look for the adapter and its COM number. |
| Open the classic Control Panel | **Windows shortcuts → Control Panel**. |
| Reopen a previous diagnostic result | In **Operation history**, select an entry and choose **Open result**. |

## What's included

- **Dashboard.** View the Windows build, CPU, physical memory, free space on the system drive and current privilege level. Language and theme selections apply to the current session.
- **Command library.** Search 13 operations covering network routes, MAC addresses, processes, services, drivers and firewall profiles. Review the command and its arguments before running it. Flushing the DNS cache requires administrator privileges and confirmation. Cancelling stops the process. Any changes already applied may remain in effect.
- **Windows shortcuts.** Open 11 built-in tools. The **Startup and recovery** section also offers a confirmed restart to UEFI settings on compatible systems, or to Windows startup options. Save your work first. For Safe Mode, choose **Troubleshoot → Advanced options → Startup Settings → Restart**, then press **4**.
- **History and reports.** Completed command results are stored on the serviced computer under `%LOCALAPPDATA%\WinToolkit\History`. The app shows the latest 50 entries. Older files stay in the folder until removed manually. A JSON export includes the selected operation's result and the current computer details.

## Build and test

Install the .NET 10 SDK. From the solution directory on Windows, run:

```powershell
dotnet build WinToolkit.sln -c Release
dotnet test tests/Tests -c Release
dotnet run --project src/Desktop
```

To publish a self-contained executable in the `portable` directory:

```powershell
dotnet publish src/Desktop -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o portable
```

On Linux, run the portable tests with `dotnet test tests/Tests --filter "Platform!=Windows"`. Windows CI also runs `ipconfig`, launches the published executable and opens the shortcuts view. Production qualification includes hands-on checks on Windows 10, Windows 11 and a physical USB drive.

The [project specification (Polish)](docs/Projekt.md) describes the architecture, the planned 19 modules and the roadmap for expanding the command library to 300–500 entries.
