// #528: pages off a fight on which a hero stands at a quarter of their hit points or less, and a draw of them for readers. No model.
//   dotnet fsi spikes/wounds-528/count.fsx <out folder> [half]
// With `half`: below half but above a quarter, runs up to 27 December, and a smaller draw (27 December).
// Page text goes to the out folder only, never into the repository.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let out = Directory.CreateDirectory(fsi.CommandLineArgs[1]).FullName

let key (root: JsonElement) =
    [ "Scenario"; "Key"; "Seed"; "Repeat" ]
    |> List.map (fun name ->
        match root.TryGetProperty name with
        | true, value -> string value
        | _ -> "")
    |> String.concat "/"

let saved (line: string) =
    try
        let root = (JsonDocument.Parse line).RootElement
        Json.deserialize<Page>((root.GetProperty "Page").GetRawText()) |> Result.toOption |> Option.map (fun page -> key root, page)
    with _ ->
        None

/// The story's pages in order, up to the first that this build cannot read.
let whole pages =
    pages |> List.sortBy (fun (page: Page) -> page.Number) |> List.indexed |> List.takeWhile (fun (index, page) -> page.Number = index) |> List.map snd

let half = Array.contains "half" fsi.CommandLineArgs
let isQuarter (hero: Character) = hero.Life = Alive && hero.Hp.Current * 4 <= hero.Hp.Max
let isBad (hero: Character) = if half then hero.Life = Alive && hero.Hp.Current * 2 < hero.Hp.Max && not (isQuarter hero) else isQuarter hero
/// Unhurt all story so far: the pages that show how often a page speaks so of anybody.
let isWhole (hero: Character) = hero.Life = Alive && hero.Hp.Current >= hero.Hp.Max

/// A net of words for a wound, to order the pages by; readers judge.
let wound =
    Regex(@"\b(wound|hurt|injur|bleed|blood|pain|limp|weak|pale|ache|aching|bruis|battered|gash|stagger|faint|trembl|exhaust|unstead|wince|grimac|ragged|frail)", RegexOptions.IgnoreCase)

type Case =
    { Run: string
      Story: string
      Number: int
      Hero: string
      Hp: string
      Since: int // off-fight pages since the hero came to this state, 1 for the first
      Input: string
      Beat: string
      Narration: string
      Words: bool }

let cases (isBad: Character -> bool) run =
    File.ReadLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
    |> Seq.filter _.Contains("\"Page\":{")
    |> Seq.choose saved
    |> Seq.toList
    |> List.groupBy fst
    |> List.collect (fun (story, rows) ->
        let pages = rows |> List.map snd |> whole
        let worlds = pages |> List.scan (fun world page -> Evolve.pageEvents page |> Evolve.fold world) Evolve.empty |> List.tail

        let step (since: Map<CharacterId, int>) (page: Page, world: World) =
            let bad = world.Party |> List.filter (fun who -> isBad world.Characters[who])
            // A round page neither counts nor breaks the stretch.
            let off = page.Round.IsNone && page.Number > 0
            let next = bad |> List.map (fun who -> who, (since.TryFind who |> Option.defaultValue 0) + (if off then 1 else 0)) |> Map.ofList

            let found =
                if not off then
                    []
                else
                    bad
                    |> List.map (fun who ->
                        let hero = world.Characters[who]

                        { Run = run
                          Story = story
                          Number = page.Number
                          Hero = hero.Name
                          Hp = $"{hero.Hp.Current}/{hero.Hp.Max}"
                          Since = next[who]
                          Input = page.Input
                          Beat = page.Beat
                          Narration = page.Narration
                          Words = wound.IsMatch page.Narration })

            (off, (page.Input, page.Beat).GetHashCode(), found), next

        List.zip pages worlds |> List.mapFold step Map.empty |> fst)

