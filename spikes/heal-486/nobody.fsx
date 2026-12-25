// #486 offline: a holder turned hostile and nobody can carry the clue: whom and what did the world still have?
// Usage: bash spikes/heal-486/run.sh .run/heal-build nobody.fsx
#load "plant.fsx"
open RPGGen.Core
open Count
open Plant

let left =
    stories
    |> Array.Parallel.collect (fun story ->
        let worlds = Pacing.worldsOf story
        [| for index in 1 .. story.Length - 1 do
               let before = waiting worlds[index - 1]
               for (truth, text), site in waiting worlds[index] |> List.filter (fun held -> List.contains held before && (lost worlds[index] (snd held)).IsNone) |> List.distinctBy snd do
                   match site with
                   | WithPerson id when story[index].Round.IsNone ->
                       let pages = List.truncate index story @ [ { story[index] with Events = story[index].Events @ [ AttitudeChanged(id, Hostile) ] } ]
                       let world = Evolve.ofPages pages
                       if quiet pages world && (Healing.wanted pages world).IsNone then
                           let seen = PlayersView.seen pages "" world
                           let written = worlds |> List.findIndex (fun past -> past.Notebook.Secrets |> List.exists (fun secret -> secret.Truth = truth))
                           let been = worlds[written .. index] |> List.map _.PartyLocation |> Set.ofList
                           let people = world.Characters.Values |> Seq.filter (fun who -> who.Kind = NonPlayer && who.Id <> id && who.Life <> Dead && who.Attitude <> Hostile && not (List.contains who.Id world.Party)) |> List.ofSeq
                           let used = world.Locations.Values |> Seq.filter (fun place -> not (been.Contains place.Id)) |> List.ofSeq
                           people |> List.exists (fun who -> PlayersView.showsCharacter seen who.Id),
                           people |> List.exists (fun who -> not (PlayersView.showsCharacter seen who.Id)),
                           used |> List.exists (fun place -> not (seen.Unknown.Contains place.Id)),
                           used |> List.exists (fun place -> seen.Unknown.Contains place.Id)
                   | _ -> () |])

printfn "\nnobody could carry it: %d" left.Length
let count pick = left |> Array.filter pick |> Array.length
printfn "somebody met is there, but dealt with, behind the act or holding a clue of it: %d" (count (fun (met, _, _, _) -> met))
printfn "somebody the party has not met: %d" (count (fun (_, unmet, _, _) -> unmet))
printfn "a known place not visited since: %d; a place the party does not know of: %d" (count (fun (_, _, known, _) -> known)) (count (fun (_, _, _, hidden) -> hidden))
printfn "none of these at all: %d" (count (fun (met, unmet, known, hidden) -> not (met || unmet || known || hidden)))
