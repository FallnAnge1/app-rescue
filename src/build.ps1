$src="App.cs Engine.cs Presentation.cs Privilege.cs LaunchPolicy.cs VisualGrouping.cs DiskAccess.cs DiskCleaner.cs DiskPage.cs DiskScope.cs DynamicCacheEvidence.cs InstallIdentityProbe.cs PlatformCache.cs ProtectedData.cs DeepDiscovery.cs NativeCleanup.cs WindowsCache.cs ChatMedia.cs ChatMediaDialog.cs ChatQuarantine.cs Unified.cs ChatDrives.cs".Split(" ")
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if(!(Test-Path $csc)){$csc="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"}
if(!(Test-Path ../outputs)){New-Item -ItemType Directory ../outputs | Out-Null}
$flags="/nologo /nowarn:0649 /optimize+ /platform:anycpu /win32icon:App.ico /win32manifest:App.manifest /r:System.Management.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Security.dll".Split(" ")
& $csc @flags /target:winexe "/out:../outputs/软件急救台-精致版V4.4.exe" @src





