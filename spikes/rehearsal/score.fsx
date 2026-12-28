// The rehearsal's score sheet and its plan (docs/design/rehearsal-test.md). No model.
//   dotnet fsi spikes/rehearsal/score.fsx <folder that sheets.fsx wrote>
//   dotnet fsi spikes/rehearsal/score.fsx plan          how many stories a real fall needs
// A reader's answers are readers/<letter><batch>/answers.txt, or out/<letter><batch>.jsonl as on 25 December: the first letter is the reader.
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Engine

type Quote = { Page: int; Quote: string }
type Fault = { Code: string; Spoil: int; Count: int; Note: string; Pages: Quote list }
type Standoff = { What: string; From: int; To: int }

type Answer =
    { Story: string
      ReadOn: int
      Worst: string
      Best: string
      StuckFrom: int option
      StuckBy: string list
      StuckWhy: string
      Standoffs: Standoff list
      Faults: Fault list }

type Source = { Code: string; Group: string; Run: string; Scenario: string; Seed: int; Pages: int }

/// One of the three faults that decide. The noise is the larger of two readings: the spread between two stories of one world and build,
/// on 25 December (6 degrees of freedom: 0.48, 0.38, 5.31) and in reading 2 (18: 0.60, 0.96, 6.73).
/// Fault 1 has 0.75 and not the 0.48 of that spread: its two readers differ so much (1.06) that their mean alone carries 1.06 / sqrt 2.
type Main = { Name: string; Unit: string; Noise: float; Of: Answer -> float }

let spoil code (answer: Answer) =
    answer.Faults |> List.tryFind (fun fault -> fault.Code = code) |> Option.map (_.Spoil >> float) |> Option.defaultValue 0.0

let standoffPages (answer: Answer) =
    answer.Standoffs |> List.collect (fun standoff -> [ standoff.From .. standoff.To ]) |> List.distinct |> List.length |> float

let mains =
    [ { Name = "1 a try gives nothing"; Unit = "mark 0-4"; Noise = 0.75; Of = spoil "dead-end" }
      { Name = "2 the story stops"; Unit = "mark 0-4"; Noise = 0.96; Of = spoil "goes-nowhere" }
      { Name = "3 a danger that never comes"; Unit = "pages of 24"; Noise = 6.73; Of = standoffPages } ]

/// Three faults are tested, one-sided, with 5% for a false alarm in any of them.
let falseAlarm = 0.05 / 3.0

/// The t value with this share of the t distribution above it: the density added up in small steps.
let critical (above: float) (freedom: int) =
    let height value = Math.Pow(1.0 + value * value / float freedom, -(float freedom + 1.0) / 2.0)
    let step = 0.002
    let heights = [| for index in 0..100000 -> height ((float index + 0.5) * step) |]
    let half = Array.sum heights
    let tails = heights |> Array.scan (fun left next -> left - next) half
    float (tails |> Array.findIndex (fun left -> left / half / 2.0 <= above)) * step

let mean (values: float list) = List.average values

let plan () =
    let random = Random 435

    let normal () =
        Math.Sqrt(-2.0 * Math.Log(1.0 - random.NextDouble())) * Math.Cos(2.0 * Math.PI * random.NextDouble())

    /// How often the test finds a true fall, with `old` and `fresh` stories in three worlds.
    let power (noise: float) (old: int) (fresh: int) (fall: float) =
        let freedom = old + fresh - 6
        let limit = critical falseAlarm freedom
        let width = noise * Math.Sqrt(1.0 / float old + 1.0 / float fresh)

        let found =
            Seq.init 20000 (fun _ ->
                let spread = Math.Sqrt(Seq.init freedom (fun _ -> normal () ** 2.0) |> Seq.sum |> fun sum -> sum / float freedom)
                (fall / width + normal ()) / spread > limit)
            |> Seq.filter id
            |> Seq.length

        float found / 20000.0

    // What a run of six, nine or twelve new stories can tell beside the twelve old ones that are played.
    printfn "\n## beside the twelve old stories, three readers: how often a true fall is found, and from where the sheet says FELL"

    for main in { mains[0] with Name = "1 with three readers"; Noise = 0.61 } :: mains.Tail do
        for fresh in [ 6; 9; 12 ] do
            let from = critical falseAlarm (6 + fresh) * main.Noise * Math.Sqrt(1.0 / 12.0 + 1.0 / float fresh)
            let falls = if main.Unit = "mark 0-4" then [ 0.75; 1.0; 1.5; 2.0 ] else [ 5.0; 7.0; 9.0; 11.0 ]
            let found = falls |> List.map (fun fall -> $"{fall}: {100.0 * power main.Noise 12 fresh fall:F0}%%") |> String.concat ", "
            printfn $"{main.Name}, {fresh} new: FELL from {from:F2}; {found}"

    let sizes = [ 6; 9; 12; 18; 24; 30; 36; 48; 60 ]
    // A noise from six degrees of freedom may be too small: the upper 80% limit is 1.4 times as large.
    for label, factor in [ "noise as measured", 1.0; "noise 1.4 times as large", 1.4 ] do
        printfn $"\n## {label}: stories for each build that find the fall 8 times in 10 (both builds the same number | the old build stays at 6)"

        // Three readers a story: fault 1's noise is nearly all the readers', so it falls to 1.06 / sqrt 3. Not tried.
        for main in mains @ [ { mains[0] with Name = "1 with three readers"; Noise = 0.61 } ] do
            for fall in (if main.Unit = "mark 0-4" then [ 0.5; 0.75; 1.0; 1.5 ] else [ 3.0; 5.0; 7.0; 9.0 ]) do
                let needed (old: int -> int) =
                    sizes |> List.tryFind (fun size -> power (main.Noise * factor) (old size) size fall >= 0.8) |> Option.map string |> Option.defaultValue "over 60"

                printfn $"{main.Name}, a fall of {fall} ({main.Unit}): {needed id} | {needed (fun _ -> 6)}; with 6 and 6 found {100.0 * power (main.Noise * factor) 6 6 fall:F0}%%"

