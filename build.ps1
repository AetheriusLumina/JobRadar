param([switch]$Test)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out=Join-Path $root 'release'
New-Item -ItemType Directory -Force -Path (Join-Path $root 'work') | Out-Null
New-Item -ItemType Directory -Force -Path $out | Out-Null
$common=@('/nologo','/optimize+','/platform:x64','/r:System.Core.dll','/r:System.Web.Extensions.dll','/r:System.Security.dll','/r:System.Xml.Linq.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
& $compiler /nologo /target:exe /r:System.Drawing.dll ('/out:'+(Join-Path $root 'work\BrandBuild.exe')) (Join-Path $root 'src\Brand.cs') (Join-Path $root 'src\BrandBuild.cs')
if($LASTEXITCODE -ne 0){throw 'Logo build failed'}
& (Join-Path $root 'work\BrandBuild.exe') (Join-Path $root 'work\assets')
$brand=@(('/win32icon:'+(Join-Path $root 'work\assets\radar.ico')),('/resource:'+(Join-Path $root 'work\assets\radar.ico')+',radar.ico'))
$manifest='/win32manifest:'+(Join-Path $root 'src\app.manifest')
$sources=@('Model.cs','Sqlite.cs','Store.cs','Collect.cs','VisitorSource.cs','ExcelImport.cs','Alerts.cs','Platform.cs') | ForEach-Object {Join-Path $root ('src\'+$_)}
& $compiler @common /target:library ('/out:'+(Join-Path $out 'Radar.Core.dll')) @sources
if($LASTEXITCODE -ne 0){throw 'Core build failed'}
$uiSources=@('Brand.cs','StudioTheme.cs','ChartView.cs','StudioLayout.cs','StudioSheet.cs','StudioImport.cs','StudioExcel.cs','StudioDecision.cs','Studio.cs','StudioResident.cs','StudioDialogs.cs','StudioInsights.cs','StudioQa.cs','Program.cs') | ForEach-Object {Join-Path $root ('src\'+$_)}
& $compiler @common $manifest @brand /target:winexe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Accessibility.dll ('/r:'+(Join-Path $out 'Radar.Core.dll')) ('/out:'+(Join-Path $out '岗位雷达.exe')) @uiSources
if($LASTEXITCODE -ne 0){throw 'UI build failed'}
& $compiler @common $manifest @brand /target:winexe /r:System.Windows.Forms.dll /r:System.Drawing.dll ('/r:'+(Join-Path $out 'Radar.Core.dll')) ('/out:'+(Join-Path $out 'Radar.Collector.exe')) (Join-Path $root 'src\Worker.cs') (Join-Path $root 'src\Brand.cs')
if($LASTEXITCODE -ne 0){throw 'Collector build failed'}
if($Test){
 & $compiler @common $manifest /target:exe ('/r:'+(Join-Path $out 'Radar.Core.dll')) ('/out:'+(Join-Path $out 'Radar.Tests.exe')) (Join-Path $root 'tests\Tests.cs')
 if($LASTEXITCODE -ne 0){throw 'Test build failed'}
 & (Join-Path $out 'Radar.Tests.exe')
 if($LASTEXITCODE -ne 0){throw 'Tests failed'}
}

