# envytui Architecture Specification

This document provides a comprehensive technical overview of the internal architecture, design patterns, and engineering choices behind **`envytui`**—the standalone, zero-dependency NVIDIA Optimus session manager for Linux.

---

## 📐 High-Level Architecture Overview

`envytui` is built using **C# 12 and .NET NativeAOT**. It is designed as a self-contained, single-binary application that interacts directly with Linux kernel interfaces (`sysfs`), POSIX C runtime functions (`libc`), and configuration paths (`/etc/modprobe.d`, `/etc/udev/rules.d`).

```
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
│                                       │ Strategy Pattern                    │
│             ┌─────────────────────────┼─────────────────────────┐           │
│             ▼                         ▼                         ▼           │
│  ┌────────────────────┐    ┌────────────────────┐    ┌────────────────────┐ │
│  │ IntegratedStrategy │    │   HybridStrategy   │    │   NvidiaStrategy   │ │
│  └──────────┬─────────┘    └──────────┬─────────┘    └──────────┬─────────┘ │
└─────────────┼─────────────────────────┼─────────────────────────┼───────────┘
              │                         │                         │
┌─────────────┼─────────────────────────┼─────────────────────────┼───────────┐
│             ▼                         ▼                         ▼           │
│                           INFRASTRUCTURE & SYSTEM                           │
│  ┌──────────────────────┐    ┌───────────────────┐    ┌───────────────────┐ │
│  │     SysFsReader      │    │  AtomicFileWriter │    │ LinuxRootAccess   │ │
│  │ (/sys/bus/pci/...)   │    │ (/etc/modprobe.d) │    │  (POSIX libc)     │ │
│  └──────────────────────┘    └───────────────────┘    └───────────────────┘ │
└─────────────────────────────────────────────────────────────────────────────┘
```

---

## 🔍 Layer 1: Hardware & SysFs Discovery

Unlike traditional Optimus scripts that rely on parsing `lspci` or external Python utilities, `envytui` communicates directly with the Linux virtual filesystem (`sysfs`).

### 1.1 PCI Device Scanning (`SysFsGpuDetector`)
The GPU detector iterates through entries in `/sys/bus/pci/devices/` and inspects kernel attribute files:

- **PCI Class Filtering:** Reads `/sys/bus/pci/devices/{slot}/class`. Devices starting with base class `0x03` are identified as graphics controllers:
  - `0x030000`: VGA Compatible Controller
  - `0x030100`: XGA Controller
  - `0x030200`: 3D Controller (Typically discrete dGPU)
  - `0x038000`: Display Controller
- **Vendor Identification:** Reads `/sys/bus/pci/devices/{slot}/vendor`:
  - `0x10de` ➔ `GpuVendor.Nvidia`
  - `0x1002` ➔ `GpuVendor.Amd`
  - `0x8086` ➔ `GpuVendor.Intel`
- **Driver Symlink Resolution:** Resolves `/sys/bus/pci/devices/{slot}/driver` link target to determine the active kernel driver (`nvidia`, `amdgpu`, `i915`, `xe`, or none).
- **Runtime Power Status:** Reads `/sys/bus/pci/devices/{slot}/power/runtime_status` to report current GPU state (`active`, `runtimeD3`, `suspended`, `off`).

### 1.2 Power Supply Monitoring (`SysFsPowerManager`)
Scans `/sys/class/power_supply/`:
- Identifies supply types (`Mains`, `AC`, `ADP`, `Battery`).
- Reads `/sys/class/power_supply/{name}/online` (`1` = AC connected, `0` = Discharging).
- Reads `/sys/class/power_supply/{name}/capacity` (Battery level percentage).

---

## 🛡️ Layer 2: Atomic Transactional Configuration Writer

Writing GPU configurations to `/etc/` can leave system configurations corrupted if power is lost or the application is interrupted. `envytui` implements an **Atomic Transactional Writer** (`AtomicFileWriter`).

### 2.1 Cross-Device Link Safety (`EXDEV` Prevention)
In Linux, atomic file renaming (`File.Move`) across different filesystem partitions fails with `EXDEV` (Cross-device link). To guarantee atomicity across exotic partitioning schemes:
1. `AtomicFileWriter` creates temporary files **inside the exact destination directory** (e.g. `/etc/modprobe.d/envytui.conf.abc12345.tmp`).
2. Content is written to the temporary file.
3. POSIX file permissions are explicitly assigned (`0644` - `UserRead | UserWrite | GroupRead | OtherRead`) via C# 12 `File.SetUnixFileMode`.
4. File buffers are flushed to disk.
5. The temporary file is atomically renamed over the destination file. If an exception occurs, cleanup handlers automatically remove the temporary file.

