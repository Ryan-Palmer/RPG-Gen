// #513, #487: saved pages since 24 December, outside a fight, whose line names two heroes and holds speech. Different line and page only. No model.
//   dotnet fsi spikes/quiet-words-513/gather.fsx <absolute out.jsonl> [<stories folder>]
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, play =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ out ] -> out, None
    | [ out; play ] -> out, Some play
    | _ -> failwith "usage"

/// Wide on purpose: it only picks what the readers read.
let speech =
    Regex(
        @"[“""]|\b(?:tell|say|ask|whisper|mutter|murmur|remark|mention|confess|admit|suggest|propose|warn|remind|joke|grumble|confide|wonder|speak|talk|call|shout|hiss|explain|answer|repl(?:y|ies)|sigh|agree|promis|beg|urge|signal|gesture|nudge|discuss|chat|complain|boast|brag|wish|quiet|under (?:his|her|their|my) breath)\w*",
        RegexOptions.IgnoreCase
    )

let kindOf (act: PlannedAction) =
    match act.Kind with
    | Check(_, check, dc, _, _) -> $"check {check} {dc}"
    | NoRoll _ -> "no roll"
    | kind -> (Json.serialize kind).TrimStart('{', '"').Split('"')[0]

let pages (turns: Saved.Turn seq) =
    [ for turn in turns do
          let party = turn.Before.Party |> List.choose turn.Before.Characters.TryFind
          let named = party |> List.filter (fun hero -> Cues.namesSomeone hero.Name (Id.character hero.Id) turn.Page.Input)

          if turn.Page.Round.IsNone && turn.Before.Combat.IsNone && turn.Page.Input <> "" then
              let isTalk = named.Length >= 2 && speech.IsMatch turn.Page.Input

              isTalk,
              {| Run = turn.Run
                 Story = turn.Story
                 Page = turn.Page.Number
                 Input = turn.Page.Input
                 Party = party |> List.map _.Name
                 Last = (List.last turn.Earlier).Narration
                 First = turn.Page.Interpreted |> Option.map (_.Answer >> List.map (fun act -> $"{Id.character act.Actor} [{kindOf act}] {act.Intent}"))
                 Plan = turn.Page.Actions |> List.map (fun act -> $"{Id.character act.Actor} [{kindOf act}] {act.Intent}")
                 Rolls = turn.Page.Rolls |> List.map Json.serialize
                 Beat = turn.Page.Beat
                 Events = turn.Page.Events |> List.map Json.serialize
                 Text = turn.Page.Narration |} ]

let turns =
    match play with
    | Some folder ->
        Directory.GetDirectories folder
        |> Seq.collect (fun story ->
            match Store.load (Store.StoriesRoot folder) (Path.GetFileName story) with
            | Ok saved -> Saved.turns ("PLAY", { Scenario = Path.GetFileName story; Seed = 1; Pages = saved.Pages })
            | Error _ -> [])
    | None ->
        Saved.stories "I:/Repos/RPGGen/evals/runs"
        |> Seq.filter (fun (run, _) -> String.CompareOrdinal(run, "20261224") > 0)
        |> Seq.collect Saved.turns

let all = pages turns
let talk = all |> List.filter fst |> List.map snd |> List.distinctBy (fun page -> page.Input, page.Text)
File.WriteAllLines(out, talk |> List.map Json.serialize)
let lines = talk |> List.map _.Input |> List.distinct |> List.length
let runs = all |> List.map (fun (_, page) -> page.Run) |> List.distinct |> List.length
let different = all |> List.map (fun (_, page) -> page.Input, page.Text) |> List.distinct |> List.length
printfn $"{runs} runs, {all.Length} pages outside a fight, {different} different; two heroes and speech: {talk.Length} different pages, {lines} lines"
