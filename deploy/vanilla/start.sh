#!/usr/bin/env bash
# Run from the extracted bundle. Only the front door needs a public UDP port.
set -euo pipefail
umask 077
cd -- "$(dirname -- "$0")"
root="$PWD"
die() { printf 'vanilla: %s\n' "$*" >&2; exit 2; }
[[ $# == 0 ]] || die "Use the environment variables in README.md, not command arguments."
bind=${BIND_ADDR:-127.0.0.1}
port=${PORT:-24642}
backend=${BACKEND_PORT:-24643}
[[ "$bind" == 127.0.0.1 || -n "${ALLOW_IPS:-}" ]] || die "Set ALLOW_IPS to your friends' IPv4 addresses."
flags=(-listen "$bind:$port" -allow "${ALLOW_IPS:-127.0.0.1}")
if [[ "${USE_SYSTEMD:-0}" == 1 ]]; then
    flags+=(-systemd -quit-after 15s)
fi
[[ -x "$root/vanilla-edge" ]] || die "Make vanilla-edge executable first (chmod +x vanilla-edge)."
if [[ -n "${RELAY_UPSTREAM:-}" ]]; then
    [[ -z "${GAME_DIR:-}${IMPORT_DIR:-}${RECOVER_FROM:-}${EXPORT_TO:-}" && "${PREPARE_ONLY:-0}" == 0 && "${PLAYABLE_OWNER:-false}" == false ]] || die "A relay must not be configured with a game or save."
    exec "$root/vanilla-edge" "${flags[@]}" -upstream "$RELAY_UPSTREAM"
fi
case "${PLAYABLE_OWNER:-false}" in
    true) [[ "${MIN_CABINS:-0}" =~ ^[0-6]$ ]] || die "A playable owner leaves room for at most six guest cabins." ;;
    false) ;;
    *) die "Use PLAYABLE_OWNER=true or false." ;;
esac
if [[ -v EXPORT_TO ]]; then
    [[ "$EXPORT_TO" == /* && "${STATE_DIR:-}" == /* && "${PREPARE_ONLY:-0}" == 0 &&
       -z "${RECOVER_FROM:-}${IMPORT_DIR:-}${IMPORT_SLOT:-}${IMPORT_DAY:-}${REBUILD_INFO:-}${FARM_NAME:-}${FARM_TYPE:-}" ]] ||
        die "Use an absolute EXPORT_TO and offline STATE_DIR without farm or import options."
    exec dotnet "$root/host/Unified.VanillaHost.dll" --export --state "$STATE_DIR" --output "$EXPORT_TO"
fi
if [[ -n "${RECOVER_FROM:-}" ]]; then
    [[ "$RECOVER_FROM" == /* && "${STATE_DIR:-}" == /* && -z "${IMPORT_DIR:-}${IMPORT_SLOT:-}${IMPORT_DAY:-}${REBUILD_INFO:-}${FARM_NAME:-}${FARM_TYPE:-}" ]] ||
        die "Use an absolute RECOVER_FROM and new STATE_DIR without farm or import options."
    exec dotnet "$root/host/Unified.VanillaHost.dll" --prepare --state "$STATE_DIR" \
        --recover-from "$RECOVER_FROM" --playable-owner "${PLAYABLE_OWNER:-false}"
fi
game=${GAME_DIR:?Set GAME_DIR to an absolute path to your own installation}
state=${STATE_DIR:-"$HOME/.local/share/stardew-vanilla/farm"}
[[ "$game" == /* && "$state" == /* ]] || die "Use absolute paths for GAME_DIR and STATE_DIR."
[[ -r "$game/Stardew Valley.dll" && -d "$game/Content" ]] || die "GAME_DIR must contain Stardew Valley.dll and Content/."
[[ -f "$root/host/Unified.VanillaHost.dll" && -f "$root/host/liblwjgl_lz4.so" ]] || die "Install the full Linux server bundle."
command -v dotnet >/dev/null || die "Install .NET 8 runtime first."
farm=()
if [[ -n "${IMPORT_DIR:-}" ]]; then
    [[ "$IMPORT_DIR" == /* && -z "${FARM_NAME:-}" ]] || die "Use an absolute IMPORT_DIR without FARM_NAME."
    farm=(--import "$IMPORT_DIR")
    if [[ -n "${IMPORT_SLOT:-}" ]]; then farm+=(--import-slot "$IMPORT_SLOT"); fi
    farm+=(--import-day "${IMPORT_DAY:-current}" --rebuild-info "${REBUILD_INFO:-false}")
    if [[ "${PREPARE_ONLY:-0}" == 1 ]]; then
        exec dotnet "$root/host/Unified.VanillaHost.dll" --prepare --state "$state" --playable-owner "${PLAYABLE_OWNER:-false}" "${farm[@]}"
    fi
elif [[ -n "${IMPORT_SLOT:-}${IMPORT_DAY:-}${REBUILD_INFO:-}" || "${PREPARE_ONLY:-0}" != 0 ]]; then
    die "Save preparation and selection require IMPORT_DIR."
elif [[ -n "${FARM_NAME:-}" || ! -f "$state/.farm-slot" ]]; then
    [[ "${PLAYABLE_OWNER:-false}" != true ]] || die "Use PLAYABLE_OWNER with an imported or existing farm."
    farm=(--new-farm "${FARM_NAME:-Acorn}" --cabins "${CABINS:-2}" --farm-type "${FARM_TYPE:-Standard}")
fi
export SDL_VIDEODRIVER=offscreen SDL_AUDIODRIVER=dummy ALSOFT_DRIVERS=null
export EGL_PLATFORM=surfaceless LIBGL_ALWAYS_SOFTWARE=1 LP_NUM_THREADS=1
export DOTNET_GCConserveMemory=5 DOTNET_CLI_TELEMETRY_OPTOUT=1
export LD_LIBRARY_PATH="$root/host${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
exec "$root/vanilla-edge" "${flags[@]}" -upstream "127.0.0.1:$backend" -- \
    dotnet "$root/host/Unified.VanillaHost.dll" --game "$game" --state "$state" \
    --port "$backend" --empty-mode "${EMPTY_MODE:-pause}" --idle-exit "${IDLE_SECONDS:-300}" \
    --playable-owner "${PLAYABLE_OWNER:-false}" \
    --min-cabins "${MIN_CABINS:-0}" --relocate-debris "${RELOCATE_DEBRIS:-false}" "${farm[@]}"
