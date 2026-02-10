#!/usr/bin/env bash
# envytui.sh - Main dispatcher for envytui session manager
# TUI session manager for NVIDIA Optimus laptops
# Dependencies: gum, envycontrol, powerprofilesctl, lspci
set -euo pipefail

# ---------------------------------------------------------------------------
# Resolve script location and source libraries
# ---------------------------------------------------------------------------
SCRIPT_DIR="$(cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")" && pwd)"
source "${SCRIPT_DIR}/lib/state.sh"
source "${SCRIPT_DIR}/lib/gpu.sh"
source "${SCRIPT_DIR}/lib/power.sh"

# ---------------------------------------------------------------------------
# Color constants
# ---------------------------------------------------------------------------
readonly GREEN="#00FF00"
readonly RED="#FF0000"
readonly BLUE="#00BFFF"
readonly YELLOW="#FFD700"
readonly DIM="#888888"
readonly BORDER_STYLE="rounded"



# ---------------------------------------------------------------------------
# Helper: styled banners
# ---------------------------------------------------------------------------
banner_success() {
    gum style \
        --border "${BORDER_STYLE}" \
        --border-foreground "${GREEN}" \
        --foreground "${GREEN}" \
        --padding "1 3" \
        --bold \
        "$@"
}

banner_error() {
    gum style \
        --border "${BORDER_STYLE}" \
        --border-foreground "${RED}" \
        --foreground "${RED}" \
        --padding "1 3" \
        --bold \
        "$@"
}

banner_info() {
    gum style \
        --border "${BORDER_STYLE}" \
        --border-foreground "${BLUE}" \
        --foreground "${BLUE}" \
        --padding "1 3" \
        --bold \
        "$@"
}

# ---------------------------------------------------------------------------
# Helper: profile label with color context
# ---------------------------------------------------------------------------
profile_label() {
    local mode="$1"
    case "${mode}" in
        battery)      echo "Battery (Integrated + Power Save)" ;;
        performance)  echo "Performance (Hybrid + Performance)" ;;
        max)          echo "Max (dGPU Only + Performance)" ;;
        *)            echo "${mode}" ;;
    esac
}

# ---------------------------------------------------------------------------
# Status dashboard: show current GPU, power, and AC info
# ---------------------------------------------------------------------------
phase_dashboard() {
    local gpu_mode power_profile ac_status
    local igpu dgpu

    # Gather system info (failures are non-fatal)
    gpu_mode="$(gpu_get_mode 2>/dev/null || echo "unknown")"
    power_profile="$(power_get_profile 2>/dev/null || echo "unknown")"
    igpu="$(gpu_detect_igpu 2>/dev/null || echo "unknown")"
    dgpu="$(gpu_detect_dgpu 2>/dev/null || echo "unknown")"

    if power_check_ac 2>/dev/null; then
        ac_status="Connected"
    else
        ac_status="Battery"
    fi

    # Build the dashboard
    local header
    header="$(gum style \
        --foreground "${BLUE}" \
        --bold \
        "envytui - Session Manager")"

    local info_block
    info_block="$(gum style \
        --foreground "${DIM}" \
        "iGPU:   ${igpu}" \
        "dGPU:   ${dgpu}" \
        "Mode:   ${gpu_mode}" \
        "Power:  ${power_profile}" \
        "AC:     ${ac_status}")"

    gum style \
        --border "${BORDER_STYLE}" \
        --border-foreground "${BLUE}" \
        --padding "1 3" \
        "${header}" \
        "" \
        "${info_block}" >&2

    echo "" >&2
}

# ---------------------------------------------------------------------------
# Phase 1 — Validation: check for READY state (post-reboot)
# ---------------------------------------------------------------------------
phase_validate() {
    local state status mode

    state="$(state_read)" || return 1  # no state file -> move to selection

    status="$(state_get_status)"
    mode="$(state_get_mode)"

    if [[ "${status}" == "READY" ]]; then
        local mode_label
        mode_label="$(profile_label "${mode}")"

        banner_success \
            "envytui" \
            "" \
            "Mode applied successfully!" \
            "Active: ${mode_label}"

        state_clear
        exit 0
    fi

    # If state is PENDING, something went wrong (reboot didn't complete?)
    # Clear it and fall through to selection.
    if [[ "${status}" == "PENDING" ]]; then
        banner_error \
            "envytui" \
            "" \
            "Previous mode change did not complete." \
            "State has been reset."
        state_clear
    fi
}

# ---------------------------------------------------------------------------
# Phase 2 — Selection: present the gum chooser
# ---------------------------------------------------------------------------
phase_select() {
    # Show the status dashboard
    phase_dashboard

    local choice
    choice=$(gum choose \
        --cursor.foreground "${BLUE}" \
        --item.foreground "${GREEN}" \
        --selected.foreground "${GREEN}" \
        --header "Select a GPU/power profile:" \
        "Battery      -- iGPU only, dGPU off, power-saver" \
        "Performance  -- iGPU + dGPU hybrid, full performance" \
        "Max          -- dGPU only, maximum GPU performance" \
        "Skip         -- No changes, continue to desktop")

    case "${choice}" in
        Battery*)
            echo "battery"
            ;;
        Performance*)
            echo "performance"
            ;;
        Max*)
            echo "max"
            ;;
        Skip*|"")
            echo "skip"
            ;;
    esac
}

