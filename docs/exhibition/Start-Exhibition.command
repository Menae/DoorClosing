#!/bin/bash
set -u
cd -- "$(dirname -- "$0")" || exit 1
app="$PWD/Homecoming.app"
if [ ! -d "$app" ]; then
    printf '%s\n' 'Extract the whole ZIP before starting the exhibition.' >&2
    exit 1
fi

watchdir="$(mktemp -d "${TMPDIR:-/tmp}/homecoming-exhibition.XXXXXXXX")" || exit 1
marker="$watchdir/owner-quit"
cleanup() {
    rm -f -- "$marker"
    rmdir -- "$watchdir"
}
trap cleanup EXIT
trap 'exit 1' HUP INT TERM

while :; do
    # LaunchServices supplies the standard macOS opening and security checks.
    if ! open -W -n "$app" --args -exhibition-quit-marker "$marker" "$@"; then
        printf '%s\n' 'macOS reported a launch error. If it repeats, press Control-C and see README.txt.' >&2
    fi
    [ -f "$marker" ] && exit 0
    printf '%s\n' 'Exhibition closed unexpectedly. Restarting in three seconds...'
    sleep 3
done
