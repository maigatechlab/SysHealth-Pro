[CmdletBinding()]
param(
  [Parameter(Mandatory=$true)][ValidateSet('IdleBaseline','Recording30m','Recording2h','Recording8h','Recording24h','MonitorAndRecording','NearCapacity','RepeatedSessions')][string]$Profile,
  [Parameter(Mandatory=$true)][ValidateRange(1,1440)][int]$DurationMinutes,
  [Parameter(Mandatory=$true)][ValidateRange(1,2147483647)][int]$ProcessId,
  [Parameter(Mandatory=$true)][string]$CsvPath,
  [Parameter(Mandatory=$true)][string]$RecorderPath,
  [ValidateRange(5,3600)][int]$SampleIntervalSeconds=30,
  [string]$TestId=([Guid]::NewGuid().ToString('D')),
  [string]$ReferenceTestId='',
  [string]$PackageIdentityName='',
  [string]$PackagePath,
  [switch]$Append
)

$ErrorActionPreference = 'Stop'
$Invariant = [Globalization.CultureInfo]::InvariantCulture
$CoverageStates = @('Confirmed','Partial','Unknown','Unavailable','TimedOut','Error','Delayed')
$CoverageProviders = @('cpu','memory','disk','gpu','ssd','power','events','ui','power-transitions')
$RecorderStates = @('off','starting','recording','stopping','degraded','interrupted')
$Columns = @(
  'TestId','ReferenceTestId','Profile','TargetDurationMinutes','SampleIntervalSeconds','TimestampUtc','ElapsedSeconds','WallClockElapsedSeconds','SampleStatus',
  'ProcessId','ProcessCpuSeconds','ProcessCpuDeltaSeconds','ProcessCpuPercentOfMachine','PrivateBytes','WorkingSetBytes','ProcessIoStatus',
  'ReadOperationCount','ReadOperationDelta','ReadTransferBytes','ReadTransferDeltaBytes','WriteOperationCount','WriteOperationDelta','WriteTransferBytes','WriteTransferDeltaBytes','OtherOperationCount','OtherTransferBytes',
  'RecorderLastObservedState','RecorderLastObservedRecordUtc','RecorderBytes','RecorderSegmentCount','RecorderFileCount','RecorderPathStatus','LastCheckpointUtcObserved','LastDurableSampleUtcObserved',
  'CoverageCpu','CoverageMemory','CoverageDisk','CoverageGpu','CoverageSsd','CoveragePower','CoverageEvents','CoverageUi','CoveragePowerTransitions',
  'PackageIdentityName','PackagePublisher','PackageVersion','PackageArchitecture','PackageLanguages','InstalledPackageFamilyName','InstalledPackageSignatureKind','InstalledPackageStatus',
  'PackageAuthenticodeStatus','PackageSignerThumbprint','PackageSha256'
)

if ($DurationMinutes -notin 30,120,480,1440 -and $Profile -in @('IdleBaseline','Recording30m','Recording2h','Recording8h','Recording24h','MonitorAndRecording')) {
  throw 'Acceptance duration must be 30, 120, 480, or 1440 minutes for a duration profile.'
}
if ($Profile -eq 'Recording30m' -and $DurationMinutes -ne 30) { throw 'Recording30m requires DurationMinutes 30.' }
if ($Profile -eq 'Recording2h' -and $DurationMinutes -ne 120) { throw 'Recording2h requires DurationMinutes 120.' }
if ($Profile -eq 'Recording8h' -and $DurationMinutes -ne 480) { throw 'Recording8h requires DurationMinutes 480.' }
if ($Profile -eq 'Recording24h' -and $DurationMinutes -ne 1440) { throw 'Recording24h requires DurationMinutes 1440.' }
if ($Profile -eq 'IdleBaseline' -and $DurationMinutes -ne 30) { throw 'IdleBaseline uses a 30-minute same-device baseline.' }
if ($Profile -eq 'MonitorAndRecording' -and $DurationMinutes -ne 120) { throw 'MonitorAndRecording uses a 2-hour profile.' }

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
    ReadOperationCount=if ($io) { [ulong]$io.ReadOperationCount } else { $null }
    ReadTransferBytes=if ($io) { [ulong]$io.ReadTransferCount } else { $null }
    WriteOperationCount=if ($io) { [ulong]$io.WriteOperationCount } else { $null }
    WriteTransferBytes=if ($io) { [ulong]$io.WriteTransferCount } else { $null }
    OtherOperationCount=if ($io) { [ulong]$io.OtherOperationCount } else { $null }
    OtherTransferBytes=if ($io) { [ulong]$io.OtherTransferCount } else { $null }
  }
}

function Convert-RowValue([object]$Value) { if ($null -eq $Value) { return '' }; return Convert-Invariant $Value }

$packageEvidence = Get-PackageEvidence
$process = Get-ProcessSnapshot
$recorderEvidence = Get-RecorderEvidence
$start = [Diagnostics.Stopwatch]::StartNew()
$startedUtc = [DateTimeOffset]::UtcNow
$previous = $process
$previousElapsed = 0.0
$deadlineSeconds = $DurationMinutes * 60.0
$headerWritten = Test-Path -LiteralPath $fullCsv

