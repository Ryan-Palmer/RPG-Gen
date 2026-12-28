/// #288: could code see that a given event drops in from nowhere? For every page of marks/ends-key.tsv: whether the
/// event's words name a person who is not at its place, against the two readers' "from nowhere" marks. No model. dotnet fsi spikes/act-end-288/dropped.fsx
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"
let private marks = Path.Combine(__SOURCE_DIRECTORY__, "marks")

let private rows (file: string) =
    File.ReadAllLines(Path.Combine(marks, file))
    |> Array.map (fun line -> line.Split '\t' |> Array.map _.Trim())
    |> Array.filter (fun cells -> fst (Int32.TryParse cells[0]))
    |> List.ofArray

let private dropped =
    let marked (file: string) =
        rows file
        |> List.filter (fun cells -> cells[4] = "Y")
        |> List.map (fun cells -> int cells[0])
        |> Set.ofList

    Set.intersect (marked "ends-reader-1.tsv") (marked "ends-reader-2.tsv")

let private load (label: string) =
    let folder = Directory.GetDirectories(runs, "*-" + label) |> Array.sort |> Array.last
    (StoryJudge.readStories folder |> Result.defaultValue []).Head.Pages |> List.ofSeq

let results =
    [ for cells in rows "ends-key.tsv" do
          let item, label, number = int cells[0], cells[3], int cells[4]
          let pages = load label
          let before = Evolve.ofPages (List.truncate number pages)
          let arc = before.Arc.Value

          let key =
              Evolve.pageEvents pages[number]
              |> List.pick (function
                  | BeatGiven(key, _) -> Some key
                  | _ -> None)

          let beat = (StoryArc.tryBeat key arc).Value
          let place = StoryArc.placeOf arc beat

          let persons =
              beat.Needs
              |> List.choose (fun need -> StoryArc.tryCast need arc)
              |> List.filter (fun entry -> entry.Kind = CastPerson)

          // The check: every person the event's own words name by their full name is at its place, or with the party.
          let flags =
              before.Characters
              |> Map.toList
              |> List.map snd
              |> List.filter (fun character ->
                  beat.What.Contains(character.Name, StringComparison.OrdinalIgnoreCase)
                  && not (List.contains character.Id before.Party)
                  && (character.Life = Dead || Some character.Location <> place))
              |> List.map (fun character ->
                  $"{character.Name} at {World.placeName before character.Location}, {character.Life}")

          yield item, cells[1], label, number, persons.Length, flags, dropped.Contains item ]

for item, arm, label, number, persons, flags, isDropped in results do
    if isDropped || not flags.IsEmpty then
        let shown = String.concat "; " flags
        printfn $"item {item} ({arm}, {label} p{number}): from nowhere {isDropped}; persons {persons}; flags [{shown}]"

let flagged = results |> List.filter (fun (_, _, _, _, _, flags, _) -> not flags.IsEmpty)
let withPerson = results |> List.filter (fun (_, _, _, _, persons, _, _) -> persons > 0)
let caught = flagged |> List.filter (fun (_, _, _, _, _, _, isDropped) -> isDropped)

printfn
    $"pages {results.Length}; with a needed person {withPerson.Length}; from nowhere {dropped.Count}; flagged {flagged.Length}; flagged and from nowhere {caught.Length}"
