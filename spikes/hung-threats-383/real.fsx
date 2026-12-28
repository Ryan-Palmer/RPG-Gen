// #383: the reach of the proposal over saved long stories, no model. (1) A creature of the plan is made in the log, at its
// event's place, on the page that finds a sign of it (a clue of the secret that leads to its event) or tells its event.
// (2) A foe of the plan may be a danger: a creature always, a person when no event waits for them. Build first.
// dotnet fsi real.fsx <first run stamp> <least pages> [part of the runs' names to list]
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let first, least = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2]
let shown = fsi.CommandLineArgs |> Array.tryItem 3 |> Option.defaultValue "-"

let stories =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          if String.CompareOrdinal(Path.GetFileName run, first) >= 0 then
              match (try RPGGen.Eval.StoryJudge.readStories run with _ -> Error "unreadable") with
              | Error _ -> ()
              | Ok found ->
                  for story in found |> List.filter (fun story -> story.Pages.Length >= least) do
                      Path.GetFileName run, story, Saved.turns (Path.GetFileName run, story) |> List.ofSeq ]

let made =
    [ for run, story, turns in stories do
          let last = (List.last turns).After
          match last.Arc with
          | None -> ()
          | Some arc ->
              for entry in arc.Cast |> List.filter _.Kind.IsCastCreature do
                  let onPage =
                      turns
                      |> List.tryPick (fun turn ->
                          let world = turn.After
                          world.Arc
                          |> Option.bind (fun arc ->
                              arc.Beats
                              |> List.filter (fun beat -> List.contains entry.Key beat.Needs)
                              |> List.tryPick (fun beat ->
                                  let sign =
                                      world.Notebook.Secrets
                                      |> List.exists (fun secret ->
                                          secret.Truth = beat.Lead
                                          && (secret.EarnedOn.IsSome || secret.Clues |> List.exists _.FoundOn.IsSome))
                                  match StoryArc.placeOf arc beat with
                                  | Some place when sign || beat.Reached.IsSome ->
                                      Some(turn.Page.Number, world.Locations[place].Name, (if sign then "sign" else "event told"))
                                  | _ -> None)))
                  match onPage with
                  | Some(page, place, by) ->
                      run, story.Scenario, story.Seed, entry, page, place, by, entry.Bound |> Option.map snd
                  | None -> () ]

printfn "stories %d" stories.Length
let early = made |> List.filter (fun (_, _, _, _, page, _, _, bound) -> bound |> Option.forall (fun bound -> bound > page))
printfn "(1) creatures it would act on %d in %d stories (never made in play %d, made later in play %d)" early.Length (early |> List.map (fun (run, scenario, seed, _, _, _, _, _) -> run, scenario, seed) |> List.distinct |> List.length) (early |> List.filter (fun (_, _, _, _, _, _, _, bound) -> bound.IsNone) |> List.length) (early |> List.filter (fun (_, _, _, _, _, _, _, bound) -> bound.IsSome) |> List.length)
for run, scenario, seed, entry, page, place, by, bound in early do
    printfn "   %s %s s%d p%d at %s by %s, in play %A | %s: %s" run scenario seed page place by bound entry.Name entry.Role

let held =
    [ for run, story, turns in stories do
          for turn in turns do
              let world = turn.After
              if world.Combat.IsNone && turn.Page.Round.IsNone then
                  for foe in Encounter.foesAt world world.PartyLocation do
                      if Dangers.mayThreaten foe && Dangers.isCast world foe.Id then
                          let entry = world.Arc |> Option.bind (fun arc -> arc.Cast |> List.tryFind (fun entry -> StoryArc.entityOf entry = Some(Character foe.Id)))
                          let waits =
                              match world.Arc, entry with
                              | Some arc, Some entry -> arc.Beats |> List.exists (fun beat -> beat.Reached.IsNone && beat.Lost.IsNone && List.contains entry.Key beat.Needs)
                              | _ -> false
                          let kind = entry |> Option.map (fun entry -> if entry.Kind = CastCreature then "creature" else "person") |> Option.defaultValue "side job's"
                          let fair = Encounter.xp foe <= Dangers.limit world
                          run, story.Scenario, story.Seed, foe.Name, kind, waits, fair, StoryArc.isSafe world, turn.Page.Number ]

printfn "(2) pages outside fights with a Hostile foe of the plan at the party's place: %d" held.Length
for (kind, waits, fair, safe), these in held |> List.groupBy (fun (_, _, _, _, kind, waits, fair, safe, _) -> kind, waits, fair, safe) do
    let foes = these |> List.map (fun (run, scenario, seed, name, _, _, _, _, _) -> run, scenario, seed, name) |> List.distinct |> List.length
    printfn "   %s, an event waits for it %b, weak enough %b, safe place %b: %d pages, %d foes" kind waits fair safe these.Length foes
for (run, scenario, seed, name, kind, waits), these in held |> List.groupBy (fun (run, scenario, seed, name, kind, waits, _, _, _) -> run, scenario, seed, name, kind, waits) do
    if run.Contains shown then
        let pages = these |> List.map (fun (_, _, _, _, _, _, _, _, page) -> string page) |> String.concat " "
        printfn "   %s s%d %s (%s, event waits %b): %s" scenario seed name kind waits pages
