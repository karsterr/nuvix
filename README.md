# envytui

<p align="center">
  <img src="https://img.shields.io/badge/GitLab_CI%2FCD-passing-brightgreen?style=for-the-badge&logo=gitlab" alt="GitLab CI/CD" />
  <img src="https://img.shields.io/badge/.NET_NativeAOT-10.0-purple?style=for-the-badge&logo=dotnet" alt=".NET NativeAOT" />
  <img src="https://img.shields.io/badge/Dependencies-Zero-blue?style=for-the-badge" alt="Zero Dependencies" />
  <img src="https://img.shields.io/badge/License-GPL--3.0-orange?style=for-the-badge" alt="License GPL-3.0" />
  <img src="https://img.shields.io/badge/Platform-Linux_Distro--Agnostic-lightgrey?style=for-the-badge&logo=linux" alt="Linux Distro-Agnostic" />
</p>

> **Standalone, zero-dependency, lightning-fast Terminal UI (TUI) & CLI GPU session manager for NVIDIA Optimus laptops on modern Linux.**

---

## ⚡ Elevator Pitch

`envytui` is a high-performance Linux session manager engineered specifically for NVIDIA Optimus laptops (AMD/Intel iGPU + NVIDIA dGPU). Built from the ground up using **C# 12 and .NET NativeAOT**, it completely eliminates external tool dependencies (`envycontrol`, `lspci`, `bash`, `powerprofilesctl`). 

It directly inspects Linux kernel `sysfs` trees, writes atomic configuration files (`modprobe.d`, `udev`, `xorg`), and provides both a rich interactive terminal UI and a headless CLI suitable for modern Wayland compositors (Hyprland, Sway, Nival) and X11 setups.

---

## 🔄 Why the Rewrite? (Bash to C# NativeAOT)

`envytui` originally started as a shell script wrapper around external CLI utilities. While functional, wrapping tools like `envycontrol` introduced fragility across different Linux distributions, fragile parsing of `lspci` text output, and potential boot-loop risks if file writes were interrupted.

