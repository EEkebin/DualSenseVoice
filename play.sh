#!/bin/sh
# One launcher for macOS and Linux. Never install packages or request root.
set -eu
umask 077
version=v0.3.1
case "$(uname -s)-$(uname -m)" in
    Darwin-arm64) rid=osx-arm64; hash=81a1d39c27535d5188992dbb3e023c348c1b0f9c85f2db99daeb664e2803f7f4 ;;
    Darwin-x86_64) rid=osx-x64; hash=2c5d016b4ae5b95cbbfefe69a874ed45fbc7669b92484f48fa7407e1dba4a225 ;;
    Linux-x86_64) rid=linux-x64; hash=0c90ce7dc4aa67c5852665a71f52aa38ce479f7ac710ff9108311b84e59288ee ;;
    Linux-aarch64|Linux-arm64) rid=linux-arm64; hash=81b08cef4f1ac68dc9eea6c8fe59538daa0a7fbd8e98a4bf2ab8ceb3d2799160 ;;
    *) echo "Requires macOS or glibc Linux on arm64 or x86_64." >&2; exit 1 ;;
esac

digest() {
    if command -v sha256sum >/dev/null 2>&1; then
        sha256sum "$1" | awk '{print $1}'
    else
        shasum -a 256 "$1" | awk '{print $1}'
    fi
}
dir="${XDG_CACHE_HOME:-$HOME/.cache}/dualsense-voice/$version"
name=dualsense-voice-$rid
app="$dir/$name"
mkdir -p "$dir"
if [ ! -f "$app" ] || [ "$(digest "$app")" != "$hash" ]; then
    tmp=$(mktemp "$dir/.download.XXXXXXXX")
    trap 'rm -f "$tmp"' EXIT
    echo "Downloading DualSense Voice $version ($rid)..." >&2
    curl -fLSs --proto '=https' --proto-redir '=https' \
      "https://github.com/EEkebin/DualSenseVoice/releases/download/$version/$name" -o "$tmp"
    if [ "$(digest "$tmp")" != "$hash" ]; then
        echo "Download checksum mismatch. Stopping." >&2
        exit 1
    fi
    chmod 700 "$tmp"
    mv -f "$tmp" "$app"
    trap - EXIT
fi
case "$rid" in
    linux-*)
        if [ ! -x /usr/bin/aplay ] || ! (command -v espeak-ng || command -v espeak) >/dev/null 2>&1; then
            echo "For Linux playback, install alsa-utils and espeak-ng with your package manager." >&2
        fi ;;
esac
# A curl pipeline occupies stdin. Reattach the interactive keyboard.
if [ -t 1 ] && [ ! -t 0 ]; then
    exec "$app" "$@" </dev/tty
fi
exec "$app" "$@"
