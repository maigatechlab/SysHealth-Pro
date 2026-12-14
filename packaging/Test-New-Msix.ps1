[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Private\PreviewExecutableMetadata.ps1')
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$packager=Join-Path $root 'packaging\New-Msix.ps1'
$buildDirectory=Join-Path $root 'src'
$outputDirectory=Join-Path ([IO.Path]::GetTempPath()) ('syshealth-private-package-test-' + [guid]::NewGuid().ToString('N'))
function Invoke-PackagingValidation([string]$Name,[hashtable]$Overrides,[bool]$ExpectedSuccess) {
  $options=@{
    BuildDirectory=$buildDirectory
    OutputDirectory=$outputDirectory
    IdentityName='MaigaTechLab.SysHealthProPreview'
    Publisher='CN=D373EB93-8F4C-4B1A-9507-24B8241828F7'
    PublisherDisplayName='Maiga Tech Lab'
    Version='3.2.6.0'
    PreviewBuild=$true
    PrivateStorePreview=$true
    ValidateOnly=$true
  }
  foreach ($key in $Overrides.Keys) { $options[$key]=$Overrides[$key] }
  $passed=$true
  try { & $packager @options | Out-Null } catch { $passed=$false }
  if ($passed -ne $ExpectedSuccess) { throw "Packaging validation case '$Name' returned $passed, expected $ExpectedSuccess." }
  Write-Output ("PASS: packaging guard {0}" -f $Name)
}
function Test-PrivatePreviewMetadataCleanup {
  $testRoot = Join-Path ([IO.Path]::GetTempPath()) ('syshealth-preview-metadata-' + [guid]::NewGuid().ToString('N'))
  $stage = Join-Path $testRoot 'stage'
  New-Item -ItemType Directory -Path $stage -Force | Out-Null
  try {
    $cscCandidates = @(
      (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
      (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
    )
    $csc = $cscCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (!$csc) { throw 'In-box .NET Framework C# compiler unavailable for metadata cleanup regression test.' }

    $fixtureName = 'PrivatePreviewMetadataFixture_' + [guid]::NewGuid().ToString('N')
    $sourcePath = Join-Path $testRoot ($fixtureName + '.cs')
    $fixtureSource = @(
      'using System.Reflection;'
      '[assembly: AssemblyVersion("3.2.6.0")]'
      '[assembly: AssemblyFileVersion("3.2.6.0")]'
      '[assembly: AssemblyInformationalVersion("3.2.0-preview.6")]'
      'public static class PrivatePreviewMetadataFixture { public static int Value { get { return 1; } } }'
    ) -join "`r`n"
    [IO.File]::WriteAllText($sourcePath,$fixtureSource,[Text.Encoding]::ASCII)
    $fixturePath = Join-Path $testRoot ($fixtureName + '.exe')
    $compilerArguments = @('/nologo','/target:library',('"/out:{0}"' -f $fixturePath),('"{0}"' -f $sourcePath))
    $compile = Start-Process -FilePath $csc -ArgumentList $compilerArguments -Wait -PassThru -NoNewWindow
    if ($compile.ExitCode -ne 0 -or !(Test-Path -LiteralPath $fixturePath)) { throw "Could not compile synthetic metadata fixture (exit $($compile.ExitCode))." }

    $stagedExe = Join-Path $stage 'SysHealthPro.exe'
    Copy-Item -LiteralPath $fixturePath -Destination $stagedExe
    $metadata = Get-PrivatePreviewExecutableMetadata -Path $stagedExe
    $validInformationalVersion = $metadata.InformationalVersion -ceq '3.2.0-preview.6'
    if ($metadata.FileVersionInfo.FileVersion -cne '3.2.6.0' -or $metadata.FileVersionInfo.ProductVersion -cne $metadata.InformationalVersion -or $metadata.AssemblyVersion -cne '3.2.6.0' -or !$validInformationalVersion) {
      throw 'Synthetic executable metadata assertions failed during cleanup regression test.'
    }

    Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction Stop
    if (Test-Path -LiteralPath $stage) { throw 'Staged executable directory remained after metadata inspection.' }
    Write-Output 'PASS: in-memory executable metadata inspection preserves FileVersion, AssemblyVersion, and InformationalVersion assertions and permits immediate staged-directory deletion.'
  } finally {
    if (Test-Path -LiteralPath $testRoot) { Remove-Item -LiteralPath $testRoot -Recurse -Force -ErrorAction Stop }
    if (Test-Path -LiteralPath $testRoot) { throw 'Metadata cleanup regression fixture cleanup failed.' }
  }
}
Test-PrivatePreviewMetadataCleanup
Invoke-PackagingValidation 'official private identity accepted' @{} $true
Invoke-PackagingValidation 'wrong package identity rejected' @{IdentityName='MaigaTechLab.SysHealthPro.Preview'} $false
Invoke-PackagingValidation 'wrong publisher rejected' @{Publisher='CN=00000000-0000-0000-0000-000000000000'} $false
Invoke-PackagingValidation 'wrong publisher display rejected' @{PublisherDisplayName='Other Publisher'} $false
Invoke-PackagingValidation 'wrong package version rejected' @{Version='3.2.5.0'} $false
Invoke-PackagingValidation 'PreviewBuild requirement enforced' @{PreviewBuild=$false} $false
Invoke-PackagingValidation 'certified production configuration remains valid' @{IdentityName='MaigaTechLab.SysHealthPro';Version='3.1.2.0';PreviewBuild=$false;PrivateStorePreview=$false} $true
Invoke-PackagingValidation 'experimental development preview remains distinct' @{IdentityName='MaigaTechLab.SysHealthPro.Preview';PublisherDisplayName='Maiga Tech Lab — Experimental Preview';Version='3.2.5.0';PreviewBuild=$true;PrivateStorePreview=$false} $true
if (Test-Path -LiteralPath $outputDirectory) { throw 'ValidateOnly unexpectedly created an output directory or package.' }
Write-Output 'PASS: validation-only checks generated no MSIX and created no output directory.'