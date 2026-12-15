# Run in a private scope even when invoked via Invoke-Expression.
& {
    $ErrorActionPreference = 'Stop'
    $version = 'v0.1.0'
    $name = 'dualsense-voice-win-x64.exe'
    $hash = '3ef707557ffbe75de0023d6b6639f9b5e7e15a1ab3e09045a166bbcd036185af'
    $folder = Join-Path $env:LOCALAPPDATA "DualSenseVoice\$version"
    $app = Join-Path $folder $name
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    if (!(Test-Path -LiteralPath $app -PathType Leaf) -or (Get-FileHash -LiteralPath $app -Algorithm SHA256).Hash -ne $hash) {
        $tmp = Join-Path $folder ([System.IO.Path]::GetRandomFileName())
        try {
            Write-Host "Downloading DualSense Voice $version (Windows x64)..."
            Invoke-WebRequest -UseBasicParsing -Uri "https://github.com/EEkebin/DualSenseVoice/releases/download/$version/$name" -OutFile $tmp
            if ((Get-FileHash -LiteralPath $tmp -Algorithm SHA256).Hash -ne $hash) {
                throw 'Download checksum mismatch. Stopping.'
            }
            Move-Item -LiteralPath $tmp -Destination $app -Force
        } finally {
            if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp }
        }
    }
    & $app @args
} @args
