$ErrorActionPreference = 'Stop'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
Push-Location -LiteralPath $PSScriptRoot
try {
    if (-not (Test-Path -LiteralPath '..\outputs')) { New-Item -ItemType Directory -Path '..\outputs' | Out-Null }
    $refs = @('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object { '/r:' + $fw + '\WPF\' + $_ + '.dll' }
    $opts = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xaml.dll','/r:System.Core.dll','/r:System.Web.Extensions.dll') + $refs
    & "$fw\csc.exe" @opts /target:exe /out:Check.exe Audio.cs Lights.cs Devices.cs Engine.cs AutoBeat.cs Frequencies.cs Player.cs Motion.cs Library.cs Command.cs Checks.cs
    if ($LASTEXITCODE) { throw 'Check build failed' }
    & .\Check.exe
    if ($LASTEXITCODE) { throw 'Unit tests failed' }
    $ui = $opts + @('/target:winexe','/win32manifest:App.manifest','/resource:Main.xaml,Main.xaml','Audio.cs','Lights.cs','Devices.cs','Engine.cs','AutoBeat.cs','Frequencies.cs','Player.cs','Art.cs','Motion.cs','Library.cs','Colors.cs','Extras.cs','Command.cs','App.cs')
    & "$fw\csc.exe" /out:IconMaker.exe @ui
    if ($LASTEXITCODE) {throw 'UI build failed'}
    function Invoke-KeyLitTest([string]$exe, [string]$flag) {
        $task = Start-Process -FilePath (Resolve-Path -LiteralPath $exe).Path -ArgumentList $flag -WindowStyle Hidden -Wait -PassThru
        if ($task.ExitCode) {
            if(Test-Path -LiteralPath .\render-error.txt) {Get-Content -LiteralPath .\render-error.txt}
            throw "Failed $flag"
        }
    }
    Invoke-KeyLitTest '.\IconMaker.exe' '--icon'
    & "$fw\csc.exe" /win32icon:KeyLit.ico '/out:..\outputs\KeyLit.exe' @ui
    if ($LASTEXITCODE) {throw 'Build failed'}
    $manifest = [xml](Get-Content -LiteralPath .\App.manifest -Raw)
    $version = (Get-Item -LiteralPath '..\outputs\KeyLit.exe').VersionInfo
    if ($version.FileVersion -ne $manifest.assembly.assemblyIdentity.version) {
        throw 'The versions in App.manifest and App.cs must match.'
    }
    Write-Output "KeyLit $($version.ProductVersion)"
    Invoke-KeyLitTest '..\outputs\KeyLit.exe' '--render'
    Invoke-KeyLitTest '..\outputs\KeyLit.exe' '--smoke'
    Get-Content -LiteralPath .\smoke.txt
    Get-Item -LiteralPath '..\outputs\KeyLit.exe', '.\preview.png', '.\demo.png' | Select-Object Name,Length | Format-Table
} finally { Pop-Location }