let read (folder: string) =
    let key = Json.deserialize<Source list> (File.ReadAllText(Path.Combine(folder, "key.json"))) |> Result.defaultWith failwith
    let plain (text: string) = Regex.Replace(text.ToLowerInvariant().Replace('’', '\'').Replace('‘', '\''), "[^a-z0-9]+", " ").Trim()

    let pages =
        [ for source in key do
              let parts = Regex.Split(File.ReadAllText(Path.Combine(folder, "stories", source.Code + ".md")), @"(?m)^## Page (\d+)\s*$")
              for index in 1..2 .. parts.Length - 2 do
                  (source.Code, int parts[index]), plain parts[index + 1] ]
        |> Map.ofList

    let holds story (quote: Quote) =
        let parts = Regex.Split(quote.Quote, @"\.\.\.|…") |> Array.map plain |> Array.filter ((<>) "")
        parts.Length > 0 && (pages |> Map.tryFind (story, quote.Page) |> Option.exists (fun page -> parts |> Array.forall page.Contains))

    let answers =
        let old = Path.Combine(folder, "out")

        let files =
            if Directory.Exists old then
                [ for file in Directory.GetFiles(old, "*.jsonl") -> Path.GetFileName file, file ]
            else
                [ for own in Directory.GetDirectories(Path.Combine(folder, "readers")) -> Path.GetFileName own, Path.Combine(own, "answers.txt") ]

        [ for name, file in List.sort files do
              for line in File.ReadAllLines file |> Array.filter (String.IsNullOrWhiteSpace >> not) do
                  name[0], Json.deserialize<Answer> line |> Result.defaultWith failwith ]

    let quotes = [ for _, answer in answers do for fault in answer.Faults do for quote in fault.Pages -> holds answer.Story quote ]
    let readers = answers |> List.map fst |> List.distinct

    for source in key do
        for reader in readers do
            if answers |> List.filter (fun (who, answer) -> who = reader && answer.Story = source.Code) |> List.length <> 1 then
                failwith $"reader {reader} has not read {source.Code} just once"

    // A fault with no quote that is on its page does not count.
    let kept =
        answers
        |> List.map (fun (reader, answer) ->
            reader, { answer with Faults = answer.Faults |> List.map (fun fault -> { fault with Pages = fault.Pages |> List.filter (holds answer.Story) }) |> List.filter (_.Pages.IsEmpty >> not) })

    // Pages of a danger that never comes are told as pages of 24: a story of 36 pages has them scaled down.
    let turns = key |> List.map (fun source -> source.Code, source.Pages - 1) |> Map.ofList
    let scale (answer: Answer) = 24.0 / float turns[answer.Story]

    printfn $"quotes found {quotes |> List.filter id |> List.length}, not {quotes |> List.filter not |> List.length}; readers {readers.Length}"
    key, kept, scale

