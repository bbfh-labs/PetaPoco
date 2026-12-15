# Run each assembly in a fresh Windows PowerShell process on the desktop CLR.
param([ValidateSet('net40','net45')] [string] $Target)
$ErrorActionPreference = 'Stop'
$path = (Resolve-Path "$PSScriptRoot/../PetaPoco/bin/Release/$Target/PetaPoco.dll").Path
$assembly = [Reflection.Assembly]::LoadFrom($path)
if ($assembly.GetName().Version -ne [version]'6.0.683.0') { throw 'Unexpected binary version' }
$hasAsync = $assembly.GetType('PetaPoco.Database', $true).GetMethods().Name -contains 'OpenSharedConnectionAsync'
if ($hasAsync -ne ($Target -eq 'net45')) { throw "Unexpected async surface for $Target" }
$sql = [PetaPoco.Sql]::Builder.Append('SELECT @0', [object[]]@(42))
if ($sql.SQL -ne 'SELECT @0' -or $sql.Arguments[0] -ne 42) { throw 'SQL builder mismatch' }
Write-Host "Passed $Target on $([Environment]::Version)"
