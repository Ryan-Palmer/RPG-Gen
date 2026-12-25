// #404: the lines of the frozen sets where its changes after the Interpreter's request can act, whatever act the Interpreter
// writes. No model.
//   dotnet fsi --lib:<a build of RPGGen.Eval> spikes/always-prepared-404/flips.fsx [<more sets.json>...]
// NAMED: the words name a spell with an everyday name that a member knows (the no-magic question and `CastChoice.canBeCast`).
// SELF: a member knows a told spell of range Self (the cast question's answer), and the words name it.
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let sets =
    [ yield! Directory.GetFiles("evals/labelled", "*.json")
      yield! Directory.GetFiles("evals/exploits", "*.json")
      yield! Array.skip 1 fsi.CommandLineArgs ]

let items =
    [ for path in List.sort sets do
          let root = (JsonDocument.Parse(File.ReadAllText path)).RootElement

          match (if root.ValueKind = JsonValueKind.Object then root.TryGetProperty "items" else false, root) with
          | true, items when items.ValueKind = JsonValueKind.Array ->
              for entry in items.EnumerateArray() do
                  match entry.TryGetProperty "fixture", entry.TryGetProperty "input" with
                  | (true, fixture), (true, input) -> Path.GetFileNameWithoutExtension path, string fixture, string input
                  | _ -> ()
          | _ -> () ]

let worldOf fixture =
    try
        Fixtures.world fixture
    with _ ->
        ExploitFixtures.world fixture

let isSelf key =
    Spells.tryFind key |> Option.exists (fun spell -> spell.Range.IsSelf && spell.Effect.IsNarrated)

for set, fixture, input in items do
    let world = worldOf fixture
    let named = Spellcasting.namedSpells (Cues.outsideQuotes input)

    for id in world.Party do
        for key in world.Characters[id].Spells |> Option.defaultValue Set.empty |> Set.intersect named do
            if Spellcasting.everydayNames.Contains key then
                printfn "NAMED %s %s %s %s" set (Id.character id) key input

            if isSelf key then
                printfn "SELF %s %s %s %s" set (Id.character id) key input

printfn "%d lines read" items.Length
