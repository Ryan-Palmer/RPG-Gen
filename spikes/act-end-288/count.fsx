// #288: the counts of the run in docs/design/act-end.md, and the blind readers' case files. No model. From the
// repository root, after a build:
//   dotnet fsi spikes/act-end-288/count.fsx <folder for the cases> <run folder> ...
// A run folder's name ends in <arm>-<scenario>-<seed>. The cases hold story text: keep the folder out of the repository.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private out = fsi.CommandLineArgs[1]
Directory.CreateDirectory out |> ignore

let private read (run: string) =
    let _, _, saved =
        Images.readSet (Path.Combine(run, "pages.jsonl"))
        |> Result.defaultWith (fun error -> failwithf "%A" error)
        |> Seq.head

    let pages = List.ofSeq saved

    let worlds =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail

    Path.GetFileName(run).Split("again-")[1], pages, worlds

let private page (number: int) (page: Page) =
    $"--- page {number} ---\nTHE PLAYER WROTE: {page.Input}\nTHE PAGE:\n{page.Narration}\n"

let private stories = [ for run in fsi.CommandLineArgs[2..] -> read run ]

let private results =
    [ for name, pages, worlds in stories do
          let final = List.last worlds
          let arc = final.Arc.Value
          let beats = StoryArc.beatsOf 1 arc
          let turn = beats |> List.find _.Turn
          let placeOfKey key = StoryArc.tryBeat key arc |> Option.bind (StoryArc.placeOf arc)
          let placeName (place: LocationId) = final.Locations[place].Name
          let ended = arc.Acts |> List.tryPick (fun act -> if act.Number = 1 then act.Ended else None)

          let pointers =
              pages
              |> List.indexed
              |> List.collect (fun (i, saved) ->
                  Evolve.pageEvents saved
                  |> List.choose (function
                      | WayFound(key, words, _) -> placeOfKey key |> Option.map (fun place -> i, place, words)
                      | _ -> None))

          let seconds =
              pointers
              |> List.indexed
              |> List.filter (fun (order, (_, place, _)) ->
                  pointers |> List.take order |> List.exists (fun (_, p, _) -> p = place))
              |> List.map snd

          let followed =
              seconds
              |> List.filter (fun (i, place, _) ->
                  [ i + 1; i + 2 ] |> List.exists (fun j -> j < worlds.Length && worlds[j].PartyLocation = place))

          let events (wanted: Event -> BeatKey option) =
              pages
              |> List.indexed
              |> List.collect (fun (i, saved) ->
                  Evolve.pageEvents saved |> List.choose (wanted >> Option.map (fun key -> i, key)))

          let due =
              events (function
                  | BeatDue(key, _) -> Some key
                  | _ -> None)

          let given =
              events (function
                  | BeatGiven(key, _) -> Some key
                  | _ -> None)

          let reached =
              events (function
                  | BeatReached(key, _) -> Some key
                  | _ -> None)

          let smaller = reached |> List.filter (fun (_, key) -> key <> turn.Key) |> List.map fst
          let turnDue = due |> List.filter (fun (_, key) -> key = turn.Key) |> List.map fst

          // For each second pointer the party followed: how long it stayed, and what was found due and given there.
          let returns =
              [ for i, place, _ in followed do
                    let first =
                        [ i + 1; i + 2 ] |> List.find (fun j -> j < worlds.Length && worlds[j].PartyLocation = place)

                    let stay =
                        [ first .. worlds.Length - 1 ] |> List.takeWhile (fun j -> worlds[j].PartyLocation = place)

                    let within (found: (int * BeatKey) list) =
                        found |> List.filter (fun (j, _) -> List.contains j stay) |> List.length

                    $"turn {i} {placeName place}: stayed {stay.Length}, due {within due}, given {within given}" ]

          printfn
              $"\n== {name}: {pages.Length - 1} turns; act 1 ended {ended}; smaller events on {smaller}; turn found due on {turnDue}"

          printfn
              $"  pointers {pointers.Length}; second pointers {seconds.Length} (turns {seconds |> List.map (fun (i, _, _) -> i)}), followed {followed.Length}; turn's place is {StoryArc.placeOf arc turn |> Option.map placeName}"

          for line in returns do
              printfn $"    {line}"

          // Cases for brief B: a place where an event of act 1 waits is named, and the log has the party elsewhere.
          let arrivals =
              [ for i in 1 .. pages.Length - 1 do
                    let before = worlds[i - 1].Arc.Value

                    let open' = before.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone)

                    if open' then
                        let waiting =
                            beats
                            |> List.filter (fun beat ->
                                StoryArc.tryBeat beat.Key before |> Option.exists StoryArc.waiting)
                            |> List.choose (StoryArc.placeOf arc)
                            |> List.distinct

                        for place in waiting do
                            let called = (placeName place).Replace("The ", "")

                            if
                                worlds[i].PartyLocation <> place
                                && (pages[i].Input + " " + pages[i].Narration)
                                    .Contains(called, StringComparison.OrdinalIgnoreCase)
                            then
                                yield name, i, placeName place, pages[i] ]

          let repeats =
              [ for i, _, words in seconds ->
                    let so = pages |> List.truncate (i + 1) |> List.mapi page |> String.concat "\n"
                    name, i, words, so ]

          yield
              {| Name = name
                 Ended = ended
                 Seconds = seconds.Length
                 Followed = followed.Length
                 Arrivals = arrivals
                 Repeats = repeats |} ]

let private arms = results |> List.groupBy (fun story -> story.Name.Split('-')[0])

for arm, mine in arms do
    let total
        (pick:
            {| Name: string
               Ended: int option
               Seconds: int
               Followed: int
               Arrivals: (string * int * string * Page) list
               Repeats: (string * int * string * string) list |}
                -> int)
        =
        mine |> List.sumBy pick

    printfn
        $"\n{arm}: act 1 ended in {total (fun s -> if s.Ended.IsSome then 1 else 0)} of {mine.Length}; second pointers {total _.Seconds}, followed {total _.Followed}; cases for brief B {total _.Arrivals.Length}"

// Brief B's cases are shuffled by a fixed order that hides the arm; brief A's are all of one arm.
let private cases =
    results
    |> List.collect _.Arrivals
    |> List.sortBy (fun (name, i, place, _) ->
        Convert.ToHexString(Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes $"{name}{i}{place}")))
    |> List.indexed

File.WriteAllText(
    Path.Combine(out, "arrivals.txt"),
    cases
    |> List.map (fun (n, (_, _, place, saved)) ->
        $"=== case B{n + 1} ===\nPLACE: {place}\nTHE PLAYER WROTE: {saved.Input}\nTHE PAGE:\n{saved.Narration}\n")
    |> String.concat "\n"
)

File.WriteAllLines(
    Path.Combine(out, "arrivals-key.tsv"),
    cases |> List.map (fun (n, (name, i, place, _)) -> $"B{n + 1}\t{name}\t{i}\t{place}")
)

let private again = results |> List.collect _.Repeats |> List.indexed

File.WriteAllText(
    Path.Combine(out, "repeats.txt"),
    again
    |> List.map (fun (n, (_, _, words, so)) ->
        $"=== case A{n + 1} ===\n{so}\nTHE SENTENCE TO JUDGE (on the last page): {words}\n")
    |> String.concat "\n"
)

File.WriteAllLines(
    Path.Combine(out, "repeats-key.tsv"),
    again |> List.map (fun (n, (name, i, _, _)) -> $"A{n + 1}\t{name}\t{i}")
)
