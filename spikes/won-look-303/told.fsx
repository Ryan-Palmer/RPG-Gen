// #303 offline: clues on offer and not recorded as found, whose words are in the page's facts or lore (or in the page
// as the player reads it) but not in the beat, which is all the clue check reads. Word overlap is only a counter here.
// Usage: dotnet fsi spikes/won-look-303/told.fsx [--dump <file>] <run>...
#load "../refs.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval
let dumpTo, runs =
    match fsi.CommandLineArgs |> List.ofArray |> List.tail with
    | "--dump" :: file :: rest -> Some file, rest
    | rest -> None, rest
let small = set [ "with"; "that"; "from"; "this"; "into"; "near"; "like"; "their"; "there"; "through"; "than"; "where"; "when"; "which"; "against" ]
let words (text: string) =
    Regex.Matches(text.ToLowerInvariant(), "[a-z]{4,}") |> Seq.map _.Value |> Seq.filter (small.Contains >> not) |> Seq.map (fun word -> word.Substring(0, min 5 word.Length)) |> set
let share (clue: string) (text: string) =
    let asked = words clue
    float (Set.intersect asked (words text)).Count / float (max 1 asked.Count)
let rows =
    [ for run in runs do
          match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
          | Error problem -> failwithf "%A" problem
          | Ok stories ->
              for story, seed, pages in stories do
                  let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                  for before, after, page in List.zip3 (List.truncate pages.Length worlds) (List.tail worlds) pages do
                      if page.Number > 0 && page.Round.IsNone && before.Combat.IsNone then
                          for _, clue in Notebook.cluesOnOffer before page.Number do
                              let found = after.Notebook.Secrets |> List.exists (_.Clues >> List.exists (fun kept -> kept.Text = clue.Text && kept.FoundOn = Some page.Number))
                              let noted = page.Events |> List.choose (function LoreAdded text | FactSet(_, text) -> Some(share clue.Text text) | _ -> None) |> List.fold max 0.0
                              {| Id = $"{run}|{story}|{seed}|{page.Number}"; Clue = clue.Text; Page = page; Found = found; Noted = noted
                                 Beat = share clue.Text page.Beat; Told = share clue.Text page.Narration |} ]
let count label picked = printfn "%-62s %4d" label (rows |> List.filter picked |> List.length)
printfn "clues on offer, by page: %d; pages: %d" rows.Length (rows |> List.distinctBy _.Id |> List.length)
count "recorded as found" _.Found
count "found, and noted in facts or lore (0.6 of its words)" (fun row -> row.Found && row.Noted >= 0.6)
count "not found, noted in facts or lore" (fun row -> not row.Found && row.Noted >= 0.6)
count "not found, noted, and not in the beat (under 0.6)" (fun row -> not row.Found && row.Noted >= 0.6 && row.Beat < 0.6)
count "not found, not in the beat, half its words in the page told" (fun row -> not row.Found && row.Beat < 0.5 && row.Told >= 0.5)
let toRead = rows |> List.filter (fun row -> not row.Found && (row.Noted >= 0.6 || row.Told >= 0.5))
printfn "to read: %d clues on %d pages" toRead.Length (toRead |> List.distinctBy _.Id |> List.length)
dumpTo |> Option.iter (fun file ->
    File.WriteAllLines(file, toRead |> List.mapi (fun index row -> $"""## C{index + 1:D3} {row.Id}
CLUE: {row.Clue}
BEAT: {row.Page.Beat.ReplaceLineEndings " "}
PAGE: {row.Page.Narration.ReplaceLineEndings " "}
""")))

// A shuffled reading set (fixed seed): every page of `toRead`, 30 recorded finds and 30 other misses. The key is apart.
dumpTo |> Option.iter (fun file ->
    let noted share = if share >= 0.6 then "noted" else "unnoted"
    let some seed count list = list |> List.randomSampleWith (System.Random seed) count
    let mixed =
        [ yield! toRead |> List.map (fun row -> "screened", row)
          yield! rows |> List.filter _.Found |> some 303 30 |> List.map (fun row -> "found", row)
          yield! rows |> List.filter (fun row -> not row.Found && row.Noted < 0.6 && row.Told < 0.5) |> some 304 30 |> List.map (fun row -> "other", row) ]
        |> List.randomShuffleWith (System.Random 305)
    File.WriteAllLines(file, mixed |> List.mapi (fun index (_, row) -> $"""## C{index + 1:D3}
CLUE: {row.Clue}
BEAT: {row.Page.Beat.ReplaceLineEndings " "}
PAGE: {row.Page.Narration.ReplaceLineEndings " "}
"""))
    File.WriteAllLines("spikes/won-look-303/told-key.txt", mixed |> List.mapi (fun index (group, row) -> $"C{index + 1:D3} {group} {noted row.Noted} {row.Id}")))
