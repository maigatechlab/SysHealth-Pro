function Get-PrivatePreviewExecutableMetadata {
  [CmdletBinding()]
  param([Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Path)

  $resolvedPath = (Resolve-Path -LiteralPath $Path -ErrorAction Stop).Path
  $versionInfo = [Diagnostics.FileVersionInfo]::GetVersionInfo($resolvedPath)
  $assemblyBytes = [IO.File]::ReadAllBytes($resolvedPath)
  if ($assemblyBytes.Length -eq 0) { throw 'Private preview executable is empty.' }

  # Load managed metadata from memory so reflection cannot retain a file handle on the staged executable.
  $assembly = [Reflection.Assembly]::ReflectionOnlyLoad($assemblyBytes)
  $assemblyVersion = $assembly.GetName().Version
  if (!$assemblyVersion) { throw 'Private preview executable assembly version is unavailable.' }
  $informationalAttributes = @($assembly.GetCustomAttributesData() | Where-Object { $_.AttributeType.FullName -eq 'System.Reflection.AssemblyInformationalVersionAttribute' })
  $informationalVersion = if ($informationalAttributes.Count -eq 1) { [string]$informationalAttributes[0].ConstructorArguments[0].Value } else { '' }

  return [PSCustomObject]@{
    FileVersionInfo = $versionInfo
    AssemblyVersion = $assemblyVersion.ToString()
    InformationalVersion = $informationalVersion
  }
}
