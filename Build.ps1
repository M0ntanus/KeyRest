[CmdletBinding()]
param([string]$ToolDirectory,[switch]$Restore)
& "$PSScriptRoot\driver\Build-Lab.ps1" @PSBoundParameters
