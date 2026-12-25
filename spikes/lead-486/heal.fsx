// #486 offline (no model): if a clue moved to somebody else when its carrier is lost, for how many saved stories would it matter?
// All the act's beats that still wait (no act's place is needed for this), clues not yet found. The holder's state is worked
// out as in spikes/clues-486/count.fsx. Counts only.
// Usage: bash spikes/lead-486/five.sh .run/five-new heal.fsx
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = 6
let isTurn (page: Page) = page.Number > 0 && page.Round.IsNone

let copies =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        let read =
            try
                Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.mapError string
            with error ->
                Error error.Message

        match read with
        | Error _ -> [||]
        | Ok stories ->
            [| for _, _, story in stories do
                   let story = List.ofSeq story

                   if story |> List.filter isTurn |> List.length >= fewest && (Evolve.ofPages story).Arc.IsSome then
                       story |> List.truncate 12 |> List.map _.Narration |> String.concat "\n", story |])

let stories =
    copies |> Array.groupBy fst |> Array.map (fun (_, same) -> same |> Array.map snd |> Array.maxBy List.length)

// ---------- What a clue's holder is worth ----------

/// The thing's holder outside every box.
let rec holderOf (world: World) (depth: int) (item: Item) =
    match item.Holder with
    | InContainer box when depth < 6 ->
        World.tryItem box world |> Option.map (holderOf world (depth + 1)) |> Option.defaultValue item.Holder
    | holder -> holder

let held = set [ "captive"; "prisoner"; "bound"; "jailed"; "imprisoned"; "restrained" ]

let holder (world: World) (arc: Arc) (route: Route) =
    match route.Via with
    | None -> "anywhere"
    | Some key ->
        match StoryArc.tryCast key arc with
        | None -> "never made"
        | Some entry ->
            match StoryArc.entityOf entry with
            | None -> "never made"
            | Some(Character id) ->
                match World.tryCharacter id world with
                | None -> "never made"
                | Some who when who.Life = Dead -> "dead"
                | Some who when who.Attitude = Hostile -> "hostile"
                | Some who when who.Tags.Contains "fled" -> "fled"
                | Some who when who.Tags |> Set.exists held.Contains -> "held captive"
                | Some who when who.Location = world.PartyLocation -> "person here"
                | Some _ -> "person elsewhere"
            | Some(Location id) -> if id = world.PartyLocation then "place here" else "place elsewhere"
            | Some(Item id) ->
                match World.tryItem id world with
                | None -> "destroyed or lost"
                | Some item when item.Tags.Contains "destroyed" -> "destroyed or lost"
                | Some item ->
                    match holderOf world 0 item with
                    | HeldBy who when List.contains who world.Party -> "thing with the party"
                    | HeldBy who ->
                        match World.tryCharacter who world with
                        | Some who when who.Life <> Dead && who.Attitude = Hostile -> "thing held by a hostile"
                        | _ -> "thing held by someone"
                    | InLocation place when place = world.PartyLocation -> "thing here"
                    | _ -> "thing elsewhere"
            | Some _ -> "never made"

let lostStates = set [ "dead"; "hostile"; "fled"; "held captive"; "never made"; "destroyed or lost"; "thing held by a hostile" ]

let found (world: World) (beat: Beat) (route: Route) =
    world.Notebook.Secrets
    |> List.exists (fun secret ->
        secret.Truth = beat.Lead
        && secret.Clues |> List.exists (fun clue -> clue.Text = route.Text && clue.FoundOn.IsSome))


let carried = set [ "person here"; "person elsewhere"; "thing here"; "thing elsewhere"; "thing with the party"; "thing held by someone" ]
let gone = set [ "dead"; "hostile"; "fled"; "destroyed or lost" ]

type Seen =
    { World: string
      Long: bool
      /// A waiting clue had a person or a thing for a holder.
      Exposed: bool
      Persons: int
      /// Lost on a page: the state after, a turning point's or not, was the clue on offer in the notebook, live clues left of its beat.
      Losses: (string * bool * bool * int) list }

