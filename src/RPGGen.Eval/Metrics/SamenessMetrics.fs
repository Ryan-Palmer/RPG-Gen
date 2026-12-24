/// How alike the pages are across unlike worlds (#381, #387, #388; docs/evals.md "Sameness"): the words the writer brings to every world, dark endings, and page length against what happened.
module RPGGen.Eval.SamenessMetrics

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

/// Words that carry no image: grammar, number and direction. Frozen with the metric (23 Dec).
let private plainWords =
    "a an the and or but nor so yet if then than as at by for from in into of off on onto out over through to toward towards under up upon with within without against along among around away back before behind below beneath beside between beyond down near after above across about until till while when where which who whom whose what why how that this these those there here it its it's he him his she her hers they them their theirs we us our you your i me my himself herself itself themselves is was were be been being am are had has have having do did does done will would could should can cannot can't may might must not no none nothing never ever only just even still already again once more most much many less least very too also all any both each every either neither some something someone anything everything other others another own same such one two three first last next few now instead though although because since like seemed remained became began however whether rather almost nearly didn't wasn't couldn't wouldn't hadn't isn't don't"
        .Split
        ' '
    |> Set.ofArray

/// The words of a text that carry an image, a plural counted with its singular.
let imageWords (text: string) =
    Text.words text
    |> Array.filter (plainWords.Contains >> not)
    |> Array.map (fun word -> if word.EndsWith 's' && not (word.EndsWith "ss") then word[.. word.Length - 2] else word)

/// One of the words most at home in every world: the least of its shares of pages over the worlds.
type HouseWord = { Word: string; Share: float }

type Sameness =
    {
        Pages: int
        Worlds: int
        /// The ten words with the highest `Share`, chosen from these pages: a new favourite takes its place by itself.
        HouseWords: HouseWord list
        /// The mean of their `Share`s.
        HouseShare: float
        /// Uses of those ten words in 1,000 words of narration, so a shorter page is not credited for being short.
        HouseRate: float
        /// Pages whose last sentence is about dark, waiting or something nearing (the words of #358).
        DarkEndings: float
        /// Mean words outside quotation marks on pages with no event that moves the story on (`Pacing.substantive`), and on pages with two or more.
        QuietWords: float
        BusyWords: float
        /// Guard: the share of the beat's image words found on its page, today's house words left out.
        BeatKept: float
    }

let private houseCount = 10

/// Words that begin so ("shadows", "waiting"), but not "avoid", "bloom" or "unmistakable".
let private menace =
    Regex(
        @"\b(shadow|dark|silence|loom|wait|closer|approach|depths|gloom|void|unseen|lurk|hungry|fog|mist(?!ake|ook|er|ress|rust))",
        RegexOptions.IgnoreCase
    )

/// Words in quotation marks, straight or curly.
let private spoken = Regex("[\"\u201c][^\"\u201c\u201d]*[\"\u201d]")

let private lastSentence (text: string) = Regex.Split(text.Trim(), @"(?<=[.!?])\s+") |> Array.last

let private mean (values: float list) = if values.IsEmpty then 0.0 else List.average values

/// The house words of the six noise runs (docs/evals.md "Sameness"), frozen. `BeatKept` leaves them out, or a page that drops
/// them would count as one that drops the beat.
let private worn =
    set [ "heavy"; "stone"; "rhythmic"; "shadow"; "eye"; "air"; "wet"; "dark"; "sound"; "gloom" ]

