# #302: score.fsx with a build's DLLs (head's, so v2's guard judges the saved answers). No model.
param([string] $Build, [string] $Root, [string] $Runs, [switch] $Pages)
$folder = (Resolve-Path $Build).Path
$references = 'FSharp.SystemTextJson', 'FsToolkit.ErrorHandling', 'RPGGen.Core', 'RPGGen.Engine', 'RPGGen.Eval' | ForEach-Object { "-r:$folder\$_.dll" }
$last = if ($Pages) { '--pages' } else { '--totals' }
& dotnet fsi "--lib:$folder" @references "$PSScriptRoot\score.fsx" $Root $Runs $last
exit $LASTEXITCODE
