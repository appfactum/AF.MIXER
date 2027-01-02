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
  'IMidiEndpointConnection'               = @{ 8 = 'Open'; 10 = 'AddMessageProcessingPlugin' }
  'IMidiMessageReceivedEventSource'       = @{ 6 = 'add_MessageReceived' }
  'IMidiMessageReceivedEventArgs'         = @{ 11 = 'FillWords' }
  'IMidiVirtualDeviceManagerStatics'      = @{ 6 = 'get_IsTransportAvailable'; 8 = 'CreateVirtualDevice' }
  'IMidiVirtualDevice'                    = @{ 6 = 'get_DeviceEndpointDeviceId' }
  'IMidiVirtualDeviceCreationConfigFactory' = @{ 6 = 'CreateInstance' }
  'IMidiVirtualDeviceCreationConfig'      = @{ 16 = 'put_DeclaredDeviceIdentity'; 21 = 'get_FunctionBlocks' }
  'IMidiDeclaredDeviceIdentity'           = @{ 8 = 'SetSystemExclusiveId'; 11 = 'SetDeviceFamily'; 14 = 'SetDeviceFamilyModelNumber'; 16 = 'SetSoftwareRevisionLevel' }
  'IMidiEndpointConnectionSource'         = @{ 12 = 'get_ConnectionId' }
  'IMidiEndpointDeviceInformationStatics' = @{ 9 = 'FindAll' }
  'IMidiEndpointDeviceInformation'        = @{ 6 = 'get_EndpointDeviceId'; 7 = 'get_Name'; 11 = 'GetDeclaredEndpointInfo'; 17 = 'GetDeclaredFunctionBlocks'; 19 = 'GetGroupTerminalBlocks'; 21 = 'GetTransportSuppliedInfo' }
  'IMidiDeclaredEndpointInfo'             = @{ 8 = 'put_Name'; 10 = 'put_ProductInstanceId'; 12 = 'put_SupportsMidi10Protocol'; 13 = 'get_SupportsMidi20Protocol'; 14 = 'put_SupportsMidi20Protocol'; 20 = 'put_HasStaticFunctionBlocks'; 22 = 'put_DeclaredFunctionBlockCount'; 24 = 'put_SpecificationVersionMajor'; 26 = 'put_SpecificationVersionMinor' }
  'IMidiEndpointTransportSuppliedInfo'    = @{ 21 = 'get_NativeDataFormat' }
  'IMidiFunctionBlock'                    = @{ 8 = 'put_Number'; 9 = 'get_Name'; 10 = 'put_Name'; 11 = 'get_IsActive'; 12 = 'put_IsActive'; 13 = 'get_Direction'; 14 = 'put_Direction'; 16 = 'put_UIHint'; 19 = 'get_FirstGroup'; 20 = 'put_FirstGroup'; 21 = 'get_GroupCount'; 22 = 'put_GroupCount'; 25 = 'put_MidiCIMessageVersionFormat' }
  'IMidiGroupTerminalBlock'               = @{ 7 = 'get_Name'; 8 = 'get_Direction'; 10 = 'get_FirstGroup'; 11 = 'get_GroupCount' }
  'IMidiGroup'                            = @{ 6 = 'get_Index' }
  'IMidiEndpointDeviceWatcherStatics'     = @{ 7 = 'Create' }
  'IMidiEndpointDeviceWatcher'            = @{ 6 = 'Start'; 10 = 'add_Added'; 12 = 'add_Removed'; 14 = 'add_Updated' }
}
# Diese Klassen werden als Parameter übergeben oder zurückgegeben: Dort reist ihre Standardschnittstelle.
$defaultInterfaces = @{
  'MidiVirtualDevice' = 'IMidiVirtualDevice'; 'MidiVirtualDeviceCreationConfig' = 'IMidiVirtualDeviceCreationConfig'; 'MidiDeclaredEndpointInfo' = 'IMidiDeclaredEndpointInfo'
  'MidiDeclaredDeviceIdentity' = 'IMidiDeclaredDeviceIdentity'; 'MidiFunctionBlock' = 'IMidiFunctionBlock'; 'MidiGroup' = 'IMidiGroup'; 'MidiEndpointConnection' = 'IMidiEndpointConnection'
  'MidiMessageReceivedEventArgs' = 'IMidiMessageReceivedEventArgs'
}
$stream = [IO.File]::OpenRead($file.FullName)
$image = [Reflection.PortableExecutable.PEReader]::new($stream)
$reader = [Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($image)
$found = @{}; $failures = 0
foreach ($handle in $reader.TypeDefinitions) {
  $type = $reader.GetTypeDefinition($handle)
  $name = $reader.GetString($type.Name)
  if ($defaultInterfaces.ContainsKey($name)) {
    $default = '(keine)'
    foreach ($implementationHandle in $type.GetInterfaceImplementations()) {
      $implementation = $reader.GetInterfaceImplementation($implementationHandle)
      foreach ($attributeHandle in $implementation.GetCustomAttributes()) {
        $constructor = $reader.GetCustomAttribute($attributeHandle).Constructor
        if ($constructor.Kind -ne 'MemberReference') { continue }
        $parent = $reader.GetMemberReference([Reflection.Metadata.MemberReferenceHandle]$constructor).Parent
        if ($parent.Kind -ne 'TypeReference' -or $reader.GetString($reader.GetTypeReference([Reflection.Metadata.TypeReferenceHandle]$parent).Name) -ne 'DefaultAttribute') { continue }
        $interface = $implementation.Interface
        $default = if ($interface.Kind -eq 'TypeDefinition') { $reader.GetString($reader.GetTypeDefinition([Reflection.Metadata.TypeDefinitionHandle]$interface).Name) } else { $reader.GetString($reader.GetTypeReference([Reflection.Metadata.TypeReferenceHandle]$interface).Name) }
      }
    }
    $isRight = $default -eq $defaultInterfaces[$name]
    if (-not $isRight) { $failures++ }
    Write-Host ("{0} {1}: Standardschnittstelle {2}" -f $(if ($isRight) { 'ok    ' } else { 'FALSCH' }), $name, $default)
    continue
  }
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
  if ($name -in 'IMidiSession', 'IMidiVirtualDeviceCreationConfigFactory', 'IMidiVirtualDeviceManagerStatics', 'IMidiDeclaredDeviceIdentity', 'IMidiEndpointDeviceInformationStatics', 'IMidiEndpointDeviceWatcherStatics') { Write-Host ('       ' + (($methods | ForEach-Object { "$($_.Name)/$($_.Parameters)" }) -join ', ')) }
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
