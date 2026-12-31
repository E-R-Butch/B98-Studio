$ErrorActionPreference='Stop'
$src=Split-Path -Parent $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$units='Hid','Protocol','Model','Meter','DialInput','TriggerStats','ShortcutGuard','Rollover','RolloverProof','Diagnostics'
$files=@($units | ForEach-Object { Join-Path $src "$_.cs" })
$files+=@(Get-ChildItem -LiteralPath $PSScriptRoot -File -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
$temp=[IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$leaf='B98-Studio-tests-'+[Guid]::NewGuid().ToString('N')
$dir=Join-Path $temp $leaf
$created=New-Item -ItemType Directory -Path $dir
try {
    & "$fx\csc.exe" /nologo /codepage:65001 /platform:x64 "/out:$dir\tests.exe" @files
    if($LASTEXITCODE){throw "Compile failed"}
    $map=@(0)*580
    $map[464]=31744
    Set-Content -LiteralPath "$dir\sample.txt" -Value @(($map -join ','),'255,27,102,0,255') -Encoding ascii
    & "$dir\tests.exe" "$dir\data" "$dir\sample.txt"
    if($LASTEXITCODE){throw "Test failed"}
} finally {
    # Only remove the freshly created directory. Do not follow links.
    if($created.FullName -ne (Join-Path $temp $leaf) -or (Resolve-Path -LiteralPath $dir).Path -ne $created.FullName){
        throw 'Unexpected test path'
    }
    $pending=[Collections.Generic.Stack[string]]::new()
    $pending.Push($dir)
    while($pending.Count){
        $item=Get-Item -LiteralPath $pending.Pop() -Force
        if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected link in test directory'}
        if($item.PSIsContainer){
            foreach($child in (Get-ChildItem -LiteralPath $item.FullName -Force)){$pending.Push($child.FullName)}
        }
    }
    Remove-Item -LiteralPath $created.FullName -Recurse -Force
}