### 2.2 Managed Configuration Files
- **Modprobe Configuration (`/etc/modprobe.d/envytui.conf`):** Controls kernel module loading, DRM modesetting (`nvidia-drm modeset=1`), driver blacklisting (`blacklist nouveau`, `blacklist nvidia`), and Turing/Ampere/Ada Dynamic Power Management (`NVreg_DynamicPowerManagement=0x02`).
- **Udev Rules (`/etc/udev/rules.d/10-envytui.rules`):** Enables PCIe Runtime Power Management (`power/control="auto"`) for NVIDIA dGPUs, audio controllers, and USB Type-C controllers.
- **Xorg Fallback (`/etc/X11/xorg.conf.d/10-envytui.conf`):** Formats PCI addresses into `PCI:bus:dev:func` syntax for X11 / XWayland compatibility.

---

## ⚙️ Layer 3: Optimus Engine & Strategy Pattern

Core business logic is encapsulated in `OptimusEngine` using the **Strategy Pattern**.

### 3.1 Reflection-Free Strategy Resolution
To maintain NativeAOT compatibility, dynamic reflection (e.g., `Assembly.GetTypes()`) is strictly avoided. Strategies (`IntegratedModeStrategy`, `HybridModeStrategy`, `NvidiaModeStrategy`) are registered with the DI container as `IEnumerable<IOptimusModeStrategy>` and resolved using strong compile-time LINQ filters:

```csharp
var strategy = _strategies.FirstOrDefault(s => s.TargetMode == targetMode);
```

### 3.2 System Calls via POSIX P/Invoke
`envytui` interacts directly with Linux kernel APIs via C# 11+ AOT-friendly `[LibraryImport]`:

- **Root Access Validation:** Executes `geteuid()` from `libc`. If EUID is not `0`, operations requiring elevated permissions are halted cleanly without raw stack trace dumps.
- **Graceful Reboot:** When a system restart is requested, `envytui` invokes POSIX `sync()` to flush dirty file buffers to disk followed by `reboot(LINUX_REBOOT_CMD_RESTART)`, avoiding external processes like `systemctl` or `shutdown`.

---

## ⚡ Layer 4: NativeAOT Optimization Advantages

`envytui` is published as a **NativeAOT (Ahead-Of-Time)** native binary (`linux-x64`).

| Optimization | Benefit |
| :--- | :--- |
| **No JIT Compilation** | Zero execution warmup time; instant CLI execution (< 10ms). |
| **Dead Code Trimming** | Unused framework classes are stripped, yielding a small native binary size. |
| **Low Memory Footprint** | Extremely compact RSS memory usage (~15MB). |
| **Zero Runtime Dependencies** | Runs on any glibc-based Linux distribution without requiring .NET runtime, Python, or shell utilities. |

---

## 📁 Project Directory Structure

```text
src/EnvyTui/
├── Abstractions/                  # Core Interfaces & Contracts
│   ├── ISysFsReader.cs
│   ├── IGpuDetector.cs
│   ├── IPowerManager.cs
│   ├── IConfigWriter.cs
│   ├── IAtomicFileWriter.cs
│   ├── IRootAccessValidator.cs
│   ├── IOptimusModeStrategy.cs
│   └── IOptimusEngine.cs
├── Domain/                        # Strongly-Typed Models & Enums
│   ├── Enums/                     # OptimusMode, GpuVendor, GpuPowerState
│   └── Models/                    # GpuDeviceInfo, PowerSupplyInfo, OptimusConfigPathOptions
├── Infrastructure/                # Hardware & OS Implementations
│   ├── SysFs/                     # SysFsReader, SysFsGpuDetector, SysFsPowerManager
│   ├── Configuration/             # AtomicFileWriter, ModprobeConfigWriter, UdevRulesWriter, XorgConfigWriter
│   ├── Security/                  # LinuxRootAccessValidator (geteuid P/Invoke)
│   └── Engine/                    # OptimusEngine & Strategies (Integrated, Hybrid, Nvidia)
└── Presentation/                  # User Interface & CLI
    ├── DependencyInjection/       # NativeAOT Spectre.Console TypeRegistrar & TypeResolver
    ├── Views/                     # DashboardView (Spectre.Console TUI)
    ├── Commands/                  # InteractiveCommand, SetModeCommand, StatusCommand
    └── Program.cs                 # Main Entry Point & DI Bootstrapper
```
