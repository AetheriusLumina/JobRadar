param([string]$Destination=(Join-Path $PSScriptRoot '..\release\合成导入模板.json'))
$ErrorActionPreference='Stop'
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($Destination))) | Out-Null
$now=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
$data=[ordered]@{Schema=1;Campaign=[ordered]@{Id=('synthetic-import-'+$now);Name='用户导入示例（3条虚构数据）';Start=($now-86400000);End=($now+2592000000);Mode='import'};SampledAt=$now;ExpectedTotal=3;ConfirmTotalChange=$false;ChangeReason=$null;Positions=@()}
foreach($n in 1..3){$data.Positions += [ordered]@{Id=('SAMPLE-'+$n);Title='虚构示例岗位';Unit='示例单位';Branch=$null;Locations=@(@{Province='山东省';City=$(if($n -eq 1){'济南市'}else{$null})});Quota=$n;Count=$(if($n -eq 3){$null}else{5*$n});Education=@('本科','硕士研究生');Degree=$null;Majors=@('软件工程');MajorGroup=$null;MaxAge=$null;Sex='不限';Category='示例类别';Work='纯合成导入测试';Requirements='本记录为虚构，不能用于报考';SourceUrl=$null;SourceTime=$null;AnnouncementVersion='synthetic-v1';Deadline=$null;DeadlineEvidence=$null}}
$data | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $Destination -Encoding UTF8
Write-Output $Destination
