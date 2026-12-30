// #560: each place where play would ask "is it a part of the place where an event waits?" (StoryArc.mayHoldParty), over the saved stories. No model.
//   dotnet fsi spikes/part-events-560/cards.fsx <first run> <last run> <out.jsonl>      (after dotnet build src/RPGGen.Eval)
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Card =
    { id: int; run: string; story: string; page: int; stay: int; events: int; came: int; held: int; part: Location; whole: Location; isNamesake: bool; beat: string; what: string }

let first, last, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> String.CompareOrdinal(Path.GetFileName folder, first) >= 0 && String.CompareOrdinal(Path.GetFileName folder, last) < 0)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Saved.turns (Path.GetFileName folder, story))
        | Error _ -> [])
    |> Seq.filter (List.isEmpty >> not)
    |> List.ofSeq

/// Each question of a story, as if every answer before it was yes: the most that play would ask.
let questions (turns: Saved.Turn list) =
    turns
    |> List.fold (fun (parts, found) turn ->
        let after = { turn.After with Parts = parts }
        match (if turn.Page.Round.IsNone then StoryArc.mayHoldParty after (turn.Earlier @ [ turn.Page ]) else None) with
        | None -> parts, found
        | Some(wholes, made) ->
            let asked = wholes |> List.map (fun whole -> after.PartyLocation, whole)
            (parts, asked) ||> List.fold (fun parts pair -> parts.Add(pair, true)), found @ [ for pair in asked -> pair, turn, made ]) (Map.empty, [])
    |> snd

let cards =
    [ for turns in stories do
          let ends = (List.last turns).After
          for (part, whole), turn, made in questions turns do
              // What would come there if the answer is yes, and what came in the story as it was played.
              let inPart = { turn.After with Parts = Map [ (part, whole), true ] }
              let beats = StoryArc.atParty inPart
              let waits (turn: Saved.Turn) = turn.After.PartyLocation = part && beats |> List.exists (fun beat -> turn.After.Arc |> Option.bind (StoryArc.tryBeat beat.Key) |> Option.exists StoryArc.waiting)
              { id = 0; run = turn.Run; story = turn.Story; page = turn.Page.Number; stay = turns |> List.filter waits |> List.length; events = beats.Length
                held = beats |> List.filter (fun beat -> not (StoryArc.awaited inPart (turn.Earlier @ [ turn.Page ]) beat).IsEmpty) |> List.length
                came = beats |> List.filter (fun beat -> ends.Arc |> Option.bind (StoryArc.tryBeat beat.Key) |> Option.exists _.Reached.IsSome) |> List.length
                part = turn.After.Locations[part]; whole = turn.After.Locations[whole]
                isNamesake = StoryArc.sameName turn.After.Locations[part].Name turn.After.Locations[whole].Name
                beat = made.Beat; what = beats |> List.tryHead |> Option.map _.What |> Option.defaultValue "" } ]
    |> List.distinctBy (fun card -> card.part.Name, card.whole.Name, card.beat)
    |> List.mapi (fun index card -> { card with id = index })

printfn $"{stories.Length} stories, {stories |> List.sumBy List.length} pages; {cards.Length} questions ({cards |> List.filter _.isNamesake |> List.length} by one name), {cards |> List.sumBy _.stay} pages in those places, {cards |> List.sumBy _.events} events wait there, {cards |> List.sumBy _.held} for a person elsewhere, and {cards |> List.sumBy _.came} came"
File.WriteAllLines(out, cards |> List.map Json.serialize)
