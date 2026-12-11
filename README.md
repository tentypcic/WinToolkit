# WinToolkit

A portable Windows service toolkit for troubleshooting PCs, configuring network adapters and collecting diagnostic reports. Built for technicians and automation engineers working with Windows workstations, PLC connections and USB–serial adapters.

**Version 0.8.0 · Windows 10 and 11 x64 · Polish and English · Light and dark themes**  
**Created by tentypcic**

[Download the latest release](https://github.com/tentypcic/WinToolkit/releases/latest) · [Report an issue](https://github.com/tentypcic/WinToolkit/issues) · [Project specification](docs/Projekt.md)

WinToolkit runs from a local folder or service USB drive and includes the .NET runtime. Diagnostics, reports, network profiles and backups work offline. Checking for application updates requires internet access. System changes require the applicable privileges and confirmation.

![WinToolkit 0.7.1 dashboard in English with the dark theme](docs/images/dashboard.webp)

*WinToolkit 0.7.1 dashboard, English interface, dark theme.*

## Quick start

1. Download the **win-x64 ZIP** from [Releases](https://github.com/tentypcic/WinToolkit/releases/latest), then extract it to a local drive or service USB stick.
2. Run `WinToolkit.exe` as a standard user. The portable build includes the .NET runtime.
3. For the English interface, click **English** in the upper-right corner. On the dashboard, choose **IP configuration** and locate the Ethernet adapter's IPv4 address and subnet mask.
4. Choose **Export report** to keep a record of the configuration before making changes.

Version 0.8.0 is unsigned. When opened from a download, Windows SmartScreen may show **Unknown publisher**.

## Feature guide

| Tab | Use it to |
|---|---|
| [Dashboard](#dashboard) | Identify the computer, inspect the network or system, and export the result. |
| [Command library](#command-library) | Search and run 19 built-in operations with an argument preview. |
| [Windows shortcuts](#windows-shortcuts) | Open 11 Windows tools and access two restart options. |
| [Windows maintenance](#windows-maintenance) | Clean up storage, configure Windows, manage a shutdown timer, inspect accounts and make backups. |
| [Network profiles](#network-profiles) | Save and switch named IPv4 configurations per adapter. |
| [USB and COM ports](#usb-and-com-ports) | Capture connected devices and compare after connecting a service adapter. |
| [Battery and sensors](#battery-and-sensors) | Read laptop battery condition and available voltage, temperature, power and fan telemetry; export a hardware report. |
| [App updates](#app-updates) | Check stable GitHub Releases, download a verified ZIP and replace the portable EXE after confirmation. |
| [Activation and licensing](#activation-and-licensing) | Inspect local Windows and classic Office activation status and save HTML or JSON. |
| [Computer report](#computer-report) | Collect hardware, device drivers and installed programs, then save an offline HTML or JSON report. |
| [Performance](#performance) | View live CPU and RAM usage and run short CPU and memory throughput checks. |
| [Operation history](#operation-history) | Review command output, profile applications, verified backups and shutdown timer operations. |

The header shows the application version, author and GitHub link. **Switch theme** toggles the light and dark themes. The language button switches between Polish and English for the current session. Output from Windows tools uses the operating system's language.

### Find actions and favorites

Press **Ctrl+K** or choose **Find actions**. Search across commands, Windows shortcuts, maintenance actions and tabs. Try **IP**, **RS485** or **extensions**. Use **Down** and **Enter** to select a result, or **Esc** to close. Select a result and choose **Toggle favorite** to add it to or remove it from the dashboard. Favorites persist for the current Windows user. Actions keep their normal confirmation and privilege checks.

### Dashboard

Four cards show the Windows build and architecture, processor model, physical RAM and free space on the system drive. The privilege indicator tells you whether WinToolkit is running as a standard user or administrator.

| Action | Result |
|---|---|
| IP configuration | Runs IP configuration for all adapters. Use the Ethernet adapter's IPv4 address and subnet mask when troubleshooting a PLC connection. |
| System information | Collects a system inventory and displays the output and exit code. |
| Export report | Saves a JSON file with the selected result and separately labelled computer details from the export session. Available after running a command or reopening a result from history. |
| Cancel | Stops the running command. Any change already applied can remain in effect. |

### Command library

Search by title or command text, select an entry and review its purpose, executable, arguments, impact and required privileges. Choose **Run operation** to open the result on the dashboard. Commands have a two-minute timeout.

| Operation | Windows tool | What you get |
|---|---|---|
| IP configuration | `ipconfig /all` | Adapter addresses, subnet masks, gateways, DNS servers and DHCP details. |
| Routing table | `route print` | Routes Windows can use to reach a destination. |
| ARP cache | `arp -a` | Cached IP-to-MAC mappings on local networks. |
| MAC addresses | `getmac /v` | Network interfaces and their physical addresses. |
| System information | `systeminfo` | Inventory of the running Windows installation and computer. |
| Process list | `tasklist` | Process names, IDs and memory use. |
| Active services | `sc.exe query` | Active Windows services and their states. |
| Driver list | `driverquery` | Registered drivers. |
| Local administrators | `Get-LocalGroupMember` | Direct members of the local Administrators group, resolved using its built-in SID. |
| Local account password status | `Get-LocalUser` | Account name, enabled state, password requirement and last password change. The report contains account metadata only. |
| User groups | `whoami /groups` | Groups present in the current user's access token. |
| Firewall profiles | `netsh advfirewall show allprofiles` | Windows Firewall settings for each profile. |
| Active power plan | `powercfg /getactivescheme` | Name and ID of the current plan. |
| Available sleep states | `powercfg /a` | Sleep modes supported by the machine. |
| Last wake source | `powercfg /lastwake` | Most recently reported wake source. |
| OEM driver packages | `pnputil /enum-drivers` | Third-party packages in the driver store. |
| Volumes and mount points | `mountvol` | Volume IDs and mount paths. |
| Time zone | `tzutil /g` | Local time zone ID for correlating logs. |
| Flush DNS cache | `ipconfig /flushdns` | Clears cached DNS records. This operation requires administrator privileges and explicit confirmation. |

### Windows shortcuts

Each shortcut opens the corresponding Windows tool. Use that tool's own controls to inspect or change settings.

| Shortcut | What you can do in Windows |
|---|---|
| Disk Management | Inspect physical disks, partitions, volumes and assigned drive letters. |
| Device Manager | Inspect hardware, driver status and COM port numbers. |
| Computer Management | Open the management console for the local computer. |
| Services | Inspect service status and startup configuration. |
| Event Viewer | Read system and application event logs. |
| Task Scheduler | Inspect and configure scheduled tasks. |
| Control Panel | Open the classic Windows configuration interface. |
| Network Connections | Open adapter properties to configure an Ethernet IPv4 address, subnet mask, gateway or DNS. |
| Programs and Features | Review installed desktop programs and their uninstall options. |
| Task Manager | Inspect running processes and system performance. |
| System Information | Browse detailed hardware, firmware and Windows configuration in the native viewer. |

**Startup and recovery** offers two actions. Save open documents before confirming either restart.

- **Restart to UEFI settings** requests a restart into firmware setup on a compatible UEFI system.
- **Startup options and Safe Mode** restarts into Windows recovery. Choose **Troubleshoot → Advanced options → Startup Settings → Restart**, then **4** for Safe Mode or **5** for Safe Mode with Networking. Encrypted devices may require the BitLocker recovery key.

### Windows maintenance

| Control | What happens when you use it |
|---|---|
| Folder Options – View | Opens the native File Explorer View tab. Show hidden files, folders and drives, or clear **Hide extensions for known file types** to see names such as `recipe.csv.txt`. Confirm with **Apply**. |
| Disk Cleanup | Opens the Windows cleanup utility. Choose the files to remove and confirm in Windows. |
| Windows Update | Opens the update page to check for, download or install updates. Downloading requires access to the configured update source. |
| Power options | Opens the classic power-plan settings. |
| Power button action | Opens the power controls for choosing what pressing the hardware button does. Available actions depend on the device. |
| Print Screen key | Opens keyboard accessibility settings, where supported Windows builds expose the screen-capture preference. |
| Desktop icons | Opens the settings for standard desktop icons such as This PC and Recycle Bin. |
| Schedule shutdown | Enter a delay of 1–10,080 minutes. Review the local shutdown time and confirm. When the countdown expires, Windows can force applications to close, so save your work. |
| Cancel shutdown | After confirmation, asks Windows to abort the computer's pending shutdown or restart. |
| Local administrators | Runs the membership report and opens the result on the dashboard. |
| Password status | Runs the local account report. A password requirement describes account policy. |
| Password and sign-in options | Opens Windows settings for your own sign-in methods. To remove a local account password where policy permits, use **Password → Change**, enter the current password and leave the new password blank. |
| Show Windows OEM key | After confirmation, reads the firmware key and displays it in a separate dialog. A digitally activated installation can have no firmware key. |
| Back up OEM key | After confirmation, saves the full key to a new plain-text file at the chosen location. Keep this file private. Key values are excluded from WinToolkit history and JSON reports. |
| Back up folder to ZIP | Choose a source folder, a new archive outside that folder, then confirm. WinToolkit reads back every archived file and compares SHA-256 with the bytes read from the source before publishing the ZIP. History records the destination, file count, skipped links and verification outcome. The ZIP includes files, subfolders and empty folders. Links and junctions are skipped and counted. To restore, extract the ZIP to the desired location. |
| Cancel | Stops an active folder backup. WinToolkit publishes the final archive only after the backup completes. |

### Network profiles

Select your Ethernet or Wi-Fi adapter. The editor starts with its addressing mode. Save the current configuration under a name such as **Office**, or enter a static IPv4 address, subnet mask and optional gateway for a PLC workstation. Select DHCP to save an automatic profile. Profiles persist per Windows user and adapter ID under `%LOCALAPPDATA%\WinToolkit\Networks`.

Select a saved profile and choose **Apply profile**. Applying requires an elevated WinToolkit session and confirmation of the adapter and the before/after addressing. The previous configuration is saved before the change and can be selected to switch back. Changes may disconnect active sessions. Enable **Configure IPv4 DNS** to store an ordered, comma-separated IPv4 DNS list. A blank list selects automatic DNS. Clear the checkbox to preserve DNS, which is also the behavior of older profiles. The app reads back the configuration and displays observed addresses, gateway and DNS. A DHCP lease may still be pending. IPv6 remains managed by Windows. Switching is limited to simple IPv4 configurations with at most one address and gateway. Use **Refresh adapters** to check the assigned address, particularly after enabling DHCP.

### USB and COM ports

Choose **Capture devices**, plug in or unplug the adapter, then **Compare**. The baseline stays in memory for the session until you capture again. WinToolkit compares present USB devices and devices in the Ports class by PnP instance ID and shows additions and removals. Each row includes the Windows name, instance ID, and available COM number, manufacturer and driver version. A composite device can produce several rows.

### Battery and sensors

Select **Read hardware parameters** to collect an on-demand snapshot. The top row shows external power, battery presence and charge level as reported by Windows. Each reported battery shows design and full-charge capacity, capacity health, estimated wear, reported cycles, battery voltage and design voltage separately, charging/discharging state and available charge/discharge power.

Health is full-charge capacity divided by design capacity. Wear is derived only when this ratio is within 0–100%. A ratio above 100% remains visible and can reflect calibration or firmware data. Relative or unknown capacity units remain labelled as driver units and are not converted to mWh or watts. A reported cycle count of zero can mean the counter is unsupported. Battery records are matched by their instance ID; unavailable information stays blank.

The sensor list includes available voltage (V), current (A), temperature (°C), power (W), fan speed (RPM), clocks (MHz) and load (%), with the device name and provider. Supported LibreHardwareMonitor or OpenHardwareMonitor versions must be running with WMI export available. **Get LibreHardwareMonitor** opens the official release page. On supported NVIDIA systems, WinToolkit also queries the driver's installed nvidia-smi tool for temperature, utilization, power and graphics clock. Windows ACPI thermal zones retain their zone names. These are provider readings, and some values may be absent, unsupported or differently labelled by firmware. Assessing power-supply health and voltage quality requires measuring equipment.

**Provider availability** lists each queried source, record count and any errors. A desktop with no battery has a separate no-battery message. Missing providers do not cause the entire snapshot to fail. Readings are timestamped, collection can be cancelled and the total collection timeout is 45 seconds. **Save hardware report** exports the captured snapshot as HTML or JSON. **Windows battery history** saves Windows' own powercfg battery report as a separate HTML file when available, including the history maintained by Windows.

### App updates

Choose **Check for updates** to contact GitHub for the latest stable WinToolkit release. Checking runs when requested. Public releases can be checked and downloaded with the token field empty. If repository access is restricted, use a GitHub fine-grained personal access token with access to **tentypcic/WinToolkit** and **Contents: Read-only** permission. The token stays in the current process for the session. **GitHub releases** opens the releases page in your browser.

**Download ZIP** saves the selected release at your chosen location. The application limits the download size and verifies its size and SHA-256 against GitHub release metadata before publishing the local ZIP. Downloads can be cancelled. A failed or cancelled transfer leaves an existing destination file intact.

When a newer version is downloaded, **Install and restart** asks for confirmation, verifies the ZIP again, checks the contained EXE version and stages it beside the application. A helper waits for WinToolkit to exit, preserves the old EXE in a uniquely named **.previous-…exe** file, places the new EXE at the original path and starts it. An immediate launch failure triggers restoration of the previous EXE. The application folder needs write access. You can also extract the downloaded ZIP into a new folder. The previous EXE backup remains available for manual recovery, and staging folders retain helper files and a result record.

Updates use GitHub Releases, which persist beyond temporary Actions artifacts. The Windows workflow publishes a versioned ZIP and a SHA-256 sidecar after verification and the replacement integration check pass on main. Increase **Version** in **Directory.Build.props** for a new release. Existing releases are preserved. The first update-capable version is **0.7.2**; older executables receive this version through a one-time manual download.

### Activation and licensing

Choose **Inspect activation** to query the local Software Licensing (SPP) and Office Software Protection (OSPP) providers. Installed-key records for Windows and classic Office show the product, key channel, localized status, remaining service-reported minutes, evaluation end when available, configured KMS host, last discovered KMS host and renewal interval. A GVLK key can also be used with Active Directory activation. The volume activation expiry shown for a licensed GVLK client is an estimate based on remaining minutes at collection time, covering both KMS and domain-based volume activation. An absent expiry is displayed as unavailable. Status is the local service's report.

Provider failures and empty results remain visible. Missing OSPP support is common on systems with no legacy Office provider. An empty provider result alone does not establish whether Office is installed or activated. Microsoft 365 Apps uses a different mechanism: check the Account page in an Office app or Microsoft's installed **vnextdiag.ps1 -action list** tool. This tab covers SPP/OSPP records.

**Save activation report** exports the collected snapshot to offline HTML or JSON, including source errors. Reports contain computer and current user names, license identifiers and possibly corporate KMS host names. Product keys are excluded. The diagnostics read local data and preserve the licensing configuration. Find the tab with **Ctrl+K** and a term such as **KMS**, **OEM**, **Office** or **activation**.

### Computer report

Select **Hardware and Windows**, **Device drivers** and/or **Installed programs**, then choose **Collect computer data**. Collection runs in the background and can be cancelled. The preview lists the collected sections, row counts and any source errors. **Save computer report** exports the completed snapshot as a standalone HTML file or structured JSON. You can open HTML offline in a browser and print it to PDF.

Hardware includes the computer manufacturer and model, Windows build and last boot, motherboard, BIOS, processor, RAM modules, graphics adapters, physical disks and network adapters. Driver rows include the device name and ID, provider, version, date, INF name and signing status reported by Windows. Desktop software comes from the machine and current user's 32-bit and 64-bit Uninstall registry views. App packages cover the current account. Portable software may be absent. Registry views remain labelled, so a shared entry may appear in both views.

A source failure is shown beside that section and retained in both export formats. The report includes computer and user names and, for network hardware, MAC addresses. Choose the scope before collecting. Exports contain the snapshot timestamps and WinToolkit version. Collection uses CIM, the Uninstall registry and app package enumeration. The existing dashboard **Export report** continues to export a selected operation result.

### Performance

CPU and physical RAM usage refresh every two seconds while this tab is open. The tab also shows Windows uptime and WinToolkit working-set memory. The first CPU sample is unavailable while the baseline is established. CPU usage is unavailable on machines exposing more than 64 logical processors.

**CPU test** hashes 1 MiB buffers with SHA-256 for about five seconds using up to four workers. **Memory test** repeatedly copies a 32 MiB buffer for about five seconds and verifies the last copy. These actions increase system load. **Cancel** stops an active test without publishing a score. A successful result records the workload, duration, worker count and MiB/s. The last 20 successful tests stay in memory for the session, and each completed test is recorded in operation history. **Save test results** writes JSON with those results, the latest live sample, computer name and application version.

Use the same workload to compare results under similar background load. Buffer copying is influenced by CPU caches and the runtime. These brief checks cover throughput, while sustained stability, disk health and temperatures require diagnostic tools.

### Operation history

Open the tab to load up to 50 recent saved results, including profile applications, shutdown timer changes and folder backups. Each entry shows its time, operation ID and exit code. Select an entry and choose **Open result** to review its original output on the dashboard. You can export that result without rerunning the command.

History files stay on the serviced computer under `%LOCALAPPDATA%\WinToolkit\History`. Older files remain on disk until removed manually. The history covers completed command-library operations, including their dashboard and maintenance shortcuts. Opening a native settings panel does not add an operation-history entry.


## Common service tasks

| Task | Where to go |
|---|---|
| Change the laptop's IP address for a PLC connection | **Windows shortcuts → Network Connections**. Right-click the Ethernet adapter connected to the PLC, choose **Properties**, then open **Internet Protocol Version 4 (TCP/IPv4)**. |
| Inspect a drive connected through a USB adapter | **Windows shortcuts → Disk Management**. Identify the drive by capacity, then check its partitions and assigned drive letters. |
| Find the COM port of a USB–RS485 adapter | **USB and COM ports → Capture devices** before plugging in, then **Compare**. |
| Open the classic Control Panel | **Windows shortcuts → Control Panel**. |
| Reopen a previous diagnostic result | In **Operation history**, select an entry and choose **Open result**. |

## Architecture

| Project | Responsibility |
|---|---|
| `src/Domain` | Operation results, network profiles, computer reports, activation records and update metadata. |
| `src/Application` | Built-in operation and shortcut catalogues, execution contracts and permission checks. |
| `src/Infrastructure` | Windows process execution, CIM and registry inventory, backups, history, networking and GitHub update downloads. |
| `src/Desktop` | WPF views, MVVM bindings, navigation, themes and Polish/English interface text. |
| `tests` | Unit tests, Windows integration tests, UI checks and portable-update verification. |

## Development roadmap

The current release contains 19 built-in command operations alongside the graphical service tools above. Planned development includes a larger command catalogue with compatibility and risk metadata, guided file restoration, disk and partition inventory, and service-session reports.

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

The [service audit](docs/Service-audit.md) lists findings, hardware acceptance checks and proposed console commands.

The [project specification (Polish)](docs/Projekt.md) describes the architecture, the planned 19 modules and the roadmap for expanding the command library to 300–500 entries.
