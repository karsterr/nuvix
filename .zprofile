# --- envytui: session manager hook ---
# Add this to ~/.zprofile (zsh) or ~/.bash_profile (bash)
if [[ $(tty) == /dev/tty1 && $- == *i* ]]; then
    envytui
fi
# --- end envytui ---
