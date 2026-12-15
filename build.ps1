# Default builds never start playback. Checks are opt-in.
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot\terminal\build-windows.ps1"
if ($args -contains '-Check') {
    Push-Location $PSScriptRoot
    try {
        Add-Type -AssemblyName System.Speech
        $speech = [System.Speech.Synthesis.SpeechSynthesizer].Assembly.Location
        & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /out:dist\Check.exe "/reference:$speech" Sound.cs PadAudio.cs PadHid.cs terminal\Instrument.cs Check.cs
        if ($LASTEXITCODE) { throw 'Check build failed' }
        & .\dist\Check.exe @args
        if ($LASTEXITCODE) { throw 'Checks failed' }
    } finally { Pop-Location }
}
