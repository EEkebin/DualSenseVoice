$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
    Add-Type -AssemblyName System.Speech
    $speech = [System.Speech.Synthesis.SpeechSynthesizer].Assembly.Location
    New-Item -ItemType Directory -Path ..\dist -Force | Out-Null
    & "$framework\csc.exe" /nologo /optimize+ /platform:x64 /target:exe /out:..\dist\dualsense-voice-win-x64.exe "/reference:$speech" /resource:..\LICENSE,LICENSE /resource:..\notices\NoSpeaker-LICENSE.txt,NoSpeaker-LICENSE.txt Terminal.cs Calibration.cs GripVocoder.cs Instrument.cs Score.cs Speech.cs Stage.cs ..\Sound.cs ..\PadAudio.cs ..\PadHid.cs
    if ($LASTEXITCODE) { throw 'Windows compilation failed' }
} finally { Pop-Location }

