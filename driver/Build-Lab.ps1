# Local lab build. Compiles only. Nothing in this tree registers a kernel service.
[CmdletBinding()]
param([string]$ToolDirectory,[switch]$Restore)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$ToolDirectory){$ToolDirectory=Join-Path $root '.driver-tools'}
$tools=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ToolDirectory)
$kit='10.0.26100.0'
$ver='10.0.26100.6584'
$out=Join-Path $root 'bin\lab'
[void][IO.Directory]::CreateDirectory($out)
$zig="$tools\zig-x86_64-windows-0.14.1\zig.exe"
$env:ZIG_LOCAL_CACHE_DIR="$tools\zig-cache"
$env:ZIG_GLOBAL_CACHE_DIR="$tools\global-cache"
$env:NUGET_PACKAGES="$tools\packages"
$env:DOTNET_CLI_HOME="$tools\dotnet-home"
$env:NUGET_HTTP_CACHE_PATH="$tools\http"
function Confirm-LabBuild([string]$Step){if($LASTEXITCODE){throw "$Step failed ($LASTEXITCODE)"}}
if($Restore){
    [void][IO.Directory]::CreateDirectory($tools)
    & dotnet restore "$PSScriptRoot\BuildHeaders.csproj" --locked-mode --source 'https://api.nuget.org/v3/index.json' --packages "$tools\packages"
    Confirm-LabBuild 'Restore locked packages'
    $packages=Get-ChildItem -LiteralPath "$tools\packages" -Recurse -File -Filter "*.nupkg"
    & dotnet nuget verify $packages.FullName --all
    Confirm-LabBuild 'Verify NuGet signatures'
    if(!(Test-Path -LiteralPath $zig)){
        $zip="$tools\zig-x86_64-windows-0.14.1.zip"
        if(!(Test-Path -LiteralPath $zip)){
            Invoke-WebRequest -UseBasicParsing -Uri 'https://ziglang.org/download/0.14.1/zig-x86_64-windows-0.14.1.zip' -OutFile $zip
        }
        if((Get-FileHash -LiteralPath $zip).Hash -ne '554f5378228923ffd558eac35e21af020c73789d87afeabf4bfd16f2e6feed2c'){throw 'Compiler archive digest mismatch'}
        Expand-Archive -LiteralPath $zip -DestinationPath $tools
    }
}
if(!(Test-Path -LiteralPath $zig)){throw 'Missing local tools. Use -Restore or specify -ToolDirectory.'}
Push-Location $root
try{
    $sdk="$tools\packages\microsoft.windows.sdk.cpp\$ver\c"
    foreach($arch in 'x64','arm64'){
        $wdk="$tools\packages\microsoft.windows.wdk.$arch\$ver\c"
        $km="$wdk\Include\$kit\km"
        $flags=@('clang','-target')
        if($arch -eq 'x64'){
            $flags+=@('x86_64-pc-windows-msvc','-D_AMD64_','-DAMD64','-mno-red-zone','-mno-sse','-mno-sse2','-mno-mmx','-msoft-float')
        }else{
            $flags+=@('aarch64-pc-windows-msvc','-D_ARM64_','-DARM64','-mgeneral-regs-only')
        }
        $flags+=@('-std=c17','-c','-ffreestanding','-fms-extensions','-fms-compatibility','-fms-compatibility-version=19.39',
            '-fshort-wchar','-nostdinc','-D_WIN64','-D_KERNEL_MODE','-DNTDDI_VERSION=0x0A000000','-D_WIN32_WINNT=0x0A00',
            '-DWINVER=0x0A00','-DWINNT=1','-DUNICODE','-D_UNICODE','-DKMDF_VERSION_MAJOR=1','-DKMDF_VERSION_MINOR=15',
            '-DWIN32_LEAN_AND_MEAN','-DDEPRECATE_DDK_FUNCTIONS=1','-D_SECURE_SCL=0','-isystem',"$wdk\Include\wdf\kmdf\1.15",
            '-isystem',$km,'-isystem',"$km\crt",'-isystem',"$wdk\Include\$kit\shared",'-isystem',"$sdk\Include\$kit\shared",
            '-isystem',"$sdk\Include\$kit\ucrt",'-isystem',"$tools\zig-x86_64-windows-0.14.1\lib\include",
            '-O2','-fno-builtin','-fno-omit-frame-pointer','-fstack-protector-strong','-Wall','-Wextra','-Werror','-Xclang','-cfguard')
        $link=@('lld-link','/driver','/subsystem:native,10.00',"/machine:$arch",'/entry:FxDriverEntry','/nodefaultlib','/dynamicbase',
            '/nxcompat','/release','/opt:ref','/opt:icf','/align:4096','/filealign:512','/version:0.1','/guard:cf','/Brepro','/integritycheck',
            "/libpath:$wdk\Lib\$kit\km\$arch","/libpath:$wdk\Lib\wdf\kmdf\$arch\1.15",'ntoskrnl.lib','hal.lib','wmilib.lib',
            'wdmsec.lib','WdfLdr.lib','WdfDriverEntry.lib','BufferOverflowFastFailK.lib')
        $dest="$out\KeyRestFilter-$arch"
        & $zig @flags '.\driver\KeyRestFilter.c' -o "$dest.obj"
        Confirm-LabBuild "Compile $arch"
        & $zig @link "$dest.obj" "/out:$dest.sys"
        Confirm-LabBuild "Link $arch"
        $stream=[IO.File]::OpenRead("$dest.sys")
        try{
            $pe=[System.Reflection.PortableExecutable.PEReader]::new($stream)
            $h=$pe.PEHeaders
            $expected=if($arch -eq 'x64'){'Amd64'}else{'Arm64'}
            if($h.CoffHeader.Machine.ToString() -ne $expected -or $h.PEHeader.Subsystem.ToString() -ne 'Native'){throw 'Unexpected image'}
            foreach($section in $h.SectionHeaders){
                $mode=$section.SectionCharacteristics.ToString()
                if($mode -match 'MemExecute' -and $mode -match 'MemWrite'){throw 'Writable executable section'}
            }
            foreach($name in 'DynamicBase','NxCompatible','ForceIntegrity','ControlFlowGuard'){
                if($h.PEHeader.DllCharacteristics.ToString() -notmatch $name){throw "Missing $name"}
            }
            "Built $arch native driver image for inspection only. Unsigned."
        }finally{if($pe){$pe.Dispose()};$stream.Dispose()}
    }
    foreach($unit in 'GateTests','MockDevice'){
        & $zig clang -target x86_64-pc-windows-msvc -std=c17 -Wall -Wextra -Werror -DKR_TEST_LIBRARY -O2 -ffreestanding -c ".\driver\tests\$unit.c" -o "$out\$unit.obj"
        Confirm-LabBuild 'Compile mock'
    }
    & $zig lld-link /dll /noentry /nodefaultlib /machine:x64 /nxcompat /dynamicbase "$out\GateTests.obj" "$out\MockDevice.obj" "/out:$out\KeyRestTests.dll"
    Confirm-LabBuild 'Link mock'
    $csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $csc /nologo /platform:x64 /target:exe /warnaserror+ /define:KEYREST_TEST /main:Checks "/out:$out\KeyRestChecks.exe" KeyRest.cs DriverLock.cs LoginStartup.cs Checks.cs
    Confirm-LabBuild 'Build checks'
    foreach($lang in 'en','zh'){& "$out\KeyRestChecks.exe" $lang;Confirm-LabBuild "Tests $lang"}
    & $csc /nologo /target:winexe /win32icon:KeyRest.ico /warnaserror+ "/out:$out\KeyRest-Lab.exe" KeyRest.cs DriverLock.cs LoginStartup.cs
    Confirm-LabBuild 'Build client'
}finally{Pop-Location}
