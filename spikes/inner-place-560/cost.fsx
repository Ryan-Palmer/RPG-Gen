// #560, part 2: what the copies cost. For each place in labels-after.tsv (by hand): the pages in it, and who and what was at the whole place when the party went in. No model.
//   dotnet fsi spikes/inner-place-560/cost.fsx [rows]
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core

let runs = "I:/Repos/RPGGen/evals/runs"
let labels = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "labels-after.tsv")) |> Array.skip 1 |> Array.map _.Split('\t') |> List.ofArray


let rows =
    [ for run, rows in labels |> List.filter (fun row -> row[5] <> "own") |> List.groupBy (fun row -> row[0]) do
          let stories = match RPGGen.Eval.StoryJudge.readStories $"{runs}/{run}" with Ok found -> found | Error error -> failwith error
          for row in rows do
              let turns = stories |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[1]) |> fun story -> Saved.turns (run, story)
              let index = turns |> List.findIndex (fun turn -> string turn.Page.Number = row[2])
              let place = turns[index].Page.Events |> List.choose (function LocationCreated place when not (turns[index].Before.Locations.ContainsKey place.Id) -> Some place | _ -> None) |> List.item (int row[4])
              let made = place.Id
              let start = index + int row[3]
              let entering = turns[start]
              // Blank: the place that it was joined to. Else the name of another known place, or "@" and its number in the state.
              let whole =
                  match row[6] with
                  | "" -> turns[index].After.Locations[made].Exits |> List.tryPick (fun way -> turns[index].Before.Locations.TryFind way.To)
                  | number when number.StartsWith "@" -> entering.After.Locations.Values |> Seq.tryItem (int number[1..])
                  | name -> entering.After.Locations.Values |> Seq.tryFind (fun known -> known.Name = name && known.Id <> made)
              match whole with
              | None -> printfn "no whole place: %s %s p%s %s" run row[1] row[2] row[6]
              | Some whole ->
                  let stay = turns |> List.skip start |> List.takeWhile (fun later -> later.After.PartyLocation = made)
                  let last = List.last stay
                  let atWhole = { entering.After with PartyLocation = whole.Id }
                  let waits = StoryArc.atParty atWhole |> List.map _.Key
                  let reached some = some |> List.collect (fun (turn: Saved.Turn) -> Evolve.pageEvents turn.Page |> List.choose (function BeatReached(key, _) -> Some key | _ -> None))
                  let during, after = reached (List.tail stay), reached (turns |> List.skip (start + stay.Length))
                  let people = World.present atWhole |> List.filter (fun person -> not (List.contains person.Id entering.After.Party)) |> List.map _.Name
                  let clues = entering.After.Notebook.Secrets |> List.sumBy (fun secret -> secret.Clues |> List.filter (fun clue -> clue.FoundOn.IsNone && clue.Site = AtPlace whole.Id) |> List.length)
                  let things = (World.itemsAt whole.Id entering.After).Length
                  let leftIn = (World.itemsAt made last.After).Length
                  let next = turns |> List.skip (start + stay.Length) |> List.tryHead |> Option.map (fun turn -> turn.After.PartyLocation)
                  {| Kind = row[5]; Asked = row[7]; JoinedHere = (turns[index].After.Locations[made].Exits |> List.exists (fun way -> way.To = turns[index].Before.PartyLocation || way.To = turns[index].After.PartyLocation && way.To <> made)); Is36 = run >= "20261227" && row[1].Contains "-36/"; Run = run; Story = row[1]; Page = entering.Page.Number; Whole = whole.Name; Place = place.Name
                     Later = row[3] <> "0"; Map = entering.Page.Input.StartsWith "We go to "
                     Stay = stay.Length; Waits = waits.Length; During = waits |> List.filter (fun key -> List.contains key during) |> List.length
                     After = waits |> List.filter (fun key -> not (List.contains key during) && List.contains key after) |> List.length
                     IsGiven = turns |> List.exists (fun turn -> Evolve.pageEvents turn.Page |> List.exists _.IsBeatGiven)
                     People = people; Clues = clues; Things = things; LeftIn = leftIn; Back = (next = Some whole.Id); Ends = next.IsNone |} ]

let median (some: int list) = (List.sort some)[some.Length / 2]
for is36, rows in rows |> List.groupBy _.Is36 do
    printfn "\n%s" (if is36 then "The 36-page stories of 27 December" else "All other stories since 24 December")
    for kind, some in rows |> List.groupBy _.Kind |> List.sort do
        let count find = some |> List.filter find |> List.length
        printfn "%-6s %3d places, %4d pages in them (median %d, longest %d) | gone into on a later page %d, by the map's button %d | then back %d, story ends %d" kind some.Length (some |> List.sumBy _.Stay) (some |> List.map _.Stay |> median) (some |> List.map _.Stay |> List.max) (count _.Later) (count _.Map) (count _.Back) (count _.Ends)
        printfn "       left at the whole place: an event %d (%d events: %d came inside, %d after), people %d, clues %d, things %d | things left in the copy %d" (count (fun row -> row.Waits > 0)) (some |> List.sumBy _.Waits) (some |> List.sumBy _.During) (some |> List.sumBy _.After) (count (fun row -> not row.People.IsEmpty)) (count (fun row -> row.Clues > 0)) (count (fun row -> row.Things > 0)) (count (fun row -> row.LeftIn > 0))
printfn "\nBy the question's own three meanings (far: a copy of a place that it is not joined to)"
for is36, rows in rows |> List.filter (fun row -> row.Kind <> "stage") |> List.groupBy _.Is36 do
    for asked, some in rows |> List.groupBy _.Asked |> List.sort do
        let given = some |> List.filter _.IsGiven
        printfn "%s %-6s %3d places, %4d pages | joined to where the party was %d | where events wait at their place: %d places, %d with %d events (%d came inside, %d after) | people left %d, clues %d, things %d, left in the copy %d" (if is36 then "36 pages" else "others  ") asked some.Length (some |> List.sumBy _.Stay) (some |> List.filter _.JoinedHere |> List.length) given.Length (given |> List.filter (fun row -> row.Waits > 0) |> List.length) (given |> List.sumBy _.Waits) (given |> List.sumBy _.During) (given |> List.sumBy _.After) (some |> List.filter (fun row -> not row.People.IsEmpty) |> List.length) (some |> List.filter (fun row -> row.Clues > 0) |> List.length) (some |> List.filter (fun row -> row.Things > 0) |> List.length) (some |> List.filter (fun row -> row.LeftIn > 0) |> List.length)
let given = rows |> List.filter (fun row -> row.IsGiven && row.Kind <> "stage")
printfn "\nStories where events wait at their place, stages left out (%d stories): %d places, %d with an event waiting, %d events: %d came inside, %d after" (given |> List.distinctBy (fun row -> row.Run, row.Story) |> List.length) given.Length (given |> List.filter (fun row -> row.Waits > 0) |> List.length) (given |> List.sumBy _.Waits) (given |> List.sumBy _.During) (given |> List.sumBy _.After)
if fsi.CommandLineArgs |> Array.contains "rows" then
    for row in rows |> List.sortBy (fun row -> row.Kind, row.Run) do
        printfn "%s | %s %s p%d | %s > %s | %d pages | events %d/%d/%d people %d clues %d things %d in copy %d%s" row.Kind row.Run row.Story row.Page row.Whole row.Place row.Stay row.Waits row.During row.After row.People.Length row.Clues row.Things row.LeftIn (if row.Map then " | map" else "")
