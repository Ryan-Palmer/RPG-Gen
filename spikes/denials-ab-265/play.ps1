# #265 run 1: play.fsx against a build folder. Prints the plan; plays (GPU) only with -Live.
#   pwsh -File spikes/denials-ab-265/play.ps1 <build folder> <label> <repeats> <items> [-Live]
param([string] $Build, [string] $Label, [int] $Repeats, [string] $Items, [switch] $Live, [string] $Endpoint = 'http://127.0.0.1:1234/v1')
$folder = (Resolve-Path $Build).Path
$names = 'FSharp.SystemTextJson', 'FsToolkit.ErrorHandling', 'RPGGen.Core', 'RPGGen.Engine', 'RPGGen.Eval'
$references = $names | ForEach-Object { "-r:$folder\$_.dll" }
$last = if ($Live) { '--live' } else { '--plan' }
& dotnet fsi "--lib:$folder" @references "$PSScriptRoot\play.fsx" $Label $Repeats $Items $Endpoint $last
exit $LASTEXITCODE
