# nuvix Architecture Specification

This document provides a technical overview of the internal architecture, design patterns, and engineering choices behind **`nuvix`**—the standalone, zero-dependency NVIDIA Optimus session manager for Linux.

---

## High-Level Architecture Overview

`nuvix` is built with **C# and .NET 10 NativeAOT**. It is designed as a self-contained single binary that interacts directly with Linux kernel `sysfs` interfaces, POSIX `libc` (`geteuid`), and system configuration directories (`/etc/modprobe.d`, `/etc/udev/rules.d`, `/etc/X11/xorg.conf.d`).

```text
┌─────────────────────────────────────────────────────────────────────────────┐
│                          PRESENTATION LAYER                                 │
│      ┌─────────────────────────────┐       ┌───────────────────────────┐    │
│      │   Interactive Dashboard TUI │       │       Headless CLI        │    │
│      │      (Spectre.Console)      │       │   (Spectre.Console.Cli)   │    │
│      └──────────────┬──────────────┘       └─────────────┬─────────────┘    │
└─────────────────────┼────────────────────────────────────┼──────────────────┘
                      │                                    │
┌─────────────────────┼────────────────────────────────────┼──────────────────┐
│                     ▼                                    ▼                  │
│                             BUSINESS LOGIC & ENGINE                         │
│                    ┌───────────────────────────────────────┐                │
│                    │            OptimusEngine              │                │
│                    └──────────────────┬────────────────────┘                │
│                                       │ IOptimusModeStrategy                │
│                                       ▼                                     │
│                    ┌───────────────────────────────────────┐                │
│                    │          OptimusModeStrategy          │                │
│                    │      (Integrated / Hybrid / Nvidia)   │                │
│                    └──────────────────┬────────────────────┘                │
└───────────────────────────────────────┼─────────────────────────────────────┘
                                        │
┌───────────────────────────────────────┼─────────────────────────────────────┐
│                     ┌─────────────────┴─────────────────┐                   │
│                     ▼                                   ▼                   │
│                           INFRASTRUCTURE & SYSTEM                           │
│  ┌──────────────────────┐    ┌───────────────────┐    ┌───────────────────┐ │
│  │     SysFsReader      │    │  AtomicFileWriter │    │ LinuxRootAccess & │ │
│  │ (/sys/bus/pci/...)   │    │ (/etc/modprobe.d) │    │ SystemdRebooter   │ │
│  └──────────────────────┘    └───────────────────┘    └───────────────────┘ │
└─────────────────────────────────────────────────────────────────────────────┘
```

---

## Layer 1: Hardware & SysFs Discovery

Unlike traditional Optimus scripts that parse `lspci` or wrap Python utilities, `nuvix` reads the Linux `sysfs` virtual filesystem directly via `ISysFsReader`.

### 1.1 PCI Device Scanning (`SysFsGpuDetector`)
`SysFsGpuDetector` enumerates `/sys/bus/pci/devices/` in deterministic order and inspects kernel attribute files:

- **PCI Class Filtering:** Reads `/sys/bus/pci/devices/{slot}/class`. Devices with base class `0x03` are identified as graphics controllers:
  - `0x030000`: VGA Compatible Controller
  - `0x030100`: XGA Controller
  - `0x030200`: 3D Controller (typically discrete dGPU)
  - `0x038000`: Display Controller
- **Vendor Identification:** Reads `/sys/bus/pci/devices/{slot}/vendor`:
  - `0x10de` → `GpuVendor.Nvidia`
  - `0x1002` → `GpuVendor.Amd`
  - `0x8086` → `GpuVendor.Intel`
- **Driver Symlink Resolution:** Reads `/sys/bus/pci/devices/{slot}/driver` symlink target to determine the bound kernel driver (`nvidia`, `amdgpu`, `i915`, `xe`, or `null` if unbound).
- **Power State Inspection (`SysFsPowerStateParser`):**
  - Reads `/sys/bus/pci/devices/{slot}/power_state` for ACPI/PCI device states (`D3cold`, `D3hot` → `RuntimeD3`; `D0` → `Active`; `off` → `Off`).
  - Reads `/sys/bus/pci/devices/{slot}/power/runtime_status` for Linux runtime PM states (`active`, `resuming`, `suspended`, `suspending`, `unsupported`).

### 1.2 Power Supply Monitoring (`SysFsPowerManager`)
Scans `/sys/class/power_supply/`:
- Identifies AC adapters (`Mains`, `AC`, `ADP`, `ACAD`) and reads `online` (`1` = connected, `0` = disconnected).
- Identifies batteries (`Battery`) and reads `capacity` and `status`.

