#!/bin/sh
# One launcher for macOS and Linux. Never install packages or request root.
set -eu
umask 077
version=v0.1.0
case "$(uname -s)-$(uname -m)" in
    Darwin-arm64) rid=osx-arm64; hash=ef598d74a1ef5360f2ee6bb823d48c36e723a67e1c73cfd031aecad46e9f2e73 ;;
    Darwin-x86_64) rid=osx-x64; hash=b9122922c1fa1e90ae6b98dd88bf349e8d0525fc98fb6258343cdda57a5a4258 ;;
    Linux-x86_64) rid=linux-x64; hash=0e1a6587de4c83bc17c24812f0b0db8184bc16ba675352b67f035e12a75fe698 ;;
    Linux-aarch64|Linux-arm64) rid=linux-arm64; hash=ba412bccffcaf8d8c5861d6a8a5ac66a6dc71e204a208ae47ce450eb1581d13a ;;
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
