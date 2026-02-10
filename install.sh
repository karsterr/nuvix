#!/usr/bin/env bash
# install.sh - Installer for envytui
# Checks dependencies, sets up directories, installs to /usr/local/share/envytui
set -euo pipefail

readonly INSTALL_DIR="/usr/local/share/envytui"
readonly BIN_LINK="/usr/local/bin/envytui"

# Colors for plain output (no gum dependency during install bootstrap)
RED='\033[0;31m'
GREEN='\033[0;32m'
BLUE='\033[0;34m'
YELLOW='\033[0;33m'
BOLD='\033[1m'
NC='\033[0m'

info()    { echo -e "${BLUE}${BOLD}[INFO]${NC}  $*"; }
success() { echo -e "${GREEN}${BOLD}[OK]${NC}    $*"; }
warn()    { echo -e "${YELLOW}${BOLD}[WARN]${NC}  $*"; }
error()   { echo -e "${RED}${BOLD}[ERROR]${NC} $*"; }
die()     { error "$*"; exit 1; }

# ---------------------------------------------------------------------------
# Package manager detection
# ---------------------------------------------------------------------------
detect_pkg_manager() {
    if command -v pacman &>/dev/null; then
        echo "pacman"
    elif command -v apt &>/dev/null; then
        echo "apt"
    elif command -v dnf &>/dev/null; then
        echo "dnf"
    elif command -v zypper &>/dev/null; then
        echo "zypper"
    else
        echo "unknown"
    fi
}

# Return the install command for a given package manager and package name.
pkg_install_hint() {
    local pkg_manager="$1"
    local pkg="$2"

    case "${pkg_manager}" in
        pacman)  echo "sudo pacman -S ${pkg}" ;;
        apt)     echo "sudo apt install ${pkg}" ;;
        dnf)     echo "sudo dnf install ${pkg}" ;;
        zypper)  echo "sudo zypper install ${pkg}" ;;
        *)       echo "(install '${pkg}' using your distribution's package manager)" ;;
    esac
}

# ---------------------------------------------------------------------------
# Dependency check
# ---------------------------------------------------------------------------
check_dependency() {
    local cmd="$1"
    local pkg="${2:-$1}"
    local pkg_manager="$3"

    if command -v "${cmd}" &>/dev/null; then
        success "${cmd} found: $(command -v "${cmd}")"
        return 0
    else
        error "${cmd} not found."
        echo -e "       Install it with: ${BOLD}$(pkg_install_hint "${pkg_manager}" "${pkg}")${NC}"
        return 1
    fi
}

check_all_deps() {
    local pkg_manager
    pkg_manager="$(detect_pkg_manager)"

    info "Checking dependencies..."
    info "Detected package manager: ${pkg_manager}"
    echo ""

    local missing=0

    check_dependency gum gum "${pkg_manager}"                                    || ((missing++))
    check_dependency envycontrol envycontrol "${pkg_manager}"                     || ((missing++))
    check_dependency powerprofilesctl power-profiles-daemon "${pkg_manager}"       || ((missing++))

    echo ""

    if ((missing > 0)); then
        die "${missing} missing dependency(ies). Install them and re-run this script."
    fi

    success "All dependencies satisfied."
}

# ---------------------------------------------------------------------------
# Install
# ---------------------------------------------------------------------------
do_install() {
    info "Installing envytui to ${INSTALL_DIR}..."

    sudo mkdir -p "${INSTALL_DIR}/lib"

    # Copy files
    sudo cp -v envytui.sh        "${INSTALL_DIR}/envytui.sh"
    sudo cp -v lib/state.sh      "${INSTALL_DIR}/lib/state.sh"
    sudo cp -v lib/gpu.sh        "${INSTALL_DIR}/lib/gpu.sh"
    sudo cp -v lib/power.sh      "${INSTALL_DIR}/lib/power.sh"

    # Make main script executable
    sudo chmod +x "${INSTALL_DIR}/envytui.sh"

    # Create symlink in PATH
    sudo ln -sf "${INSTALL_DIR}/envytui.sh" "${BIN_LINK}"

    echo ""
    success "Installed to ${INSTALL_DIR}"
    success "Symlinked ${BIN_LINK} -> ${INSTALL_DIR}/envytui.sh"
}

# ---------------------------------------------------------------------------
# Setup user state directory
# ---------------------------------------------------------------------------
setup_user_dirs() {
    local state_dir="${HOME}/.config/envytui"
    mkdir -p "${state_dir}"
    success "State directory ready: ${state_dir}"
}

# ---------------------------------------------------------------------------
# Print login hook instructions for detected shell
# ---------------------------------------------------------------------------
print_hook() {
    local user_shell
    user_shell="$(basename "${SHELL:-/bin/bash}")"

    echo ""
    info "Add the following lines to your shell's login profile to auto-launch on TTY1."
    echo ""

    # zsh hook
    if [[ "${user_shell}" == "zsh" ]]; then
        info "Detected shell: zsh (add to ~/.zprofile)"
    else
        info "For zsh users (add to ~/.zprofile):"
    fi
    echo ""
    echo -e "${BOLD}# --- envytui: session manager hook ---${NC}"
    echo -e "${BOLD}if [[ \$(tty) == /dev/tty1 && \$- == *i* ]]; then${NC}"
    echo -e "${BOLD}    envytui${NC}"
    echo -e "${BOLD}fi${NC}"
    echo -e "${BOLD}# --- end envytui ---${NC}"
    echo ""

    # bash hook
    if [[ "${user_shell}" == "bash" ]]; then
        info "Detected shell: bash (add to ~/.bash_profile)"
    else
        info "For bash users (add to ~/.bash_profile):"
    fi
    echo ""
    echo -e "${BOLD}# --- envytui: session manager hook ---${NC}"
    echo -e "${BOLD}if [[ \$(tty) == /dev/tty1 && \$- == *i* ]]; then${NC}"
    echo -e "${BOLD}    envytui${NC}"
    echo -e "${BOLD}fi${NC}"
    echo -e "${BOLD}# --- end envytui ---${NC}"
    echo ""

    info "This ensures envytui ONLY runs on TTY1 in interactive shells."
    info "SSH, SCP, and non-interactive sessions are unaffected."
}

# ===========================================================================
# Main
# ===========================================================================
main() {
    echo ""
    echo -e "${BOLD}${BLUE}╔══════════════════════════════════════╗${NC}"
    echo -e "${BOLD}${BLUE}║        envytui installer             ║${NC}"
    echo -e "${BOLD}${BLUE}║   NVIDIA Optimus Session Manager     ║${NC}"
    echo -e "${BOLD}${BLUE}╚══════════════════════════════════════╝${NC}"
    echo ""

    # Need sudo for installation
    if ! sudo -v; then
        die "sudo access is required for installation."
    fi

    check_all_deps
    echo ""
    do_install
    echo ""
    setup_user_dirs
    print_hook

    echo ""
    success "Installation complete! Run 'envytui' to launch."
}

main "$@"
