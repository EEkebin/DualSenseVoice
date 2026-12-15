$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$speech = (Add-Type -AssemblyName System.Speech -PassThru | Select-Object -First 1).Assembly.Location
if (!$speech) { $speech = [System.Speech.Synthesis.SpeechSynthesizer].Assembly.Location }
$common = @('/nologo', '/optimize+', '/platform:x64', "/reference:$speech", 'Sound.cs', 'PadAudio.cs', 'PadHid.cs')
if ($args -notcontains '-BuildOnly') {
    & "$framework\csc.exe" /out:Check.exe @common Check.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & .\Check.exe @args
    if ($LASTEXITCODE) { throw 'Tests failed' }
}
$wpf = "$framework\WPF"
& "$framework\csc.exe" /target:winexe /out:DualSenseVoice.exe "/reference:$wpf\WindowsBase.dll" "/reference:$wpf\PresentationCore.dll" "/reference:$wpf\PresentationFramework.dll" "/reference:$framework\System.Xaml.dll" /resource:Window.xaml @common App.cs
if ($LASTEXITCODE) { throw 'App build failed' }