while ($true) {
  $elapsed = $start.Elapsed.TotalSeconds
  $rowStatus = 'Sampled'
  if ($elapsed -ge $deadlineSeconds) { break }
  $wait = [Math]::Min($SampleIntervalSeconds,[Math]::Max(1,[int][Math]::Ceiling($deadlineSeconds-$elapsed)))
  Start-Sleep -Seconds $wait
  $elapsed = $start.Elapsed.TotalSeconds
  $wallElapsed = ([DateTimeOffset]::UtcNow-$startedUtc).TotalSeconds
  try { $process = Get-ProcessSnapshot } catch { $process=$null; $rowStatus='TargetProcessExitedOrUnavailable' }
  if ($process -and $previous -and $process.StartTimeUtcTicks -ne $previous.StartTimeUtcTicks) { $process=$null; $rowStatus='TargetProcessInstanceChanged' }
  $recorderEvidence = Get-RecorderEvidence
  $interval = $elapsed-$previousElapsed
  $sameProcess = $process -and $previous -and $process.StartTimeUtcTicks -eq $previous.StartTimeUtcTicks
  $cpuDelta = if ($sameProcess -and $process.CpuSeconds -ge $previous.CpuSeconds) { $process.CpuSeconds-$previous.CpuSeconds } else { $null }
  $cpuPercent = if ($null -ne $cpuDelta -and $interval -gt 0) { 100.0*$cpuDelta/($interval*[Environment]::ProcessorCount) } else { $null }
  $readOperationDelta = if ($sameProcess -and $null -ne $process.ReadOperationCount -and $null -ne $previous.ReadOperationCount -and $process.ReadOperationCount -ge $previous.ReadOperationCount) { $process.ReadOperationCount-$previous.ReadOperationCount } else { $null }
  $readDelta = if ($sameProcess -and $null -ne $process.ReadTransferBytes -and $null -ne $previous.ReadTransferBytes -and $process.ReadTransferBytes -ge $previous.ReadTransferBytes) { $process.ReadTransferBytes-$previous.ReadTransferBytes } else { $null }
  $writeOperationDelta = if ($sameProcess -and $null -ne $process.WriteOperationCount -and $null -ne $previous.WriteOperationCount -and $process.WriteOperationCount -ge $previous.WriteOperationCount) { $process.WriteOperationCount-$previous.WriteOperationCount } else { $null }
  $writeDelta = if ($sameProcess -and $null -ne $process.WriteTransferBytes -and $null -ne $previous.WriteTransferBytes -and $process.WriteTransferBytes -ge $previous.WriteTransferBytes) { $process.WriteTransferBytes-$previous.WriteTransferBytes } else { $null }
  $row = [ordered]@{
    TestId=$TestId; ReferenceTestId=$ReferenceTestId; Profile=$Profile; TargetDurationMinutes=$DurationMinutes; SampleIntervalSeconds=$SampleIntervalSeconds
    TimestampUtc=[DateTimeOffset]::UtcNow.ToString('o',$Invariant); ElapsedSeconds=Convert-Invariant $elapsed; WallClockElapsedSeconds=Convert-Invariant $wallElapsed; SampleStatus=$rowStatus
    ProcessId=$ProcessId; ProcessCpuSeconds=if($process){Convert-RowValue $process.CpuSeconds}else{''}; ProcessCpuDeltaSeconds=Convert-RowValue $cpuDelta; ProcessCpuPercentOfMachine=Convert-RowValue $cpuPercent
    PrivateBytes=if($process){Convert-RowValue $process.PrivateBytes}else{''}; WorkingSetBytes=if($process){Convert-RowValue $process.WorkingSetBytes}else{''}; ProcessIoStatus=if($process){$process.ProcessIoStatus}else{'Unavailable'}
    ReadOperationCount=if($process){Convert-RowValue $process.ReadOperationCount}else{''}; ReadOperationDelta=Convert-RowValue $readOperationDelta; ReadTransferBytes=if($process){Convert-RowValue $process.ReadTransferBytes}else{''}; ReadTransferDeltaBytes=Convert-RowValue $readDelta
    WriteOperationCount=if($process){Convert-RowValue $process.WriteOperationCount}else{''}; WriteOperationDelta=Convert-RowValue $writeOperationDelta; WriteTransferBytes=if($process){Convert-RowValue $process.WriteTransferBytes}else{''}; WriteTransferDeltaBytes=Convert-RowValue $writeDelta
    OtherOperationCount=if($process){Convert-RowValue $process.OtherOperationCount}else{''}; OtherTransferBytes=if($process){Convert-RowValue $process.OtherTransferBytes}else{''}
  }
  foreach ($key in $recorderEvidence.Keys) { $row[$key]=$recorderEvidence[$key] }
  foreach ($key in $packageEvidence.Keys) { $row[$key]=$packageEvidence[$key] }
  $ordered = [pscustomobject]$row
  if ($headerWritten) { $ordered | Export-Csv -LiteralPath $fullCsv -NoTypeInformation -Append -Encoding UTF8 }
  else { $ordered | Export-Csv -LiteralPath $fullCsv -NoTypeInformation -Encoding UTF8; $headerWritten=$true }
  if ($process) { $previous=$process }
  $previousElapsed=$elapsed
  if ($rowStatus -ne 'Sampled') { break }
  if ($elapsed -ge $deadlineSeconds) { break }
}

Write-Output ("Acceptance measurement completed: profile={0}, elapsedSeconds={1}, samplesCsvCreated={2}" -f $Profile,$start.Elapsed.TotalSeconds,(Test-Path -LiteralPath $fullCsv))
