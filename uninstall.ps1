# Removes Symbiote Cursor: stops the listener, restores the normal cursors,
# deletes the Startup shortcut and the install folder.
$dest = Join-Path $env:LOCALAPPDATA 'SymbioteCursor'
$lnkPath = Join-Path ([Environment]::GetFolderPath('Startup')) 'Symbiote Cursor.lnk'

Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
    Where-Object { $_.CommandLine -match [regex]::Escape("$dest\run.ps1") } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Confirm:$false }

Add-Type -Name Spi -Namespace SymbioteUninstall -MemberDefinition '[DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint b, System.IntPtr c, uint d);'
[SymbioteUninstall.Spi]::SystemParametersInfo(0x57, 0, [IntPtr]::Zero, 0) | Out-Null  # reload normal cursors

Remove-Item $lnkPath -ErrorAction SilentlyContinue -Confirm:$false
if (Test-Path $dest) { Remove-Item $dest -Recurse -Force -Confirm:$false }
"Symbiote Cursor removed."
