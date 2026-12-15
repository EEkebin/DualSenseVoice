#!/bin/sh
# One launcher for macOS and Linux. Never install packages or request root.
set -eu
umask 077
version=v0.2.1
case "$(uname -s)-$(uname -m)" in
    Darwin-arm64) rid=osx-arm64; hash=7245a0eee9c7a69d0a7da593834876520558c7fba0a09d61154b8ff105a200bd ;;
    Darwin-x86_64) rid=osx-x64; hash=75e539cd19ee13546b7fa5c8bcae749595feacbb9e535f01bdef5d195fcee7bf ;;
    Linux-x86_64) rid=linux-x64; hash=e210a1a5a8748259e40fdb9a4cbf4a919bcf7dc418a4c531c6f28c807e993cf0 ;;
    Linux-aarch64|Linux-arm64) rid=linux-arm64; hash=e806a785f4d9f01acd5b1f175fd059b9acf1debbf946736cffcf9208294ce2ab ;;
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
