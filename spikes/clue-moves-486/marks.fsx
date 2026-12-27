// The marks of docs/design/clue-moves.md section 3 on saved stories. No model.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261217"

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= from && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match RPGGen.Eval.StoryJudge.readStories run with
            | Ok found -> [| for story in found -> $"{Path.GetFileName run} {story.Scenario}/{story.Seed}", List.ofSeq story.Pages |]
            | Error _ -> [||]
        with _ -> [||])
    |> Array.filter (fun (_, pages) -> pages.Length > 6 && pages.Head.Number = 0)
    |> Array.sortByDescending (fun (_, pages) -> pages.Length)
    |> Array.distinctBy (fun (_, pages) -> pages |> List.truncate 3 |> List.map _.Narration)
    |> Array.filter (fun (_, pages) -> (Evolve.ofPages pages).Arc.IsSome)

let waitingTurn (world: World) =
    world.Arc |> Option.bind (fun arc -> StoryArc.current arc |> Option.bind (fun act -> StoryArc.turnOf act.Number arc)) |> Option.filter StoryArc.waiting

let lostTurn (world: World) =
    world.Arc
    |> Option.exists (fun arc ->
        StoryArc.current arc |> Option.exists (fun act -> StoryArc.beatsOf act.Number arc |> List.exists (fun beat -> beat.Turn && beat.Lost.IsSome)))

let smaller (world: World) =
    match world.Arc with
    | Some arc -> StoryArc.current arc |> Option.map (fun act -> StoryArc.beatsOf act.Number arc |> List.filter (fun beat -> not beat.Turn && StoryArc.waiting beat)) |> Option.defaultValue []
    | None -> []

// Mark 1: the first page on which the act in play has no turning point.
printfn "%d stories with a plan" stories.Length
let stuck =
    [ for name, pages in stories do
          match Pacing.worldsOf pages |> List.tryFind (fun world -> world.Arc |> Option.exists _.Closed.IsNone && lostTurn world && (waitingTurn world).IsNone) with
          | Some world ->
              let after = Evolve.fold world (NewTurn.after world)
              printfn "  %s: events that wait %d, a turning point after the rule %b" name (smaller world).Length (waitingTurn after).IsSome
              (smaller world).Length, (waitingTurn after).IsSome
          | None -> () ]
printfn "mark 1: %d of %d" (stuck |> List.filter (fun (waits, turned) -> waits > 0 && turned) |> List.length) (stuck |> List.filter (fun (waits, _) -> waits > 0) |> List.length)

// Mark 2: pages with a turning point that waits.
let healthy = stories |> Array.Parallel.collect (fun (_, pages) -> Pacing.worldsOf pages |> List.filter (waitingTurn >> Option.isSome) |> List.map (NewTurn.after >> List.isEmpty) |> Array.ofList)
printfn "mark 2: the rule acts on %d of %d pages" (healthy |> Array.filter not |> Array.length) healthy.Length

// Mark 3: the turning point lost after each page.
/// The other events of the act happen one by one, or are lost; then the new turning point has to come and end the act.
let ends (losing: bool) (world: World) =
    let act = StoryArc.current world.Arc.Value |> Option.get
    let done' = smaller world |> List.mapi (fun index beat -> if losing && index = 0 then BeatGone(beat.Key, 0) else BeatReached(beat.Key, 0))
    let world = { Evolve.fold world done' with Serving = None }
    match waitingTurn world with
    | None -> false
    | Some turn ->
        // It is told at its place, or when the story leans on it.
        let comes =
            match StoryArc.placeOf world.Arc.Value turn with
            | Some place -> StoryArc.atParty { world with PartyLocation = place } |> List.exists (fun beat -> beat.Key = turn.Key)
            | None -> true
        let leans = StoryArc.aim world |> Option.exists (fun beat -> beat.Key = turn.Key)
        let after = Evolve.fold world (StoryArc.reached world.Arc.Value 0 turn)
        comes && leans && StoryArc.current after.Arc.Value |> Option.forall (fun next -> next.Number > act.Number)

let planted =
    stories
    |> Array.Parallel.collect (fun (_, pages) ->
        [| for world in Pacing.worldsOf pages do
               match waitingTurn world with
               | Some turn when not (smaller world).IsEmpty ->
                   let lost = Evolve.fold world [ BeatGone(turn.Key, 0) ]
                   let after = Evolve.fold lost (NewTurn.after lost)
                   let turns = StoryArc.beatsOf turn.Act after.Arc.Value |> List.filter (fun beat -> beat.Turn && StoryArc.waiting beat)
                   turns.Length = 1 && ends false after && ends true after
               | _ -> () |])
printfn "mark 3: %d failures of %d planted losses" (planted |> Array.filter not |> Array.length) planted.Length

// Reported: on how many pages of the stuck stories the reviser is asked about a loss, today and with the rule. An ask keeps no edit here.
let asks isNew (pages: Page list) =
    let folder (sofar: Page list, count) (page: Page) =
        let keep = page.Arced |> Option.defaultValue [] |> List.filter (function ArcEdited(_, BeatLost _) | ArcRevised _ -> false | _ -> true)
        let page = { page with Arced = Some keep }
        let turned = if isNew then NewTurn.after (Evolve.ofPages (sofar @ [ page ])) else []
        let page = { page with Arced = Some(keep @ turned) }
        match StoryArc.trigger (sofar @ [ page ]) with
        | Some(BeatLost _ as cause) -> sofar @ [ { page with Arced = Some(keep @ turned @ [ ArcRevised(cause, page.Number) ]) } ], count + 1
        | _ -> sofar @ [ page ], count
    pages |> List.fold folder ([], 0) |> snd
let affected = stories |> Array.filter (fun (_, pages) -> Pacing.worldsOf pages |> List.exists (fun world -> lostTurn world))
printfn "reported: the reviser asked about a loss in these %d stories: %d times, with the rule %d" affected.Length (affected |> Array.sumBy (snd >> asks false)) (affected |> Array.sumBy (snd >> asks true))

// After the marks: a picked event whose lead the party has already (`Opened`) is in reach at once, before the act's other events.
let early =
    stories
    |> Array.Parallel.collect (fun (_, pages) ->
        [| for world in Pacing.worldsOf pages do
               match waitingTurn world with
               | Some turn when not (smaller world).IsEmpty ->
                   let lost = Evolve.fold world [ BeatGone(turn.Key, 0) ]
                   let after = Evolve.fold lost (NewTurn.after lost)
                   match waitingTurn after with
                   | Some next ->
                       let over = StoryArc.beatsOf next.Act world.Arc.Value |> List.filter (fun beat -> not beat.Turn && not (StoryArc.waiting beat)) |> List.length
                       let tooSoon = next.Opened.IsSome && over < StoryArc.nodesForTurn world && not (smaller after).IsEmpty
                       let offered = tooSoon && (StoryArc.nextTurn after |> Option.exists (fun beat -> beat.Key = next.Key)) && not (StoryArc.waitsAtPlace after next)
                       tooSoon, offered, smaller world |> List.exists _.Opened.IsNone
                   | None -> ()
               | _ -> () |])
let count test = early |> Array.filter test |> Array.length
printfn "picked too soon: %d of %d; its line offered at once %d; with an unopened event there instead %d" (count (fun (soon, _, _) -> soon)) early.Length (count (fun (_, offered, _) -> offered)) (count (fun (soon, _, other) -> soon && other))
