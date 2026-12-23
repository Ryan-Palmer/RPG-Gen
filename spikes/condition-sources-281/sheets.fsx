/// Random samples (by hash) of the conditions ops gave, for blind readers. Writes heroes.md, others.md and their keys.
///   dotnet fsi spikes/condition-sources-281/sheets.fsx 20261211 <out folder>
#load "pages.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open RPGGen.Core
open Pages

let since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
Directory.CreateDirectory out |> ignore
let hash (text: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes text))

let every =
    [ for turn in load (fun name -> name >= since) do
          for who, condition, _ in given turn do
              turn, who, condition ]

let key (turn: Turn, who, condition: Condition) = $"{turn.Run}\t{turn.Scenario}\t{turn.Seed}\t{turn.Page.Number}\t{Id.character who}\t{condition}"
let pick count rows = rows |> List.sortBy (key >> fun text -> hash ("sources/" + text)) |> List.truncate count
let hero (turn, who, _) = isHero turn who
let calm (turn: Turn, _, _) = turn.Page.Round.IsNone

let heroes =
    [ [ Condition.Poisoned ], 60
      [ Condition.Restrained ], 60
      [ Condition.Prone ], 50
      [ Condition.Blinded ], 30
      [ Condition.Stunned ], 30
      [ Condition.Unconscious ], 30
      [ Condition.Deafened; Condition.Incapacitated; Condition.Charmed; Condition.Grappled; Condition.Invisible ], 30 ]
    |> List.collect (fun (names, count) ->
        every |> List.filter (fun row -> let _, _, condition = row in hero row && calm row && List.contains condition names) |> pick count)
    |> pick 1000

let others = every |> List.filter (hero >> not) |> pick 120

for name, rows in [ "heroes", heroes; "others", others ] do
    File.WriteAllLines(Path.Combine(out, name + "-key.tsv"), rows |> List.mapi (fun index row -> $"{index + 1}\t{key row}"))

    File.WriteAllLines(
        Path.Combine(out, name + ".md"),
        rows
        |> List.mapi (fun index (turn, who, condition) ->
            let called = turn.Before.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)
            $"## {index + 1}\n\nPlayer: {turn.Page.Input}\n\nWhat happened: {turn.Page.Beat}\n\nGiven: {called} is {condition}\n")
    )

    printfn "%s: %d" name rows.Length

// How often a hero's new condition comes with harm the state already records on the same page.
for condition in [ Condition.Poisoned; Condition.Restrained; Condition.Prone; Condition.Blinded; Condition.Stunned; Condition.Unconscious ] do
    let rows = every |> List.filter (fun row -> let _, _, given = row in hero row && calm row && given = condition)

    let hurt (turn: Turn, who, _) =
        turn.Accepted
        |> List.exists (function
            | Damage(target, _, _, _)
            | Fall(target, _, _)
            | AddExhaustion(target, _) -> target = who
            | _ -> false)

    printfn "%A: %d, with Damage, Fall or Exhaustion on the same hero %d" condition rows.Length (rows |> List.filter hurt).Length
