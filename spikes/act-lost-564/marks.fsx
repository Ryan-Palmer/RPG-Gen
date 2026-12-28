// The marks of docs/design/act-lost.md section 2 on saved stories. No model.
#load "../refs.fsx"
open System.IO
open RPGGen.Core

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261217"

let every =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= from && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match RPGGen.Eval.StoryJudge.readStories run with
            | Ok found -> [| for story in found -> $"{Path.GetFileName run} {story.Scenario}/{story.Seed}", List.ofSeq story.Pages |]
            | Error _ -> [||]
        with _ -> [||])
    |> Array.filter (fun (_, pages) -> pages.Length > 1 && pages |> List.indexed |> List.forall (fun (index, page) -> index = page.Number))
    |> Array.filter (fun (_, pages) -> (Evolve.ofPages pages).Arc.IsSome)

/// Two stories that begin with the same pages are one here, but not in mark 1: they may part later.
let stories =
    every
    |> Array.sortByDescending (fun (_, pages) -> pages.Length)
    |> Array.distinctBy (fun (_, pages) -> pages |> List.truncate 3 |> List.map _.Narration)

printfn "%d saved stories with a plan, %d different" every.Length stories.Length

let act (world: World) = world.Arc |> Option.filter _.Closed.IsNone |> Option.bind StoryArc.current
let beats (world: World) = act world |> Option.map (fun act -> StoryArc.beatsOf act.Number world.Arc.Value) |> Option.defaultValue []
let waiting world = beats world |> List.filter StoryArc.waiting
let turnLost world = let turns = beats world |> List.filter _.Turn in not turns.IsEmpty && turns |> List.forall _.Lost.IsSome
/// The engine's order at the end of a turn page, without the writer.
let settle page (world: World) =
    let world = Evolve.fold world (StoryArc.lost world |> List.map (fun beat -> BeatGone(beat.Key, page)))
    let ended = NewTurn.ended world page
    let world = Evolve.fold world ended
    let turned = NewTurn.after world
    Evolve.fold world turned, ended, turned

// Mark 1: the stories whose act in play lost its turning point.
let rows =
    [ for name, pages in every do
          let last = Evolve.ofPages pages
          if turnLost last then
              let after, ended, turned = settle pages.Length last
              let stuck = turnLost last && (waiting last).IsEmpty
              printfn "  %s: act %A, stuck %b, side job %b, ends %b, new turning point %b, then act %A, can close %b"
                  name (act last |> Option.map _.Number) stuck last.Serving.IsSome (not ended.IsEmpty) (not turned.IsEmpty) (act after |> Option.map _.Number) (StoryArc.closing after)
              stuck, last.Serving.IsSome, not ended.IsEmpty ]
printfn "mark 1: %d have lost the turning point of the act in play; stuck at their end %d, of these ended %d; not stuck but ended %d"
    rows.Length (rows |> List.filter (fun (stuck, _, _) -> stuck) |> List.length) (rows |> List.filter (fun (stuck, _, ended) -> stuck && ended) |> List.length)
    (rows |> List.filter (fun (stuck, _, ended) -> not stuck && ended) |> List.length)

let worlds = stories |> Array.Parallel.collect (fun (name, pages) -> Pacing.worldsOf pages |> List.zip pages |> List.map (fun (page, world) -> name, page, world) |> Array.ofList)

// Mark 2: pages whose act has an event that waits, or is a sketch.
let healthy = worlds |> Array.filter (fun (_, _, world) -> match act world with Some act -> not act.Detailed || not (waiting world).IsEmpty | None -> true)
printfn "mark 2: the rule acts on %d of %d pages" (healthy |> Array.filter (fun (_, page, world) -> not (NewTurn.ended world page.Number).IsEmpty) |> Array.length) healthy.Length

/// What a right end looks like: `lost` has no event left.
let failure (page: int) (lost: World) =
    let number = (act lost).Value.Number
    let after, ended, _ = settle page lost
    let ends = ended |> List.filter _.IsActEnded |> List.length
    let isLast = StoryArc.tryAct (number + 1) lost.Arc.Value |> Option.isNone
    [ if lost.Serving.IsSome then
          if not ended.IsEmpty then "ends while a job is played"
      else
          if ends <> 1 then $"{ends} ends"
          if isLast && not (StoryArc.closing after) then "the book cannot close"
          if not isLast && (act after |> Option.map _.Number) <> Some(number + 1) then "the next act is not in play"
          let once = Evolve.fold lost ended
          if not (NewTurn.ended once page).IsEmpty && (act once |> Option.exists (_.Detailed >> not)) then "a sketch ended too"
          if SideQuests.after once page <> SideQuests.after lost page then "a job settles otherwise"
          if not isLast && SideQuests.known once page <> SideQuests.known lost page then "the jobs known differ" ]

let report name (found: (bool * bool * string list) array) =
    let failed = found |> Array.collect (fun (_, _, why) -> Array.ofList why)
    printfn "%s: %d failures of %d planted (%d in a last act, %d in a job) %A" name failed.Length found.Length
        (found |> Array.filter (fun (isLast, _, _) -> isLast) |> Array.length) (found |> Array.filter (fun (_, job, _) -> job) |> Array.length) (failed |> Array.countBy id)

let turnPages = worlds |> Array.filter (fun (_, page, world) -> page.Number > 0 && page.Round.IsNone && (act world |> Option.exists _.Detailed) && not (waiting world).IsEmpty)

/// The same story in its last act: the acts to come are taken off the plan, for few saved stories reach the last one.
let shortened (world: World) =
    let number = (act world).Value.Number
    { world with Arc = world.Arc |> Option.map (fun arc -> { arc with Acts = arc.Acts |> List.filter (fun act -> act.Number <= number) }) }

let isLast (world: World) = StoryArc.tryAct ((act world).Value.Number + 1) world.Arc.Value |> Option.isNone
let plant change =
    turnPages |> Array.Parallel.collect (fun (_, page, world) ->
        // Few saved pages are in a job, so one is also served by hand where the story has one that runs.
        let inJob = world.Sides |> List.tryFind (fun side -> not side.Stage.IsSideEnded) |> Option.map (fun side -> { world with Serving = Some side.Key })
        [| for world in [ world; shortened world ] @ Option.toList inJob @ Option.toList (inJob |> Option.map shortened) do
               match change page.Number world with
               | Some lost -> isLast world, world.Serving.IsSome, failure page.Number lost
               | None -> () |])

report "mark 3" (plant (fun page world -> Some(Evolve.fold world (waiting world |> List.map (fun beat -> BeatGone(beat.Key, page))))))

// Mark 4: whoever all waiting events need dies.
report "mark 4" (plant (fun _ world ->
    let waiting = waiting world
    world.Arc.Value.Cast
    |> List.tryPick (fun entry ->
        match StoryArc.entityOf entry with
        | Some(Character id) when waiting |> List.forall (fun beat -> List.contains entry.Key beat.Needs) && world.Characters.ContainsKey id -> Some id
        | _ -> None)
    |> Option.filter (fun _ -> turnLost world || waiting |> List.exists _.Turn)
    |> Option.map (fun id -> Evolve.fold world [ LifeChanged(id, Dead) ])))

printfn "read by marks 3 and 4: %d pages with a side job in the story, %d with a known job on offer"
    (turnPages |> Array.filter (fun (_, _, world) -> not world.Sides.IsEmpty) |> Array.length)
    (turnPages |> Array.filter (fun (_, page, world) -> not (SideQuests.known world page.Number).IsEmpty) |> Array.length)
