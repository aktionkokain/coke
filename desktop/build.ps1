param([string]$Dist='../dist',[switch]$Test)
$ErrorActionPreference='Stop'
$names=@('SHA256SUMS.txt','opengl32.dll','coke_config.ini')
./icon.ps1
$assets=foreach($name in $names){
    $path=Join-Path $Dist $name
    "/resource:$path,$name"
}
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$kind=if($Test){'exe'}else{'winexe'}
& $compiler /nologo /resource:Coke.png,Coke.png /win32icon:Coke.ico /r:System.Web.Extensions.dll /target:$kind /optimize+ /out:CokeSetup.exe /r:System.IO.Compression.dll @assets Coke.cs Window.cs Tests.cs Wizard.cs Packages.cs Settings.cs Distribution.cs Transaction.cs
if($LASTEXITCODE){throw 'Build failed'}
if(!$Test){Copy-Item CokeSetup.exe CokeManager.exe -Force}
if($Test){
    & .\CokeSetup.exe --test $Dist
    if($LASTEXITCODE){throw 'Test failed'}
}
