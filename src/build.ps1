param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$sys="$env:WINDIR\System32\WinMetadata"
$compiler=Get-ChildItem -Path "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$refs=foreach($f in 'mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Runtime.WindowsRuntime','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Xml','System.Xml.Linq','System.IO','System.Threading.Tasks','System.Runtime.InteropServices','System.Collections','System.Runtime.Extensions','System.Threading','System.Numerics','System.Numerics.Vectors','System.ObjectModel'){
    if(Test-Path "$fx\$f.dll"){"/r:$fx\$f.dll"}
}
$refs+=foreach($f in 'Foundation','Graphics','Media','Storage','System','Devices','UI','Security','ApplicationModel','Networking','Data'){"/r:$sys\Windows.$f.winmd"}
$refs=@($refs | Where-Object {$_ -notlike '*\System.Runtime.WindowsRuntime.dll'})
$refs+="/r:$fx\System.Xaml.dll"
$refs+=foreach($f in 'PresentationCore','PresentationFramework','WindowsBase'){"/r:$fx\WPF\$f.dll"}
$files=@((Get-ChildItem -Filter *.cs).FullName)
$opts=@('/target:winexe','/win32manifest:Recorder.manifest','/out:KaoyaRecorder.exe')
$opts+='/resource:Panel.xaml,Panel.xaml'
if(Test-Path logo.ico){$opts+='/win32icon:logo.ico'}
if($Test){$opts+=@('/define:TEST','/out:Test.exe')}
& dotnet $compiler.FullName /noconfig /nologo /nostdlib+ /platform:x64 /optimize+ /unsafe /langversion:latest /utf8output /codepage:65001 @opts @refs @files
if($LASTEXITCODE){throw 'Compile failed'}
