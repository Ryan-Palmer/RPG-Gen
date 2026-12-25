// #517: every fresh page of head's saved runs with a refused act of a hero who could act. No model.
// Fresh: the page's text is in no earlier run, for many runs begin with pages of an older story.
// dotnet fsi spikes/refused-told-517/list.fsx <runs folder> <first run, e.g. 20261224-17> <out.json>
// out.json holds story text (bots' play): never commit it.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let runs, first, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

/// v2 as it was: the head arm of a pair, or a run with no new arm.
let isHead (run: string) =
    Regex.IsMatch(run, "-(head|old|plain-head|asks-head)[-0-9a-z]*$|-head-|-end288-|-481-night|-gate-head|-dangers-head")

let turns = [ for story in Saved.stories runs do yield! Saved.turns story ]

/// The first run each page's text is in.
let firstIn =
    turns |> List.groupBy _.Page.Narration |> List.map (fun (text, same) -> text, (same |> List.map _.Run |> List.min)) |> Map.ofList

let fresh =
    turns
    |> List.filter (fun turn ->
        String.CompareOrdinal(turn.Run, first) >= 0 && isHead turn.Run && firstIn[turn.Page.Narration] = turn.Run)
    |> List.distinctBy _.Page.Narration

/// Refusals of heroes who could act as the page began, each once.
let refusals (turn: Saved.Turn) =
    turn.Page.Rolls
    |> List.choose (function
        | Refused(who, reason) when
            List.contains who turn.Before.Party && Sheet.canAct turn.Before.Characters[who]
            && not (reason.Contains "cannot act right now")
            -> Some(who, reason)
        | _ -> None)
    |> List.distinct

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

let rows =
    [ for turn in fresh do
          for who, reason in refusals turn do
              let page = turn.Page
              let acts = page.Actions |> List.filter (fun action -> action.Actor = who)
              // The act that drew it: the one marked Impossible for this reason, else the last (an extra), or the only one.
              let act =
                  acts
                  |> List.tryFind (fun action -> action.Kind = Impossible reason)
                  |> Option.orElse (List.tryLast acts)
              let mine = page.Rolls |> List.filter (function
                                                    | Checked(id, _, _, _, _) | Contested(id, _, _, _, _) | Unrolled id | Helped(id, _, _) -> id = who
                                                    | Attacked(id, _, _, _, _, _, _, _) -> id = who
                                                    | _ -> false)
              {| Run = turn.Run; Story = turn.Story; Page = page.Number
                 Where = (if page.Round.IsSome then "round" else "turn")
                 Hero = Slice.name turn.Before who
                 Reason = clean reason
                 Act = act |> Option.map (_.Intent >> clean) |> Option.defaultValue ""
                 Kind = act |> Option.map (fun one -> $"%A{one.Kind}" |> clean) |> Option.defaultValue ""
                 // Whether this hero did something else on the page.
                 Beside = mine |> List.map (Slice.rollLine turn.Before)
                 Input = clean page.Input
                 // The words the storyteller had as the player's.
                 Said = clean (Commands.pageSaid turn.Before page)
                 Defaulted = page.Defaulted |> Option.exists (List.contains who)
                 Beat = clean page.Beat
                 Before = turn.Earlier |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
                 Narration = page.Narration
                 Events = page.Events |> List.map (sprintf "%A" >> clean) |} ]

let pages where = fresh |> List.filter (fun turn -> turn.Page.Round.IsSome = (where = "round")) |> List.length
for where in [ "round"; "turn" ] do
    let here = rows |> List.filter (fun row -> row.Where = where)
    printfn $"{where}: {pages where} fresh pages; {here |> List.distinctBy _.Narration |> List.length} with a refusal; {here.Length} refusals"
    for run, some in here |> List.countBy _.Run do printfn $"    {run}: {some}"
    for reason, some in here |> List.countBy (fun row -> Regex.Replace(row.Reason.Replace(row.Hero, "HERO"), @"\(.*\)", "()")) |> List.sortByDescending snd do
        printfn $"  {some}  {reason}"
printfn "runs read:"
for run, some in fresh |> List.countBy _.Run do printfn $"  {run} {some}"
File.WriteAllText(out, Text.Json.JsonSerializer.Serialize(rows))
