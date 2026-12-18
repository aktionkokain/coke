param([string]$Dist='../dist',[switch]$Test)
$ErrorActionPreference='Stop'
$names=@('SHA256SUMS.txt','coke-mods.zip','PROFILES.zip','opengl32.dll','coke_config.ini')
if(Select-String -Quiet -Path (Join-Path $Dist SHA256SUMS.txt) -Pattern '  catalog\.json$'){$names+='catalog.json'}
$assets=foreach($name in $names){
    $path=Join-Path $Dist $name
    "/resource:$path,$name"
}
$packages=@(Get-ChildItem catalog/*/mod.json | ForEach-Object {Get-Content $_ -Raw | ConvertFrom-Json})
ConvertTo-Json -InputObject $packages -Depth 8 | Set-Content -Encoding utf8 catalog.json
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$kind=if($Test){'exe'}else{'winexe'}
& $compiler /nologo /resource:Coke.png,Coke.png /resource:catalog.json,fallback.json /r:System.Web.Extensions.dll /target:$kind /optimize+ /out:CokeSetup.exe /r:System.IO.Compression.dll @assets Coke.cs Window.cs Tests.cs Wizard.cs Packages.cs
if($LASTEXITCODE){throw 'Build failed'}
if(!$Test){Copy-Item CokeSetup.exe CokeManager.exe -Force}
if($Test){
    & .\CokeSetup.exe --test $Dist
    if($LASTEXITCODE){throw 'Test failed'}
}