let runs =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.map Path.GetFileName
    |> Array.filter (fun run -> run.CompareTo "20261222" > 0 && run.CompareTo(if half then "20261228" else "20261226") < 0 && File.Exists $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl")
    |> Array.toList

let all = runs |> List.collect (cases isBad)
let off = all |> List.filter (fun (isOff, _, _) -> isOff)
let pagesOff = off |> List.distinctBy (fun (_, words, _) -> words)
let found (_, _, cases: Case list) = cases
printfn "different pages off a fight: %d" pagesOff.Length
let bad = off |> List.collect found |> List.distinctBy (fun case -> case.Hero, case.Input, case.Beat)
printfn "%d off-fight pages read (replays of the same page included), %d with a badly hurt hero; different: %d hero-pages in %d stories" off.Length (off |> List.filter (found >> List.isEmpty >> not) |> List.length) bad.Length (bad |> List.distinctBy (fun case -> case.Run, case.Story) |> List.length)

for since, some in bad |> List.groupBy (fun case -> min case.Since 12) |> List.sortBy fst do
    let named = some |> List.filter _.Words |> List.length
    printfn "page %2d of the stretch: %4d pages, %4d with a word of the net" since some.Length named

// A line on the first two pages after the blow and then on every fifth (6, 11, 16), as section 3 has it.
let isDue (case: Case) = case.Since = 2 || case.Since = 3 || (case.Since > 3 && (case.Since - 2) % 5 = 0)
printfn "a line would be due on %d of these pages" (bad |> List.filter isDue |> List.length)

printfn "\nLongest stretch, by story:"
let stretches = bad |> List.groupBy (fun case -> case.Run, case.Story, case.Hero) |> List.map (fun (who, some) -> who, some |> List.map _.Since |> List.max)
for length, some in stretches |> List.countBy (snd >> min 12) |> List.sortBy fst do
    printfn "%2d: %d" length some

for (run, story, hero), length in stretches |> List.filter (snd >> (<=) 5) do
    printfn "%s %s %s %d" run story hero length


/// For the readers: the badly hurt up to the twelfth page of a stretch, and among them unhurt heroes of the same stories, unmarked.
let random = Random 528
let drawn =
    let early = bad |> List.filter (fun case -> case.Since <= 12)

    if not half then
        early
    else
        // At most 3 pages of one stretch, 110 in all.
        let shuffled = early |> List.sortBy (fun case -> case.Run, case.Story, case.Number, case.Hero) |> List.toArray
        random.Shuffle shuffled

        shuffled
        |> Array.toList
        |> List.groupBy (fun case -> case.Run, case.Story, case.Hero)
        |> List.collect (snd >> List.truncate 3)
        |> List.truncate 110

let stories = drawn |> List.map (fun case -> case.Run) |> Set.ofList

let controls =
    let unhurt =
        stories
        |> Set.toList
        |> List.collect (cases isWhole)
        |> List.collect found
        |> List.distinctBy (fun case -> case.Input, case.Beat)
        |> List.sortBy (fun case -> case.Run, case.Story, case.Number)
        |> List.toArray

    random.Shuffle unhurt
    unhurt |> Array.toList |> List.truncate(if half then 40 else 60)

let packet =
    let mixed = drawn @ controls |> List.toArray
    random.Shuffle mixed
    mixed |> Array.toList |> List.mapi (fun index case -> $"W{index + 1:D3}", case)

File.WriteAllText($"{out}/truth.json", packet |> List.map (fun (id, case) -> {| Id = id; Bad = List.contains case drawn; Case = case |}) |> Json.serialize)

let text (id, case: Case) =
    $"\n## {id}\nHERO: {case.Hero}\nPLAYER: {case.Input.Trim()}\nPAGE: {case.Narration.Trim()}\n"

for part, some in packet |> List.splitInto 2 |> List.indexed do
    File.WriteAllText($"{out}/packet-{part + 1}.md", some |> List.map text |> String.concat "")

printfn "drawn %d badly hurt, %d unhurt" drawn.Length controls.Length

