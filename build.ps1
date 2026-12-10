$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /optimize+ /codepage:65001 `
    "/out:$PSScriptRoot\WakeMeUp.exe" "/resource:$PSScriptRoot\MainWindow.xaml,MainWindow.xaml" `
    "/win32icon:$PSScriptRoot\App.ico" "/resource:$PSScriptRoot\App.ico,App.ico" `
    "/reference:$wpf\WindowsBase.dll,$wpf\PresentationCore.dll,$wpf\PresentationFramework.dll,$framework\System.Xaml.dll,$framework\System.Xml.Linq.dll" `
    "$PSScriptRoot\Program.cs" "$PSScriptRoot\DeviceStore.cs"
if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)." }