let seen =
    stories
    |> Array.Parallel.map (fun story ->
        let worlds = Pacing.worldsOf story

        // The state of every clue that waits, after a page.
        let clues (world: World) =
            match world.Arc |> Option.bind (fun arc -> StoryArc.current arc |> Option.map (fun act -> arc, act)) with
            | Some(arc, act) ->
                [ for beat in StoryArc.beatsOf act.Number arc do
                      if StoryArc.waiting beat && beat.Opened.IsNone then
                          for route in beat.Routes do
                              if not (found world beat route) then
                                  (beat.Key, route.Text), (beat, holder world arc route) ]
            | None -> []

        let states = [ for number in 0 .. story.Length - 1 -> clues worlds[number] ]

        let losses =
            [ for number in 1 .. story.Length - 1 do
                  let before = Map.ofList states[number - 1]

                  for key, (beat, now) in states[number] do
                      match before.TryFind key with
                      | Some(_, was) when carried.Contains was && gone.Contains now ->
                          let inNotebook =
                              worlds[number].Notebook.Secrets |> List.exists (fun secret -> secret.Truth = beat.Lead)

                          let left =
                              states[number]
                              |> List.filter (fun (_, (other, state)) -> other.Key = beat.Key && not (lostStates.Contains state))
                              |> List.length

                          now, beat.Turn, inNotebook, left
                      | _ -> () ]

        let everCarried = states |> List.collect (List.filter (fun (_, (_, state)) -> carried.Contains state)) |> List.map fst |> List.distinct

        let start = Evolve.ofPages [ story.Head ]

        { World = $"{start.Bible.Title} / {World.placeName start start.PartyLocation}"
          Long = (story |> List.filter isTurn).Length >= 20
          Exposed = not everCarried.IsEmpty
          Persons = everCarried.Length
          Losses = losses })

// A beat that a page lost for good, and what held its clues on the page before: the clues went with it.
let beatsLost =
    stories
    |> Array.Parallel.collect (fun story ->
        Pacing.worldsOf story
        |> List.pairwise
        |> List.collect (fun (before, after) ->
            match before.Arc, after.Arc with
            | Some was, Some now ->
                [ for beat in was.Beats do
                      if StoryArc.waiting beat && now.Beats |> List.exists (fun other -> other.Key = beat.Key && other.Lost.IsSome) then
                          beat.Routes |> List.filter (fun route -> carried.Contains(holder before was route)) |> List.length,
                          beat.Routes |> List.filter (fun route -> carried.Contains(holder before was route) && gone.Contains(holder after was route)) |> List.length ]
            | _ -> [])
        |> List.toArray)

printfn "beats lost in play: %d; with a clue that a person or thing held: %d; that holder lost on the same page: %d" beatsLost.Length (beatsLost |> Array.filter (fst >> (<) 0) |> Array.length) (beatsLost |> Array.filter (snd >> (<) 0) |> Array.length)

// Does the count see a loss at all? On the last page of each story, the first living person who holds a waiting clue turns hostile.
let planted =
    stories
    |> Array.Parallel.map (fun story ->
        let world = Evolve.ofPages story

        match world.Arc |> Option.bind (fun arc -> StoryArc.current arc |> Option.map (fun act -> arc, act)) with
        | None -> None
        | Some(arc, act) ->
            StoryArc.beatsOf act.Number arc
            |> List.filter (fun beat -> StoryArc.waiting beat && beat.Opened.IsNone)
            |> List.collect (fun beat -> beat.Routes |> List.filter (found world beat >> not))
            |> List.tryPick (fun route ->
                match holder world arc route, route.Via |> Option.bind (fun key -> StoryArc.tryCast key arc) |> Option.bind StoryArc.entityOf with
                | ("person here" | "person elsewhere"), Some(Character id) ->
                    let after = Evolve.fold world [ AttitudeChanged(id, Hostile) ]
                    Some(gone.Contains(holder after after.Arc.Value route))
                | _ -> None))
    |> Array.choose id

printfn "planted: %d people turned hostile, seen as lost %d" planted.Length (planted |> Array.filter id |> Array.length)

for title, group in [ "all, 6 turn pages or more", seen; "long, 20 or more", seen |> Array.filter _.Long ] do
    let count holds = group |> Array.filter holds |> Array.length
    let losses = group |> Seq.collect _.Losses |> List.ofSeq
    printfn "%s: %d stories" title group.Length
    printfn "  with a waiting clue that a person or a thing holds: %d stories, %d clues" (count _.Exposed) (group |> Array.sumBy _.Persons)
    printfn "  a holder lost while the clue waits: %d clues in %d stories" losses.Length (count (fun story -> not story.Losses.IsEmpty))
    for state, number in losses |> List.countBy (fun (state, _, _, _) -> state) do printfn "    %s: %d" state number
    printfn "    of the turning point: %d; on offer in the notebook: %d" (losses |> List.filter (fun (_, turn, _, _) -> turn) |> List.length) (losses |> List.filter (fun (_, _, offered, _) -> offered) |> List.length)
    printfn "    live clues the beat has left: %A" (losses |> List.countBy (fun (_, _, _, left) -> left) |> List.sort)

printfn "by world: stories, with a waiting clue that a person or a thing holds"
for name, stories in seen |> Array.groupBy _.World |> Array.sortByDescending (snd >> Array.length) do
    printfn "  %4d %4d  %s" stories.Length (stories |> Array.filter _.Exposed |> Array.length) name
