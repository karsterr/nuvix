# Contributing to envytui

Thanks for considering contributing to envytui. This document covers the process for reporting bugs, suggesting features, and submitting code changes.

## Reporting Bugs

1. Check [existing issues](https://github.com/karsterr/envytui/issues) to see if it's already reported.
2. Open a new issue using the **Bug Report** template.
3. Include your hardware info (CPU, GPU, laptop model), distro, kernel version, and versions of envycontrol and gum.
4. Paste any relevant terminal output or error messages.

## Suggesting Features

1. Open a new issue using the **Feature Request** template.
2. Describe the use case and why the feature would be useful.
3. If you have a proposed implementation, include it.

## Development Setup

### Prerequisites

- bash 4.0+
- [gum](https://github.com/charmbracelet/gum)
- [envycontrol](https://github.com/bayasdev/envycontrol)
- [powerprofilesctl](https://gitlab.freedesktop.org/upower/power-profiles-daemon) (power-profiles-daemon)
- [ShellCheck](https://github.com/koalaman/shellcheck)

### Clone and run

```bash
git clone https://github.com/karsterr/envytui.git
cd envytui
# Run directly without installing
bash envytui.sh
```

### Linting

All shell scripts must pass ShellCheck with no warnings at the `warning` severity level:

```bash
shellcheck --severity=warning envytui.sh lib/*.sh install.sh
```

This check runs automatically on every push and PR via GitHub Actions.

## Code Style

- Use `set -euo pipefail` in all scripts.
- Use `local` for function variables.
- Use `readonly` for constants.
- Quote all variable expansions (`"${var}"`, not `$var`).
- Use `[[ ]]` for conditionals, not `[ ]`.
- Use meaningful function names with a module prefix (e.g., `gpu_set_mode`, `power_check_ac`).
- Add comments for non-obvious logic.
- Keep lines under 100 characters where reasonable.

## Pull Request Process

1. **Fork** the repository and create a branch from `main`.
2. **Make your changes** in focused, logical commits.
3. **Run ShellCheck** locally and fix any warnings.
4. **Test on hardware** if your change affects GPU switching, power management, or system detection.
5. **Open a PR** against `main` using the PR template.
6. **Wait for review** -- PRs require CI to pass (ShellCheck) and at least one approval.

### Commit Messages

Use clear, descriptive commit messages. Conventional commit format is encouraged but not required:

```
feat: add support for nvidia-only mode
fix: handle missing AC adapter gracefully
docs: add troubleshooting section to README
refactor: extract GPU detection into separate functions
```

## Questions?

Open a [discussion](https://github.com/karsterr/envytui/discussions) or an issue. We're happy to help.
