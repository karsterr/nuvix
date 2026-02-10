#!/usr/bin/env bash
# envytui - lib/gpu.sh
# GPU detection and envycontrol wrapper for NVIDIA Optimus laptops

# ---------------------------------------------------------------------------
# GPU detection helpers (via lspci)
# ---------------------------------------------------------------------------

# Detect the integrated GPU name from lspci.
# Looks for VGA-class devices from AMD or Intel (non-NVIDIA).
gpu_detect_igpu() {
    local line
    line="$(lspci -mm 2>/dev/null \
        | grep -i 'VGA\|3D\|Display' \
        | grep -iv 'nvidia' \
        | head -n 1)"

    if [[ -n "${line}" ]]; then
        # Extract the device name (4th quoted field in lspci -mm output)
        echo "${line}" | sed 's/.*"\([^"]*\)".*/\1/' | tail -n 1
    else
        echo "Unknown iGPU"
    fi
}

# Detect the discrete NVIDIA GPU name from lspci.
gpu_detect_dgpu() {
    local line
    line="$(lspci -mm 2>/dev/null \
        | grep -i 'VGA\|3D\|Display' \
        | grep -i 'nvidia' \
        | head -n 1)"

    if [[ -n "${line}" ]]; then
        echo "${line}" | sed 's/.*"\([^"]*\)".*/\1/' | tail -n 1
    else
        echo "Unknown dGPU"
    fi
}

# Get a short summary string of detected GPUs.
# Example: "AMD Cezanne + NVIDIA GeForce RTX 3060 Mobile"
gpu_detect_summary() {
    local igpu dgpu
    igpu="$(gpu_detect_igpu)"
    dgpu="$(gpu_detect_dgpu)"
    echo "${igpu} + ${dgpu}"
}

# ---------------------------------------------------------------------------
# envycontrol wrapper
# ---------------------------------------------------------------------------

# Set GPU mode via envycontrol.
# Usage: gpu_set_mode MODE
#   MODE: "integrated", "hybrid", or "nvidia"
gpu_set_mode() {
    local mode="$1"
    local output
    local rc=0

    case "${mode}" in
        integrated|hybrid|nvidia)
            output="$(sudo envycontrol -s "${mode}" 2>&1)" || rc=$?
            ;;
        *)
            echo "gpu_set_mode: unknown mode '${mode}' (expected integrated|hybrid|nvidia)" >&2
            return 1
            ;;
    esac

    if [[ ${rc} -ne 0 ]]; then
        # When in integrated mode, the Nvidia GPU is powered off and invisible
        # to the PCI bus. envycontrol errors with "Could not find Nvidia GPU"
        # but still writes the config files that take effect on next reboot.
        # This is expected behavior on any Optimus laptop — treat as a warning.
        if echo "${output}" | grep -qi "could not find nvidia gpu"; then
            echo "gpu_set_mode: [WARNING] Nvidia GPU not visible (expected in integrated mode)" >&2
            echo "gpu_set_mode: Config written — will take effect after reboot." >&2
            return 0
        fi

        # Any other error is a real failure
        echo "gpu_set_mode: envycontrol failed (exit ${rc}):" >&2
        echo "${output}" >&2
        return 1
    fi

    # Print envycontrol's success output
    echo "${output}"
}

# Query the current GPU mode from envycontrol.
gpu_get_mode() {
    envycontrol --query 2>/dev/null
}

# Convenience: set the GPU mode that corresponds to a user-facing profile.
# Usage: gpu_apply_profile PROFILE
#   PROFILE: "battery" -> integrated, "performance" -> hybrid, "max" -> nvidia
gpu_apply_profile() {
    local profile="$1"

    case "${profile}" in
        battery)
            gpu_set_mode integrated
            ;;
        performance)
            gpu_set_mode hybrid
            ;;
        max)
            gpu_set_mode nvidia
            ;;
        *)
            echo "gpu_apply_profile: unknown profile '${profile}'" >&2
            return 1
            ;;
    esac
}