---

## Layer 2: Atomic Transactional Configuration Writer

Writing GPU configuration files under `/etc/` must avoid leaving truncated or half-written files on disk. `nuvix` uses `AtomicFileWriter`:

### 2.1 Cross-Device Safety (`EXDEV`) and Real Disk Flushing
1. Creates a uniquely named temporary file **inside the destination directory** (e.g., `/etc/modprobe.d/nuvix.conf.<guid>.tmp`) with `FileMode.CreateNew`.
2. Writes UTF-8 content without a BOM using `FileStream` with `FileOptions.Asynchronous | FileOptions.WriteThrough`.
3. Flushes managed buffers (`FlushAsync`) and calls `fs.Flush(flushToDisk: true)` (`fsync`) so data reaches stable storage before rename.
4. Explicitly assigns POSIX `0644` permissions (`UserRead | UserWrite | GroupRead | OtherRead`) via `File.SetUnixFileMode`.
5. Atomically replaces the target file with `File.Move(tempFilePath, targetFilePath, overwrite: true)`. Any exception cleans up the temporary file.

### 2.2 Managed Configuration Files
- **Modprobe Configuration (`/etc/modprobe.d/nuvix.conf`):** Manages kernel module blacklisting (`Integrated`) or `NVreg_DynamicPowerManagement` and `nvidia-drm modeset=1` options (`Hybrid` and `Nvidia`).
- **Udev Rules (`/etc/udev/rules.d/10-nuvix.rules`):** Sets PCIe Runtime Power Management (`power/control="auto"` or `"on"`) for NVIDIA PCI devices.
- **Xorg Configuration (`/etc/X11/xorg.conf.d/10-nuvix.conf`):** Generates valid `ServerLayout`, `Device`, and matching `Screen` sections with decimal Xorg BusIDs (`PCI:bus:dev:func` for domain 0, and `PCI:bus@domain:dev:func` for non-zero PCI domains).

---

## Layer 3: Optimus Engine, Privileges & Safe Reboot

### 3.1 Reflection-Free Strategy Resolution
To remain 100% NativeAOT-safe, dynamic assembly scanning is never used. Strategies (`OptimusModeStrategy` instances for `Integrated`, `Hybrid`, and `Nvidia`) are explicitly registered in DI as `IEnumerable<IOptimusModeStrategy>` and resolved via compile-time LINQ filtering.

### 3.2 Root Privilege Verification
`LinuxRootAccessValidator` invokes POSIX `geteuid()` from `libc` via AOT-compatible `[LibraryImport]`. Non-root invocations of state-mutating operations fail cleanly with `UnauthorizedAccessException`.

### 3.3 Graceful System Reboot (`SystemdRebooter`)
Instead of invoking raw `libc reboot()` or `/proc/sysrq-trigger` (which bypasses init shutdown and risks data loss), `nuvix` defaults to writing configs without rebooting. When reboot is explicitly requested:
- In the TUI (`DashboardView`), a cancellable 5-second countdown runs **after** configuration files are saved and **before** triggering reboot (pressing `Ctrl+C` cancels cleanly).
- `SystemdRebooter` invokes `/usr/bin/systemctl reboot` (or `/bin/systemctl reboot`) cleanly; if `systemctl` is unavailable or fails, `nuvix` prints a warning instructing the user to reboot manually.

---

## Layer 4: NativeAOT Compatibility

`nuvix` is configured for NativeAOT publishing (`<PublishAot>true</PublishAot>`, `<InvariantGlobalization>true</InvariantGlobalization>`):

- `Spectre.Console.Cli` command types and settings are annotated with `[DynamicDependency]` so the IL trimmer preserves required metadata.
- `TypeRegistrar` and `TypeResolver` integrate `Microsoft.Extensions.DependencyInjection` without runtime reflection emitters.
- All dynamic strings rendered via `Spectre.Console` markup (including exception messages and `sysfs` values) are escaped via `Markup.Escape(...)`.

---

## Testing Strategy (`tests/Nuvix.Tests`)

All OS paths are injectable via `OptimusConfigPathOptions`, and privileged/system boundaries are abstracted behind `IRootAccessValidator` and `ISystemRebooter`. The `Nuvix.Tests` xUnit suite creates isolated temporary directories and realistic mock `sysfs` trees (including driver symlinks, `power_state`, `power/runtime_status`, and `power_supply`) to test hardware detection, power parsing, atomic writes, config generators, engine orchestration, and CLI/markup safety without requiring root privileges or real Optimus hardware.
