#!/bin/sh
# One launcher for macOS and Linux. Never install packages or request root.
set -eu
umask 077
version=v0.3.0
case "$(uname -s)-$(uname -m)" in
    Darwin-arm64) rid=osx-arm64; hash=ad16e2a99180304ca3e1169a531fde418ffd296ad7c5b8109dec1d68d9242f50 ;;
    Darwin-x86_64) rid=osx-x64; hash=e43f0c340d2dc79810eee1ca7f4bfc5d22ef8b91074950b3a38bfa5dd6f3a61b ;;
    Linux-x86_64) rid=linux-x64; hash=61146ffc0dc35c91845c2aca2760250b5da7bee1755aad836d19eaa31fb0c6b9 ;;
    Linux-aarch64|Linux-arm64) rid=linux-arm64; hash=eb2a15b81c26238809860d5814aaad827dba6f9f71b8e06785e126aa970506bc ;;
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
