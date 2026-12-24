/// Heroes' conditions given by ops on a page where code cast a spell or used an item, or where a foe acted.
///   dotnet fsi spikes/condition-sources-281/cast.fsx 20261211
#load "pages.fsx"

open RPGGen.Core
open Pages

let turns = load (fun name -> name >= fsi.CommandLineArgs[1])

let magic (turn: Turn) =
    turn.Page.Actions
    |> List.map (fun action -> (sprintf "%A" action).Replace("\n", " "))
    |> List.filter (fun text -> text.Contains "CastSpell" || text.Contains "Cast " || text.Contains "UseItem" || text.Contains "Drink")

let rows =
    [ for turn in turns do
          if not (magic turn).IsEmpty then
              for who, condition, _ in given turn do
                  if isHero turn who then turn, who, condition ]

printfn "pages with a spell or item used: %d; heroes' conditions by ops there: %d" (turns |> List.filter (magic >> List.isEmpty >> not)).Length rows.Length
rows |> List.countBy (fun (_, _, condition) -> condition) |> List.iter (printfn "  %A")

for turn, who, condition in rows |> List.filter (fun (_, _, condition) -> condition <> Condition.Prone && condition <> Condition.Frightened) |> List.distinctBy (fun (turn, who, condition) -> turn.Page.Input, who, condition) |> List.truncate 30 do
    printfn "%A %A | %s | %s" who condition turn.Page.Input (turn.Page.Beat.Substring(0, min 230 turn.Page.Beat.Length))
