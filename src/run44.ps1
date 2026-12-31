. ./build.ps1
if($LASTEXITCODE){throw "Build error"}
& $csc @flags /define:RESCUE_TEST /main:AppRescueLab.Test44 /out:Test44.exe @src Test44.cs
if($LASTEXITCODE){throw "Test build error"}
$parent='D:\'
if([IO.DriveInfo]::new($parent).DriveType -ne 'Fixed'){throw "Test requires fixed D:"}
$testName='AppRescueTest44-'+[guid]::NewGuid().ToString('N')
$base=Join-Path $parent $testName
New-Item -ItemType Directory -Path $base -ErrorAction Stop | Out-Null
$env:APPRESCUE_TEST_VOLUME=$base
try{.\Test44.exe;if($LASTEXITCODE){throw "Tests failed"}}finally{
 $resolved=(Resolve-Path -LiteralPath $base).Path
 if($resolved -eq "D:\$testName" -and $resolved -match '^D:\\AppRescueTest44-[a-f0-9]{32}$' -and !((Get-Item -LiteralPath $base).Attributes -band [IO.FileAttributes]::ReparsePoint)){
 Remove-Item -LiteralPath $resolved -Recurse -Force
 }
 Remove-Item Env:\APPRESCUE_TEST_VOLUME
}
