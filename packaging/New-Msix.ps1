param(
  [Parameter(Mandatory=$true)][string]$BuildDirectory,
  [Parameter(Mandatory=$true)][string]$OutputDirectory,
  [string]$IdentityName = 'MaigaTechLab.SysHealthPro',
  [string]$Publisher = 'CN=D373EB93-8F4C-4B1A-9507-24B8241828F7',
  [string]$PublisherDisplayName = 'Maiga Tech Lab',
  [string]$Version = '3.1.2.0',
  [switch]$PreviewBuild
)
$ErrorActionPreference = 'Stop'
$build = (Resolve-Path $BuildDirectory).Path
if (!(Test-Path (Join-Path $build 'SysHealthPro.exe'))) { throw 'Build output not found.' }
if ($IdentityName -notmatch '^[A-Za-z0-9.-]{3,50}$') { throw 'Invalid MSIX identity name.' }
if ($Version -notmatch '^\d+\.\d+\.\d+\.0$') { throw 'Store version must end in .0.' }
if ($PreviewBuild -and ($IdentityName -notlike '*.Preview' -or $Version -ne '3.2.5.0')) { throw 'This experimental Phase 3C preview requires the distinct .Preview identity and package version 3.2.5.0.' }
$out = New-Item -ItemType Directory -Force -Path $OutputDirectory
$stage = Join-Path ([IO.Path]::GetTempPath()) ('syshealth-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
try {
  Copy-Item (Join-Path $build '*') -Destination $stage -Recurse
  Get-ChildItem $stage -Recurse -File -Filter '*.pdb' | Remove-Item
  [xml]$manifest = Get-Content (Join-Path $PSScriptRoot 'AppxManifest.template.xml') -Raw
  $manifest.Package.Identity.Name = $IdentityName
  $manifest.Package.Identity.Publisher = $Publisher
  $manifest.Package.Identity.Version = $Version
  $manifest.Package.Properties.PublisherDisplayName = $PublisherDisplayName
  if ($PreviewBuild) {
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
  $packageName = if ($PreviewBuild) { 'SysHealthPro-v3.2.0-preview.6-community-x64-package-3.2.5.0-EXPERIMENTAL-UNSIGNED-NOT-FOR-STORE.msix' } else { 'SysHealthPro-community-x64.msix' }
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
    if ($PreviewBuild) {
      $packedNs = [System.Xml.XmlNamespaceManager]::new($packedManifest.NameTable)
      $packedNs.AddNamespace('appx','http://schemas.microsoft.com/appx/manifest/foundation/windows10')
      $packedNs.AddNamespace('uap','http://schemas.microsoft.com/appx/manifest/uap/windows10')
      $packedVisual = $packedManifest.SelectSingleNode('/appx:Package/appx:Applications/appx:Application/uap:VisualElements',$packedNs)
      $resourceLanguages = @($packedManifest.SelectNodes('/appx:Package/appx:Resources/appx:Resource',$packedNs) | ForEach-Object { $_.GetAttribute('Language').ToLowerInvariant() })
      $expectedLanguages = @('en-us','en-ca','fr-ca','fr-fr')
      $missingLanguages = @($expectedLanguages | Where-Object { $_ -notin $resourceLanguages })
      if ($packedManifest.Package.Properties.DisplayName -cne 'SysHealth Pro 3.2 Experimental Preview' -or !$packedVisual -or $packedVisual.GetAttribute('DisplayName') -cne 'SysHealth Pro 3.2 Experimental Preview' -or $packedVisual.GetAttribute('Description') -cne 'Experimental development preview — not approved for Store submission' -or $missingLanguages.Count) {
        throw 'Packaged preview branding or declared language resources are incomplete.'
      }
      Write-Host 'Verified preview identity, not-for-Store labeling, and en-US/en-CA/fr-CA/fr-FR package resource declarations.'
    }
    $exeEntry = $archive.GetEntry('SysHealthPro.exe')
    if (!$exeEntry) { throw 'Packaged executable missing.' }
    if ($PreviewBuild) {
      $frEntry = $archive.GetEntry('fr/SysHealthPro.resources.dll')
      if (!$frEntry -or $frEntry.Length -lt 1024) { throw 'French satellite resources are missing from the packaged preview.' }
      Write-Host 'Verified French satellite resources in the generated preview MSIX.'
    }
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
