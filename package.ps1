param([switch]$SkipBuild)
$ErrorActionPreference='Stop'
if(-not $SkipBuild){& (Join-Path $PSScriptRoot 'build.ps1')}
& (Join-Path $PSScriptRoot 'scripts\New-Sample.ps1')
$out=Join-Path $PSScriptRoot 'release'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'docs\使用说明.md') -Destination (Join-Path $out '使用说明.md') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'docs\导入格式.md') -Destination (Join-Path $out '导入格式.md') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -Destination (Join-Path $out 'LICENSE.txt') -Force
$payload=Join-Path $PSScriptRoot 'work\payload.zip'
$payload=[IO.Path]::GetFullPath($payload)
if(Test-Path -LiteralPath $payload){Remove-Item -LiteralPath $payload -Force}
$files=@('岗位雷达.exe','Radar.Collector.exe','Radar.Core.dll','使用说明.md','导入格式.md','合成导入模板.json','LICENSE.txt')|ForEach-Object {Join-Path $out $_}
Compress-Archive -LiteralPath $files -DestinationPath $payload -CompressionLevel Optimal
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /optimize+ /platform:x64 /target:winexe /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll ('/win32manifest:'+(Join-Path $PSScriptRoot 'src\app.manifest')) ('/resource:'+$payload+',payload.zip') ('/out:'+(Join-Path $out '岗位雷达安装.exe')) (Join-Path $PSScriptRoot 'src\Setup.cs') (Join-Path $PSScriptRoot 'src\Brand.cs') ('/win32icon:'+(Join-Path $PSScriptRoot 'work\assets\radar.ico')) ('/resource:'+(Join-Path $PSScriptRoot 'work\assets\radar.ico')+',radar.ico')
if($LASTEXITCODE -ne 0){throw 'Installer build failed'}
$hashFiles=@($files)+(Join-Path $out '岗位雷达安装.exe')
$hashFiles | ForEach-Object { $hash=Get-FileHash -LiteralPath $_ -Algorithm SHA256; $hash.Hash+'  '+[IO.Path]::GetFileName($_) } | Set-Content -LiteralPath (Join-Path $out 'SHA256.txt') -Encoding utf8
Write-Output 'Windows artifacts saved in release.'