| Feature | Legacy Version (Shell Script) | New Architecture (C# NativeAOT) |
| :--- | :--- | :--- |
| **Tool Dependencies** | `envycontrol`, `lspci`, `powerprofilesctl`, `gum` | **Zero** (Standalone single binary) |
| **Hardware Discovery** | `lspci` text scraping via subshells | **Pure Kernel SysFs Parsing** (`/sys/bus/pci/devices/`) |
| **Startup Speed** | Slow (Multiple bash subshell invocations) | **Instant (< 10ms)** compiled to native machine code |
| **File Operations** | Standard file writes (Risk of partial write) | **Atomic Transactions** (Temp file + `0644` + POSIX rename) |
| **Bootloader Manipulation** | Modifies GRUB / systemd-boot configs | **Bootloader Independent** (Managed entirely via `modprobe.d`) |
| **Type Safety & Testing** | Fragile bash strings | **Strongly typed C# 12** with Strategy Pattern |

---

## ✨ Features

- 🚀 **Zero External Dependencies:** No python packages, no third-party CLI wrappers, no bash script child processes.
- ⚡ **Blazing Fast NativeAOT Single Binary:** Compiled straight to native `x86-64` machine code with minimal memory footprint.
- 🔍 **Direct SysFs Donanım Discovery:** Directly inspects `/sys/bus/pci/devices/` for PCI classes (`0x03xxxx`), Vendor IDs (`0x10de`, `0x1002`, `0x8086`), bound drivers, and `/sys/class/power_supply/` for AC/Battery status.
- 🛡️ **Atomic Configuration Transactions:** Guarantees zero system corruption. Files are written to temporary files within the target path, assigned `0644` POSIX permissions, and atomically replaced (`File.Move`).
- 🔋 **Advanced Power Management (RTD3):** Configures Turing/Ampere/Ada NVIDIA dGPUs for Dynamic Power Management (`NVreg_DynamicPowerManagement=0x02` and udev `power/control="auto"`).
- 🎨 **Modern Spectre.Console TUI:** Features a terminal dashboard with live hardware status, GPU driver details, battery levels, and intuitive arrow-key navigation.
- 🤖 **Headless Automation CLI:** Complete headless support for script automation via `envytui set --mode hybrid --no-reboot`.
- 🌐 **Distro & Compositor Agnostic:** Full support for Arch Linux, NixOS, Void Linux, Fedora, Debian, Ubuntu, Hyprland, Sway, KDE, GNOME, X11, and Wayland.

---

## 🖥️ Supported Hardware

Designed for dual-GPU laptops equipped with an integrated graphics processor (iGPU) and a discrete NVIDIA graphics card (dGPU):

| iGPU | dGPU | Supported | Notes |
| :--- | :--- | :---: | :--- |
| **AMD Radeon (Ryzen 5000/6000/7000/8000/AI)** | **NVIDIA GeForce (GTX/RTX)** | ✅ **Yes** | Primary target architecture (e.g. Ryzen 7 5800H + RTX 3060) |
| **Intel UHD / Iris Xe / Arc** | **NVIDIA GeForce (GTX/RTX)** | ✅ **Yes** | Full Optimus / PRIME Offload support |
| AMD Radeon (Discrete) | AMD Radeon (Integrated) | ❌ No | NVIDIA Optimus specific |

---

## ⚙️ How It Works (Under the Hood)

```
                       ┌────────────────────────┐
                       │   SysFsReader / SysFs  │
                       │   (/sys/bus/pci/...)   │
                       └───────────┬────────────┘
                                   │ Donanım Discovery
                                   ▼
┌───────────────────┐    ┌───────────────────┐    ┌───────────────────┐
│   Dashboard TUI   │ ── │   OptimusEngine   │ ── │   Headless CLI    │
│ (Spectre.Console) │    │  (Strategy Pattern)│   │ (envytui set ...) │
└───────────────────┘    └───────────┬───────┘    └───────────────────┘
                                     │
                     ┌───────────────┼───────────────┐
                     ▼               ▼               ▼
             ┌──────────────┐ ┌──────────────┐ ┌──────────────┐
             │ Integrated   │ │ Hybrid       │ │ Nvidia       │
             │ Strategy     │ │ Strategy     │ │ Strategy     │
             └───────┬──────┘ └───────┬──────┘ └───────┬──────┘
                     └───────────────┼───────────────┘
                                     │ Apply Atomic Config
                                     ▼
                       ┌────────────────────────┐
                       │   AtomicFileWriter     │
                       │  (/etc/modprobe.d/...) │
                       └───────────┬────────────┘
                                   │ POSIX libc P/Invoke
                                   ▼
                       ┌────────────────────────┐
                       │   sync() + reboot()    │
                       └────────────────────────┘
```

1. **Hardware Discovery:** `SysFsGpuDetector` scans `/sys/bus/pci/devices/` to detect PCI vendor IDs (`0x10de` NVIDIA), PCI slot addresses (`0000:01:00.0`), active kernel drivers, and power states (`active`, `runtimeD3`, `suspended`).
2. **Strategy Execution:** Depending on the requested profile (`Integrated`, `Hybrid`, or `Nvidia`), `OptimusEngine` invokes the corresponding `IOptimusModeStrategy`.
3. **Atomic File Write:** `AtomicFileWriter` creates temporary files in `/etc/modprobe.d/`, `/etc/udev/rules.d/`, and `/etc/X11/xorg.conf.d/`, applies `0644` Unix permissions, flushes buffers, and performs an atomic POSIX rename to prevent partial writes.
4. **POSIX Syscall Reboot:** When a reboot is requested, `OptimusEngine` calls `sync()` and `reboot()` via `libc` P/Invoke to restart the machine smoothly without invoking shell processes.

---

## 📦 Installation

### Option 1: Quick Download (Pre-compiled Native Binary)

Download the standalone native binary from the latest GitLab Release and place it in your `PATH`:

```bash
sudo curl -L https://gitlab.com/karsterr/envytui/-/releases/permalink/latest/downloads/envytui -o /usr/local/bin/envytui
sudo chmod +x /usr/local/bin/envytui
```

### Option 2: Build From Source (NativeAOT)

Requirements: [.NET 8.0 SDK or newer](https://dotnet.microsoft.com/download) and standard C build tools (`clang` or `gcc`).

```bash
# Clone repository
git clone https://gitlab.com/karsterr/envytui.git
cd envytui

# Publish NativeAOT Release Binary
dotnet publish src/EnvyTui/EnvyTui.csproj -c Release -r linux-x64 /p:PublishAot=true

# Copy binary to system PATH
sudo cp src/EnvyTui/bin/Release/net10.0/linux-x64/publish/envytui /usr/local/bin/
sudo chmod +x /usr/local/bin/envytui
```

---

## 🚀 Usage

### 1. Interactive Terminal UI (TUI) Mode

Simply run `sudo envytui` to launch the interactive dashboard:

```bash
sudo envytui
```

*(Note: Root privileges are required to write `/etc/modprobe.d/` and `/etc/udev/rules.d/` configurations).*

### 2. Headless CLI Mode (Automation & Scripts)

Switch GPU modes directly from shell scripts, login hooks, or Wayland keybindings without launching the UI:

```bash
# Switch to Hybrid (PRIME Offload) mode and reboot
sudo envytui set --mode hybrid

# Switch to Integrated (iGPU only) mode without rebooting
sudo envytui set --mode integrated --no-reboot

# Switch to NVIDIA (Max Performance) mode
sudo envytui set --mode nvidia
```

### 3. Check System & GPU Status

Inspect current GPU profile, driver status, and battery state (no root required):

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

## 🚦 Optimus Profiles Comparison

| Profile | GPU Allocation | Power Consumption | Dynamic Power Management | Recommended Use Case |
| :--- | :--- | :--- | :--- | :--- |
| **Integrated** | iGPU Only (NVIDIA blacklisted) | 🍃 Lowest (dGPU powered off) | N/A | Battery saver, travel, office work |
| **Hybrid** | iGPU Primary + dGPU PRIME Offload | ⚖️ Dynamic (Offload on demand) | `NVreg_DynamicPowerManagement=0x02` | Daily driving, Wayland compositors |
| **Nvidia** | dGPU Primary (Always active) | ⚡ Maximum Performance | `NVreg_DynamicPowerManagement=0x00` | Heavy gaming, CUDA, 3D rendering |

---

## 🤝 Contributing

Contributions are welcome! Feel free to open issues or submit Merge Requests on [GitLab](https://gitlab.com/karsterr/envytui).

1. Fork the project repository.
2. Create your feature branch (`git checkout -b feature/AmazingFeature`).
3. Commit your changes (`git commit -m 'Add some AmazingFeature'`).
4. Push to the branch (`git push origin feature/AmazingFeature`).
5. Open a Merge Request.

---

## 📄 License

Distributed under the **GNU General Public License v3.0**. See [`LICENSE`](LICENSE) for more details.
