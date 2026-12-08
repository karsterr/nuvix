# nuvix

> **Standalone, zero-dependency Terminal UI (TUI) & CLI GPU session manager for NVIDIA Optimus laptops on Linux.**

<p align="center">
  <img src="https://img.shields.io/badge/.NET_NativeAOT-10.0-purple?style=for-the-badge&logo=dotnet" alt=".NET 10.0 NativeAOT" />
  <img src="https://img.shields.io/badge/Dependencies-Zero-blue?style=for-the-badge" alt="Zero Runtime Dependencies" />
  <img src="https://img.shields.io/badge/License-GPL--3.0-orange?style=for-the-badge" alt="License GPL-3.0" />
  <img src="https://img.shields.io/badge/Platform-Linux-lightgrey?style=for-the-badge&logo=linux" alt="Linux" />
</p>

**Demo Video (1080p60, 1:20):** [Watch technical walkthrough on YouTube](https://youtu.be/nBXJKyEL5D4)

---

## Overview

`nuvix` is a Linux GPU mode manager engineered for dual-GPU NVIDIA Optimus laptops (AMD or Intel iGPU paired with an NVIDIA dGPU). Built with **C# and .NET 10 NativeAOT**, it eliminates external CLI wrappers such as `envycontrol`, `lspci`, `powerprofilesctl`, and `gum`.

It reads Linux kernel `sysfs` directly, writes `modprobe.d`, `udev`, and `Xorg` configuration files using atomic temp-file replacement with explicit disk flushing (`fsync`), and exposes both an interactive `Spectre.Console` TUI dashboard and a scriptable headless CLI.

---

## Features

- **Zero External Discovery Dependencies:** Compiled with `.NET 10 NativeAOT` (`<PublishAot>true</PublishAot>`), requiring no .NET runtime, Python environment, or shell wrappers on the target machine.
- **Direct SysFs Hardware Discovery:** Scans `/sys/bus/pci/devices/` for graphics PCI classes (`0x03xxxx`), Vendor IDs (`0x10de` NVIDIA, `0x1002` AMD, `0x8086` Intel), bound kernel drivers, `power_state` (`D0` / `D3hot` / `D3cold`), and `power/runtime_status`, plus `/sys/class/power_supply/` for AC and battery state.
- **Atomic Configuration Replacement:** Writes UTF-8 (no BOM) temporary files inside the destination directory (avoiding cross-device `EXDEV` rename errors), flushes buffers to disk (`Flush(flushToDisk: true)`), sets `0644` Unix permissions via `File.SetUnixFileMode`, and atomically replaces target files via `File.Move(..., overwrite: true)`.
- **Three Optimus Profiles:** Supports `Integrated`, `Hybrid` (PRIME Offload with `NVreg_DynamicPowerManagement=0x02` and udev `power/control="auto"`), and `Nvidia` (`NVreg_DynamicPowerManagement=0x00` and udev `power/control="on"`).
- **Safe Graceful Reboot Flow:** Never forces a raw kernel reset. Configuration writes do not reboot by default; when reboot is explicitly requested (`--reboot` in CLI or confirmed in TUI), `nuvix` runs a cancellable countdown in the TUI and triggers a graceful `systemctl reboot` (falling back to manual reboot instructions if unavailable).
- **Interactive TUI & Headless CLI:** Includes a `Spectre.Console` terminal dashboard (`tui` / default command) alongside headless `set` and `status` subcommands for scripts and compositor keybindings.

---

## Supported Hardware

Designed for dual-GPU laptops with an integrated GPU (AMD or Intel) and a discrete NVIDIA GPU:

| iGPU | dGPU | Supported | Notes |
| :--- | :--- | :---: | :--- |
| **AMD Radeon (iGPU)** | **NVIDIA GeForce (GTX/RTX)** | Yes | Primary target architecture (e.g., Ryzen + RTX) |
| **Intel UHD / Iris Xe / Arc** | **NVIDIA GeForce (GTX/RTX)** | Yes | Optimus / PRIME Offload |
| AMD Radeon (Discrete) | AMD Radeon (Integrated) | No | NVIDIA Optimus specific |

---

## How It Works

```text
                       ┌────────────────────────┐
                       │   SysFsReader / SysFs  │
                       │   (/sys/bus/pci/...)   │
                       └───────────┬────────────┘
                                   │ Hardware Discovery
                                   ▼
┌───────────────────┐    ┌───────────────────┐    ┌───────────────────┐
│   Dashboard TUI   │ ── │   OptimusEngine   │ ── │   Headless CLI    │
│ (Spectre.Console) │    │  (Strategy Layer) │    │  (nuvix set ...)  │
└───────────────────┘    └───────────┬───────┘    └───────────────────┘
                                     │
                                     ▼
                       ┌────────────────────────┐
                       │     ConfigWriter &     │
                       │    AtomicFileWriter    │
                       │  /etc/modprobe.d/...   │
                       │  /etc/udev/rules.d/... │
                       │  /etc/X11/xorg.conf.d/ │
                       └────────────────────────┘
```

### Managed Configuration Files

Applying a mode writes the following files (paths defined in `OptimusConfigPathOptions`):

- `/etc/modprobe.d/nuvix.conf` — kernel module blacklist (`Integrated`) or `nvidia` / `nvidia-drm` options (`Hybrid`, `Nvidia`).
- `/etc/udev/rules.d/10-nuvix.rules` — PCIe Runtime Power Management (`power/control="auto"` or `"on"`).
- `/etc/X11/xorg.conf.d/10-nuvix.conf` — Xorg `ServerLayout`, `Device`, and matching `Screen` blocks with decimal `PCI:bus:dev:func` (or `PCI:bus@domain:dev:func`) BusIDs.

---

## Building From Source

### Prerequisites

- [.NET 10.0 SDK](https://dotnet.microsoft.com/download) (default `TargetFramework` is `net10.0`; developers on `.NET 8.0` can pass `-p:NuvixTargetFramework=net8.0`)
- Native C/C++ linker toolchain (`clang` or `gcc`, plus `zlib` development headers) for NativeAOT compilation
- Linux (`x86_64`)

### Development Build & Test

```bash
git clone https://github.com/karsterr/nuvix.git
cd nuvix

# Build and run unit tests
dotnet build Nuvix.sln
dotnet test Nuvix.sln

# Inspect hardware and current mode (no root required)
dotnet run --project src/Nuvix/Nuvix.csproj -- status
```

### NativeAOT Release Publish

`PublishAot` is enabled by default in `src/Nuvix/Nuvix.csproj`:

```bash
dotnet publish src/Nuvix/Nuvix.csproj -c Release -r linux-x64

# Install compiled standalone binary to PATH
sudo cp src/Nuvix/bin/Release/net10.0/linux-x64/publish/nuvix /usr/local/bin/nuvix
sudo chmod +x /usr/local/bin/nuvix
```

---

## Usage

### 1. Interactive Terminal UI (Default)

Launch the interactive dashboard (`tui` is the default command):

```bash
sudo nuvix
# or explicitly:
sudo nuvix tui
```

*(Root privileges are checked via `libc` `geteuid()` and are required to modify files under `/etc/`.)*

### 2. Headless CLI Mode

Switch modes directly from shell scripts or keybindings:

```bash
# Switch to Hybrid (PRIME Offload) without rebooting (safe default)
sudo nuvix set --mode hybrid

# Switch to Integrated (iGPU only) without rebooting
sudo nuvix set --mode integrated

# Switch to NVIDIA (dGPU primary) and initiate a graceful systemctl reboot
sudo nuvix set --mode nvidia --reboot
```

### 3. Check System & GPU Status

Inspect detected GPUs, bound drivers, power source, and active profile without root privileges:

```bash
nuvix status
```

**Example Output:**

```text
Current Optimus Mode: Hybrid
Integrated iGPU: AMD Graphics (0x1002:0x1638) (0000:06:00.0) - Driver: amdgpu
Discrete dGPU:   NVIDIA GPU (0x10de:0x2520) (0000:01:00.0) - Driver: nvidia - State: RuntimeD3
Power Source:    Battery (Battery: 75%, Status: Discharging)
```

---

## Important Operational Notes

- **Graceful Reboot Behavior:** `nuvix` does not reboot automatically unless you explicitly opt in (`--reboot` in CLI or confirming the prompt in the TUI, which runs a cancellable 5-second countdown before calling `systemctl reboot`). If `systemctl` is unavailable, `nuvix` prints a clear instruction to reboot manually.
- **Initramfs:** On distributions that embed NVIDIA kernel modules in the initramfs (such as Arch Linux with `mkinitcpio` or Fedora with `dracut`), regenerate your initramfs after switching modes if `modprobe.d` blacklist changes do not take effect on boot.

---

## Optimus Profiles Comparison

| Profile | GPU Allocation | Modprobe Settings | Udev Power Control | Typical Use Case |
| :--- | :--- | :--- | :--- | :--- |
| **Integrated** | iGPU only (NVIDIA & Nouveau blacklisted) | `blacklist nvidia*`, `alias nvidia* off` | `auto` | Maximum battery life, travel, office work |
| **Hybrid** | iGPU primary + NVIDIA PRIME Offload | `NVreg_DynamicPowerManagement=0x02`, `nvidia-drm modeset=1` | `auto` | Daily use, Wayland compositors |
| **Nvidia** | dGPU primary (always powered on) | `NVreg_DynamicPowerManagement=0x00`, `nvidia-drm modeset=1` | `on` | Heavy gaming, CUDA, 3D workloads |

---

## Repository Layout

```text
.
├── Nuvix.sln                  # Solution file (app + tests)
├── Directory.Build.props      # Shared target framework and compiler settings
├── src/Nuvix/                 # C# / .NET 10 NativeAOT application
│   ├── Abstractions/          # Core interfaces (ISysFsReader, IGpuDetector, IOptimusEngine, ISystemRebooter, ...)
│   ├── Domain/                # Enums and record models
│   ├── Infrastructure/        # SysFs readers, atomic config writers, strategies, libc geteuid, systemd rebooter
│   ├── Presentation/          # Spectre.Console TUI dashboard, CLI commands, DI registrar
│   ├── Nuvix.csproj           # Project configuration (PublishAot, AssemblyName=nuvix)
│   └── Program.cs             # Entry point and DI bootstrapper
├── tests/Nuvix.Tests/         # xUnit unit & integration tests (mock sysfs + temp directories)
├── .github/workflows/         # GitHub Actions CI (build, test, NativeAOT publish)
├── ARCHITECTURE.md            # Technical architecture specification
└── CONTRIBUTING.md            # Contribution guidelines
```

---

## Contributing

Contributions are welcome! Feel free to open an issue or submit a Pull Request on [GitHub](https://github.com/karsterr/nuvix).

1. Fork the repository.
2. Create a feature branch (`git checkout -b feat/your-feature`).
3. Ensure `dotnet test Nuvix.sln` passes.
4. Commit your changes (`git commit -m "feat: describe your change"`).
5. Push to your branch (`git push origin feat/your-feature`).
6. Open a Pull Request.

---

## License

Distributed under the **GNU General Public License v3.0**. See [`LICENSE`](LICENSE) for details.
