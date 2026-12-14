[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
if ($PSVersionTable.PSVersion.Major -ne 5 -or $PSVersionTable.PSVersion.Minor -lt 1) { throw 'Acceptance runtime test requires Windows PowerShell 5.1.' }
$core=Join-Path $PSScriptRoot 'Measure-SysHealthAcceptance.Core.ps1'
$measure=Join-Path $PSScriptRoot 'Measure-SysHealthAcceptance.ps1'
. $core
if ($null -ne (ConvertTo-NullableUInt64 $null)) { throw 'Missing CIM counter was not preserved as unavailable.' }
if ($null -ne (ConvertTo-NullableUInt64 'not-a-counter')) { throw 'Invalid CIM counter was not preserved as unavailable.' }
if ((ConvertTo-NullableUInt64 0) -ne [uint64]0) { throw 'A real zero CIM counter was not preserved.' }
if ((ConvertTo-NullableUInt64 '42') -ne [uint64]42) { throw 'A valid numeric CIM counter was not parsed.' }
Write-Output 'PASS: null, invalid, zero, and numeric CIM counter conversion.'
$tempRoot=Join-Path ([IO.Path]::GetTempPath()) ('syshealth-acceptance-runtime-' + [guid]::NewGuid().ToString('N'))
$recorder=Join-Path $tempRoot 'synthetic-recorder'
New-Item -ItemType Directory -Path $recorder -Force | Out-Null
$now=[DateTimeOffset]::UtcNow
$stamp=$now.ToString('yyyyMMddTHHmmssfffZ',[Globalization.CultureInfo]::InvariantCulture)
$segment='fg-v1-' + $stamp + '-' + ([guid]::NewGuid().ToString('N')) + '-0001.fgs'
$providers=[ordered]@{cpu='Confirmed';memory='Confirmed';disk='Unavailable';gpu='Unavailable';ssd='Unavailable';power='Unknown';events='Unavailable';ui='Unavailable';'power-transitions'='Unavailable'}
$records=@(
  [pscustomobject]@{RecordType='SegmentHeader';Sequence=0;UtcTimestamp=$now.ToString('o');RecorderStatus='recording';ProviderStates=[pscustomobject]@{}},
  [pscustomobject]@{RecordType='TelemetrySample';Sequence=1;UtcTimestamp=$now.ToString('o');RecorderStatus='recording';ProviderStates=[pscustomobject]$providers},
  [pscustomobject]@{RecordType='DurabilityCheckpoint';Sequence=2;PersistedThroughSequence=1;UtcTimestamp=$now.ToString('o');RecorderStatus='recording';ProviderStates=[pscustomobject]@{}}
)
$lines=@($records | ForEach-Object { ConvertTo-Json -InputObject $_ -Compress -Depth 5 })
[IO.File]::WriteAllLines((Join-Path $recorder $segment),$lines,[Text.UTF8Encoding]::new($false))
$powerShell=Join-Path $PSHOME 'powershell.exe'
function Start-TestProcess([int]$Seconds) {
  return Start-Process -FilePath $powerShell -ArgumentList @('-NoProfile','-Command',("Start-Sleep -Seconds {0}" -f $Seconds)) -PassThru -WindowStyle Hidden
}
function Run-Measurement([int]$TargetPid,[string]$Csv,[int]$Seconds) {
  & $measure -Profile SyntheticRuntimeTest -TestMode -TestDurationSeconds $Seconds -DurationMinutes 1 -SampleIntervalSeconds 5 -ProcessId $TargetPid -CsvPath $Csv -RecorderPath $recorder -TestId ([guid]::NewGuid().ToString('D'))
}
try {
  $completeCsv=Join-Path $tempRoot 'completed.csv'
  $completeProcess=Start-TestProcess 60
  try { Run-Measurement $completeProcess.Id $completeCsv 10 } finally { if (!$completeProcess.HasExited) { Stop-Process -Id $completeProcess.Id -Force } }
  $completeRows=@(Import-Csv -LiteralPath $completeCsv)
  $baseline=$completeRows | Where-Object SampleStatus -eq 'Baseline' | Select-Object -First 1
  $summary=$completeRows | Where-Object SampleStatus -eq 'SessionSummary' | Select-Object -First 1
  if (!$baseline -or $baseline.ElapsedSeconds -ne '0' -or $baseline.LogicalProcessorCount -ne [Environment]::ProcessorCount) { throw 'Elapsed-zero baseline or logical processor count is missing.' }
  if ($completeRows[0].PSObject.Properties.Name -notcontains 'ProcessCpuPercentOfOneLogicalProcessor' -or $completeRows[0].PSObject.Properties.Name -notcontains 'ProcessCpuPercentOfMachine') { throw 'CPU percentage columns are missing.' }
  if (!$summary -or $summary.SessionStatus -ne 'Completed') { throw 'Completed measurement session was not recorded.' }
  if ($baseline.CoverageCpu -ne 'Confirmed') { throw 'Synthetic recorder provider evidence was not read.' }
  Write-Output 'PASS: completed synthetic measurement, elapsed-zero baseline, processor count, CPU columns, and synthetic recorder data.'
  $interruptedCsv=Join-Path $tempRoot 'interrupted.csv'
  $shortProcess=Start-TestProcess 8
  Run-Measurement $shortProcess.Id $interruptedCsv 20
  $interruptedRows=@(Import-Csv -LiteralPath $interruptedCsv)
  $interruptedSummary=$interruptedRows | Where-Object SampleStatus -eq 'SessionSummary' | Select-Object -First 1
  if (!$interruptedSummary -or $interruptedSummary.SessionStatus -ne 'Interrupted') { throw 'Early target process exit was not recorded as an interrupted session.' }
  Write-Output 'PASS: interrupted measurement session distinguished from completion.'
  $failedCsv=Join-Path $tempRoot 'failed.csv'
  $failed=$false
  try { Run-Measurement 2147483647 $failedCsv 10 } catch { $failed=$true }
  $failedRows=@(Import-Csv -LiteralPath $failedCsv)
  $failedSummary=$failedRows | Where-Object SampleStatus -eq 'SessionSummary' | Select-Object -First 1
  if (!$failed -or !$failedSummary -or $failedSummary.SessionStatus -ne 'Failed') { throw 'Failed measurement session was not recorded and returned as an error.' }
  Write-Output 'PASS: failed measurement session distinguished from completion and interruption.'
} finally {
  if (Test-Path -LiteralPath $tempRoot) { Remove-Item -LiteralPath $tempRoot -Recurse -Force }
}
