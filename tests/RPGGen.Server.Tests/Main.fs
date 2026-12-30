module RPGGen.Server.Tests.Main

open Expecto

[<EntryPoint>]
let main argv =
    RPGGen.Core.Cues.keepPatterns ()
    runTestsInAssemblyWithCLIArgs [] argv
