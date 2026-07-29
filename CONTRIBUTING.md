# Contributing to envytui

Thank you for your interest in contributing to **envytui**! We welcome bug reports, documentation updates, feature requests, and merge requests.

---

## ⛔ The Golden Rule: Zero External Dependencies

`envytui` was rewritten in C# 12 and .NET NativeAOT specifically to **eliminate all external dependencies** (such as `lspci`, `envycontrol`, `powerprofilesctl`, or subshell `bash` calls).

> **CRITICAL REQUIREMENT FOR ALL CONTRIBUTIONS:**
> Under **no circumstances** should new code invoke external CLI binaries via `Process.Start`, subshells, or shell scripts. All hardware detection, power status checks, and configuration logic MUST be implemented using:
> 1. Pure `sysfs` parsing via `ISysFsReader`.
> 2. Direct atomic filesystem operations via `IAtomicFileWriter`.
> 3. C# POSIX `[LibraryImport]` P/Invoke bindings.

---

## 🛠️ Development Setup & Building

### Prerequisites

- [.NET 8.0 SDK or .NET 10.0 SDK](https://dotnet.microsoft.com/download)
- Standard C build tools (`gcc` or `clang`) for NativeAOT compilation.
- Linux operating system with dual-GPU (Optimus) hardware or mock `sysfs` tree for testing.

### 1. Clone the Repository

```bash
git clone https://gitlab.com/karsterr/envytui.git
cd envytui
```

### 2. Local Debug Build & Test

You can build and test the project in JIT mode during development:

```bash
dotnet build src/EnvyTui/EnvyTui.csproj
dotnet run --project src/EnvyTui/EnvyTui.csproj -- status
```

### 3. NativeAOT Release Publishing

Before submitting a Merge Request, verify that the project compiles cleanly under **NativeAOT**:

```bash
dotnet publish src/EnvyTui/EnvyTui.csproj -c Release -r linux-x64 /p:PublishAot=true
```

The compiled standalone native binary will be generated at:
`src/EnvyTui/bin/Release/net10.0/linux-x64/publish/envytui`

Test the native executable:
```bash
./src/EnvyTui/bin/Release/net10.0/linux-x64/publish/envytui status
```

---

## 📐 Code Style & Architecture Guidelines

1. **NativeAOT Compatibility:** Avoid dynamic reflection (`Type.GetType()`, reflection-based JSON serialization, or dynamic proxies). All dependencies must be resolvable at compile time.
2. **Nullable Reference Types:** Maintain `#nullable enable` across all files. Do not ignore nullability warnings.
3. **Immutability:** Use C# `record` types (`GpuDeviceInfo`, `PowerSupplyInfo`) for domain data transfers.
4. **Dependency Injection:** Always inject interfaces (`ISysFsReader`, `IGpuDetector`, `IConfigWriter`) into constructors rather than hardcoding static dependencies. This preserves unit testing capability.

---

## 🔀 Merge Request (MR) Guidelines

1. **Fork the Repository:** Create a feature branch off `main` (e.g. `feature/support-custom-path` or `fix/sysfs-parser-edge-case`).
2. **Commit Messages:** Write clear, concise commit messages following Conventional Commits where possible:
   ```text
   feat(sysfs): add support for secondary 3D controllers
   fix(atomic): handle read-only filesystem gracefully
   docs(readme): update NativeAOT build instructions
   ```
3. **Test on Hardware:** Test your changes on real NVIDIA Optimus hardware or verify using overridden `OptimusConfigPathOptions` test paths.
4. **Submit Merge Request:** Open an MR against the `main` branch with a description of the changes and motivation.

Thank you for helping make `envytui` the best GPU manager for Linux!
