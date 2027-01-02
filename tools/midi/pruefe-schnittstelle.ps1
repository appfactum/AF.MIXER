# Vergleicht die Methodenplätze, die AF.MIXER für die Windows MIDI Services benutzt (src/AF.Mixer.Audio/Midi), mit der
# amtlichen Metadatendatei aus Microsofts NuGet-Paket. Ein falscher Platz wäre ein Absturz auf Rechnern mit Windows 11 25H2.
# Aufruf: pwsh pruefe-schnittstelle.ps1 <Ordner mit dem entpackten Paket>
param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference = 'Stop'
$file = Get-ChildItem $Package -Recurse -Filter 'Windows.Devices.Midi2*.winmd' | Select-Object -First 1
if (-not $file) { Write-Host "Keine .winmd in $Package"; exit 1 }
Write-Host "Metadaten: $($file.FullName)"
# Platz = 6 Methoden von IUnknown und IInspectable + Reihenfolge in der Schnittstelle.
$expected = [ordered]@{
  'IMidiApiStatics'                       = @{ 6 = 'EnsureServiceAvailable'; 7 = 'GetCurrentlySelectedApiMode' }
  'IMidiSessionStatics'                   = @{ 6 = 'Create' }
  'IMidiSession'                          = @{ 10 = 'CreateEndpointConnection'; 12 = 'DisconnectEndpointConnection' }
  'IMidiEndpointConnection'               = @{ 8 = 'Open' }
  'IMidiEndpointConnectionSource'         = @{ 12 = 'get_ConnectionId' }
  'IMidiEndpointDeviceInformationStatics' = @{ 9 = 'FindAll' }
  'IMidiEndpointDeviceInformation'        = @{ 6 = 'get_EndpointDeviceId'; 7 = 'get_Name'; 11 = 'GetDeclaredEndpointInfo'; 17 = 'GetDeclaredFunctionBlocks'; 19 = 'GetGroupTerminalBlocks'; 21 = 'GetTransportSuppliedInfo' }
  'IMidiDeclaredEndpointInfo'             = @{ 13 = 'get_SupportsMidi20Protocol' }
  'IMidiEndpointTransportSuppliedInfo'    = @{ 21 = 'get_NativeDataFormat' }
  'IMidiFunctionBlock'                    = @{ 9 = 'get_Name'; 11 = 'get_IsActive'; 13 = 'get_Direction'; 19 = 'get_FirstGroup'; 21 = 'get_GroupCount' }
  'IMidiGroupTerminalBlock'               = @{ 7 = 'get_Name'; 8 = 'get_Direction'; 10 = 'get_FirstGroup'; 11 = 'get_GroupCount' }
  'IMidiGroup'                            = @{ 6 = 'get_Index' }
  'IMidiEndpointDeviceWatcherStatics'     = @{ 7 = 'Create' }
  'IMidiEndpointDeviceWatcher'            = @{ 6 = 'Start'; 10 = 'add_Added'; 12 = 'add_Removed'; 14 = 'add_Updated' }
}
$stream = [IO.File]::OpenRead($file.FullName)
$image = [Reflection.PortableExecutable.PEReader]::new($stream)
$reader = [Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($image)
$found = @{}; $failures = 0
foreach ($handle in $reader.TypeDefinitions) {
  $type = $reader.GetTypeDefinition($handle)
  $name = $reader.GetString($type.Name)
  if (-not $expected.Contains($name)) { continue }
  $found[$name] = $true
  $methods = @(foreach ($method in $type.GetMethods()) { $definition = $reader.GetMethodDefinition($method); [pscustomobject]@{ Name = $reader.GetString($definition.Name); Parameters = $definition.GetParameters().Count } })
  foreach ($slot in $expected[$name].Keys) {
    $actual = if ($slot - 6 -lt $methods.Count) { $methods[$slot - 6].Name } else { '(fehlt)' }
    # Überladene Methoden tragen in den Metadaten denselben Namen; die Reihenfolge zählt.
    $isRight = $actual -eq $expected[$name][$slot] -or $actual -eq $expected[$name][$slot].Replace('get_', 'get_')
    if (-not $isRight) { $failures++ }
    Write-Host ("{0} {1}[{2}] = {3}" -f $(if ($isRight) { 'ok    ' } else { 'FALSCH' }), $name, $slot, $actual)
  }
  if ($name -in 'IMidiSession', 'IMidiEndpointDeviceInformationStatics', 'IMidiEndpointDeviceWatcherStatics') { Write-Host ('       ' + (($methods | ForEach-Object { "$($_.Name)/$($_.Parameters)" }) -join ', ')) }
  foreach ($attribute in $type.GetCustomAttributes()) {
    $blob = $reader.GetBlobReader($reader.GetCustomAttribute($attribute).Value)
    if ($blob.Length -eq 20) { $null = $blob.ReadUInt16(); Write-Host ("       IID {0}" -f [Guid]::new($blob.ReadBytes(16))) }
  }
}
foreach ($name in $expected.Keys) { if (-not $found[$name]) { Write-Host "FALSCH $name nicht in den Metadaten"; $failures++ } }
$image.Dispose()
Write-Host ("Windows-Fassung dieses Rechners: {0}" -f [Environment]::OSVersion.Version)
if ($failures) { Write-Host "$failures Abweichungen"; exit 1 }
Write-Host 'Alle Methodenplätze stimmen.'
