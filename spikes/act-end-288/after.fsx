// #288: what was on offer after enough of act 1's events had happened, and how the stays at an event's place ended.
// No model. From the repository root, after a build: dotnet fsi spikes/act-end-288/after.fsx <run folder> ...
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private stories =
    [ for run in fsi.CommandLineArgs[1..] do
          let _, _, saved =
              Images.readSet (Path.Combine(run, "pages.jsonl"))
              |> Result.defaultWith (fun error -> failwithf "%A" error)
              |> Seq.head

          let pages = List.ofSeq saved

          let worlds =
              pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

          (Path.GetFileName run).Substring 16, pages, worlds ]

for name, pages, worlds in stories do
    let final = List.last worlds
    let arc = final.Arc.Value
    let beats = StoryArc.beatsOf 1 arc
    let turn = beats |> List.find _.Turn
    let smaller = beats |> List.filter (fun beat -> not beat.Turn) |> List.choose _.Reached |> List.sort
    let need = StoryArc.nodesForTurn final
    let place = StoryArc.placeOf arc turn

    match List.tryItem (need - 1) smaller, place with
    | Some met, Some place when turn.Reached |> Option.forall (fun reached -> reached > met) ->
        let placeName = final.Locations[place].Name.Replace("The ", "")
        let after = [ met + 1 .. pages.Length - 1 ] |> List.filter (fun i -> turn.Reached |> Option.forall (fun r -> i <= r))
        let at = after |> List.filter (fun i -> worlds[i].PartyLocation = place)

        let named =
            after
            |> List.filter (fun i ->
                worlds[i].PartyLocation <> place
                && pages[i].Narration.Contains(placeName, StringComparison.OrdinalIgnoreCase))

        let won =
            after
            |> List.filter (fun i -> worlds[i].PartyLocation <> place && WayClue.won worlds[i] pages[i].Rolls)

        let told = pages |> List.indexed |> List.filter (fun (_, page) -> Evolve.pageEvents page |> List.exists (function
                                                            | WayFound(key, _, _) ->
                                                                StoryArc.placeOf arc ((StoryArc.tryBeat key arc).Value) = Some place
                                                            | _ -> false)) |> List.map fst

        printfn
            $"{name}: enough after page {met}; way to the turn's place told on {told}; of {after.Length} later pages, {at.Length} there, {named.Length} elsewhere name it, {won.Length} elsewhere win a look or question (pages {won})"
    | _ -> printfn $"{name}: not counted (enough after {List.tryItem (need - 1) smaller}, turn at {place.IsSome}, turn reached {turn.Reached})"

// Every stay at a place where an event of act 1 could come: how long, and what it got.
let rows =
  [ for name, pages, worlds in stories do
      let arc = (List.last worlds).Arc.Value
      let beats = StoryArc.beatsOf 1 arc
      let need = StoryArc.nodesForTurn (List.last worlds)

      let stays =
          worlds
          |> List.indexed
          |> List.fold
              (fun stays (i, world) ->
                  match stays with
                  | (place, at) :: rest when place = world.PartyLocation -> (place, i :: at) :: rest
                  | _ -> (world.PartyLocation, [ i ]) :: stays)
              []
          |> List.rev

      for place, reversed in stays do
          let at = List.rev reversed
          let before = worlds[max 0 (at.Head - 1)].Arc.Value
          let waiting (beat: Beat) = StoryArc.tryBeat beat.Key before |> Option.exists StoryArc.waiting
          let over = beats |> List.filter (fun beat -> not beat.Turn && not (waiting beat)) |> List.length
          let left = beats |> List.exists (fun beat -> not beat.Turn && waiting beat)
          let here = beats |> List.filter (fun beat -> StoryArc.placeOf arc beat = Some place && waiting beat && (not beat.Turn || over >= need || not left))
          let actOpen = before.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone)

          if actOpen && not here.IsEmpty then
              let events = at |> List.collect (fun i -> Evolve.pageEvents pages[i])
              let got = events |> List.exists (function BeatReached _ -> true | _ -> false)
              let due = events |> List.exists (function BeatDue _ -> true | _ -> false)
              yield name.Contains "new", at.Length, got, due, List.last at = pages.Length - 1 ]

for isNew, label in [ true, "new"; false, "old" ] do
    let mine = rows |> List.filter (fun (n, _, _, _, _) -> n = isNew)
    printfn $"\n{label}: {mine.Length} stays where an event could come"

    for length, group in mine |> List.groupBy (fun (_, n, _, _, _) -> min n 3) |> List.sortBy fst do
        let got = group |> List.filter (fun (_, _, got, _, _) -> got) |> List.length
        let dueLost = group |> List.filter (fun (_, _, got, due, last) -> due && not got && not last) |> List.length
        printfn $"  {length} pages (3 = 3 or more): {group.Length} stays, an event in {got}, found due and left without it {dueLost}"