# ---------------------------------------------------------------------------
# Phase 3 — Action: apply the selected profile
# ---------------------------------------------------------------------------
phase_action() {
    local mode="$1"

    # Performance and Max modes require AC power
    if [[ "${mode}" == "performance" || "${mode}" == "max" ]]; then
        if ! power_check_ac; then
            local mode_label
            mode_label="$(profile_label "${mode}")"
            banner_error \
                "envytui - AC Power Required" \
                "" \
                "${mode_label} requires AC power." \
                "Please plug in your charger and try again."
            exit 1
        fi
    fi

    local mode_label
    mode_label="$(profile_label "${mode}")"

    banner_info \
        "envytui" \
        "" \
        "Applying profile: ${mode_label}" \
        "This will change GPU and power settings..."

    echo ""

    # Apply GPU mode with spinner feedback
    if ! gum spin \
        --spinner dot \
        --title "Setting GPU mode..." \
        --spinner.foreground "${BLUE}" \
        -- bash -c "source '${SCRIPT_DIR}/lib/gpu.sh' && gpu_apply_profile '${mode}'"; then
        banner_error \
            "envytui - GPU Error" \
            "" \
            "Failed to set GPU mode via envycontrol." \
            "" \
            "Troubleshooting:" \
            "  - Check sudo permissions" \
            "  - Run 'sudo envycontrol -s <mode>' manually to debug" \
            "  - See: https://github.com/karsterr/envytui#troubleshooting"
        exit 1
    fi

    # Apply power profile with spinner feedback
    if ! gum spin \
        --spinner dot \
        --title "Setting power profile..." \
        --spinner.foreground "${BLUE}" \
        -- bash -c "source '${SCRIPT_DIR}/lib/power.sh' && power_apply_profile '${mode}'"; then
        banner_error \
            "envytui - Power Error" \
            "" \
            "Failed to set power profile via powerprofilesctl." \
            "" \
            "Troubleshooting:" \
            "  - Check sudo permissions" \
            "  - Run 'powerprofilesctl set <profile>' manually to debug" \
            "  - Ensure power-profiles-daemon is running"
        exit 1
    fi
}

# ---------------------------------------------------------------------------
# Phase 4 — Reboot: confirm, write state, countdown, reboot
# ---------------------------------------------------------------------------
phase_reboot() {
    local mode="$1"
    local mode_label
    mode_label="$(profile_label "${mode}")"

    echo ""

    # Confirm before reboot
    if ! gum confirm \
        --prompt.foreground "${YELLOW}" \
        --selected.background "${BLUE}" \
        "Apply '${mode_label}' and reboot now?"; then
        banner_info \
            "envytui" \
            "" \
            "Reboot cancelled." \
            "Changes will NOT take effect until you reboot manually."
        exit 0
    fi

    # Write state so post-reboot Phase 1 picks it up
    state_write READY "${mode}"

    banner_info \
        "envytui" \
        "" \
        "Profile '${mode_label}' applied." \
        "System will reboot in 5 seconds..." \
        "" \
        "Press Ctrl+C to cancel."

    echo ""

    # 5-second escape hatch with visible countdown
    if gum spin \
        --spinner dot \
        --title "Rebooting in 5 seconds... (Ctrl+C to cancel)" \
        --spinner.foreground "${RED}" \
        -- sleep 5; then
        sudo reboot
    else
        # User cancelled
        banner_info \
            "envytui" \
            "" \
            "Reboot cancelled." \
            "State file preserved — reboot manually to complete."
        exit 0
    fi
}

# ===========================================================================
# Main
# ===========================================================================
main() {
    # Ensure state directory exists
    state_init

    # Phase 1: Check if we're returning from a reboot with READY state
    # This path needs NO sudo — just reads state, shows banner, clears file.
    phase_validate || true

    # Phase 2: No state -> present selection with dashboard
    local mode
    mode="$(phase_select)"

    # Handle skip — no sudo needed, just exit cleanly
    if [[ "${mode}" == "skip" ]]; then
        banner_success \
            "envytui" \
            "" \
            "Skipped. No changes made."
        exit 0
    fi

    # sudo is only needed from here on (envycontrol, powerprofilesctl, reboot)
    banner_info \
        "envytui - Authorization" \
        "" \
        "Applying '$(profile_label "${mode}")' requires root privileges." \
        "You will be prompted for your password."
    echo ""

    if ! sudo -v; then
        banner_error \
            "envytui - Permission Denied" \
            "" \
            "sudo authentication failed." \
            "Cannot apply profile without root privileges."
        exit 1
    fi

    # Keep sudo alive in the background for the duration of the session
    # so the user isn't prompted again during envycontrol/powerprofilesctl/reboot
    (while true; do sudo -n true; sleep 50; kill -0 "$$" 2>/dev/null || exit; done) &

    # Phase 3: Apply the profile
    phase_action "${mode}"

    # Phase 4: Confirm and reboot
    phase_reboot "${mode}"
}

main "$@"
