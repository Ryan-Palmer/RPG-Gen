// The blind sheets for part 2 (#507, moment-reader.md): each moment's two pages before and its four pages, both builds
// mixed by a hash, five files. `count` reads the two readers' answers and prints the counts of earned-told-measure.md.
//   dotnet fsi spikes/earned-507/moment-sheets.fsx write|count <moments.jsonl> <folder>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Moment = { Id: string; Story: string; Truth: string; Company: int; Pages: Page list }
type Played = { Id: string; Arm: string; Truth: string; Company: int; Failed: string; Pages: Page list }

let action, folder = fsi.CommandLineArgs[1], fsi.CommandLineArgs[3]
let read<'row> path = File.ReadAllLines path |> Array.toList |> List.map (Json.deserialize<'row> >> Result.defaultWith failwith)
let moments = read<Moment> fsi.CommandLineArgs[2] |> List.map (fun moment -> moment.Id, moment) |> Map.ofList
let hash (text: string) = text |> Seq.fold (fun (sum: uint32) letter -> (sum ^^^ uint32 letter) * 16777619u) 2166136261u
let parts = 5

let cases =
    [ "head"; "new" ]
    |> List.collect (fun arm -> read<Played> (Path.Combine(folder, $"e-{arm}.jsonl")))
    |> List.sortBy (fun played -> hash $"{played.Arm}/{played.Id}/507")
    |> List.mapi (fun index played -> index + 1, played)

if action = "write" then
    for part, rows in cases |> List.groupBy (fun (number, _) -> (number - 1) % parts + 1) do
        let texts =
            [ for number, played in rows do
                  let before = moments[played.Id].Pages |> List.rev |> List.truncate 2 |> List.rev

                  yield $"# c{number}\nTRUTH: {played.Truth}\n"

                  for page in before do
                      yield $"BEFORE: {page.Narration.Trim()}\n"

                  for index, page in List.indexed played.Pages do
                      yield $"PLAYER {index + 1}: {page.Input}\n\nPAGE {index + 1}: {page.Narration.Trim()}\n" ]

        File.WriteAllText(Path.Combine(folder, $"e-pages-{part}.md"), String.Join("\n", texts))

    printfn $"{cases.Length} cases, {cases |> List.filter (fun (_, played) -> played.Failed <> String.Empty) |> List.length} cut short"
else
    let answers reader =
        [ for part in 1..parts do
              for line in File.ReadAllLines(Path.Combine(folder, $"e-answers-{part}-{reader}.txt")) do
                  if line.StartsWith "c" then
                      let words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                      let value (key: string) = words |> Array.pick (fun word -> if word.StartsWith(key + "=") then Some(word.Substring(key.Length + 1)) else None)
                      let pages key = value key |> fun text -> if text = "-" then [] else text.Split ',' |> Array.toList |> List.map int
                      int (words[0].Substring 1), (value "before" = "yes", List.tryHead (pages "told"), pages "asks", pages "looks") ]
        |> Map.ofList

    let a, b = answers "a", answers "b"
    let before number = (let known, _, _, _ = a[number] in known) || (let known, _, _, _ = b[number] in known)
    let told number =
        match a[number], b[number] with
        | (_, Some first, _, _), (_, Some second, _, _) -> Some(max first second)
        | _ -> None
    let either number = match a[number], b[number] with (_, first, _, _), (_, second, _, _) -> first.IsSome || second.IsSome
    let upTo number pages = pages |> List.exists (fun page -> page <= (told number |> Option.defaultValue 4))
    let asked number = (let _, _, pages, _ = a[number] in upTo number pages) || (let _, _, pages, _ = b[number] in upTo number pages)
    let looked number = (let _, _, _, pages = a[number] in upTo number pages) || (let _, _, _, pages = b[number] in upTo number pages)
    let out = cases |> List.filter (fun (number, _) -> before number) |> List.map (fun (_, played) -> played.Id) |> Set.ofList
    let holds (played: Played) =
        played.Pages
        |> List.collect _.Events
        |> List.exists (function
            | LoreAdded text -> text = played.Truth
            | FactSet(_, value) -> value = played.Truth
            | _ -> false)

    printfn $"left out of both builds (known before): {out.Count}: {String.Join(' ', out)}"
    printfn $"readers agree on told: {cases |> List.filter (fun (number, _) -> (told number).IsSome = either number) |> List.length} of {cases.Length}"

    for arm in [ "head"; "new" ] do
        let rows = cases |> List.filter (fun (_, played) -> played.Arm = arm && not (out.Contains played.Id))
        let count (chosen: (int * Played) list) = $"{chosen |> List.filter (fun (number, _) -> (told number).IsSome) |> List.length} of {chosen.Length}"
        let where test = rows |> List.filter test |> count

        printfn $"\n{arm}: told {count rows}; either reader {rows |> List.filter (fst >> either) |> List.length}"
        printfn $"  player asked {where (fst >> asked)}; not asked {where (fst >> asked >> not)}"
        printfn $"  not asked: looked {where (fun (number, _) -> not (asked number) && looked number)}; no look {where (fun (number, _) -> not (asked number) && not (looked number))}"
        printfn $"  company {where (fun (_, played) -> played.Company > 0)}; nobody {where (fun (_, played) -> played.Company = 0)}"
        printfn $"  in the lore or a fact, no page told it: {rows |> List.filter (fun (number, played) -> holds played && not (either number)) |> List.length}"
        for number, played in rows do
            match told number with
            | Some page -> printfn $"    c{number} {played.Id} page {page} asked={asked number} looked={looked number} | {played.Truth}"
            | None -> ()
