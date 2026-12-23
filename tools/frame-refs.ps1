# Windows 10 1903+ system metadata, no downloaded SDK or runtime package.
$metadata=Join-Path $env:WINDIR 'System32\WinMetadata'
foreach($name in 'Foundation','Graphics','Storage') {"/r:$metadata\Windows.$name.winmd"}
foreach($name in 'System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Runtime.WindowsRuntime') {"/r:$name.dll"}
