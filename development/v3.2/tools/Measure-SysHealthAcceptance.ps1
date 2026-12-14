[CmdletBinding()]
param(
  [Parameter(Mandatory=$true)][ValidateSet('IdleBaseline','Recording30m','Recording2h','Recording8h','Recording24h','MonitorAndRecording','NearCapacity','RepeatedSessions','SyntheticRuntimeTest')][string]$Profile,
  [Parameter(Mandatory=$true)][ValidateRange(1,1440)][int]$DurationMinutes,
  [Parameter(Mandatory=$true)][ValidateRange(1,2147483647)][int]$ProcessId,
  [Parameter(Mandatory=$true)][string]$CsvPath,
  [Parameter(Mandatory=$true)][string]$RecorderPath,
  [ValidateRange(5,3600)][int]$SampleIntervalSeconds=30,
  [string]$TestId=([Guid]::NewGuid().ToString('D')),
  [string]$ReferenceTestId='',
  [string]$PackageIdentityName='',
  [string]$PackagePath,
  [switch]$Append,
  [switch]$TestMode,
  [ValidateRange(5,600)][int]$TestDurationSeconds=10
)

$ErrorActionPreference = 'Stop'
$Invariant = [Globalization.CultureInfo]::InvariantCulture
. $PSScriptRoot\Measure-SysHealthAcceptance.Core.ps1
$CoverageStates = @('Confirmed','Partial','Unknown','Unavailable','TimedOut','Error','Delayed')
$CoverageProviders = @('cpu','memory','disk','gpu','ssd','power','events','ui','power-transitions')
$RecorderStates = @('off','starting','recording','stopping','degraded','interrupted')
$Columns = @(
  'TestId','ReferenceTestId','Profile','TargetDurationMinutes','TargetDurationSeconds','SampleIntervalSeconds','TimestampUtc','ElapsedSeconds','WallClockElapsedSeconds','SampleStatus','SessionStatus',
  'ProcessId','LogicalProcessorCount','ProcessCpuSeconds','ProcessCpuDeltaSeconds','ProcessCpuPercentOfOneLogicalProcessor','ProcessCpuPercentOfMachine','PrivateBytes','WorkingSetBytes','ProcessIoStatus',
  'ReadOperationCount','ReadOperationDelta','ReadTransferBytes','ReadTransferDeltaBytes','WriteOperationCount','WriteOperationDelta','WriteTransferBytes','WriteTransferDeltaBytes','OtherOperationCount','OtherTransferBytes',
  'RecorderLastObservedState','RecorderLastObservedRecordUtc','RecorderBytes','RecorderSegmentCount','RecorderFileCount','RecorderPathStatus','LastCheckpointUtcObserved','LastDurableSampleUtcObserved',
  'CoverageCpu','CoverageMemory','CoverageDisk','CoverageGpu','CoverageSsd','CoveragePower','CoverageEvents','CoverageUi','CoveragePowerTransitions',
  'PackageIdentityName','PackagePublisher','PackageVersion','PackageArchitecture','PackageLanguages','InstalledPackageFamilyName','InstalledPackageSignatureKind','InstalledPackageStatus',
  'PackageAuthenticodeStatus','PackageSignerThumbprint','PackageSha256'
)

