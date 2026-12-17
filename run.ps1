# Starts the Alt+C listener. install.ps1 runs this hidden at sign-in.
Add-Type -Path "$PSScriptRoot\src\SymbioteCursor.cs" -ReferencedAssemblies System.Windows.Forms, System.Drawing
[SymbioteCursor]::Run($PSScriptRoot)
