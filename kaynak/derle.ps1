# VivaPaper'ı derler. Ek kurulum gerekmez, Windows'un içindeki C# derleyicisini kullanır.
param([string]$Cikti = (Join-Path (Split-Path $PSScriptRoot) 'VivaPaper.exe'), [string]$Ana = 'App.cs', [string]$Tur = 'winexe')
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$kaynak = 'Native','Lang','Config','Video','Light','Gpu','Silent','Scene','Screen','Host','Tray','Workshop','Discover','Update','Catch','Ui' | ForEach-Object { Join-Path $PSScriptRoot "$_.cs" }
if (-not [IO.Path]::IsPathRooted($Ana)) { $Ana = Join-Path $PSScriptRoot $Ana }
$ref = 'PresentationCore','PresentationFramework','WindowsBase','System.Xaml','System.Drawing','System.Net.Http','Microsoft.VisualBasic','UIAutomationTypes','UIAutomationProvider' | ForEach-Object { "/r:$_.dll" }
# Tema gölgelendiricileri bir kez derlenir, temalar.hlsl değişmedikçe yeniden kullanılır
$golge = Join-Path $env:TEMP "vivapaper-golge-$((Get-FileHash "$PSScriptRoot\temalar.hlsl").Hash.Substring(0,16))"
if (-not (Test-Path "$golge\tamam")) {
    New-Item -ItemType Directory -Force $golge | Out-Null
    & "$fw\csc.exe" /nologo /optimize+ /platform:x64 /codepage:65001 "/out:$golge\Golge.exe" "$PSScriptRoot\Golge.cs"; if ($LASTEXITCODE) { exit 1 }
    & "$golge\Golge.exe" "$PSScriptRoot\temalar.hlsl" $golge; if ($LASTEXITCODE) { exit 1 }
    Remove-Item "$golge\Golge.exe"
    New-Item "$golge\tamam" | Out-Null
}
$gomulu = @("/resource:$PSScriptRoot\ui.xaml,ui.xaml")
$gomulu += Get-ChildItem "$golge\*" -Exclude tamam | ForEach-Object { "/resource:$($_.FullName),golge.$($_.Name)" }
$gomulu += Get-ChildItem "$PSScriptRoot\kapak\*.jpg" | ForEach-Object { "/resource:$($_.FullName),kapak.$($_.Name)" }
& "$fw\csc.exe" /nologo "/target:$Tur" /platform:x64 /optimize+ /codepage:65001 "/win32manifest:$PSScriptRoot\app.manifest" "/win32icon:$PSScriptRoot\ikon.ico" $gomulu "/out:$Cikti" "/lib:$fw,$fw\WPF" $ref $kaynak $Ana
exit $LASTEXITCODE
