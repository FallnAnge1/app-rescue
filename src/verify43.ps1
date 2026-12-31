. ./build.ps1
if($LASTEXITCODE){throw "Build failed"}
foreach($test in @("Quick","DiskTest","ProcessUIVerify39","Test43")){
 $main=@{Quick="ProcessUIVerify39";DiskTest="CleanPolishVerify40";ProcessUIVerify39="ProcessUIVerify39";Test43="Test43"}[$test]
 & $csc @flags /define:RESCUE_TEST "/main:AppRescueLab.$main" "/out:Verify43-$test.exe" @src "$test.cs"
 if($LASTEXITCODE){throw "Test build failed"}
 & ".\Verify43-$test.exe"
 if($LASTEXITCODE){throw "Test failed"}
}
