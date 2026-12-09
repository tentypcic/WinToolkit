# WinToolkit 0.5.0 service audit

The review covered the WPF entry points, the command catalogue, process invocation, ZIP publication, adapter configuration, PnP inventory and history export. The Windows workflow builds, runs unit and integration tests and exercises the published application. A hosted runner cannot establish how a field laptop behaves when changing networks during an active PLC connection.

| Area | Finding | Next acceptance check |
|---|---|---|
| Navigation | Search and favorites shorten the path to IP, Explorer and Windows tools. The English README still shows the 0.2.2 Polish dashboard. | Refresh screenshots in both languages and test at 125%, 150% and 200% Windows scaling, including keyboard-only navigation. |
| Network | Profiles are local to an adapter. Read-back distinguishes configuration from a pending DHCP lease. A partial failure can require reapplying the saved previous configuration. | Test static-to-DHCP, DNS server order, cable removal and rollback on a spare physical Ethernet adapter. Add optional timed rollback with a local countdown. |
| USB | Comparing present instance IDs identifies physical connection changes and avoids guessing identity from the display name. | Try FTDI and CH340 adapters, two identical adapters and a composite USB hub. Add a changed-properties group for the same device acquiring a different COM port or driver. |
| Backup | An archive is published after all archived file contents pass SHA-256 read-back. The in-memory hashes cover the bytes read during this backup. Open files may change while a folder is being copied. | Add a restore wizard with destination preview and an explicit conflict policy. Include a persistent manifest if independent verification after transport is required. |
| Service history | Command, ZIP, profile and shutdown results share a local timeline. A command report labels the export-session computer separately. | Add customer/job labels, range and category filters, retention controls, and an export for a whole intervention. Keep OEM keys excluded. |
| Storage | Disk Management is a shortcut. Mount-point inventory alone cannot identify a failing physical disk. | Add a read-only disk → partition → volume view, including disks without drive letters, model and capacity. Report unavailable health telemetry explicitly for USB bridges. |

## Next console operations

| Operation | Suggested use | Validation before inclusion |
|---|---|---|
| Get-Disk and Get-Partition | Relate disk number, bus, partition and letter on a recovery workstation. | Test an offline disk, removable media and volumes without a letter. |
| Get-WinEvent with a bounded System filter | View recent storage, driver and unexpected shutdown events near the service incident. | Limit time range and row count. Preserve event IDs with localized Windows messages. |
| w32tm /query /status | Compare Windows time source and synchronization status with PLC and HMI timestamps. | Handle a stopped Windows Time service. |
| powercfg /requests | Explain which process or driver is keeping a workstation awake. | Check privilege requirements and empty results on supported Windows builds. |

Catalogue growth should follow repeatable service scenarios. Each new entry needs fixed arguments or validated typed inputs, a bilingual explanation, compatibility information, required privileges, expected duration and meaningful handling of an empty result.
