// The events that a dead or destroyed cast member took with them (#486), what replaced them, and how many events have a place. No model.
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
let ends = stories |> Array.Parallel.choose (fun (name, pages) -> (Evolve.ofPages pages).Arc |> Option.map (fun arc -> name, pages, arc))
printfn "%d stories with a plan" ends.Length
for act in 1 .. 3 do
    let beats = ends |> Seq.collect (fun (_, _, arc) -> StoryArc.beatsOf act arc |> List.map (fun beat -> arc, beat)) |> List.ofSeq
    let placed = beats |> List.filter (fun (arc, beat) -> (StoryArc.placeNeed arc.Cast beat).IsSome)
    let detailed = beats |> List.filter (fun (_, beat) -> not beat.Routes.IsEmpty)
    let detailedPlaced = detailed |> List.filter (fun (arc, beat) -> (StoryArc.placeNeed arc.Cast beat).IsSome)
    let people (arc: Arc) (beat: Beat) = beat.Needs |> List.filter (fun key -> StoryArc.tryCast key arc |> Option.exists (fun entry -> entry.Kind = CastPerson))
    let needy = beats |> List.filter (fun (arc, beat) -> not (people arc beat).IsEmpty)
    printfn "act %d: %d events, %d with a place; in detail %d, %d with a place; %d need a person" act beats.Length placed.Length detailed.Length detailedPlaced.Length needy.Length
let lostIn = ends |> Array.filter (fun (_, _, arc) -> arc.Beats |> List.exists _.Lost.IsSome)
let long = ends |> Array.filter (fun (_, pages, _) -> pages.Length > 20)
printfn "stories with an event lost: %d of %d; of 20 turns or more: %d of %d" lostIn.Length ends.Length (lostIn |> Array.filter (fun (_, pages, _) -> pages.Length > 20) |> Array.length) long.Length

let rows =
    [ for name, pages, arc in lostIn do
          let worlds = Pacing.worldsOf pages |> Array.ofList
          let world = Array.last worlds
          let asked = pages |> List.filter (fun page -> StoryArc.eventsOf page |> List.exists (function ArcRevised(BeatLost _, _) | ArcEdited(_, BeatLost _) -> true | _ -> false))
          let first = arc.Beats |> List.choose _.Lost |> List.min
          let act = StoryArc.current arc
          let noTurn page = worlds[page].Arc |> Option.exists (fun arc -> StoryArc.current arc |> Option.exists (fun act -> (StoryArc.turnOf act.Number arc |> Option.filter StoryArc.waiting).IsNone))
          let waitingNow = act |> Option.map (fun act -> StoryArc.beatsOf act.Number arc |> List.filter StoryArc.waiting |> List.length)
          printfn "%s | first p%d of %d | revisions on %d pages | current act %A: pages with no turning point %d, none at the end %b, events that wait %A" name first (pages.Length - 1) asked.Length (act |> Option.map _.Number) ([ first .. worlds.Length - 1 ] |> List.filter noTurn |> List.length) (noTurn (worlds.Length - 1)) waitingNow
          for beat in arc.Beats do
              match beat.Lost with
              | Some page ->
                  let after = worlds[min page (worlds.Length - 1)]
                  let gone = beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc) |> List.filter (StoryArc.gone after)
                  let stem (name: string) = if name.StartsWith "The " then name.Substring 4 else name
                  let named = gone |> List.exists (fun entry -> beat.What.Contains(stem entry.Name, System.StringComparison.OrdinalIgnoreCase))
                  let atPlace = StoryArc.placeOf arc beat |> Option.exists (fun place -> place = after.PartyLocation)
                  let inFight = pages[page].Round.IsSome || Aftermath.outsidePlot (List.truncate (page + 1) pages)
                  let now = StoryArc.current (after.Arc |> Option.defaultValue arc) |> Option.exists (fun act -> act.Number = beat.Act)
                  printfn "     %s act %d turn %b lost p%d: %A, named in the event %b, place %b, the party there %b, in a fight %b" (StoryArc.beatKey beat.Key) beat.Act beat.Turn page (gone |> List.map _.Kind) named (StoryArc.placeNeed arc.Cast beat).IsSome atPlace inFight
                  beat.Turn, now, named, atPlace, inFight
              | None -> () ]
let count test = rows |> List.filter test |> List.length
printfn "events lost %d: turning points %d, of them of the act in play %d; named %d; in a fight %d; in a fight at the event's place %d" rows.Length (count (fun (turn, _, _, _, _) -> turn)) (count (fun (turn, now, _, _, _) -> turn && now)) (count (fun (_, _, named, _, _) -> named)) (count (fun (_, _, _, _, fight) -> fight)) (count (fun (_, _, _, there, fight) -> there && fight))

// The living who can give no more: somebody a waiting event needs turned on the party, or fled.
let turned =
    [ for name, pages, _ in ends do
          let worlds = Pacing.worldsOf pages
          for index, (before, after) in List.indexed (List.pairwise worlds) do
              match before.Arc, after.Arc with
              | Some _, Some arc when arc.Closed.IsNone ->
                  for beat in arc.Beats |> List.filter StoryArc.waiting do
                      for key in beat.Needs do
                          match StoryArc.tryCast key arc |> Option.bind StoryArc.entityOf with
                          | Some(EntityRef.Character id) when before.Characters.ContainsKey id && after.Characters.ContainsKey id ->
                              let was, now = before.Characters[id], after.Characters[id]
                              if now.Life <> Dead && now.Attitude = Hostile && was.Attitude <> Hostile then name, "hostile", beat.Key, index + 1
                              if now.Tags.Contains "fled" && not (was.Tags.Contains "fled") then name, "fled", beat.Key, index + 1
                          | _ -> ()
              | _ -> () ]
for kind, group in turned |> List.groupBy (fun (_, kind, _, _) -> kind) do
    let happened = group |> List.filter (fun (name, _, key, _) -> ends |> Array.exists (fun (other, _, arc) -> other = name && StoryArc.tryBeat key arc |> Option.exists _.Reached.IsSome)) |> List.length
    printfn "needed by a waiting event and %s: %d events in %d stories; %d of them happened later" kind group.Length (group |> List.distinctBy (fun (name, _, _, _) -> name) |> List.length) happened

// Clues that turned up anywhere because their secret was out of reach for six pages (`Notebook.stranded`).
let moved =
    [ for name, pages, _ in ends do
          for before, after in List.pairwise (Pacing.worldsOf pages) do
              for secret in before.Notebook.Secrets do
                  match after.Notebook.Secrets |> List.tryFind (fun other -> other.Truth = secret.Truth) with
                  | Some later ->
                      for clue in secret.Clues do
                          match clue.Site, later.Clues |> List.tryFind (fun other -> other.Text = clue.Text) |> Option.map _.Site with
                          | (WithPerson _ | OnThing _ | AtPlace _), Some(Anywhere _) -> name, clue.Site.IsWithPerson
                          | _ -> ()
                  | None -> () ]
printfn "clues set free to turn up anywhere: %d, held by a person %d" moved.Length (moved |> List.filter snd |> List.length)
