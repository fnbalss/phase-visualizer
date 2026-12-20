$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Path ..\outputs -Force | Out-Null
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fx\WPF"
& "$fx\csc.exe" /nologo /codepage:65001 /optimize+ /unsafe /target:winexe /platform:x64 /win32manifest:app.manifest /win32icon:Phase.ico /resource:Portrait.png,Portrait /resource:Tokyo.jpg,Tokyo /out:..\outputs\Phase.exe /r:"$wpf\PresentationCore.dll" /r:"$wpf\PresentationFramework.dll" /r:"$wpf\WindowsBase.dll" /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll *.cs
if ($LASTEXITCODE) {throw 'Build failed'}
