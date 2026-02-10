#!/usr/bin/env bash
# envytui - lib/state.sh
# State file management: read, write, clear
# State format: "STATUS:MODE" where STATUS is PENDING|READY and MODE is battery|performance

readonly STATE_DIR="${HOME}/.config/envytui"
readonly STATE_FILE="${STATE_DIR}/state"

# Ensure the state directory exists
state_init() {
    mkdir -p "${STATE_DIR}"
}

# Read the current state file.
# Returns the raw contents (e.g. "READY:battery") or empty string if none.
# Exit code 0 if state exists, 1 if not.
state_read() {
    if [[ -f "${STATE_FILE}" ]]; then
        cat "${STATE_FILE}"
        return 0
    fi
    return 1
}

# Parse the status portion (PENDING or READY) from the state.
state_get_status() {
    local state
    state="$(state_read)" || return 1
    echo "${state%%:*}"
}

# Parse the mode portion (battery or performance) from the state.
state_get_mode() {
    local state
    state="$(state_read)" || return 1
    echo "${state#*:}"
}

# Write a new state. Usage: state_write STATUS MODE
# Example: state_write READY battery
state_write() {
    local status="$1"
    local mode="$2"

    if [[ -z "${status}" || -z "${mode}" ]]; then
        echo "state_write: requires STATUS and MODE arguments" >&2
        return 1
    fi

    # Validate inputs
    if [[ "${status}" != "PENDING" && "${status}" != "READY" ]]; then
        echo "state_write: STATUS must be PENDING or READY, got '${status}'" >&2
        return 1
    fi
    if [[ "${mode}" != "battery" && "${mode}" != "performance" && "${mode}" != "max" ]]; then
        echo "state_write: MODE must be battery, performance, or max, got '${mode}'" >&2
        return 1
    fi

    state_init
    echo "${status}:${mode}" > "${STATE_FILE}"
}

# Delete the state file.
state_clear() {
    rm -f "${STATE_FILE}"
}
