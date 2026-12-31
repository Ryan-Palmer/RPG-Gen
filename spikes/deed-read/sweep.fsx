/// Every saved story folded page by page through the rules of docs/design/deed-turns.md: which old acts wait again, what the page
/// after a fight looks like, who owns what. Counts and keys only. No model.
#load "loaded.fsx"
open RPGGen.Core
open RPGGen.Engine

let turns = Loaded.stories () |> Seq.collect Loaded.turns
let mutable n = 0
let tally = System.Collections.Generic.Dictionary<string,int>()
let samples = System.Collections.Generic.Dictionary<string,ResizeArray<string>>()
let add key (sample: string) =
    tally[key] <- (match tally.TryGetValue key with | true, v -> v + 1 | _ -> 1)
    if not (samples.ContainsKey key) then samples[key] <- ResizeArray()
    if samples[key].Count < 6 then samples[key].Add sample
let arcs = System.Collections.Generic.HashSet<string>()
for turn in turns do
    n <- n + 1
    let where = $"{turn.Run}/{turn.Story}#{turn.Page.Number}"
    let events = Evolve.pageEvents turn.Page
    if turn.After.Moment.IsSome then add "moment open after page" where
    if turn.After.Moment.IsSome && turn.Before.Moment.IsNone then add "moment opened" where
    if turn.Page.Round.IsNone && not (Deeds.without turn.After turn.Page.Number).IsEmpty then add "without fires" where
    if events |> List.exists _.IsFightEnded then
        add (if turn.Page.Round.IsSome then "fight ended on a round" else "fight ended on an ordinary page") where
        if turn.Before.Combat.IsNone then add "fight ended, none before" where
    match List.tryLast turn.Earlier with
    | Some last when last.Round.IsSome && (Evolve.pageEvents last |> List.exists _.IsFightEnded) ->
        let kind =
            if turn.Page.Round.IsSome then "a round (new fight)"
            elif events |> List.exists _.IsRoadTaken then "journey"
            elif turn.After.Combat.IsSome then "ordinary, begins a fight"
            elif List.isEmpty turn.Page.Actions then "ordinary, no actions"
            else "ordinary"
        add ("after a fight: " + kind) where
        if (Deeds.afterFight turn.Before turn.Earlier).IsSome then add "afterFight reads one" where
    | _ -> ()
    match turn.After.Arc with
    | Some arc when arcs.Add $"{turn.Run}/{turn.Story}" ->
        let owners = arc.Acts |> List.choose _.Front.Owner
        let kind = if owners.IsEmpty then "none" elif (List.distinct owners).Length < owners.Length then "one owns two or more acts" else "all different"
        add ("arc owners: " + kind) where
        for act in arc.Acts do
            match StoryArc.turnOf act.Number arc with
            | Some beat -> 
                let last = act.Number = arc.Acts.Length
                let place = (StoryArc.placeOf arc beat).IsSome
                add $"turn: last={last} place={place}" where
                if beat.Needs |> List.choose (fun k -> StoryArc.tryCast k arc) |> List.exists (fun e -> e.Kind.IsCastPerson || e.Kind.IsCastCreature) then add $"turn needs a person: last={last}" where
            | None -> ()
    | _ -> ()
printfn "turns %d stories with arc %d" n arcs.Count
for pair in tally do
    printfn "%-45s %d" pair.Key pair.Value
    if pair.Key.StartsWith "moment" || pair.Key.StartsWith "without" || pair.Key.Contains "ordinary" || pair.Key.Contains "none before" then
        for s in Seq.truncate 3 samples[pair.Key] do printfn "      %s" s
printfn "stories not read: %d" Loaded.refused
