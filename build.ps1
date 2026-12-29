param([switch]$Test, [switch]$WindowsTest, [switch]$Record)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) {
        $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    }
    $sources = (Get-ChildItem -LiteralPath .\src -Filter '*.cs').FullName
    $flags = '/nologo', '/optimize+', '/warn:4', '/codepage:65001', '/platform:anycpu',
             '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll'
    & $compiler @flags /target:winexe /win32icon:src\Verdant.ico /out:Verdant.scr @sources
    if ($LASTEXITCODE) { throw 'Screen saver compilation failed.' }
    Write-Output "Built $PSScriptRoot\Verdant.scr"
    $guide = '/resource:shared\Guide.txt,Verdant.Guide.txt'
    & $compiler @flags /target:winexe /define:GUIDE $guide /win32icon:src\Verdant.ico /out:VerdantGuide.scr @sources
    if ($LASTEXITCODE) { throw 'Guide compilation failed.' }
    Write-Output "Built $PSScriptRoot\VerdantGuide.scr"
    if ($Test -or $WindowsTest -or $Record) {
        New-Item -ItemType Directory -Force -Path .\artifacts | Out-Null
    }
    if ($Test -or $WindowsTest) {
        & $compiler @flags $guide /target:exe /main:Verdant.Tests /out:artifacts\Tests.exe @sources tests\Tests.cs
        if ($LASTEXITCODE) { throw 'Test compilation failed.' }
        & .\artifacts\Tests.exe
        if ($LASTEXITCODE) { throw 'Tests failed.' }
    }
    if ($WindowsTest) {
        & $compiler @flags /target:exe /out:artifacts\WindowsTests.exe tests\Windows.cs
        if ($LASTEXITCODE) { throw 'Windows test compilation failed.' }
        & .\artifacts\WindowsTests.exe
        if ($LASTEXITCODE) { throw 'Windows tests failed.' }
    }
    if ($Record) {
        $wpf = Join-Path (Split-Path $compiler) 'WPF'
        & $compiler @flags $guide /target:exe /main:Verdant.Record /out:artifacts\Record.exe `
            "/lib:$wpf" /reference:WindowsBase.dll /reference:PresentationCore.dll `
            /reference:System.Xaml.dll @sources tests\Record.cs
        if ($LASTEXITCODE) { throw 'Recorder compilation failed.' }
        & .\artifacts\Record.exe
        if ($LASTEXITCODE) { throw 'Recording failed.' }
    }
}
finally {
    Pop-Location
}
