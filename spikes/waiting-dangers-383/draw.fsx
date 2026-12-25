// #383, second try: the pages for the marks on whole pages. Build first.
//   dotnet fsi draw.fsx pool <runs folder> <pool.tsv> <step 1's 150 cases>   (no model)
//   dotnet fsi draw.fsx ask <runs folder> <pool.tsv> <asked.tsv>             (Gemma, through gpu.sh: the frozen question once)
//   dotnet fsi draw.fsx sheet <runs folder> <asked.tsv> <sheet.txt>          (no model: every sure YES and as many others, mixed)
// Files hold references (run, story, page), never text, but for the sheet, which stays in .run.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs
let special = [ "foe-"; "fight-"; "hunt"; "exploit"; "soak32"; "combat"; "rehearsal"; "383" ]

let stories () =
    Saved.stories args[2]
    |> Seq.filter (fun (run, _) -> run >= "20261221" && run < "20261226" && not (run.Contains "smoke"))
    |> Seq.map Saved.turns
    |> Seq.filter (List.isEmpty >> not)

let keyOf (turn: Saved.Turn) = $"{turn.Run}\t{turn.Story}\t{turn.Page.Number}"

let lookup (keys: string list) =
    let runs = keys |> List.map (fun key -> key.Split('\t')[0]) |> set
    let wanted = set keys

    Saved.stories args[2]
    |> Seq.filter (fun (run, _) -> runs.Contains run)
    |> Seq.collect Saved.turns
    |> Seq.filter (keyOf >> wanted.Contains)
    |> Seq.map (fun turn -> keyOf turn, turn)
    |> Map.ofSeq

let asked (turn: Saved.Turn) =
    if turn.Page.Round.IsSome || turn.Before.Combat.IsSome then
        []
    else
        WaitingDangers.asked turn.Earlier turn.Before turn.Page.Actions turn.Page.Rolls

match args[1] with
| "pool" ->
    let old name = File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "../heard-threats-383", name))
    let spent = [ old "tune.jsonl"; old "blind.jsonl"; old "key.tsv"; File.ReadAllText args[4] ] |> String.concat "\n"
    let isSpent (turn: Saved.Turn) = spent.Contains $"{turn.Run}/{turn.Story}/" || spent.Contains $"{turn.Run}\t{turn.Story}\t"
    let all = stories () |> Seq.filter (fun turns -> not (turns.Head.Run.StartsWith "20261222-080325-288-head1")) |> Seq.toList
    let seen = all |> List.filter (List.head >> isSpent) |> List.collect (List.map _.Page.Narration) |> set

    let pool =
        all
        |> List.filter (fun turns ->
            not (isSpent turns.Head)
            && not (special |> List.exists (fun (word: string) -> turns.Head.Story.StartsWith word || turns.Head.Run.Contains word)))
        |> List.collect (fun turns ->
            turns
            |> List.filter (fun turn ->
                not (asked turn).IsEmpty
                && turn.Earlier |> List.rev |> List.truncate 2 |> List.forall (fun page -> not (seen.Contains page.Narration)))
            |> List.randomShuffleWith (Random 1)
            |> List.truncate 3)
        |> List.randomShuffleWith (Random 3833)
        |> List.distinctBy (fun turn -> turn.Page.Input, (List.last turn.Earlier).Narration)

    File.WriteAllLines(args[3], pool |> List.map keyOf)
    printfn $"{pool.Length} pages of {(pool |> List.distinctBy (fun turn -> turn.Run, turn.Story)).Length} stories"
| "ask" ->
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
    let keys = File.ReadAllLines args[3] |> Array.truncate 550 |> Array.toList
    let turns = lookup keys
    let clock = Diagnostics.Stopwatch.StartNew()

    let answers =
        [ for key in keys do
              let turn = turns[key]

              let sure, _ =
                  (WaitingStep.settles engine turn.Earlier turn.Before turn.Page.Input turn.Page.Actions turn.Page.Rolls CancellationToken.None).Result

              let word = if sure then "YES" else "NO"
              $"{key}\t{word}" ]

    File.WriteAllLines(args[4], answers)
    printfn $"{answers.Length} pages in {clock.Elapsed.TotalSeconds:F0} s; a sure YES on {answers |> List.filter _.EndsWith(string 'S') |> List.length}"
| _ ->
    let yes, no = File.ReadAllLines args[3] |> Array.toList |> List.partition _.EndsWith("YES")
    let one = List.distinctBy (fun (line: string) -> let cell = line.Split '\t' in cell[0], cell[1])
    let yes = one yes |> List.truncate 60
    let chosen = yes @ (one no |> List.truncate 50) |> List.randomShuffleWith (Random 3834)
    let turns = lookup (chosen |> List.map (fun line -> line.Substring(0, line.LastIndexOf '\t')))

    let texts =
        chosen
        |> List.mapi (fun index line ->
            let turn = turns[line.Substring(0, line.LastIndexOf '\t')]
            let last, earlier = turn.Earlier[turn.Earlier.Length - 1], turn.Earlier[turn.Earlier.Length - 2]
            let acts = asked turn |> List.map _.Intent |> String.concat " / "
            let people = World.present turn.Before |> List.filter (fun person -> not (List.contains person.Id turn.Before.Party)) |> List.map _.Name |> String.concat ", "
            $"### %03d{index + 1}\nEarlier: {earlier.Narration}\nLast: {last.Narration}\nHere: {people}\nInput: {turn.Page.Input}\nActs: {acts}\n")

    File.WriteAllLines(args[4], texts)
    File.WriteAllLines(args[4] + ".key", chosen |> List.mapi (fun index line -> $"%03d{index + 1}\t{line}"))
    printfn $"{yes.Length} YES and {chosen.Length - yes.Length} others"
