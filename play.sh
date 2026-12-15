#!/bin/sh
# One launcher for macOS and Linux. Never install packages or request root.
set -eu
umask 077
version=v0.2.0
case "$(uname -s)-$(uname -m)" in
    Darwin-arm64) rid=osx-arm64; hash=f13f12e02527a485f8932809c0037b7592e552c340590c2a1e342714d85a2177 ;;
    Darwin-x86_64) rid=osx-x64; hash=5fbb731027cfcea879319631ff6703dada477ffd6c214866b7e016b84b875f6f ;;
    Linux-x86_64) rid=linux-x64; hash=72f5630d42d2ba91e5be7a1cdd1960f2eeaaecab4d67f843964a54a31e79382c ;;
    Linux-aarch64|Linux-arm64) rid=linux-arm64; hash=b1114bd4f00571fd1805a12936646b2a2ae47ced6f0630ad3f8fef67c8a583c4 ;;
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
