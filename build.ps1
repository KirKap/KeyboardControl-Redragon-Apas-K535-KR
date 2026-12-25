param([switch]$Test,[switch]$Render,[switch]$Package,[string]$Movie,[switch]$TrayTest)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('/r:System.Web.Extensions.dll','/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.IO.Compression.FileSystem.dll')+@('WindowsBase','PresentationCore','PresentationFramework' | ForEach-Object {"/r:$fx\WPF\$_.dll"})
$base=@('/resource:assets\ApasPhoto.png,Apas.png','/nologo','/utf8output','/codepage:65001','/optimize+','/platform:x64')
New-Item -ItemType Directory -Force -Path artifacts,KeyboardControl | Out-Null
function Invoke-Compiler {
  & "$fx\csc.exe" @base @refs @args
  if($LASTEXITCODE){throw "C# $LASTEXITCODE"}
}
Invoke-Compiler /out:artifacts\Icon.exe tests\Icon.cs
& .\artifacts\Icon.exe
if($LASTEXITCODE){throw 'Icon'}
$src=@(Get-ChildItem native -Filter *.cs | ForEach-Object FullName)
Invoke-Compiler /target:winexe /main:Program /win32manifest:native\app.manifest /win32icon:artifacts\Apas.ico /out:KeyboardControl\KeyboardControl.exe @src
if ($Test -or $Render -or $Package -or $Movie) {
 Invoke-Compiler /target:exe /main:Checks /define:CHECKS /win32icon:artifacts\Apas.ico /out:artifacts\Checks.exe @src tests\Checks.cs tests\Movie.cs tests\EffectsChecks.cs tests\PickerChecks.cs
 & .\artifacts\Checks.exe $(if($Render -or $Package){'render'}else{'test'})
 if($LASTEXITCODE){throw 'Tests'}
}
if($TrayTest) {
 Invoke-Compiler /target:exe /main:TraySmoke /define:CHECKS /win32manifest:native\app.manifest /out:artifacts\TraySmoke.exe @src tests\Checks.cs tests\Movie.cs tests\EffectsChecks.cs tests\PickerChecks.cs tests\TraySmoke.cs
 & .\artifacts\TraySmoke.exe
 if($LASTEXITCODE){throw 'Tray test'}
}
if($Movie) {
 $ffmpeg = (Get-Command $Movie -CommandType Application -ErrorAction Stop).Source
 & .\artifacts\Checks.exe movie $ffmpeg | Tee-Object -FilePath artifacts\timeline.txt
 if($LASTEXITCODE){throw 'Capture'}
}
if($Package) {
 Copy-Item README.md,README.en.md,Help.md,COMPATIBILITY.md,LICENSE KeyboardControl -Force
 New-Item -ItemType Directory -Force -Path 'KeyboardControl\Examples' | Out-Null
 Copy-Item 'Examples\Ripple.json','Examples\Night.conf' 'KeyboardControl\Examples' -Force
 Compress-Archive -LiteralPath @('KeyboardControl\KeyboardControl.exe','KeyboardControl\README.md','KeyboardControl\README.en.md','KeyboardControl\Help.md','KeyboardControl\COMPATIBILITY.md','KeyboardControl\LICENSE','Examples') -DestinationPath KeyboardControl-portable.zip -Force
 Compress-Archive -LiteralPath @('native','tests','assets','Examples','build.ps1','.clang-format','LICENSE','README.md','README.en.md','Help.md','COMPATIBILITY.md') -DestinationPath KeyboardControl-source.zip -Force
}
Get-Item KeyboardControl\KeyboardControl.exe | Select-Object FullName,Length
