[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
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