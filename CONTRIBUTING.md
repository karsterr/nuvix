# Contributing to nuvix

Thank you for your interest in contributing to **nuvix**! We welcome bug reports, documentation updates, feature requests, and pull requests on [GitHub](https://github.com/karsterr/nuvix).

---

## Core Design Principle: Direct Kernel Interfaces

`nuvix` was built in C# and .NET NativeAOT to **eliminate external CLI wrappers** for hardware detection and configuration management (no `lspci`, `envycontrol`, `powerprofilesctl`, or `gum` dependencies).

> **REQUIREMENT FOR ALL CONTRIBUTIONS:**
> All hardware discovery, power status checks, and configuration writes MUST use:
> 1. Pure `sysfs` reads via `ISysFsReader`.
> 2. Direct atomic filesystem writes via `IAtomicFileWriter` (with disk flush).
> 3. NativeAOT-compatible `[LibraryImport]` P/Invoke bindings where POSIX syscalls (such as `geteuid`) are appropriate.
>
> *(The sole exception is optional graceful reboot via `ISystemRebooter` / `systemctl reboot`, so desktop sessions and services shut down cleanly.)*

---

## Development Setup & Building

### Prerequisites

- [.NET 10.0 SDK](https://dotnet.microsoft.com/download) (or `.NET 8.0 SDK` with `-p:NuvixTargetFramework=net8.0` for local build/test)
- Native C/C++ build tools (`clang` or `gcc` + `zlib` dev headers) for NativeAOT compilation
- Linux operating system (real NVIDIA Optimus hardware or automated mock `sysfs` tests)

### 1. Clone the Repository

```bash
git clone https://github.com/karsterr/nuvix.git
cd nuvix
```

### 2. Local Debug Build & Unit Tests

```bash
dotnet build Nuvix.sln
dotnet test Nuvix.sln
dotnet run --project src/Nuvix/Nuvix.csproj -- status
```

### 3. NativeAOT Release Publishing

Before submitting a Pull Request, verify that the project publishes cleanly under **NativeAOT**:

```bash
dotnet publish src/Nuvix/Nuvix.csproj -c Release -r linux-x64
```

The compiled standalone native binary will be generated at:
`src/Nuvix/bin/Release/net10.0/linux-x64/publish/nuvix`

Verify the native executable:

```bash
./src/Nuvix/bin/Release/net10.0/linux-x64/publish/nuvix status
```

---

## Code Style & Architecture Guidelines

1. **NativeAOT Compatibility:** Avoid dynamic reflection (`Assembly.GetTypes()`, reflection-based serialization, or dynamic proxies). Keep all DI registrations compile-time resolvable.
2. **Nullable Reference Types:** Keep `<Nullable>enable</Nullable>` clean with zero warnings.
3. **Immutability:** Use C# `record` types (`GpuDeviceInfo`, `PowerSupplyInfo`) for domain data models.
4. **Dependency Injection & Testability:** Inject interfaces (`ISysFsReader`, `IGpuDetector`, `IConfigWriter`, `ISystemRebooter`) into constructors and add unit tests in `tests/Nuvix.Tests/`.
5. **Markup Safety:** Escape all dynamic strings (especially exception messages and `sysfs` attributes) with `Markup.Escape(...)` before passing to `Spectre.Console`.
6. **Language Consistency:** Write all code, comments, logs, and exception messages in clear English.

---

## Pull Request Guidelines

1. **Fork the Repository:** Create a feature branch off `main` (e.g. `feat/support-custom-path` or `fix/sysfs-parser-edge-case`).
2. **Commit Messages:** Follow Conventional Commits where possible:
   ```text
   feat(sysfs): add support for secondary 3D controllers
   fix(atomic): handle read-only filesystem gracefully
   test(xorg): cover non-zero PCI domain formatting
   ```
3. **Run Tests:** Verify `dotnet test Nuvix.sln` passes locally and CI is green.
4. **Submit Pull Request:** Open a PR against `main` on [GitHub](https://github.com/karsterr/nuvix/pulls) describing the motivation and changes.

Thank you for helping make `nuvix` a reliable GPU session manager for Linux!
