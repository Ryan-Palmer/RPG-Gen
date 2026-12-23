// Gemma's saved picture answers beside the readers' (#369), page by page. No model is called.
// `dotnet fsi spikes/picture-reading/gemma.fsx <answers folder> <pack>=<judged.jsonl>:<scenario> ...`
open System
open System.IO
open System.Text.Json

let folder, sources =
    match fsi.CommandLineArgs |> List.ofArray with
    | _ :: folder :: sources -> folder, sources
    | _ -> failwith "gemma.fsx <answers> <pack>=<judged.jsonl>:<scenario> ..."

let parse (line: string) = JsonDocument.Parse(line).RootElement

let field (name: string) (json: JsonElement) =
    match json.TryGetProperty name with
    | true, value when value.ValueKind <> JsonValueKind.Null -> Some value
    | _ -> None

let read file =
    File.ReadAllLines file
    |> Seq.filter (String.IsNullOrWhiteSpace >> not)
    |> Seq.map parse
    |> List.ofSeq

/// The judge's page: how many figures it counts, and the people it does not recognise (Present fails, or fewer than half of
/// what it was asked about them shows): first repeat only.
let judged (file: string) scenario =
    read file
    |> List.filter (fun line -> line.GetProperty("Repeat").GetInt32() = 1)
    |> List.map (fun line -> line.GetProperty "Question", line)
    |> List.filter (fun (question, _) ->
        question.GetProperty("Scenario").GetString() = scenario
        && (field "Page" question).IsSome
        && not (question.GetProperty("Control").GetBoolean()))
    |> List.groupBy (fun (question, _) -> question.GetProperty("Page").GetInt32())
    |> List.map (fun (page, asked) ->
        let kind name = asked |> List.filter (fun (question, _) -> question.GetProperty("Kind").GetString() = name)
        let yes (line: JsonElement) = field "P" line |> Option.exists (fun odds -> odds.GetDouble() >= 0.5)
        let who (question: JsonElement, _) = question.GetProperty("Character").GetString()

        let count =
            kind "Figures" |> List.tryPick (fun (_, line) -> field "Count" line |> Option.map _.GetInt32())

        let shown = kind "Shown" |> List.groupBy who |> Map.ofList

        let unknown =
            kind "Present"
            |> List.filter (fun (question, line) ->
                let attributes = shown |> Map.tryFind (who (question, line)) |> Option.defaultValue []
                let passed = attributes |> List.filter (snd >> yes) |> List.length
                not (yes line) || 2 * passed < attributes.Length)
            |> List.map who

        page, count, (kind "Present").Length, unknown)

type Row =
    { Good: float
      Figures: int list
      People: bool
      Any: bool
      Count: int option
      Cast: int
      Unknown: string list }

let rows =
    sources
    |> List.collect (fun source ->
        let pack, rest = source[..0], source[2..]
        let cut = rest.LastIndexOf ':'

        let marks reader =
            read (Path.Combine(folder, $"{pack}-{reader}.jsonl"))
            |> List.map (fun line -> line.GetProperty("picture").ToString(), line)
            |> Map.ofList

        let one, two = marks 1, marks 2

        judged rest[.. cut - 1] rest[cut + 1 ..]
        |> List.map (fun (page, count, cast, unknown) ->
            let both = [ one[string page]; two[string page] ]

            let serious keys =
                both
                |> List.exists (fun line ->
                    keys |> List.exists (fun (key: string) -> line.GetProperty(key).GetInt32() = 2))

            { Good = both |> List.averageBy (fun line -> float (line.GetProperty("good").GetInt32()))
              Figures = both |> List.map (fun line -> line.GetProperty("figures").GetInt32())
              People = serious [ "missing"; "extra"; "likeness" ]
              Any = serious [ "missing"; "extra"; "likeness"; "moment"; "held"; "place"; "light"; "state"; "anatomy" ]
              Count = count
              Cast = cast
              Unknown = unknown }))

let flagged row = not row.Unknown.IsEmpty || row.Count |> Option.exists (fun count -> count < row.Cast)
let count test = rows |> List.filter test |> List.length
printfn "%d pages" rows.Length

printfn
    "Count of figures: Gemma equals a reader on %d; the readers equal each other on %d"
    (count (fun row -> row.Figures |> List.exists (fun figures -> Some figures = row.Count)))
    (count (fun row -> row.Figures[0] = row.Figures[1]))

printfn
    "Gemma flags the people (unknown, or too few): %d; readers mark missing, extra or likeness 2: %d; both: %d"
    (count flagged)
    (count _.People)
    (count (fun row -> flagged row && row.People))

printfn
    "Readers mark any fault 2: %d; of these Gemma passes the page: %d"
    (count _.Any)
    (count (fun row -> row.Any && not (flagged row)))

let good test =
    rows
    |> List.filter test
    |> List.map _.Good
    |> fun values -> if values.IsEmpty then nan else List.average values

printfn "Readers' good where Gemma passes: %.2f; where it flags: %.2f" (good (flagged >> not)) (good flagged)
