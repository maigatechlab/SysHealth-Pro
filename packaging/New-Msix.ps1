param(
  [Parameter(Mandatory=$true)][string]$BuildDirectory,
  [Parameter(Mandatory=$true)][string]$OutputDirectory,
  [string]$IdentityName = 'MaigaTechLab.SysHealthPro',
  [string]$Publisher = 'CN=D373EB93-8F4C-4B1A-9507-24B8241828F7',
  [string]$PublisherDisplayName = 'Maiga Tech Lab',
  [string]$Version = '3.1.2.0',
  [switch]$PreviewBuild,
  [switch]$PrivateStorePreview,
  [switch]$ValidateOnly
)
$ErrorActionPreference = 'Stop'
function Get-PackageFamilyNameFromIdentity([string]$Name,[string]$PackagePublisher) {
  $algorithm = [System.Security.Cryptography.SHA256]::Create()
  try { $hash = $algorithm.ComputeHash([System.Text.Encoding]::Unicode.GetBytes($PackagePublisher)) } finally { $algorithm.Dispose() }
  $bits = (($hash | Select-Object -First 8 | ForEach-Object { [Convert]::ToString([int]$_,2).PadLeft(8,'0') }) -join '').PadRight(65,'0')
  $alphabet = '0123456789ABCDEFGHJKMNPQRSTVWXYZ'
  $publisherId = ''
  for ($i=0; $i -lt $bits.Length; $i+=5) { $publisherId += $alphabet[[Convert]::ToInt32($bits.Substring($i,5),2)] }
  return $Name + '_' + $publisherId.ToLowerInvariant()
}
$build = (Resolve-Path $BuildDirectory).Path
if (!$ValidateOnly -and !(Test-Path (Join-Path $build 'SysHealthPro.exe'))) { throw 'Build output not found.' }
if ($IdentityName -notmatch '^[A-Za-z0-9.-]{3,50}$') { throw 'Invalid MSIX identity name.' }
if ($Version -notmatch '^\d+\.\d+\.\d+\.0$') { throw 'Store version must end in .0.' }
if ($PrivateStorePreview) {
  if (!$PreviewBuild) { throw 'Official private Store preview requires PreviewBuild=true.' }
  if ($IdentityName -cne 'MaigaTechLab.SysHealthProPreview' -or $Publisher -cne 'CN=D373EB93-8F4C-4B1A-9507-24B8241828F7' -or $PublisherDisplayName -cne 'Maiga Tech Lab' -or $Version -cne '3.2.6.0') {
    throw 'Private Store preview identity, publisher, publisher display name, and package version must exactly match the approved Partner Center mapping.'
  }
  $expectedFamilyName = 'MaigaTechLab.SysHealthProPreview_391jwzggqn0tm'
  $computedFamilyName = Get-PackageFamilyNameFromIdentity $IdentityName $Publisher
  if ($computedFamilyName -cne $expectedFamilyName) { throw 'Computed package family name does not match the verified Partner Center mapping.' }
} elseif ($PreviewBuild -and ($IdentityName -notlike '*.Preview' -or $Version -ne '3.2.5.0')) {
  throw 'This experimental Phase 3C preview requires the distinct .Preview identity and package version 3.2.5.0.'
}
$manifestTemplatePath = if ($PrivateStorePreview) { Join-Path $PSScriptRoot 'AppxManifest.PrivateStorePreview.template.xml' } else { Join-Path $PSScriptRoot 'AppxManifest.template.xml' }
[xml]$manifestTemplate = Get-Content -LiteralPath $manifestTemplatePath -Raw
if ($PrivateStorePreview) {
  $templateIdentity = $manifestTemplate.Package.Identity
  if ($templateIdentity.Name -cne 'MaigaTechLab.SysHealthProPreview' -or $templateIdentity.Publisher -cne 'CN=D373EB93-8F4C-4B1A-9507-24B8241828F7' -or $templateIdentity.Version -cne '3.2.6.0' -or $manifestTemplate.Package.Properties.DisplayName -cne 'SysHealth Pro Preview' -or $manifestTemplate.Package.Properties.PublisherDisplayName -cne 'Maiga Tech Lab') {
    throw 'Dedicated private Store preview manifest template does not match the approved Partner Center identity.'
  }
  $nsCheck = [System.Xml.XmlNamespaceManager]::new($manifestTemplate.NameTable)
  $nsCheck.AddNamespace('appx','http://schemas.microsoft.com/appx/manifest/foundation/windows10')
  $nsCheck.AddNamespace('uap','http://schemas.microsoft.com/appx/manifest/uap/windows10')
  $templateVisual = $manifestTemplate.SelectSingleNode('/appx:Package/appx:Applications/appx:Application/uap:VisualElements',$nsCheck)
  if (!$templateVisual -or $templateVisual.GetAttribute('DisplayName') -cne 'SysHealth Pro Preview' -or $templateVisual.GetAttribute('Description') -cne 'Private beta preview for authorized testers') {
    throw 'Dedicated private Store preview manifest must identify the app as a private beta.'
  }
  $templateLanguages = @($manifestTemplate.SelectNodes('/appx:Package/appx:Resources/appx:Resource',$nsCheck) | ForEach-Object { $_.GetAttribute('Language').ToLowerInvariant() } | Sort-Object -Unique)
  if (($templateLanguages -join ';') -cne 'en-ca;en-us;fr-ca;fr-fr') { throw 'Private Store preview template must declare exactly en-US, en-CA, fr-CA and fr-FR.' }
  $templateApplication = $manifestTemplate.SelectSingleNode('/appx:Package/appx:Applications/appx:Application',$nsCheck)
  $templateTarget = $manifestTemplate.SelectSingleNode('/appx:Package/appx:Dependencies/appx:TargetDeviceFamily',$nsCheck)
  $templateCapabilities = @($manifestTemplate.SelectNodes('/appx:Package/appx:Capabilities/*',$nsCheck) | ForEach-Object { $_.GetAttribute('Name') })
  if (!$templateApplication -or $templateApplication.GetAttribute('Id') -cne 'SysHealthPro' -or !$templateTarget -or $templateTarget.GetAttribute('MinVersion') -cne '10.0.19041.0' -or $templateCapabilities.Count -ne 1 -or $templateCapabilities[0] -cne 'runFullTrust') {
    throw 'Private Store preview application ID, minimum Windows version, or capability set differs from the reviewed WPF configuration.'
  }
}
if ($ValidateOnly) {
  if ($PrivateStorePreview) { Write-Host 'Private Store preview identity and manifest configuration validated; no MSIX was generated.' }
  else { Write-Host 'Packaging configuration validated; no MSIX was generated.' }
  return
}
$out = New-Item -ItemType Directory -Force -Path $OutputDirectory
$stage = Join-Path ([IO.Path]::GetTempPath()) ('syshealth-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
try {
  Copy-Item (Join-Path $build '*') -Destination $stage -Recurse
  Get-ChildItem $stage -Recurse -File -Filter '*.pdb' | Remove-Item
  if ($PrivateStorePreview) {
    $previewExe = Join-Path $stage 'SysHealthPro.exe'
    $versionInfo = [Diagnostics.FileVersionInfo]::GetVersionInfo($previewExe)
    $assemblyVersion = [Reflection.AssemblyName]::GetAssemblyName($previewExe).Version.ToString()
    $assembly = [Reflection.Assembly]::ReflectionOnlyLoadFrom($previewExe)
    $informationalAttributes = @($assembly.GetCustomAttributesData() | Where-Object { $_.AttributeType.FullName -eq 'System.Reflection.AssemblyInformationalVersionAttribute' })
    $informationalVersion = if ($informationalAttributes.Count -eq 1) { [string]$informationalAttributes[0].ConstructorArguments[0].Value } else { '' }
    $expectedInformationalVersionPattern = '^3\.2\.0-preview\.6(?:\+[0-9a-f]{40})?$'
    if ($versionInfo.FileVersion -cne '3.2.6.0' -or $assemblyVersion -cne '3.2.6.0' -or $versionInfo.ProductVersion -cne $informationalVersion -or $informationalVersion -notmatch $expectedInformationalVersionPattern) {
      throw 'Private preview executable must carry file/assembly version 3.2.6.0 and preview informational version 3.2.0-preview.6, optionally with the source revision.'
    }
    if (Test-Path -LiteralPath (Join-Path $stage 'Resources\Professional')) { throw 'Community private preview output unexpectedly contains Professional resources.' }
    Write-Host "Verified executable file/assembly version 3.2.6.0 and preview informational version $informationalVersion."
  }
  [xml]$manifest = Get-Content -LiteralPath $manifestTemplatePath -Raw
  $manifest.Package.Identity.Name = $IdentityName
  $manifest.Package.Identity.Publisher = $Publisher
  $manifest.Package.Identity.Version = $Version
  $manifest.Package.Properties.PublisherDisplayName = $PublisherDisplayName
  if ($PreviewBuild -and !$PrivateStorePreview) {
    $manifest.Package.Properties.DisplayName = 'SysHealth Pro 3.2 Experimental Preview'
    $ns = [System.Xml.XmlNamespaceManager]::new($manifest.NameTable)
    $ns.AddNamespace('appx','http://schemas.microsoft.com/appx/manifest/foundation/windows10')
    $ns.AddNamespace('uap','http://schemas.microsoft.com/appx/manifest/uap/windows10')
    $visual = $manifest.SelectSingleNode('/appx:Package/appx:Applications/appx:Application/uap:VisualElements',$ns)
    if (!$visual) { throw 'Preview manifest visual elements were not found.' }
    $visual.SetAttribute('DisplayName','SysHealth Pro 3.2 Experimental Preview')
    $visual.SetAttribute('Description','Experimental development preview — not approved for Store submission')
    $resources = $manifest.SelectSingleNode('/appx:Package/appx:Resources',$ns)
    if (!$resources) { throw 'Preview manifest resource declarations were not found.' }
    foreach ($language in @('en-us','en-ca','fr-ca','fr-fr')) {
      if (!$resources.SelectSingleNode("appx:Resource[@Language='$language']",$ns)) {
        $resource = $manifest.CreateElement('Resource',$ns.LookupNamespace('appx'))
        $resource.SetAttribute('Language',$language)
        [void]$resources.AppendChild($resource)
      }
    }
  }
  $manifest.Save((Join-Path $stage 'AppxManifest.xml'))
  $assets = New-Item -ItemType Directory -Force -Path (Join-Path $stage 'Assets')
  Add-Type -AssemblyName System.Drawing
  $brandingLogo = Join-Path (Split-Path $PSScriptRoot -Parent) 'store-assets\branding\Store-Icon-300.png'
  if (!(Test-Path -LiteralPath $brandingLogo -PathType Leaf)) { throw 'Official SysHealth Pro branding logo not found.' }
  $sourceLogo = [System.Drawing.Image]::FromFile($brandingLogo)
  try {
  foreach ($name in @('StoreLogo.png','Square150x150Logo.png','Square44x44Logo.png')) {
    $size = switch ($name) { 'StoreLogo.png' {50} 'Square150x150Logo.png' {150} default {44} }
    $bitmap = [System.Drawing.Bitmap]::new($size,$size)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
      $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
      $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
      $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
      $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
      $graphics.DrawImage($sourceLogo,0,0,$size,$size)
      $bitmap.Save((Join-Path $assets.FullName $name),[System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
  }
  } finally { $sourceLogo.Dispose() }
  $sdk = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
  $tool = Get-ChildItem $sdk -Filter MakeAppx.exe -Recurse -File | Where-Object { $_.Directory.Name -eq 'x64' } | Sort-Object FullName -Descending | Select-Object -First 1
  if (!$tool) { throw 'Windows SDK MakeAppx.exe not found.' }
  if ($PreviewBuild) {
    $manifestTool = Get-ChildItem $sdk -Filter mt.exe -Recurse -File | Where-Object { $_.Directory.Name -eq 'x64' } | Sort-Object FullName -Descending | Select-Object -First 1
    if (!$manifestTool) { throw 'Windows SDK mt.exe not found; the preview execution level cannot be verified.' }
    $embeddedManifestPath = Join-Path $stage 'embedded-execution-manifest.xml'
    $inputResource = '-inputresource:' + (Join-Path $build 'SysHealthPro.exe') + ';#1'
    & $manifestTool.FullName $inputResource ('-out:' + $embeddedManifestPath)
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $embeddedManifestPath -PathType Leaf)) { throw 'Could not extract the preview executable manifest.' }
    [xml]$embeddedManifest = Get-Content -LiteralPath $embeddedManifestPath -Raw
    $executionNode = $embeddedManifest.SelectSingleNode("//*[local-name()='requestedExecutionLevel']")
    if (!$executionNode -or $executionNode.GetAttribute('level') -cne 'asInvoker' -or $executionNode.GetAttribute('uiAccess') -cne 'false') { throw 'Community preview executable must retain standard-user asInvoker execution.' }
    Remove-Item -LiteralPath $embeddedManifestPath -Force
  }
  $packageName = if ($PrivateStorePreview) { 'SysHealthPro-3.2.6.0-Community-x64-PRIVATE-STORE-CANDIDATE-UNSIGNED-NOT-SUBMITTED.msix' } elseif ($PreviewBuild) { 'SysHealthPro-v3.2.0-preview.6-community-x64-package-3.2.5.0-EXPERIMENTAL-UNSIGNED-NOT-FOR-STORE.msix' } else { 'SysHealthPro-community-x64.msix' }
  $package = Join-Path $out.FullName $packageName
  & $tool.FullName pack /d $stage /p $package /o
  if ($LASTEXITCODE -ne 0) { throw "MSIX packaging failed: $LASTEXITCODE" }
  # Inspect the generated package rather than only trusting the staging manifest.
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  $archive = [System.IO.Compression.ZipFile]::OpenRead($package)
  try {
    $entry = $archive.GetEntry('AppxManifest.xml')
    if (!$entry) { throw 'Packaged manifest missing.' }
    $reader = [System.IO.StreamReader]::new($entry.Open())
    try { [xml]$packedManifest = $reader.ReadToEnd() } finally { $reader.Dispose() }
    $id = $packedManifest.Package.Identity
    if ($id.Name -cne $IdentityName -or $id.Publisher -cne $Publisher -or $id.Version -cne $Version -or $id.ProcessorArchitecture -cne 'x64' -or $packedManifest.Package.Properties.PublisherDisplayName -cne $PublisherDisplayName) {
      throw 'Generated MSIX identity does not match requested package configuration.'
    }
    if ($PrivateStorePreview) {
      $packedFamilyName = Get-PackageFamilyNameFromIdentity $id.Name $id.Publisher
      if ($packedFamilyName -cne 'MaigaTechLab.SysHealthProPreview_391jwzggqn0tm') { throw 'Packed package identity resolves to an unexpected family name.' }
      Write-Host "Verified expected package family name: $packedFamilyName"
    }
    $packageNs = [System.Xml.XmlNamespaceManager]::new($packedManifest.NameTable)
    $packageNs.AddNamespace('appx','http://schemas.microsoft.com/appx/manifest/foundation/windows10')
    $packageNs.AddNamespace('uap','http://schemas.microsoft.com/appx/manifest/uap/windows10')
    $applicationNode = $packedManifest.SelectSingleNode('/appx:Package/appx:Applications/appx:Application',$packageNs)
    $targetFamily = $packedManifest.SelectSingleNode('/appx:Package/appx:Dependencies/appx:TargetDeviceFamily',$packageNs)
    $capabilityNodes = @($packedManifest.SelectNodes('/appx:Package/appx:Capabilities/*',$packageNs))
    $capabilityNames = @($capabilityNodes | ForEach-Object { $_.GetAttribute('Name') })
    if (!$applicationNode -or $applicationNode.GetAttribute('Id') -cne 'SysHealthPro' -or !$targetFamily -or $targetFamily.GetAttribute('MinVersion') -cne '10.0.19041.0' -or $capabilityNames.Count -ne 1 -or $capabilityNames[0] -cne 'runFullTrust') {
      throw 'Packaged application ID, minimum Windows version, or capability set does not match the reviewed WPF package configuration.'
    }
    $expectedLanguages = if ($PreviewBuild) { @('en-us','en-ca','fr-ca','fr-fr') } else { @('en-us') }
    $actualLanguages = @($packedManifest.SelectNodes('/appx:Package/appx:Resources/appx:Resource',$packageNs) | ForEach-Object { $_.GetAttribute('Language').ToLowerInvariant() } | Sort-Object -Unique)
    if (($expectedLanguages | Sort-Object -Unique) -join ';' -cne ($actualLanguages -join ';')) { throw 'Packaged language resource declarations do not match the selected package mode.' }
    if ($PreviewBuild) {
      $packedNs = [System.Xml.XmlNamespaceManager]::new($packedManifest.NameTable)
      $packedNs.AddNamespace('appx','http://schemas.microsoft.com/appx/manifest/foundation/windows10')
      $packedNs.AddNamespace('uap','http://schemas.microsoft.com/appx/manifest/uap/windows10')
      $packedVisual = $packedManifest.SelectSingleNode('/appx:Package/appx:Applications/appx:Application/uap:VisualElements',$packedNs)
      $resourceLanguages = @($packedManifest.SelectNodes('/appx:Package/appx:Resources/appx:Resource',$packedNs) | ForEach-Object { $_.GetAttribute('Language').ToLowerInvariant() })
      $expectedLanguages = @('en-us','en-ca','fr-ca','fr-fr')
      $missingLanguages = @($expectedLanguages | Where-Object { $_ -notin $resourceLanguages })
      $expectedDisplayName = if ($PrivateStorePreview) { 'SysHealth Pro Preview' } else { 'SysHealth Pro 3.2 Experimental Preview' }
      $expectedDescription = if ($PrivateStorePreview) { 'Private beta preview for authorized testers' } else { 'Experimental development preview — not approved for Store submission' }
      if ($packedManifest.Package.Properties.DisplayName -cne $expectedDisplayName -or !$packedVisual -or $packedVisual.GetAttribute('DisplayName') -cne $expectedDisplayName -or $packedVisual.GetAttribute('Description') -cne $expectedDescription -or $missingLanguages.Count) {
        throw 'Packaged preview branding or declared language resources are incomplete.'
      }
      if ($PrivateStorePreview) { Write-Host 'Verified private Store preview identity, private-beta labeling, and all four culture declarations.' }
      else { Write-Host 'Verified experimental preview identity, not-for-Store labeling, and all four culture declarations.' }
    }
    $exeEntry = $archive.GetEntry('SysHealthPro.exe')
    if (!$exeEntry) { throw 'Packaged executable missing.' }
    if ($PreviewBuild) {
      $frEntry = $archive.GetEntry('fr/SysHealthPro.resources.dll')
      if (!$frEntry -or $frEntry.Length -lt 1024) { throw 'French satellite resources are missing from the packaged preview.' }
      Write-Host 'Verified French satellite resources in the generated preview MSIX.'
    }
    foreach ($logo in @(@{Name='Assets/StoreLogo.png';Size=50},@{Name='Assets/Square150x150Logo.png';Size=150},@{Name='Assets/Square44x44Logo.png';Size=44})) {
      $logoEntry = $archive.GetEntry($logo.Name)
      if (!$logoEntry) { throw "Packaged branding asset missing: $($logo.Name)" }
      $logoStream = $logoEntry.Open()
      $logoImage = $null
      try {
        $logoImage = [System.Drawing.Image]::FromStream($logoStream)
        if ($logoImage.Width -ne $logo.Size -or $logoImage.Height -ne $logo.Size) { throw "Packaged branding asset has unexpected dimensions: $($logo.Name)" }
      } finally { if ($logoImage) { $logoImage.Dispose() }; $logoStream.Dispose() }
    }
    Write-Host 'Verified packaged Store logos: 50x50, 150x150, and 44x44 PNG.'
    $memory = New-Object System.IO.MemoryStream
    $stream = $exeEntry.Open()
    try { $stream.CopyTo($memory); $bytes = $memory.ToArray() } finally { $stream.Dispose(); $memory.Dispose() }
    foreach ($offset in @(0,1)) {
      $wide = [System.Text.Encoding]::Unicode.GetString($bytes, $offset, $bytes.Length - $offset)
      foreach ($marker in @('http://127.0.0.1:11434/api/generate','Ollama (experimental)','Generate local interpretation')) {
        if ($wide.Contains($marker)) { throw 'Store package contains excluded inference functionality.' }
      }
    }
    Write-Host 'Verified Store executable does not contain excluded inference endpoint or UI markers.'
    Write-Host "Verified packaged manifest: $IdentityName | $PublisherDisplayName | $Version | x64"
  } finally { $archive.Dispose() }
  Get-FileHash $package -Algorithm SHA256 | ForEach-Object { "$($_.Hash.ToLowerInvariant())  $packageName" } | Set-Content (Join-Path $out.FullName 'SHA256SUMS.txt') -Encoding ascii
} finally {
  Remove-Item -LiteralPath $stage -Recurse -Force
}
