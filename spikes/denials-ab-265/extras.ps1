# #265: extras.fsx with a build's DLLs (head's, so the cut guards judge the saved answers). No model.
param([string] $Build, [string] $Root, [string] $Runs, [switch] $Pages)
$folder = (Resolve-Path $Build).Path
$references = 'FSharp.SystemTextJson', 'FsToolkit.ErrorHandling', 'RPGGen.Core', 'RPGGen.Engine', 'RPGGen.Eval' | ForEach-Object { "-r:$folder\$_.dll" }
$last = if ($Pages) { '--pages' } else { '--totals' }
& dotnet fsi "--lib:$folder" @references "$PSScriptRoot\extras.fsx" $Root $Runs $last
exit $LASTEXITCODE
