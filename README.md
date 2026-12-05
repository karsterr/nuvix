# nuvix

> **Standalone, zero-dependency Terminal UI (TUI) & CLI GPU session manager for NVIDIA Optimus laptops on Linux** *(formerly `envytui`)*.

<p align="center">
  <img src="https://img.shields.io/badge/.NET_NativeAOT-10.0-purple?style=for-the-badge&logo=dotnet" alt=".NET 10.0 NativeAOT" />
  <img src="https://img.shields.io/badge/Dependencies-Zero-blue?style=for-the-badge" alt="Zero Runtime Dependencies" />
  <img src="https://img.shields.io/badge/License-GPL--3.0-orange?style=for-the-badge" alt="License GPL-3.0" />
  <img src="https://img.shields.io/badge/Platform-Linux-lightgrey?style=for-the-badge&logo=linux" alt="Linux" />
</p>

> **Naming Note:** This repository was renamed from `envytui` to `nuvix`. In the current codebase (`src/EnvyTui/EnvyTui.csproj`), the compiled binary name (`envytui`), C# namespace (`EnvyTui`), and generated configuration file names (`envytui.conf`, `10-envytui.rules`, `10-envytui.conf`) still use the `envytui` identifier until the internal rename is completed.

---

## Overview

`nuvix` is a Linux GPU mode manager engineered for dual-GPU NVIDIA Optimus laptops (AMD or Intel iGPU paired with an NVIDIA dGPU). Rewritten from its v1 Bash prototype into **C# and .NET 10 NativeAOT**, it eliminates external CLI wrappers such as `envycontrol`, `lspci`, `powerprofilesctl`, and `gum`.

It inspects Linux kernel `sysfs` directly, writes `modprobe.d`, `udev`, and `Xorg` configuration files via atomic temp-file replacement, and exposes both an interactive `Spectre.Console` TUI dashboard and a scriptable headless CLI.

---

## Why the Rewrite? (v1 Bash to v2 .NET NativeAOT)

The original v1 implementation (still present in the repository root as `envytui.sh`, `install.sh`, and `lib/*.sh`) wrapped external utilities and parsed command output in Bash. The v2 rewrite in `src/EnvyTui/` replaces that shell layer with a compiled native binary:

| Aspect | v1 Legacy (Bash Scripts) | v2 Current (`src/EnvyTui` — .NET NativeAOT) |
| :--- | :--- | :--- |
| **Runtime Dependencies** | `envycontrol`, `lspci`, `powerprofilesctl`, `gum` | **Zero external CLI tools** (standalone glibc binary) |
| **Hardware Discovery** | Subshell text parsing (`lspci`) | **Direct Linux `sysfs` reads** (`/sys/bus/pci/devices/`, `/sys/class/power_supply/`) |
| **Configuration Writes** | External wrapper / shell redirection | **Atomic temp-file rename** (`0644` permissions in target directory) |
| **Interface** | `gum`-based interactive prompts | **Spectre.Console TUI** + headless CLI (`set`, `status`, `tui`) |
| **Architecture** | Procedural shell scripts | **Layered C# with DI** (`Abstractions`, `Domain`, `Infrastructure`, `Presentation`) |

---

## Features

- **Zero External Tool Dependencies:** Compiled with `.NET 10 NativeAOT` (`<PublishAot>true</PublishAot>`), requiring no .NET runtime, Python environment, or shell helpers on the target machine.
- **Direct SysFs Hardware Discovery:** Scans `/sys/bus/pci/devices/` for graphics PCI classes (`0x03xxxx`), Vendor IDs (`0x10de` NVIDIA, `0x1002` AMD, `0x8086` Intel), bound kernel drivers, and `power/runtime_status`, plus `/sys/class/power_supply/` for AC and battery status.
- **Atomic Configuration Replacement:** Writes temporary files inside the destination directory (avoiding cross-device `EXDEV` rename errors), applies `0644` Unix permissions via `File.SetUnixFileMode`, and atomically replaces the target file via `File.Move(..., overwrite: true)`.
- **Three Optimus Profiles:** Supports `Integrated`, `Hybrid` (PRIME Offload with `NVreg_DynamicPowerManagement=0x02` and udev `power/control="auto"`), and `Nvidia` (`NVreg_DynamicPowerManagement=0x00` and `power/control="on"`).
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
│ (Spectre.Console) │    │  (Strategy Layer) │    │ (envytui set ...) │
└───────────────────┘    └───────────┬───────┘    └───────────────────┘
                                     │
                     ┌───────────────┼───────────────┐
                     ▼               ▼               ▼
             ┌──────────────┐ ┌──────────────┐ ┌──────────────┐
             │  Integrated  │ │    Hybrid    │ │    Nvidia    │
             │   Strategy   │ │   Strategy   │ │   Strategy   │
             └───────┬──────┘ └───────┬──────┘ └───────┬──────┘
                     └───────────────┼───────────────┘
                                     │ Atomic File Replace
                                     ▼
                       ┌────────────────────────┐
                       │   AtomicFileWriter     │
                       │  /etc/modprobe.d/...   │
                       │  /etc/udev/rules.d/... │
                       │  /etc/X11/xorg.conf.d/ │
                       └────────────────────────┘
