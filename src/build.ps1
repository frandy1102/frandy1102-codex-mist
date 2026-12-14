param([string]$Target='..\dist\MistStudio.exe')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 . .\common.ps1
 & $csc @flags /t:exe Icon.cs
 if($LASTEXITCODE){throw "Icon compile failed"}
 & .\Icon.exe
 $folder=Split-Path $Target
 if($folder -and !(Test-Path -LiteralPath $folder)){New-Item -ItemType Directory -Path $folder |Out-Null}
 & $csc @flags @refs /t:winexe "/out:$Target" /win32manifest:MistStudio.manifest /win32icon:Mist.ico /resource:Panel.xaml,Panel.xaml Native.cs SteamPaths.cs Sources.cs SceneCapture.cs Surface.cs Tool.cs
 if($LASTEXITCODE){throw "Build failed"}
 $link=[IO.Path]::Combine($folder,"MistLink.exe")
 & $csc @flags /t:winexe "/out:$link" /win32icon:Mist.ico /r:Microsoft.CSharp.dll /r:System.Windows.Forms.dll MistLink.cs
 if($LASTEXITCODE){throw "Watcher build failed"}
 Get-FileHash -LiteralPath $Target,$link |Format-List Hash,Path
}finally{Pop-Location}