/// `pages`: each scored page with its world's title.
let sameness (pages: (string * Page) list) : Sameness =
    let read = pages |> List.map (fun (world, page) -> world, page, imageWords page.Narration)

    let sharesByWorld =
        read
        |> List.groupBy (fun (world, _, _) -> world)
        |> List.map (fun (_, pages) ->
            pages
            |> List.collect (fun (_, _, words) -> words |> Array.distinct |> Array.toList)
            |> List.countBy id
            |> List.map (fun (word, count) -> word, float count / float pages.Length)
            |> Map.ofList)

    let house =
        match sharesByWorld with
        | [] -> []
        | first :: _ ->
            [ for word in first.Keys ->
                  { Word = word
                    Share =
                      sharesByWorld
                      |> List.map (fun shares -> shares.TryFind word |> Option.defaultValue 0.0)
                      |> List.min } ]
            |> List.filter (fun entry -> entry.Share > 0.0)
            |> List.sortByDescending (fun entry -> entry.Share, entry.Word)
            |> List.truncate houseCount

    let isHouse = house |> List.map _.Word |> Set.ofList
    let length (page: Page) = (Text.words page.Narration).Length

    // A line somebody says does not count for length (#379 adds them).
    let toldLength (page: Page) = (Text.words (spoken.Replace(page.Narration, " "))).Length

    let uses =
        read |> List.sumBy (fun (_, _, words) -> words |> Array.filter isHouse.Contains |> Array.length)

    let wordsWhere test =
        read
        |> List.choose (fun (_, page, _) ->
            let news = page.Events |> List.filter Pacing.substantive |> List.length
            if test news then Some(float (toldLength page)) else None)
        |> mean

    let kept =
        read
        |> List.choose (fun (_, page, words) ->
            let told = Set.ofArray words
            let beat = imageWords page.Beat |> Array.distinct |> Array.filter (worn.Contains >> not)

            if beat.Length = 0 then
                None
            else
                Some(float (beat |> Array.filter told.Contains |> Array.length) / float beat.Length))

    { Pages = pages.Length
      Worlds = sharesByWorld.Length
      HouseWords = house
      HouseShare = house |> List.map _.Share |> mean
      HouseRate = 1000.0 * float uses / float (max 1 (read |> List.sumBy (fun (_, page, _) -> length page)))
      DarkEndings =
        read
        |> List.map (fun (_, page, _) -> if menace.IsMatch(lastSentence page.Narration) then 1.0 else 0.0)
        |> mean
      QuietWords = wordsWhere (fun news -> news = 0)
      BusyWords = wordsWhere (fun news -> news >= 2)
      BeatKept = mean kept }

/// One line of the report.
let line (name: string) (found: Sameness) =
    let words =
        found.HouseWords
        |> List.map (fun entry -> $"{entry.Word} {100.0 * entry.Share:F0}")
        |> String.concat ", "

    $"{name}: {found.Pages} pages, {found.Worlds} worlds; HouseShare {100.0 * found.HouseShare:F1}%%, HouseRate {found.HouseRate:F1}, DarkEndings {100.0 * found.DarkEndings:F0}%%, words quiet {found.QuietWords:F0} busy {found.BusyWords:F0}, BeatKept {100.0 * found.BeatKept:F0}%%\n  {words}"

/// The turn pages of a saved run, each with its world's title. A story whose pages cannot be read is an error.
let turnPages (folder: string) : Result<(string * Page) list, string> =
    Jsonl.read<Scorecard.SavedPage>(Path.Combine(folder, "pages.jsonl"))
    |> Result.map (fun saved ->
        saved
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.collect (fun (_, lines) ->
            let pages = lines |> List.map _.Page |> List.sortBy _.Number
            let world = (Evolve.fold Evolve.empty pages.Head.Events).Bible.Title

            pages
            |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone)
            |> List.map (fun page -> world, page)))

/// `sameness <run>[,<run>...]`: one line for each run (no model).
let run (repoRoot: string) (runs: string) =
    let folders =
        runs.Split(',', StringSplitOptions.RemoveEmptyEntries ||| StringSplitOptions.TrimEntries)
        |> Array.toList
        |> List.map (RunsRoot.resolve repoRoot)

    SameEngine.warn SameEngine.runFiles folders

    folders
    |> List.map (fun folder ->
        let pages =
            if File.Exists(Path.Combine(folder, "pages.jsonl")) then
                turnPages folder
            else
                Error $"no pages.jsonl in {folder}"

        match pages with
        | Ok pages ->
            printfn "%s" (line (Path.GetFileName(Path.TrimEndingDirectorySeparator folder)) (sameness pages))
            0
        | Error error ->
            eprintfn "sameness: %s" error
            2)
    |> List.fold max 0