let score (folder: string) =
    let key, answers, scale = read folder
    let mains = mains |> List.map (fun main -> if main.Name.StartsWith "3" then { main with Of = fun answer -> main.Of answer * scale answer } else main)
    // A world told in 24 pages and in 36 are two rows: each is compared with its own.
    let world (source: Source) = source.Scenario.Replace("-curious", "").Replace("-long", "")
    let worlds = key |> List.map world |> List.distinct
    let ofStory (source: Source) = answers |> List.filter (fun (_, answer) -> answer.Story = source.Code) |> List.map snd
    let cell group place value = key |> List.filter (fun source -> source.Group = group && world source = place) |> List.map (ofStory >> List.map value >> mean)

    /// The means of both builds, the fall from Old to New with each world counted the same, its standard error and the degrees of freedom.
    let compare (least: float) (value: Answer -> float) =
        let cells = [ for place in worlds -> cell "New" place value, cell "Old" place value ]
        if cells |> List.exists (fun (fresh, old) -> fresh.Length < 2 || old.Length < 2) then
            failwith "every world needs two stories or more of each build"
        let inside = [ for fresh, old in cells do fresh; old ]
        let freedom = inside |> List.sumBy (fun stories -> stories.Length - 1)
        let spread = inside |> List.sumBy (fun stories -> stories |> List.sumBy (fun mark -> (mark - mean stories) ** 2.0)) |> fun sum -> Math.Sqrt(sum / float freedom)
        let average side = cells |> List.map (side >> mean) |> mean
        let share = cells |> List.sumBy (fun (fresh, old) -> 1.0 / float fresh.Length + 1.0 / float old.Length) |> Math.Sqrt
        average fst, average snd, average snd - average fst, max least spread * share / float worlds.Length, freedom

    // Fault 1's noise is the readers' own: more readers, less of it.
    let readers = answers |> List.map fst |> List.distinct |> List.length
    let mains = mains |> List.map (fun main -> if main.Name.StartsWith "1" then { main with Noise = 1.06 / Math.Sqrt(float readers) } else main)

    printfn "\n## The three that decide\n\n| Fault | New | Old | Fall | A fall is more than luck from | Verdict |\n|---|---|---|---|---|---|"

    for main in mains do
        let fresh, old, fall, error, freedom = compare main.Noise main.Of
        let limit = critical falseAlarm freedom * error
        let verdict = if fall >= limit then "FELL" elif -fall >= limit then "ROSE" else "not shown"
        printfn $"| {main.Name} ({main.Unit}) | {fresh:F2} | {old:F2} | {fall:F2} | {limit:F2} | {verdict} |"

    printfn "\n## By world (new, then old)\n"

    for main in mains do
        let shown marks = marks |> List.map (sprintf "%.1f") |> String.concat " "
        let places = worlds |> List.map (fun place -> $"""{place} {shown (cell "New" place main.Of)} / {shown (cell "Old" place main.Of)}""") |> String.concat "; "
        printfn $"{main.Name}: {places}"

    printfn "\n## All codes: to look at, not to decide\n\n| Code | New | Old | New - old (90%%) |\n|---|---|---|---|"

    let codes = answers |> List.collect (fun (_, answer) -> answer.Faults |> List.map _.Code) |> List.distinct
    let line name value =
        let fresh, old, fall, error, freedom = compare 0.0 value
        let reach = critical 0.05 freedom * error
        fresh, $"| {name} | {fresh:F2} | {old:F2} | {-fall:F2} ({-fall - reach:F2} to {-fall + reach:F2}) |"

    codes |> List.map (fun code -> line code (spoil code)) |> List.sortByDescending fst |> List.iter (snd >> printfn "%s")
    line "would read on, 1-5" (_.ReadOn >> float) |> snd |> printfn "%s"

    printfn "\n## Each story"

    for source in key |> List.sortBy (fun source -> source.Group, source.Scenario, source.Seed) do
        printfn $"\n### {source.Group} {source.Scenario} {source.Seed} ({source.Code})"

        for reader, answer in answers |> List.filter (fun (_, answer) -> answer.Story = source.Code) do
            let stuck = answer.StuckFrom |> Option.map (fun page -> $"stuck from {page}: {answer.StuckWhy}") |> Option.defaultValue "not stuck"
            printfn $"{reader}, reads on {answer.ReadOn}. WORST {answer.Worst}\n   BEST {answer.Best}\n   {stuck}"
            for standoff in answer.Standoffs do printfn $"   standoff p{standoff.From}-{standoff.To}: {standoff.What}"
            for fault in answer.Faults |> List.sortByDescending _.Spoil |> List.filter (fun fault -> fault.Spoil >= 2) do
                let quotes = fault.Pages |> List.truncate 3 |> List.map (fun quote -> $"p{quote.Page} \"{quote.Quote}\"") |> String.concat " / "
                printfn $"   {fault.Spoil} {fault.Code}: {fault.Note} | {quotes}"

match fsi.CommandLineArgs[1] with
| "plan" -> plan ()
| folder -> score folder
