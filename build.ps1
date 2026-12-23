[CmdletBinding()]
param([switch]$Test,[switch]$Preview,[switch]$Package)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $csc=Join-Path $framework 'csc.exe'
    $common=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/warn:4','/r:System.Web.Extensions.dll','/r:System.Xaml.dll')
    foreach($assembly in ('WindowsBase','PresentationCore','PresentationFramework')) {
        $common+="/r:$framework\WPF\$assembly.dll"
    }
    $options=$common+@('/resource:src\Theme.xaml,Theme.xaml','/resource:assets\sunset.png,sunset.png','/resource:LICENSE,LICENSE')
    New-Item -ItemType Directory -Force build,release,previews | Out-Null
    & $csc @common /out:build\Icon.exe src\Design.cs tests\Icon.cs
    if($LASTEXITCODE){throw 'Icon compilation failed'}
    & .\build\Icon.exe
    if($LASTEXITCODE){throw 'Icon generation failed'}
    $exe='release\Frontier-3.0.exe'
    & $csc @options /target:winexe "/out:$exe" /win32icon:build\Frontier.ico /win32manifest:src\Frontier.manifest src\*.cs
    if($LASTEXITCODE){throw 'Build failed'}
    if($Test -or $Preview -or $Package) {
        & $csc @options /target:exe /main:Tests /out:build\Tests.exe src\*.cs tests\Tests.cs tests\Compatibility.cs tests\Exceptions.cs
        if($LASTEXITCODE){throw 'Test compilation failed'}
        & .\build\Tests.exe $(if($Preview -or $Package){'preview'}else{'test'})
        if($LASTEXITCODE){throw 'Tests failed'}
    }
    if($Package) {
        & $csc @common /target:exe /out:build\VerifyPackage.exe tests\VerifyPackage.cs
        if($LASTEXITCODE){throw 'Package test compilation failed'}
        & .\build\VerifyPackage.exe $exe
        if($LASTEXITCODE){throw 'Packaged application checks failed'}
        Copy-Item -LiteralPath README.txt,LICENSE -Destination release
        $zip='release\Frontier-3.0-Windows-x64.zip'
        Compress-Archive -LiteralPath $exe,release\README.txt,release\LICENSE -DestinationPath $zip -Force
        Get-FileHash -Algorithm SHA256 -LiteralPath $zip,$exe | ForEach-Object {
            $_.Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_.Path)
        } | Set-Content -LiteralPath release\SHA256SUMS.txt -Encoding ascii
    }
} finally {
    Pop-Location
}
