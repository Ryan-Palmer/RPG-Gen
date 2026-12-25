// #486 tuning (docs/design/clue-facts.md): the routes of act 1, asked again on the plans of test B's openings, with today's wording and with a new one.
//   bash spikes/heal-486/run.sh .run/heal-build tune.fsx <out folder> <pages.jsonl> <worlds> <minutes> today|one [today|one]...
// Writes <arm>.jsonl (every route) and adds nothing else; `sheet` as the only arm makes sheet.md and key.txt from the arms that are there.
// HEAL_FAKE=1: canned answers. One held clue a world and arm, drawn by hash.
#load "cases.fsx"

open System
open System.IO
open System.Net.Http
open System.Security.Cryptography
open System.Text
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open Cases

let out, file, count, minutes, arms =
    match List.ofArray fsi.CommandLineArgs with
    | _ :: out :: file :: count :: minutes :: arms -> out, file, int count, float minutes, arms
    | _ -> failwith "tune.fsx <out> <pages.jsonl> <worlds> <minutes> <arms>"

Directory.CreateDirectory out |> ignore
let fake = Environment.GetEnvironmentVariable "HEAL_FAKE" = "1"
let clock = Diagnostics.Stopwatch.StartNew()
let order (text: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("tune-486" + text)))

/// A wording: (old, new) in the instructions, and in the request. Each old text must be there once.
let wordings =
    Map
        [ "today", ([], [])
          "one",
          ([ "one clue to a beat: what the party could see, hear, find or be told, and where. It points",
             "one clue to a beat: one fact that the party can come to know, and who knows it or where it can be found out. It points" ],
           [ "one sentence saying what the party could see, hear, find or be told that points toward the beat",
             "one sentence with that fact alone: what has happened, what somebody did or has, or how something is. It is as true tomorrow as today, and in any other place. It leaves out who tells it, how it is found, and every sight, sound or smell of the moment. It points toward the beat"
             "Via, the cast name where the clue is, or anywhere",
             "Via, the cast name that knows this fact or bears the mark of it, or anywhere" ])
          // From the faults that the readers found in one: the clue shows its own holder in the act, or the beat itself.
          "two",
          ([ "one clue to a beat: what the party could see, hear, find or be told, and where. It points",
             "one clue to a beat: one thing that happened before it, and who knows of that or where its mark can still be seen. It points" ],
           [ "one sentence saying what the party could see, hear, find or be told that points toward the beat without stating it",
             "one sentence in the past tense saying what happened earlier, before the beat, and helped to bring it about: who did what, and with what or to whom. It is about somebody or something other than the name in Via. It points toward the beat without stating it, and tells nothing that the beat itself will show"
             "Via, the cast name where the clue is, or anywhere",
             "Via, the cast name that saw this happen, heard of it or bears the mark of it, or anywhere" ]) ]

let reword (pairs: (string * string) list) (text: string) =
    (text, pairs)
    ||> List.fold (fun held (old, fresh) ->
        if held.Split(old).Length <> 2 then
            failwithf "not there once: %s" old

        held.Replace(old, fresh))

/// The plans, in a fixed order. The act's own beats that still wait, as when play asked for their routes.
let plans =
    openingsOf true [| file |]
    |> Array.choose (fun page ->
        let world = Evolve.ofPages [ page ]
        world.Arc |> Option.map (fun arc -> page, world, arc, arc.Beats |> List.filter (fun beat -> beat.Act = 1 && StoryArc.waiting beat)))
    |> Array.filter (fun (_, _, _, beats) -> not beats.IsEmpty)
    |> Array.sortBy (fun (page, _, _, _) -> order page.Narration)
    |> Array.truncate count

type Row = { World: string; Beat: string; What: string; Holder: string; Kind: string; Role: string; Text: string }

let rowsOf (world: World) (arc: Arc) (beats: Beat list) =
    [ for beat in beats do
          for route in beat.Routes do
              let entry = route.Via |> Option.bind (fun key -> StoryArc.tryCast key arc)

              { World = world.Bible.Title
                Beat = StoryArc.beatKey beat.Key
                What = beat.What
                Holder = entry |> Option.map _.Name |> Option.defaultValue "anywhere"
                Kind = entry |> Option.map (fun entry -> $"{entry.Kind}") |> Option.defaultValue "anywhere"
                Role = entry |> Option.map _.Role |> Option.defaultValue ""
                Text = route.Text } ]