```

### Managed Configuration Files

Applying a mode writes the following files (paths defined in `OptimusConfigPathOptions`):

- `/etc/modprobe.d/envytui.conf` — kernel module blacklist (`Integrated`) or `nvidia` / `nvidia-drm` options (`Hybrid`, `Nvidia`).
- `/etc/udev/rules.d/10-envytui.rules` — PCIe Runtime Power Management (`power/control="auto"` or `"on"`).
- `/etc/X11/xorg.conf.d/10-envytui.conf` — Xorg device layout with formatted `PCI:bus:dev:func` BusIDs.

---

## Building From Source

### Prerequisites

- [.NET 10.0 SDK](https://dotnet.microsoft.com/download) (`EnvyTui.csproj` targets `net10.0`)
- Native C/C++ linker toolchain (`clang` or `gcc`, plus `zlib` development headers) for NativeAOT compilation
- Linux (`x86_64`)

### Development Build & Run

```bash
git clone https://github.com/karsterr/nuvix.git
cd nuvix

# Build in Debug mode
dotnet build src/EnvyTui/EnvyTui.csproj

# Inspect hardware and current mode (no root required)
dotnet run --project src/EnvyTui/EnvyTui.csproj -- status
```

### NativeAOT Release Publish

`PublishAot` is enabled by default in `src/EnvyTui/EnvyTui.csproj`:

```bash
dotnet publish src/EnvyTui/EnvyTui.csproj -c Release -r linux-x64

# Install compiled standalone binary to PATH
sudo cp src/EnvyTui/bin/Release/net10.0/linux-x64/publish/envytui /usr/local/bin/envytui
sudo chmod +x /usr/local/bin/envytui
```

---

## Usage

### 1. Interactive Terminal UI (Default)

Launch the interactive dashboard (`tui` is the default command):

```bash
sudo envytui
# or explicitly:
sudo envytui tui
```

*(Root privileges are checked via `libc` `geteuid()` and are required to modify files under `/etc/`.)*

### 2. Headless CLI Mode

Switch modes directly from shell scripts or keybindings:

```bash
# Switch to Hybrid (PRIME Offload) without immediate kernel reboot (recommended)
sudo envytui set --mode hybrid --no-reboot

# Switch to Integrated (iGPU only) without rebooting
sudo envytui set --mode integrated --no-reboot

# Switch to NVIDIA (dGPU primary) and reboot immediately
sudo envytui set --mode nvidia
```

### 3. Check System & GPU Status

Inspect detected GPUs, bound drivers, power source, and active profile without root privileges:

```bash
envytui status
```

**Example Output:**

```text
Current Optimus Mode: Hybrid
Integrated iGPU: AMD Graphics (0x1002:0x1638) (0000:06:00.0) - Driver: amdgpu
Discrete dGPU:   NVIDIA GPU (0x10de:0x2520) (0000:01:00.0) - Driver: nvidia - State: Active
Power Source:    Battery (Battery: 75%, Status: Discharging)
```

---

## Important Operational Notes

- **Reboot Behavior:** When `--no-reboot` is omitted, `OptimusEngine` invokes POSIX `sync()` followed directly by the Linux `reboot(LINUX_REBOOT_CMD_RESTART)` syscall via `libc` P/Invoke (bypassing `systemd`/init shutdown hooks). For a graceful desktop/service shutdown, pass `--no-reboot` and restart with `systemctl reboot`.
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
├── src/EnvyTui/              # v2 C# / .NET 10 NativeAOT application
│   ├── Abstractions/         # Core interfaces (ISysFsReader, IGpuDetector, IOptimusEngine, ...)
│   ├── Domain/               # Enums and record models
│   ├── Infrastructure/       # SysFs readers, atomic config writers, strategies, libc P/Invoke
│   ├── Presentation/         # Spectre.Console TUI dashboard, CLI commands, DI registrar
│   ├── EnvyTui.csproj        # Project configuration (net10.0, PublishAot)
│   └── Program.cs            # Entry point and CLI routing
├── envytui.sh                # Legacy v1 Bash entry point
├── install.sh                # Legacy v1 Bash installer
├── lib/                      # Legacy v1 Bash helpers (gpu.sh, power.sh, state.sh)
├── ARCHITECTURE.md           # Technical architecture notes
└── CONTRIBUTING.md           # Contribution guidelines
```

---

## Contributing

Contributions are welcome! Feel free to open an issue or submit a Pull Request on [GitHub](https://github.com/karsterr/nuvix).

1. Fork the repository.
2. Create a feature branch (`git checkout -b feat/your-feature`).
3. Commit your changes (`git commit -m "feat: describe your change"`).
4. Push to your branch (`git push origin feat/your-feature`).
5. Open a Pull Request.

---

## License

Distributed under the **GNU General Public License v3.0**. See [`LICENSE`](LICENSE) for details.
