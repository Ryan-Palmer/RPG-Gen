/// #501, step 1: which row could be at a place. Code rolls six rows; each is asked about in turn, in both orders, and the
/// first YES is taken. `check` needs no model; `ask` asks Gemma (through the GPU queue).
/// Usage: dotnet fsi spikes/hidden-501/fit.fsx check|ask <runs folder> <places.tsv: id, run, story, page, kind> <out folder>
#load "rows.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open Rows

let mode, runs, file, out =
    match List.tail (List.ofArray fsi.CommandLineArgs) with
    | [ mode; runs; file; out ] -> mode, runs, file, out
    | _ -> failwith "check|ask <runs> <places.tsv> <out>"

let places =
    File.ReadAllLines file
    |> Array.filter (fun line -> line <> "" && line[0] <> '#')
    |> Array.map (fun line ->
        let part = line.Split '\t'
        part[0], (part[1], part[2], int part[3]), part[4])
    |> List.ofArray

let turns = turnsOf runs (places |> List.map (fun (_, key, _) -> key))

let rule =
    "You help run a D&D storybook game. Somebody came to a place now and then, long before the heroes, and left some things there. You read about the place and what was left, and say whether all of it could really be there."

let question (turn: Saved.Turn) (row: Row) (order: string list) =
    let world = turn.Before
    let place = world.Locations[world.PartyLocation]
    let last = (List.last turn.Earlier).Narration

    let options =
        Map
            [ "YES", "every piece has room and dry ground here, nobody here would have cleared it away, and it suits the people and the world of this story"
              "NO", "at least one piece could not be there: the place is water, a ledge or a gap too small for it, wind or tide would take it, it is a busy spot, the last page shows otherwise, or it belongs to another kind of world or story" ]

    String.concat
        "\n"
        [ $"The story: {world.Bible.Title}. {world.Bible.Tone}"
          $"The place: {World.placeName world place.Id}. {place.Description}"
          $"The last page there: {last}"
          ""
          $"Who came: {row.Who}. {row.Why}"
          "What was left:"
          for kind in kinds do
              $"- {row.Pieces[kind].Seen}"
          ""
          "Could all of this really be at this place?"
          yield! QuestionPrompts.optionLines options order
          QuestionPrompts.oneWord order ]

let rolled (id: string) (turn: Saved.Turn) =
    let rng = Rng.forKey 501UL 0 $"hidden {id}"
    let deal = rows |> List.map (fun row -> rng.Next 1_000_000, row) |> List.sortBy fst |> List.map snd
    deal |> List.truncate 6 |> List.map (fill rng turn.Before)

Directory.CreateDirectory out |> ignore

let engine = lazy (Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults)

let fits (turn: Saved.Turn) (row: Row) =
    let odds =
        [ for order in QuestionPrompts.yesNoOrders ->
              (Shared.askOdds engine.Value "hiddenfit" rule (question turn row order) [ "YES"; "NO" ] CancellationToken.None).Result
              |> fst ]

    odds, Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES" odds

let chosen =
    [ for id, key, kind in places do
          let turn = turns[key]
          let dealt = rolled id turn

          if mode = "check" then
              id, turn, kind, Some dealt.Head, []
          else
              let answers =
                  dealt
                  |> Seq.map (fun row -> row, fits turn row)
                  |> Seq.fold
                      (fun (done', all) (row, (odds, yes)) -> if done' then done', all else yes, all @ [ row, odds, yes ])
                      (false, [])
                  |> snd

              id, turn, kind, (answers |> List.tryFind (fun (_, _, yes) -> yes) |> Option.map (fun (row, _, _) -> row)), answers ]

let clip (text: string) = text.ReplaceLineEndings " "

for id, turn, kind, row, answers in chosen do
    let chance (odds: Map<string, float> option) =
        odds |> Option.bind (Map.tryFind "YES") |> Option.map string |> Option.defaultValue "-"

    let tried =
        [ for row, odds, yes in answers do
              let chances = odds |> List.map chance |> String.concat " "
              $"{row.Thing}: {yes} {chances}" ]
    let took = row |> Option.map _.Thing |> Option.defaultValue "NONE"
    let place = World.placeName turn.Before turn.Before.PartyLocation
    printfn $"{id} {kind} {place}: {took}"
    tried |> List.iter (clip >> printfn "    %s")

// What the readers see.
let sheet =
    [ for id, turn, kind, row, _ in chosen do
          match row with
          | None -> ()
          | Some row ->
              let world = turn.Before
              let place = world.Locations[world.PartyLocation]
              // "Anything" meets one of the easy pieces; every other look its own kind.
              let easy = List.tail kinds
              let found = if kind = "ANY" then easy[(Rng.forKey 501UL 1 id).Next easy.Length - 1] else kind

              yield $"## {id}\n"
              yield $"STORY: {world.Bible.Title}. {world.Bible.Tone}\n"
              yield $"PLACE: {World.placeName world place.Id}. {place.Description}\n"
              yield $"THE LAST PAGE THERE: {clip (List.last turn.Earlier).Narration}\n"
              yield $"WHO CAME: {row.Who}. {row.Why}\n"
              yield "WHAT IS LEFT THERE:"

              for word in kinds do
                  yield $"- {row.Pieces[word].Seen} Closer: {row.Pieces[word].Closer}"

              yield $"\nTHE PLAYER: {clip turn.Page.Input}"
              yield $"THEY FIND: {row.Pieces[found].Seen}\n" ]

File.WriteAllLines(Path.Combine(out, "sheet.md"), sheet)
let took (row: Row option) = row |> Option.map _.Thing |> Option.defaultValue "NONE"
File.WriteAllLines(Path.Combine(out, "taken.tsv"), [ for id, _, kind, row, answers in chosen -> String.Join("\t", [ id; kind; string answers.Length; took row ]) ])
