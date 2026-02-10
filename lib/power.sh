#!/usr/bin/env bash
# envytui - lib/power.sh
# Wrapper around powerprofilesctl for power profile management

# Set the power profile.
# Usage: power_set_profile PROFILE
#   PROFILE: "power-saver" or "performance"
power_set_profile() {
    local profile="$1"

    case "${profile}" in
        power-saver|performance|balanced)
            sudo powerprofilesctl set "${profile}"
            ;;
        *)
            echo "power_set_profile: unknown profile '${profile}' (expected power-saver|performance|balanced)" >&2
            return 1
            ;;
    esac
}

# Query the current power profile.
power_get_profile() {
    powerprofilesctl get 2>/dev/null
}

# Convenience: set the power profile that corresponds to a user-facing profile.
# Usage: power_apply_profile PROFILE
#   PROFILE: "battery" -> power-saver, "performance" -> performance, "max" -> performance
power_apply_profile() {
    local profile="$1"

    case "${profile}" in
        battery)
            power_set_profile power-saver
            ;;
        performance|max)
            power_set_profile performance
            ;;
        *)
            echo "power_apply_profile: unknown profile '${profile}'" >&2
            return 1
            ;;
    esac
}

# Detect the AC adapter sysfs path dynamically.
# Scans /sys/class/power_supply/*/type for entries with type "Mains".
# Returns the path to the first AC adapter found, or empty string if none.
power_find_ac_adapter() {
    local supply_dir
    for supply_dir in /sys/class/power_supply/*/; do
        if [[ -f "${supply_dir}type" ]]; then
            local supply_type
            supply_type="$(cat "${supply_dir}type" 2>/dev/null)"
            if [[ "${supply_type}" == "Mains" ]]; then
                echo "${supply_dir}"
                return 0
            fi
        fi
    done
    return 1
}

# Check if AC power is connected.
# Returns 0 if on AC, 1 if on battery, 2 if AC adapter not found.
power_check_ac() {
    local adapter_path
    adapter_path="$(power_find_ac_adapter)" || {
        echo "power_check_ac: [WARNING] No AC adapter found in /sys/class/power_supply/" >&2
        return 2
    }

    local ac_status
    ac_status="$(cat "${adapter_path}online" 2>/dev/null)"
    [[ "${ac_status}" == "1" ]]
}
