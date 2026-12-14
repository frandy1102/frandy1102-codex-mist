$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('/r:System.Xaml.dll',"/r:$fw\WPF\PresentationCore.dll","/r:$fw\WPF\WindowsBase.dll","/r:$fw\WPF\PresentationFramework.dll","/r:$fw\System.Runtime.WindowsRuntime.dll","/r:$fw\System.Runtime.dll","/r:$fw\System.Runtime.InteropServices.WindowsRuntime.dll",'/r:System.Web.Extensions.dll')
foreach($n in 'Foundation','Graphics','Storage','System','UI','Media'){
    $refs+="/r:$env:windir\System32\WinMetadata\Windows.$n.winmd"
}
$flags=@('/nologo','/codepage:65001','/optimize+','/platform:x64')
$csc="$fw\csc.exe"
