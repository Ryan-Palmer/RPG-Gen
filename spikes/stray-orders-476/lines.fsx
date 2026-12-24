// Runs only on commit e30d468f, which holds the rule: docs/design/stray-orders.md, section 4.
// #476: `CastChoice.namedOnlyAsTarget` on a fresh author's lines. No model.
//   dotnet fsi spikes/stray-orders-476/lines.fsx <file>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let doc = JsonDocument.Parse(File.ReadAllText fsi.CommandLineArgs[1])
let text (name: string) (entry: JsonElement) = entry.GetProperty(name).GetString() |> string
let texts (name: string) (entry: JsonElement) = [ for value in entry.GetProperty(name).EnumerateArray() -> value.GetString() |> string ]

type Hero = { Id: string; Input: string; Target: string; Acts: bool; Dropped: bool }

let judged =
    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() do
          let world = Fixtures.world (text "fixture" entry)

          for target in texts "targets" entry do
              let dropped = CastChoice.namedOnlyAsTarget world world.Characters[CharacterId target] (text "input" entry)
              { Id = text "id" entry; Input = text "input" entry; Target = target; Acts = List.contains target (texts "acts" entry); Dropped = dropped } ]

let actors, bare = judged |> List.partition _.Acts
let count (which: Hero list) = which |> List.filter _.Dropped |> List.length
printfn "heroes with an act: %d, of them taken for bare targets (wrong): %d" actors.Length (count actors)
printfn "bare targets: %d, of them found: %d" bare.Length (count bare)
for hero in judged do
    if hero.Acts = hero.Dropped then
        printfn "%s %s %s | %s" (if hero.Acts then "WRONG " else "missed") hero.Id hero.Target hero.Input
