param([string]$OutputFolder = "$PSScriptRoot\bin")
$ErrorActionPreference='Stop'
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$src=Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName }
$refs=@("/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\WindowsBase.dll","/r:$fx\System.Xaml.dll","/resource:$PSScriptRoot\Styles.xaml,Styles.xaml")
$OutputFolder=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputFolder)
[IO.Directory]::CreateDirectory($OutputFolder) | Out-Null
$icon=@()
if(Test-Path -LiteralPath "$PSScriptRoot\bee.ico"){$icon=@("/win32icon:$PSScriptRoot\bee.ico")}
& "$fx\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /platform:x64 "/out:$OutputFolder\B98 Studio.exe" @icon @refs @src
if($LASTEXITCODE){throw "Build failed"}