if ($Profile -eq 'SyntheticRuntimeTest' -and !$TestMode) { throw 'SyntheticRuntimeTest requires the explicit TestMode switch.' }
if ($TestMode -and $Profile -ne 'SyntheticRuntimeTest') { throw 'TestMode is restricted to SyntheticRuntimeTest; physical acceptance profiles are not shortened.' }
if (!$TestMode -and $DurationMinutes -notin 30,120,480,1440 -and $Profile -in @('IdleBaseline','Recording30m','Recording2h','Recording8h','Recording24h','MonitorAndRecording')) {
  throw 'Acceptance duration must be 30, 120, 480, or 1440 minutes for a duration profile.'
}
if (!$TestMode -and $Profile -eq 'Recording30m' -and $DurationMinutes -ne 30) { throw 'Recording30m requires DurationMinutes 30.' }
if (!$TestMode -and $Profile -eq 'Recording2h' -and $DurationMinutes -ne 120) { throw 'Recording2h requires DurationMinutes 120.' }
if (!$TestMode -and $Profile -eq 'Recording8h' -and $DurationMinutes -ne 480) { throw 'Recording8h requires DurationMinutes 480.' }
if (!$TestMode -and $Profile -eq 'Recording24h' -and $DurationMinutes -ne 1440) { throw 'Recording24h requires DurationMinutes 1440.' }
if (!$TestMode -and $Profile -eq 'IdleBaseline' -and $DurationMinutes -ne 30) { throw 'IdleBaseline uses a 30-minute same-device baseline.' }
if (!$TestMode -and $Profile -eq 'MonitorAndRecording' -and $DurationMinutes -ne 120) { throw 'MonitorAndRecording uses a 2-hour profile.' }
$fullRecorder = [IO.Path]::GetFullPath($RecorderPath)
$fullCsv = [IO.Path]::GetFullPath($CsvPath)
$recorderPrefix = $fullRecorder.TrimEnd([IO.Path]::DirectorySeparatorChar,[IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
function Test-NoReparseComponents([string]$Path) {
  $root = [IO.Path]::GetPathRoot($Path)
  $current = $root
  $relative = $Path.Substring($root.Length)
  foreach ($part in ($relative -split '[\\/]+' | Where-Object { $_ })) {
    $current = [IO.Path]::Combine($current,$part)
    if (Test-Path -LiteralPath $current) {
      $item = Get-Item -LiteralPath $current -Force
      if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { return $false }
    }
  }
  return $true
}
$applicationDataRoot = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'MaigaTechLab\SysHealthPro')).TrimEnd([IO.Path]::DirectorySeparatorChar,[IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
if ($fullCsv.StartsWith($recorderPrefix,[StringComparison]::OrdinalIgnoreCase) -or $fullCsv.StartsWith($applicationDataRoot,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($fullCsv) -in @('preferences.json','summary-history.json')) {
  throw 'CSV output must be outside the application data/recorder roots and must not overwrite preferences or history.'
}
if (!(Test-Path -LiteralPath (Split-Path -Parent $fullCsv) -PathType Container)) { throw 'The CSV output directory must already exist.' }
if (-not (Test-NoReparseComponents (Split-Path -Parent $fullCsv))) { throw 'CSV output parent contains a reparse point; choose a direct local evidence directory.' }
if ((Test-Path -LiteralPath $fullCsv) -and -not (Test-NoReparseComponents $fullCsv)) { throw 'CSV output file is a reparse point; choose a normal file path.' }
if ((Test-Path -LiteralPath $fullCsv) -and !$Append) { throw 'CSV already exists. Choose a new output file or explicitly use -Append.' }
if ($Append -and (Test-Path -LiteralPath $fullCsv)) {
  $firstLine = [IO.File]::ReadLines($fullCsv) | Select-Object -First 1
  $expectedHeader = ($Columns | ForEach-Object { '"' + $_ + '"' }) -join ','
  if ($firstLine -cne $expectedHeader) { throw 'Existing CSV columns do not match this toolkit version.' }
}

function Convert-Invariant([object]$Value) {
  if ($null -eq $Value) { return '' }
  if ($Value -is [double] -or $Value -is [single]) { return ([double]$Value).ToString('R',$Invariant) }
  if ($Value -is [IFormattable]) { return $Value.ToString($null,$Invariant) }
  return [string]$Value
}

function Get-PackageEvidence {
  $result = [ordered]@{
    PackageIdentityName=''; PackagePublisher=''; PackageVersion=''; PackageArchitecture=''; PackageLanguages=''
    InstalledPackageFamilyName=''; InstalledPackageSignatureKind=''; InstalledPackageStatus='NotQueried'
    PackageAuthenticodeStatus='NotProvided'; PackageSignerThumbprint=''; PackageSha256=''
  }
  if ($PackagePath) {
    $resolvedPackage = (Resolve-Path -LiteralPath $PackagePath).Path
    $sig = Get-AuthenticodeSignature -LiteralPath $resolvedPackage
    $result.PackageAuthenticodeStatus = [string]$sig.Status
    if ($sig.SignerCertificate) { $result.PackageSignerThumbprint = [string]$sig.SignerCertificate.Thumbprint }
    $result.PackageSha256 = (Get-FileHash -LiteralPath $resolvedPackage -Algorithm SHA256).Hash
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($resolvedPackage)
    try {
      $entry = $archive.GetEntry('AppxManifest.xml')
      if ($entry) {
        $stream = $entry.Open()
        $settings = New-Object System.Xml.XmlReaderSettings
        $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
        $settings.XmlResolver = $null
        $reader = [System.Xml.XmlReader]::Create($stream,$settings)
        try {
          $document = New-Object System.Xml.XmlDocument
          $document.XmlResolver = $null
          $document.Load($reader)
          $identity = $document.SelectSingleNode("/*[local-name()='Package']/*[local-name()='Identity']")
          if ($identity) {
            $result.PackageIdentityName = $identity.GetAttribute('Name')
            $result.PackagePublisher = $identity.GetAttribute('Publisher')
            $result.PackageVersion = $identity.GetAttribute('Version')
            $result.PackageArchitecture = $identity.GetAttribute('ProcessorArchitecture')
          }
          $languages = @($document.SelectNodes("/*[local-name()='Package']/*[local-name()='Resources']/*[local-name()='Resource']") | ForEach-Object { $_.GetAttribute('Language') } | Where-Object { $_ -match '^(?i:en-US|en-CA|fr-CA|fr-FR)$' })
          $result.PackageLanguages = ($languages | Sort-Object -Unique) -join ';'
        } finally { $reader.Dispose(); $stream.Dispose() }
      }
    } finally { $archive.Dispose() }
  }
  if ($PackageIdentityName) {
    try {
      $installed = @(Get-AppxPackage -Name $PackageIdentityName -ErrorAction Stop)
      if ($installed.Count -gt 0) {
        $latest = $installed | Sort-Object { [version]$_.Version } -Descending | Select-Object -First 1
          $result.InstalledPackageFamilyName = [string]$latest.PackageFamilyName
        $result.InstalledPackageSignatureKind = [string]$latest.SignatureKind
        $result.InstalledPackageStatus = [string]$latest.Status
        if (-not $PackagePath) {
          $result.PackageIdentityName = [string]$latest.Name
          $result.PackagePublisher = [string]$latest.Publisher
          $result.PackageVersion = [string]$latest.Version
          $result.PackageArchitecture = [string]$latest.Architecture
        }
      } else { $result.InstalledPackageStatus = 'NotInstalledForCurrentUser' }
    } catch { $result.InstalledPackageStatus = 'Unavailable' }
  }
  return $result
}

function Normalize-Coverage([object]$Value) {
  if ($null -eq $Value) { return 'Unknown' }
  $text = [string]$Value
  if ($CoverageStates -ccontains $text) { return $text }
  return 'Unknown'
}

function Get-CoverageColumn([string]$Provider) {
  switch ($Provider) {
    'power-transitions' { return 'CoveragePowerTransitions' }
    default { return 'Coverage' + $Provider.Substring(0,1).ToUpperInvariant() + $Provider.Substring(1) }
  }
}

function Get-RecorderEvidence {
  $result = [ordered]@{
    RecorderLastObservedState='Unknown'; RecorderLastObservedRecordUtc=''; RecorderBytes=''; RecorderSegmentCount=''; RecorderFileCount=''; RecorderPathStatus='Unavailable'
    LastCheckpointUtcObserved=''; LastDurableSampleUtcObserved=''
  }
  foreach ($provider in $CoverageProviders) { $result[(Get-CoverageColumn $provider)]='Unknown' }
  if (!(Test-Path -LiteralPath $fullRecorder -PathType Container)) { $result.RecorderPathStatus='Missing'; return $result }
  $rootItem = Get-Item -LiteralPath $fullRecorder -Force
  if (($rootItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 -or -not (Test-NoReparseComponents $fullRecorder)) { $result.RecorderPathStatus='ReparsePointRejected'; return $result }
  $items = @(Get-ChildItem -LiteralPath $fullRecorder -Force)
  if (@($items | Where-Object { ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 }).Count -gt 0) { $result.RecorderPathStatus='ReparsePointPresent' }
  elseif (@($items | Where-Object { $_.PSIsContainer }).Count -gt 0) { $result.RecorderPathStatus='SubdirectoriesNotScanned' }
  else { $result.RecorderPathStatus='DirectFilesOnly' }
  $safeFiles = @($items | Where-Object { -not $_.PSIsContainer -and ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -eq 0 })
  [long]$bytes = 0
  foreach ($file in $safeFiles) { $bytes += [long]$file.Length }
  $segments = @($safeFiles | Where-Object { $_.Name -match '^fg-v1-[0-9]{8}T[0-9]{9}Z-[0-9a-f]{32}-[0-9]{4}\.fgs$' })
  $result.RecorderBytes = Convert-Invariant $bytes
  $result.RecorderSegmentCount = Convert-Invariant $segments.Count
  $result.RecorderFileCount = Convert-Invariant $safeFiles.Count
  if ($segments.Count -eq 0) { return $result }

  $latest = $segments | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
  $stream = $null
  try {
    $stream = [IO.File]::Open($latest.FullName,[IO.FileMode]::Open,[IO.FileAccess]::Read,([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
    $maxTailBytes = 65536
    $length = $stream.Length
    $offset = [Math]::Max(0,$length-$maxTailBytes)
    $stream.Position = $offset
    $buffer = New-Object byte[] ([int]($length-$offset))
    $read = 0
    while ($read -lt $buffer.Length) { $count = $stream.Read($buffer,$read,$buffer.Length-$read); if ($count -le 0) { break }; $read += $count }
    $tail = [Text.Encoding]::UTF8.GetString($buffer,0,$read)
    if ($offset -gt 0) { $firstNewline = $tail.IndexOf("`n"); if ($firstNewline -ge 0) { $tail = $tail.Substring($firstNewline+1) } else { $tail='' } }
    $persistedThrough = -1L
    $sampleCandidates = New-Object 'System.Collections.Generic.List[object]'
    foreach ($line in ($tail -split "`n")) {
      if ([string]::IsNullOrWhiteSpace($line) -or $line.Length -gt 16384) { continue }
      try { $record = ConvertFrom-Json -InputObject $line -ErrorAction Stop } catch { continue }
      $recordSequence = 0L
      if ([long]::TryParse([string]$record.Sequence,[Globalization.NumberStyles]::Integer,$Invariant,[ref]$recordSequence) -and $record.RecordType -ne 'SegmentHeader') {
        $recordTime = [DateTimeOffset]::MinValue
        if ([DateTimeOffset]::TryParse([string]$record.UtcTimestamp,$Invariant,[Globalization.DateTimeStyles]::RoundtripKind,[ref]$recordTime)) {
          $state = [string]$record.RecorderStatus
          $result.RecorderLastObservedState=if ($RecorderStates -ccontains $state) { $state } else { 'Unknown' }
          $result.RecorderLastObservedRecordUtc=$recordTime.ToUniversalTime().ToString('o',$Invariant)
        }
      }
      if ($record.RecordType -eq 'DurabilityCheckpoint') {
        $sequence = 0L
        if ([long]::TryParse([string]$record.PersistedThroughSequence,[Globalization.NumberStyles]::Integer,$Invariant,[ref]$sequence)) {
          $persistedThrough = [Math]::Max($persistedThrough,$sequence)
          $parsedTime = [DateTimeOffset]::MinValue
          if ([DateTimeOffset]::TryParse([string]$record.UtcTimestamp,$Invariant,[Globalization.DateTimeStyles]::RoundtripKind,[ref]$parsedTime)) { $result.LastCheckpointUtcObserved=$parsedTime.ToUniversalTime().ToString('o',$Invariant) }
        }
      } elseif ($record.RecordType -eq 'TelemetrySample') {
        if ($recordSequence -gt 0) {
          $states = [ordered]@{}
          if ($record.ProviderStates) { foreach ($provider in $CoverageProviders) { $property = $record.ProviderStates.PSObject.Properties[$provider]; if ($property) { $states[$provider]=Normalize-Coverage $property.Value } } }
          $sampleCandidates.Add([pscustomobject]@{Sequence=$recordSequence;UtcTimestamp=[string]$record.UtcTimestamp;ProviderStates=$states})
          if ($sampleCandidates.Count -gt 128) { $sampleCandidates.RemoveAt(0) }
        }
      }
    }
    $latestSample = $sampleCandidates | Where-Object { $_.Sequence -le $persistedThrough } | Sort-Object Sequence -Descending | Select-Object -First 1
    if ($latestSample) {
      $parsedTime = [DateTimeOffset]::MinValue
      if ([DateTimeOffset]::TryParse([string]$latestSample.UtcTimestamp,$Invariant,[Globalization.DateTimeStyles]::RoundtripKind,[ref]$parsedTime)) { $result.LastDurableSampleUtcObserved=$parsedTime.ToUniversalTime().ToString('o',$Invariant) }
      foreach ($provider in $latestSample.ProviderStates.Keys) { $result[(Get-CoverageColumn $provider)]=$latestSample.ProviderStates[$provider] }
    }
  } catch { if ($result.RecorderPathStatus -eq 'DirectFilesOnly') { $result.RecorderPathStatus='DirectFilesReadPartial' } }
  finally { if ($stream) { $stream.Dispose() } }
  return $result
}

function Get-ProcessSnapshot {
  $process = Get-Process -Id $ProcessId -ErrorAction Stop
  $process.Refresh()
  $io = $null
  try { $io = Get-CimInstance -ClassName Win32_Process -Filter ("ProcessId = {0}" -f $ProcessId) -Property @('ProcessId','ReadOperationCount','ReadTransferCount','WriteOperationCount','WriteTransferCount','OtherOperationCount','OtherTransferCount') -ErrorAction Stop } catch { $io=$null }
  return [pscustomobject]@{
    StartTimeUtcTicks=[long]$process.StartTime.ToUniversalTime().Ticks
    CpuSeconds=[double]$process.TotalProcessorTime.TotalSeconds
    PrivateBytes=[long]$process.PrivateMemorySize64
    WorkingSetBytes=[long]$process.WorkingSet64
    ProcessIoStatus=if ($io) { 'Available' } else { 'Unavailable' }
    ReadOperationCount=if ($io) { ConvertTo-NullableUInt64 $io.ReadOperationCount } else { $null }
    ReadTransferBytes=if ($io) { ConvertTo-NullableUInt64 $io.ReadTransferCount } else { $null }
    WriteOperationCount=if ($io) { ConvertTo-NullableUInt64 $io.WriteOperationCount } else { $null }
    WriteTransferBytes=if ($io) { ConvertTo-NullableUInt64 $io.WriteTransferCount } else { $null }
    OtherOperationCount=if ($io) { ConvertTo-NullableUInt64 $io.OtherOperationCount } else { $null }
    OtherTransferBytes=if ($io) { ConvertTo-NullableUInt64 $io.OtherTransferCount } else { $null }
  }
}

function Convert-RowValue([object]$Value) { if ($null -eq $Value) { return '' }; return Convert-Invariant $Value }
function New-RecordShell {
  $record=[ordered]@{}
  foreach ($column in $Columns) { $record[$column]='' }
  return $record
}
function Write-MeasurementRecord([System.Collections.IDictionary]$Record) {
  [pscustomobject]$Record | Export-Csv -LiteralPath $fullCsv -NoTypeInformation -Append -Encoding UTF8
}

$headerWritten = Test-Path -LiteralPath $fullCsv
if (!$headerWritten) {
  $csvHeader = '"' + ($Columns -join '","') + '"'
  [IO.File]::WriteAllText($fullCsv,$csvHeader + [Environment]::NewLine,[Text.UTF8Encoding]::new($true))
  $headerWritten = $true
}
$start = [Diagnostics.Stopwatch]::StartNew()
$startedUtc = [DateTimeOffset]::UtcNow
$deadlineSeconds = if ($TestMode) { [double]$TestDurationSeconds } else { $DurationMinutes * 60.0 }
$logicalProcessorCount = [Environment]::ProcessorCount
$sessionStatus = 'Running'
$failureMessage = ''
try {
  $packageEvidence = Get-PackageEvidence
  $process = Get-ProcessSnapshot
  $recorderEvidence = Get-RecorderEvidence
  $baseline = New-RecordShell
  $baseline.TestId=$TestId; $baseline.ReferenceTestId=$ReferenceTestId; $baseline.Profile=$Profile
  $baseline.TargetDurationMinutes=Convert-Invariant $DurationMinutes
  $baseline.TargetDurationSeconds=Convert-Invariant $deadlineSeconds
  $baseline.SampleIntervalSeconds=Convert-Invariant $SampleIntervalSeconds
  $baseline.TimestampUtc=$startedUtc.ToString('o',$Invariant); $baseline.ElapsedSeconds='0'; $baseline.WallClockElapsedSeconds='0'
  $baseline.SampleStatus='Baseline'; $baseline.SessionStatus='Running'
  $baseline.ProcessId=Convert-Invariant $ProcessId; $baseline.LogicalProcessorCount=Convert-Invariant $logicalProcessorCount
  $baseline.ProcessCpuSeconds=Convert-RowValue $process.CpuSeconds; $baseline.ProcessIoStatus=$process.ProcessIoStatus
  $baseline.PrivateBytes=Convert-RowValue $process.PrivateBytes; $baseline.WorkingSetBytes=Convert-RowValue $process.WorkingSetBytes
  $baseline.ReadOperationCount=Convert-RowValue $process.ReadOperationCount; $baseline.ReadTransferBytes=Convert-RowValue $process.ReadTransferBytes
  $baseline.WriteOperationCount=Convert-RowValue $process.WriteOperationCount; $baseline.WriteTransferBytes=Convert-RowValue $process.WriteTransferBytes
  $baseline.OtherOperationCount=Convert-RowValue $process.OtherOperationCount; $baseline.OtherTransferBytes=Convert-RowValue $process.OtherTransferBytes
  foreach ($key in $recorderEvidence.Keys) { $baseline[$key]=$recorderEvidence[$key] }
  foreach ($key in $packageEvidence.Keys) { $baseline[$key]=$packageEvidence[$key] }
  Write-MeasurementRecord $baseline

  $previous = $process
  $previousElapsed = 0.0
  while ($true) {
    $elapsed = $start.Elapsed.TotalSeconds
    if ($elapsed -ge $deadlineSeconds) { $sessionStatus='Completed'; break }
    $wait = [Math]::Min($SampleIntervalSeconds,[Math]::Max(1,[int][Math]::Ceiling($deadlineSeconds-$elapsed)))
    Start-Sleep -Seconds $wait
    $elapsed = $start.Elapsed.TotalSeconds
    $wallElapsed = ([DateTimeOffset]::UtcNow-$startedUtc).TotalSeconds
    $rowStatus = 'Sampled'
    try { $process = Get-ProcessSnapshot } catch { $process=$null; $rowStatus='TargetProcessExitedOrUnavailable' }
    if ($process -and $previous -and $process.StartTimeUtcTicks -ne $previous.StartTimeUtcTicks) { $process=$null; $rowStatus='TargetProcessInstanceChanged' }
    $recorderEvidence = Get-RecorderEvidence
    $interval = $elapsed-$previousElapsed
    $sameProcess = $process -and $previous -and $process.StartTimeUtcTicks -eq $previous.StartTimeUtcTicks
    $cpuDelta = if ($sameProcess -and $process.CpuSeconds -ge $previous.CpuSeconds) { $process.CpuSeconds-$previous.CpuSeconds } else { $null }
    $cpuPercentOne = if ($null -ne $cpuDelta -and $interval -gt 0) { 100.0*$cpuDelta/$interval } else { $null }
    $cpuPercentMachine = if ($null -ne $cpuPercentOne -and $logicalProcessorCount -gt 0) { $cpuPercentOne/$logicalProcessorCount } else { $null }
    $readOperationDelta = if ($sameProcess -and $null -ne $process.ReadOperationCount -and $null -ne $previous.ReadOperationCount -and $process.ReadOperationCount -ge $previous.ReadOperationCount) { $process.ReadOperationCount-$previous.ReadOperationCount } else { $null }
    $readDelta = if ($sameProcess -and $null -ne $process.ReadTransferBytes -and $null -ne $previous.ReadTransferBytes -and $process.ReadTransferBytes -ge $previous.ReadTransferBytes) { $process.ReadTransferBytes-$previous.ReadTransferBytes } else { $null }
    $writeOperationDelta = if ($sameProcess -and $null -ne $process.WriteOperationCount -and $null -ne $previous.WriteOperationCount -and $process.WriteOperationCount -ge $previous.WriteOperationCount) { $process.WriteOperationCount-$previous.WriteOperationCount } else { $null }
    $writeDelta = if ($sameProcess -and $null -ne $process.WriteTransferBytes -and $null -ne $previous.WriteTransferBytes -and $process.WriteTransferBytes -ge $previous.WriteTransferBytes) { $process.WriteTransferBytes-$previous.WriteTransferBytes } else { $null }
    $row = New-RecordShell
    $row.TestId=$TestId; $row.ReferenceTestId=$ReferenceTestId; $row.Profile=$Profile
    $row.TargetDurationMinutes=Convert-Invariant $DurationMinutes; $row.TargetDurationSeconds=Convert-Invariant $deadlineSeconds
    $row.SampleIntervalSeconds=Convert-Invariant $SampleIntervalSeconds
    $row.TimestampUtc=[DateTimeOffset]::UtcNow.ToString('o',$Invariant); $row.ElapsedSeconds=Convert-Invariant $elapsed; $row.WallClockElapsedSeconds=Convert-Invariant $wallElapsed
    $row.SampleStatus=$rowStatus; $row.SessionStatus='Running'; $row.ProcessId=Convert-Invariant $ProcessId
    $row.LogicalProcessorCount=Convert-Invariant $logicalProcessorCount
    $row.ProcessCpuSeconds=if($process){Convert-RowValue $process.CpuSeconds}else{''}
    $row.ProcessCpuDeltaSeconds=Convert-RowValue $cpuDelta
    $row.ProcessCpuPercentOfOneLogicalProcessor=Convert-RowValue $cpuPercentOne
    $row.ProcessCpuPercentOfMachine=Convert-RowValue $cpuPercentMachine
    $row.PrivateBytes=if($process){Convert-RowValue $process.PrivateBytes}else{''}
    $row.WorkingSetBytes=if($process){Convert-RowValue $process.WorkingSetBytes}else{''}
    $row.ProcessIoStatus=if($process){$process.ProcessIoStatus}else{'Unavailable'}
    $row.ReadOperationCount=if($process){Convert-RowValue $process.ReadOperationCount}else{''}
    $row.ReadOperationDelta=Convert-RowValue $readOperationDelta
    $row.ReadTransferBytes=if($process){Convert-RowValue $process.ReadTransferBytes}else{''}
    $row.ReadTransferDeltaBytes=Convert-RowValue $readDelta
    $row.WriteOperationCount=if($process){Convert-RowValue $process.WriteOperationCount}else{''}
    $row.WriteOperationDelta=Convert-RowValue $writeOperationDelta
    $row.WriteTransferBytes=if($process){Convert-RowValue $process.WriteTransferBytes}else{''}
    $row.WriteTransferDeltaBytes=Convert-RowValue $writeDelta
    $row.OtherOperationCount=if($process){Convert-RowValue $process.OtherOperationCount}else{''}
    $row.OtherTransferBytes=if($process){Convert-RowValue $process.OtherTransferBytes}else{''}
    foreach ($key in $recorderEvidence.Keys) { $row[$key]=$recorderEvidence[$key] }
    foreach ($key in $packageEvidence.Keys) { $row[$key]=$packageEvidence[$key] }
    Write-MeasurementRecord $row
    if ($rowStatus -ne 'Sampled') { $sessionStatus='Interrupted'; break }
    if ($process) { $previous=$process }
    $previousElapsed=$elapsed
    if ($elapsed -ge $deadlineSeconds) { $sessionStatus='Completed'; break }
  }
} catch {
  $exception = $_.Exception
  if ($exception -is [System.Management.Automation.PipelineStoppedException] -or $exception -is [System.OperationCanceledException]) {
    $sessionStatus='Interrupted'
  } else {
    $sessionStatus='Failed'
    $failureMessage=$exception.Message
  }
} finally {
  $summary=New-RecordShell
  $summary.TestId=$TestId; $summary.ReferenceTestId=$ReferenceTestId; $summary.Profile=$Profile
  $summary.TargetDurationMinutes=Convert-Invariant $DurationMinutes
  $summary.TargetDurationSeconds=Convert-Invariant $deadlineSeconds
  $summary.SampleIntervalSeconds=Convert-Invariant $SampleIntervalSeconds
  $summary.TimestampUtc=[DateTimeOffset]::UtcNow.ToString('o',$Invariant)
  $summary.ElapsedSeconds=Convert-Invariant $start.Elapsed.TotalSeconds
  $summary.WallClockElapsedSeconds=Convert-Invariant ([DateTimeOffset]::UtcNow-$startedUtc).TotalSeconds
  $summary.SampleStatus='SessionSummary'; $summary.SessionStatus=$sessionStatus
  $summary.ProcessId=Convert-Invariant $ProcessId
  $summary.LogicalProcessorCount=Convert-Invariant $logicalProcessorCount
  Write-MeasurementRecord $summary
}
if ($sessionStatus -eq 'Failed') { throw ("Acceptance measurement failed: {0}" -f $failureMessage) }
Write-Output ("Acceptance measurement {0}: profile={1}, elapsedSeconds={2}, samplesCsvCreated={3}" -f $sessionStatus,$Profile,$start.Elapsed.TotalSeconds,(Test-Path -LiteralPath $fullCsv))
