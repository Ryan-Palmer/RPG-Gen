// #517: 24 acts of heroes that were played, for the readers' sheet: 6 won and 6 lost checks in fights, the same outside.
// dotnet fsi spikes/refused-told-517/played.fsx <runs folder> <first run> <out.json>. Never commit out.json.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs, first, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let checks =
    [ for story in Saved.stories runs do
          if String.CompareOrdinal(fst story, first) >= 0 && (fst story).Contains "head" then
              for turn in Saved.turns story do
                  for roll in turn.Page.Rolls do
                      match roll with
                      | Checked(who, SavingThrow _, _, _, _) -> ()
                      | Checked(who, _, _, _, won) when List.contains who turn.Before.Party ->
                          match turn.Page.Actions |> List.filter (fun action -> action.Actor = who) with
                          | [ act ] when act.Kind.IsCheck -> yield turn, who, act.Intent, won
                          | _ -> ()
                      | _ -> () ]
    |> List.distinctBy (fun (turn, _, _, _) -> turn.Page.Narration)

let picked =
    checks
    |> List.groupBy (fun (turn, _, _, won) -> turn.Page.Round.IsSome, won)
    |> List.collect (fun (_, some) -> some |> List.randomSampleWith (Random 517) 6)

let rows =
    picked
    |> List.mapi (fun index (turn, who, act, won) ->
        {| Id = 1000 + index; Hero = Slice.name turn.Before who; Act = act.Trim(); Won = won; Fight = turn.Page.Round.IsSome
           Before = turn.Earlier |> List.last |> _.Narration; Narration = turn.Page.Narration |})

printfn $"{checks.Length} checks, {rows.Length} picked"
File.WriteAllText(out, Text.Json.JsonSerializer.Serialize rows)
