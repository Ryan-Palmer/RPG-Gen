// #297: the raw orders the model gives for chosen blind lines (spent), to see why a hero was missed or asked about. Not run yet.
#r "../../.run/eval-297/RPGGen.Core.dll"
#r "../../.run/eval-297/RPGGen.Engine.dll"
#r "../../.run/eval-297/RPGGen.Eval.dll"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")
let wanted = set [ "b09"; "b10"; "b15"; "b46"; "b49"; "b50"; "b51"; "b53"; "b54"; "b55" ]

for item in UnclearSet.load (Path.Combine(root, "evals", "labelled", "unclear-blind.json")) |> List.filter (_.Id >> wanted.Contains) do
    let world = Fixtures.world item.Fixture
    let view = Interpret.view world []
    match (Interpret.readFightWords engine world world.Combat.Value view item.Input CancellationToken.None).Result with
    | Error error -> printfn "%s %s" item.Id error
    | Ok words ->
        printfn "%s asks %A" item.Id words.LeftOut
        printfn "   %s" (Json.serialize words.Trace)
