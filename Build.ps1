$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if(!(Test-Path $csc)){$csc="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"}
& $csc /nologo /platform:anycpu /define:KEYREST_TEST /main:Checks /out:Checks.exe KeyRest.cs KeyboardLock.cs InputFilter.cs Hid.cs HidGuard.cs LoginStartup.cs Checks.cs
if($LASTEXITCODE){throw "test compile failed"}
.\Checks.exe en
if($LASTEXITCODE){throw 'English tests failed'}
.\Checks.exe zh
if($LASTEXITCODE){throw "tests failed"}
& $csc /nologo /platform:anycpu /target:winexe /win32icon:KeyRest.ico /out:KeyRest.exe KeyRest.cs KeyboardLock.cs InputFilter.cs Hid.cs HidGuard.cs LoginStartup.cs
if($LASTEXITCODE){throw "compile failed"}
