# Draws every frame and writes the animated cursors (.ani) plus preview sheets.
param([string]$Out = $PSScriptRoot)
Add-Type -Path "$PSScriptRoot\src\SymbioteGen.cs" -ReferencedAssemblies System.Drawing
[SymbioteGen]::Build($Out)
Get-ChildItem $Out -Filter *.ani | ForEach-Object { "built $($_.Name)" }