let path arm = Path.Combine(out, $"{arm}.jsonl")

let writerOf (arm: string) =
    let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let instructions = reword (fst wordings[arm]) ArcPrompts.arcWriter
    ArcStep.writer { Shared.create http Llm.defaults with ArcWriter = Llm.agent (Llm.chatClient http Llm.defaults) "arcwriter" instructions 0.8f }

/// World by world, so that a stop leaves the arms with the same worlds, or one apart.
let ask (arms: string list) =
    let writers = arms |> List.map (fun arm -> arm, writerOf arm)

    let asked =
        [ for page, world, arc, beats in plans do
              for arm, writer in writers do
                  let prompt = reword (snd wordings[arm]) (ArcPrompts.routesUser None world [ page ] arc beats)

                  if clock.Elapsed.TotalMinutes < minutes then
                      let answer =
                          if fake then
                              Ok beats
                          else
                              match
                                  (writer.Routes (beats |> List.map (_.Key >> StoryArc.beatKey)) (arc.Cast |> List.map _.Name) prompt CancellationToken.None)
                                      .GetAwaiter()
                                      .GetResult()
                              with
                              | Ok drafted -> StoryArc.withRoutes arc.Cast beats drafted |> Result.mapError (String.concat "; ")
                              | Error error -> Error error

                      match answer with
                      | Ok routed -> yield! rowsOf world arc routed |> List.map (fun row -> arm, row)
                      | Error error -> printfn "%s %s: %s" arm world.Bible.Title error ]

    for arm in arms do
        let rows = asked |> List.filter (fst >> (=) arm) |> List.map snd
        File.WriteAllLines(path arm, rows |> List.map JsonSerializer.Serialize)

        printfn
            "%s: %d worlds, %d routes, %d held by a person or a thing (%.1f minutes in all)"
            arm
            (rows |> List.distinctBy _.World |> List.length)
            rows.Length
            (rows |> List.filter (fun row -> row.Kind <> "CastPlace" && row.Kind <> "anywhere") |> List.length)
            clock.Elapsed.TotalMinutes

let sheet () =
    let drawn =
        [ for arm in wordings.Keys do
              if File.Exists(path arm) then
                  yield!
                      File.ReadAllLines(path arm)
                      |> Array.choose (fun line -> JsonSerializer.Deserialize<Row> line |> Option.ofObj)
                      |> Array.filter (fun row -> row.Kind <> "CastPlace" && row.Kind <> "anywhere")
                      |> Array.groupBy _.World
                      |> Array.map (fun (_, rows) -> arm, rows |> Array.minBy (fun row -> order (row.World + row.Text))) ]
        |> List.sortBy (fun (arm, row) -> order (arm + row.Text + "mix"))

    File.WriteAllLines(
        Path.Combine(out, "sheet.md"),
        [ for index, (_, row) in List.indexed drawn do
              yield $"## {index + 1}\n"
              yield $"- The beat: {row.What}"
              yield $"- The holder: {row.Holder} ({row.Kind.Substring(4).ToLowerInvariant()}). {row.Role}"
              yield $"- The clue: {row.Text}\n" ]
    )

    File.WriteAllLines(Path.Combine(out, "key.txt"), [ for index, (arm, row) in List.indexed drawn -> $"{index + 1}\t{arm}\t{row.Kind}\t{row.World}\t{row.Holder}" ])
    printfn "%A" (drawn |> List.countBy fst)

printfn "%d plans" plans.Length
// Both wordings must fit today's request before any call.
for arm in wordings.Keys do
    let system, user = wordings[arm]
    reword system ArcPrompts.arcWriter |> ignore
    let page, world, arc, beats = plans[0]
    let prompt = reword user (ArcPrompts.routesUser None world [ page ] arc beats)
    if fake then printfn "%s: %s" arm (prompt.Substring(prompt.IndexOf "Each route:"))

match arms |> List.filter ((<>) "sheet") with
| [] -> ()
| asked -> ask asked

if List.contains "sheet" arms then
    sheet ()
