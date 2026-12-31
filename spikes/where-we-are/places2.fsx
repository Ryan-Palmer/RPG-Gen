/// Runs on the commit named in the result (the move question is out since).
/// Places-2 (docs/design/where-pages-part.md): the move question where an answer has no move, and a going in a later sentence.
///   dotnet fsi spikes/where-we-are/places2.fsx count <runs> <first stamp> <out.tsv>   no model: the saved pages newly asked about
///   dotnet fsi spikes/where-we-are/places2.fsx ask <runs> <first stamp> <out.tsv>     NEEDS THE GPU: the questions on them
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let mode, runs, first, out =
    fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], fsi.CommandLineArgs[4]

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> String.CompareOrdinal(run, first) >= 0 && Char.IsDigit run[0])
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Before.Combat.IsNone && turn.Page.Round.IsNone)
    |> List.ofSeq

let flat (text: string) = text.Replace("\r", "").Replace("\n", " ").Replace("\t", " ")

let moves =
    [ for turn in turns do
          if not (turn.Page.Events |> List.exists (fun event -> event.IsPartyMoved || event.IsFightBegan)) then
              match PartyMove.question turn.Before turn.Page.Requested, PartyMove.atKnown turn.Earlier turn.Before turn.Page.Input turn.Page.Requested with
              | None, Some question -> turn, question
              | _ -> () ]
    |> List.distinctBy (fun (turn, _) -> turn.Page.Beat)

let later =
    [ for turn in turns do
          match Sought.find turn.Earlier (Sought.known turn.Earlier turn.Before) turn.Page.Input with
          | Some name when PartyMove.isLater turn.Page.Input name -> turn, name
          | _ -> () ]
    |> List.distinctBy (fun (turn, _) -> turn.Page.Input)

printfn $"{turns.Length} pages; move question newly asked on {moves.Length} different; later goings {later.Length} different"

let engine = lazy (Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults)

for turn, question in moves do
    let here, place = World.placeName turn.Before question.Here, snd question.Known.Value

    let said =
        if mode = "count" then
            "-\t-"
        else
            let choice, check, _ =
                (Settle.askMove engine.Value here turn.Page.Input turn.Page.Beat question CancellationToken.None).Result

            $"%A{choice}\t{Json.serialize check |> flat}"

    File.AppendAllText(out, $"move\t{turn.Run}\t{turn.Story}\t{turn.Page.Number}\t{here}\t{place}\t{said}\t{flat turn.Page.Input}\t{flat turn.Page.Beat}\n")

for turn, name in later do
    let said =
        if mode = "count" then
            "-"
        else
            match (SoughtStep.judge engine.Value turn.Earlier turn.Before turn.Page.Input CancellationToken.None).Result |> fst with
            | None -> "SAME"
            | Some sought -> $"%A{sought}"

    File.AppendAllText(out, $"later\t{turn.Run}\t{turn.Story}\t{turn.Page.Number}\t{World.placeName turn.Before turn.Before.PartyLocation}\t{name}\t{flat said}\t-\t{flat turn.Page.Input}\t{flat turn.Page.Beat}\n")
