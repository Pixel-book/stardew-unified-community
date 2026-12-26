#!/usr/bin/env bash
# Use a private directory owned by this account, outside the application.
set -euo pipefail
umask 077
if [[ $EUID == 0 ]]; then echo "Run as a regular Linux user." >&2; exit 2; fi
cd -- "$(dirname -- "$0")"
config="${PANEL_HOME:-$HOME/.local/share/unified-community/panel}/config.json"
if [[ ! -f "$config" ]]; then
    if [[ -z "${GAME_DIR:-}" ]]; then read -r -p 'Stardew Valley 1.6.15 game directory: ' GAME_DIR; fi
    read -r -s -p 'Set the owner password (12 or more characters): ' password
    echo >&2
    printf '%s\n' "$password" | ./vanilla-panel -config "$config" -init -game "$GAME_DIR" \
      -listen "${PANEL_LISTEN:-127.0.0.2:8462}" -lan "${PANEL_LAN:-127.0.0.0/8}" -first-port "${FIRST_PORT:-24642}"
    unset password
elif [[ -n "${PANEL_LISTEN:-}${PANEL_LAN:-}${FIRST_PORT:-}" ]]; then
    echo "This panel already has a private config.json. No network settings were changed." >&2
    exit 2
fi
exec ./vanilla-panel -config "$config" "$@"
