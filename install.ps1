# Installs Symbiote Cursor for the current user:
#   copies the files to %LOCALAPPDATA%\SymbioteCursor, builds the cursors,
#   adds a Startup shortcut, and starts the listener.
$ErrorActionPreference = 'Stop'
$dest = Join-Path $env:LOCALAPPDATA 'SymbioteCursor'
$startup = [Environment]::GetFolderPath('Startup')
$lnkPath = Join-Path $startup 'Symbiote Cursor.lnk'

# stop a running copy so its files can be replaced
Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
    Where-Object { $_.CommandLine -match [regex]::Escape("$dest\run.ps1") } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Confirm:$false }

New-Item -ItemType Directory -Force "$dest\src" | Out-Null
Copy-Item "$PSScriptRoot\run.ps1", "$PSScriptRoot\build.ps1", "$PSScriptRoot\uninstall.ps1" $dest -Force
Copy-Item "$PSScriptRoot\src\*.cs" "$dest\src" -Force

& powershell -NoProfile -ExecutionPolicy Bypass -File "$dest\build.ps1" -Out $dest

$ps = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
$ws = New-Object -ComObject WScript.Shell
$lnk = $ws.CreateShortcut($lnkPath)
$lnk.TargetPath = $ps
$lnk.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -STA -File `"$dest\run.ps1`""
$lnk.WorkingDirectory = $dest
$lnk.WindowStyle = 7
$lnk.Save()

Start-Process $lnkPath
"Installed to $dest. Press Alt+C to shapeshift into the next form, Alt+Shift+C to go back to the arrow."
