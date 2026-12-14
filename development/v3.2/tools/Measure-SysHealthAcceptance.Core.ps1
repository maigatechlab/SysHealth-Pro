function ConvertTo-NullableUInt64([object]$Value) {
  if ($null -eq $Value -or $Value -is [DBNull]) { return $null }
  try {
    $text = [Convert]::ToString($Value,[Globalization.CultureInfo]::InvariantCulture)
    [uint64]$parsed = 0
    if ([UInt64]::TryParse($text,[Globalization.NumberStyles]::Integer,[Globalization.CultureInfo]::InvariantCulture,[ref]$parsed)) { return $parsed }
  } catch {}
  return $null
}