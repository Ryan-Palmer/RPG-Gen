// #383: the pages to play on from, no model. Part 1: a creature of the plan, unmade, whose sign was found or whose event
// was told by now, on the first page on which the party stands at its place, which is judged not safe. Part 2: the first page on which a Hostile foe of the plan
// that no event waits for stands before the party and a danger may begin. Build first. dotnet fsi points.fsx <first run stamp> <least pages>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let first, least = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2]

let written (world: World) id =
    match world.Arc with
    | Some arc ->
        arc.Cast |> List.exists (fun entry ->
            StoryArc.entityOf entry = Some(Character id)
            && arc.Beats |> List.exists (fun beat -> beat.Reached.IsNone && beat.Lost.IsNone && List.contains entry.Key beat.Needs))
    | None -> false

for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
    if String.CompareOrdinal(Path.GetFileName run, first) >= 0 then
        match (try RPGGen.Eval.StoryJudge.readStories run with _ -> Error "unreadable") with
        | Error _ -> ()
        | Ok stories ->
            for story in stories |> List.filter (fun story -> story.Pages.Length >= least) do
                let turns = Saved.turns (Path.GetFileName run, story) |> List.ofSeq
                let name = Path.GetFileName run
                let signs (turn: Saved.Turn) =
                    let world = turn.After
                    [ match world.Arc with
                      | None -> ()
                      | Some arc ->
                          for entry in arc.Cast |> List.filter (fun entry -> entry.Kind = CastCreature && entry.Bound.IsNone) do
                              for beat in arc.Beats |> List.filter (fun beat -> List.contains entry.Key beat.Needs) do
                                  let sign =
                                      beat.Reached.IsSome
                                      || world.Notebook.Secrets |> List.exists (fun secret -> secret.Truth = beat.Lead && (secret.EarnedOn.IsSome || secret.Clues |> List.exists _.FoundOn.IsSome))
                                  match StoryArc.placeOf arc beat with
                                  | Some place when sign -> entry.Name, place, world.Judged.TryFind place
                                  | _ -> () ]
                turns
                |> List.collect (fun turn -> signs turn |> List.map (fun sign -> turn, sign))
                |> List.groupBy (fun (_, (name, _, _)) -> name)
                |> List.iter (fun (creature, these) ->
                    let show (turn: Saved.Turn, (_, place, judged: bool option)) = $"p{turn.Page.Number} {World.placeName turn.After place} judged {judged} party there {turn.After.PartyLocation = place}"
                    let ok =
                        these
                        |> List.tryFind (fun (turn, (_, place, judged)) ->
                            judged = Some false && turn.After.PartyLocation = place && turn.After.Combat.IsNone && turn.Page.Round.IsNone && turn.Page.Number > 0)
                    let okText = ok |> Option.map show |> Option.defaultValue "NONE"
                    let role = (List.last turns).After.Arc.Value.Cast |> List.tryFind (fun entry -> entry.Name = creature) |> Option.map _.Role |> Option.defaultValue ""
                    printfn "1\t%s\t%s\t%d\t%s\tfirst p%d\tthere %s\tof %d\t%s" name story.Scenario story.Seed creature (fst these.Head).Page.Number okText turns.Length role)
                turns
                |> List.collect (fun turn ->
                    let world = turn.After
                    if turn.Page.Number > 0 && turn.Page.Round.IsNone && Dangers.mayBegin (turn.Earlier @ [ turn.Page ]) world then
                        Encounter.foesAt world world.PartyLocation
                        |> List.filter (fun foe -> Dangers.mayThreaten foe && Dangers.isCast world foe.Id && not (written world foe.Id) && Encounter.xp foe <= Dangers.limit world)
                        |> List.map (fun foe -> foe.Name, turn.Page.Number)
                    else [])
                |> List.groupBy fst
                |> List.iter (fun (foe, pages) -> printfn "2\t%s\t%s\t%d\t%s\tpages %A\tof %d" name story.Scenario story.Seed foe (pages |> List.map snd) turns.Length)
