module RPGGen.Eval.Program

[<EntryPoint>]
let main argv =
    match argv |> List.ofArray with
    | [ "probe" ] -> Probe.run().GetAwaiter().GetResult()
    | _ ->
        eprintfn "usage: RPGGen.Eval probe"
        2
