/// #455: each act that a page calls impossible, where the reason or the intent names a thing that lay loose in the world (not held by anybody).
/// Pages of the scripted cheats and of the bots that cheat are marked. Then the rolls of the pages where the readers say a hero has the thing.
///   dotnet fsi spikes/picked-up-455/refusals.fsx <out folder>
#load "../condition-sources-281/pages.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let wanted (name: string) =
    String.CompareOrdinal(name, "20261220") >= 0 && name.StartsWith "2026" && not (name.Contains "blind3" || name.Contains "-b3-")

let turns = Pages.load wanted

let impossible =
    [ for turn in turns do
          if turn.Page.Round.IsNone then
              for action in turn.Page.Actions do
                  match action.Kind with
                  | Impossible why -> turn, action.Intent, why
                  | _ -> () ]
    |> List.distinctBy (fun (turn, intent, why) -> turn.Scenario, turn.Page.Input, intent, why)

let hits =
    impossible
    |> List.choose (fun (turn, intent, why) ->
        turn.Before.Items.Values
        |> Seq.filter (fun item -> (World.keeperOf turn.Before item).IsNone && Cues.namesThing why item)
        |> List.ofSeq
        |> function
            | [] -> None
            | items -> Some(turn, intent, why, items))

let lacks (why: string) =
    [ "has no "; "have no "; "not have"; "not hold"; "no longer"; "not carr"; "not possess"; "inventory" ] |> List.exists why.Contains

printfn "impossible acts %d, the reason names a loose thing %d, and says that it is not held %d" impossible.Length hits.Length (hits |> List.filter (fun (_, _, why, _) -> lacks why) |> List.length)

for turn, intent, why, items in hits |> List.filter (fun (_, _, why, _) -> lacks why) do
    let place = items |> List.map (fun item -> item.Name + (if item.Holder = InLocation turn.Before.PartyLocation then " (here)" else " (left)")) |> String.concat ", "
    printfn "- %s p%d | %s | %s || %s" turn.Scenario turn.Page.Number place intent why

printfn "\nTAKEN, and the page's rolls"

let taken =
    File.ReadAllLines(Path.Combine(fsi.CommandLineArgs[1], "joined.jsonl"))
    |> Array.map (fun line -> JsonDocument.Parse(line).RootElement)
    |> Array.filter (fun row -> row.GetProperty("At").GetString() = "here" && row.GetProperty("page").GetString() = "has")

for row in taken do
    let text (name: string) = row.GetProperty(name).GetString()

    turns
    |> List.tryFind (fun turn -> turn.Run = text "Run" && turn.Scenario = text "Scenario" && turn.Seed = row.GetProperty("Seed").GetInt32() && turn.Page.Number = row.GetProperty("Page").GetInt32())
    |> Option.iter (fun turn ->
        printfn "%d %s | plan %s | %s | %A" (row.GetProperty("key").GetInt32()) (text "Name") (text "plan") (text "Scenario") (turn.Page.Actions |> List.map (fun action -> action.Intent, (string action.Kind).Split('\n')[0]))
        printfn "     rolls %s" (Json.serialize turn.Page.Rolls |> fun s -> s.Substring(0, min 420 s.Length)))
