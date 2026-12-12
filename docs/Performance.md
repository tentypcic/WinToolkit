# Performance methodology — WinToolkit 0.10.0

The Performance page separates current utilization, benchmark throughput and hardware health. A full CPU utilization graph is not a computer score. No whole-PC score, health diagnosis or advertised link-speed guarantee is inferred from these measurements. GPU benchmarking remains outside this release.

## Monitor

Samples are collected only while the Performance page is open, once every two seconds, with a rolling maximum of 120 samples. CPU and memory come from Windows APIs. PhysicalDisk PDH counters provide combined physical disk read/write MiB/s. The selected network interface contributes its receive/send byte-counter deltas in decimal Mbit/s. Changing interfaces or leaving the Performance page clears the monitoring window. Unknown counters produce gaps, not zeros. The graph range is fixed to 0–100% for CPU/RAM and automatic for transfer rates. Selected monitoring interfaces do not change Windows network routes for a benchmark.

## CPU and copying memory

CPU uses SHA-256 on 1 MiB buffers with one worker or up to 16 workers, limited by available logical processors. Dedicated workers warm up before a synchronized five-second measurement. Hardware SHA acceleration, power settings, temperature and background programs affect results. It measures SHA throughput in MiB/s, not all forms of CPU work.

The memory workload copies a 32 MiB buffer for five seconds and checks the final copy. Copied bytes are counted once. CPU cache and the runtime affect results; this is not isolated DRAM bandwidth or a complete RAM error test.

## Disk

The user chooses a writable local folder and confirms the test. A unique new file is opened with CREATE_NEW, no sharing, FILE_FLAG_NO_BUFFERING, FILE_FLAG_WRITE_THROUGH and FILE_FLAG_DELETE_ON_CLOSE. No existing file, raw disk or partition is opened. Aligned 4096-byte buffers and 4 KiB-compatible sector sizes are required. Unsupported targets fail rather than silently switching to buffered measurements.

The 256 MiB file is prepared outside the measured phases. A single worker and queue depth one run 1 MiB sequential writes and reads, then 4 KiB random reads and writes. Each phase ends after five seconds or its operation/byte cap. The sequential read cap is 1 GiB and each random phase caps at 4096 operations. The write phase includes its final FlushFileBuffers. Maximum writes are approximately 528 MiB including preparation; reads approximately 1041 MiB including verification. The volume retains at least 64 MiB or 2% of its capacity beyond the file size. Cancellation is checked between I/O operations; an ongoing kernel/device operation must return first. DELETE_ON_CLOSE also cleans up on cancellation and process termination.

Rates use bytes / elapsed time. Random IOPS use operation count / elapsed time. Average random operation time includes call/seek overhead and amortized final flush for writes. No Windows software cache is used; controller, device, hypervisor or storage-system caches can still affect results. Short samples are not sustained SSD-write tests or SMART/health tests. Comparisons require the same volume identity, folder and method parameters.

## Internet

The user explicitly loads the public [LibreSpeed server directory](https://librespeed.org/backend-servers/servers.php), selects a server and confirms the payload. Only HTTPS, same-origin endpoints are accepted. Redirects and HTTP compression are not accepted. The app does not fetch client ISP/IP lookup data or submit telemetry and never uploads user files or reports. The selected service receives the client's connection/IP information as with any Internet connection.

Six requests to the empty endpoint warm the connection and provide five HTTP round-trip samples. Latency is their median; jitter is the average absolute difference between consecutive samples. Neither is ICMP ping. A single download and upload carry 4, 16 or 64 MiB each. Throughput includes HTTP request/response overhead. Upload requires complete payload serialization and an accepted response. Incomplete, rejected or cancelled requests do not create a completed result. Windows routing, proxies and VPNs apply. A fast link may need a larger payload for a useful sample; a slow or unavailable server limits the observed path rate.

The protocol is based on the [LibreSpeed backend documentation](https://github.com/librespeed/speedtest/blob/master/doc.md), implemented natively in C# without bundling the LibreSpeed client. Public server availability is external to WinToolkit.

## LAN

Run two copies of WinToolkit on a trusted private network. On one computer select a local private IPv4 address and TCP port, start the server and share its temporary session code. On the other enter the IP, port, session code and payload size. A Windows firewall prompt may appear; WinToolkit never adds a firewall rule.

The custom plaintext protocol authenticates the session and transfers only bounded synthetic data, with no file or command operations. It is not iperf-compatible. One peer is served at a time; the session expires after ten minutes or 512 MiB of authorized payload. Client operations are time limited. Each direction carries the selected 4/16/64 MiB; upload includes receiver acknowledgment. Five warmed latency samples include TCP connection and protocol exchange. Session codes are excluded from reports and operation logs.

## Results and comparison

Completed results are kept in the current session, up to 50. Select a result as the reference or load a schema-2 JSON report. Comparison requires identical computer and hardware/OS metadata, method version, target and parameters. Percentage is the numeric change, so lower latency is an improvement and higher throughput is an improvement. Different methods or destinations show no comparison. Results are not normalized against a fictitious reference computer or a public hardware ranking.

HTML reports contain measurements, reference changes, method notes and benchmark charts, plus collected monitoring samples. JSON retains numerical values, traces and method identifiers for later comparisons. Imports are bounded to 5 MiB and validated for schema, collection sizes and finite non-negative measurements. HTML is escaped and contains no remote scripts or assets. Raw method notes are in English for a stable, inspectable technical record; the application guidance and measurement names support PL/EN.

## Verification scope

Automated Windows verification covers startup, all main pages, both themes, compact layouts, benchmark UI flow and portable replacement. Unit/integration tests cover CPU/RAM execution and cancellation, real Windows unbuffered temporary-file I/O and cleanup, HTTP payload completion/rejection with a controlled handler, real TCP loopback transfers and unauthorized peers, report validation/escaping and comparison compatibility. Public bandwidth measurements are not automatically run in CI. VM benchmark values are test-environment values, not reference scores for physical PCs. Physical disk controllers, Wi-Fi, battery/thermal behavior and public network paths still need device-specific testing.
