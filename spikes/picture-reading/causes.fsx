// Do the faults follow something in the prompt (#369)? The readers' marks split by what the page's prompt held.
// `dotnet fsi spikes/picture-reading/causes.fsx <packs folder> <answers folder>`
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let packs, answers =
    match fsi.CommandLineArgs |> List.ofArray with
    | [ _; packs; answers ] -> packs, answers
    | _ -> failwith "causes.fsx <packs> <answers>"

type Row =
    { Pack: string
      Page: string
      Shot: string
      Cast: string list
      Marks: JsonElement list }

let has (pattern: string) (words: string) = Regex.IsMatch(words, pattern, RegexOptions.IgnoreCase)

let rows =
    Directory.GetDirectories packs
    |> List.ofArray
    |> List.collect (fun folder ->
        let pack = Path.GetFileName folder

        let marks =
            [ 1; 2 ]
            |> List.map (fun reader ->
                File.ReadAllLines(Path.Combine(answers, $"{pack}-{reader}.jsonl"))
                |> Array.filter (String.IsNullOrWhiteSpace >> not)
                |> Array.map (fun line -> JsonDocument.Parse(line).RootElement)
                |> Array.map (fun line -> line.GetProperty("picture").ToString(), line)
                |> Map.ofArray)

        File.ReadAllLines(Path.Combine(folder, "shots.txt"))
        |> List.ofArray
        |> List.map (fun line ->
            let page = line[.. line.IndexOf ':' - 1]
            let parts = line[line.IndexOf ':' + 2 ..].Split(" | ")

            { Pack = pack
              Page = page
              Shot = parts[0] + " " + parts[1]
              Cast = parts[2].Substring(parts[2].IndexOf ':' + 1).Split(",") |> Array.map _.Trim() |> List.ofArray
              Marks = marks |> List.map (fun reader -> reader[page]) }))

let mark (key: string) row = row.Marks |> List.map (fun line -> line.GetProperty(key).GetInt32())
let serious key row = mark key row |> List.exists ((=) 2)
let any key row = mark key row |> List.forall ((<) 0)
let percent test (chosen: Row list) = 100.0 * float (chosen |> List.filter test |> List.length) / float chosen.Length

let split title (test: Row -> bool) (measures: (string * (Row -> bool)) list) =
    let yes, no = rows |> List.partition test
    printfn "\n%s: %d pages against %d" title yes.Length no.Length

    for name, measure in measures do
        printfn "- %s: %.0f%% against %.0f%%" name (percent measure yes) (percent measure no)

    let good (chosen: Row list) = chosen |> List.collect (mark "good") |> List.averageBy float
    printfn "- good: %.2f against %.2f" (good yes) (good no)

let turn row = row.Page <> "0"

let leavesOut row =
    turn row
    && row.Cast
       |> List.exists (fun name -> not (has $@"\b{Regex.Escape(name.Split(' ') |> Array.last)}\b" row.Shot))

let people row = serious "missing" row || serious "extra" row

split
    "The opening page (code writes its shot)"
    (turn >> not)
    [ "moment 2", serious "moment"; "dull 2", serious "dull"; "light 2", serious "light" ]

split
    "The shot leaves out somebody the drawing is given"
    leavesOut
    [ "missing or extra 2", people; "moment 2", serious "moment"; "place 2", serious "place" ]

split
    "The shot or mood names rain, fog or mist"
    (fun row -> has @"\b(rain\w*|fog\w*|mist\w*|storm\w*|soaked|haz\w+)\b" row.Shot)
    [ "light marked by both", any "light"; "light 2", serious "light" ]

split
    "The shot asks for a low angle"
    (fun row -> has "low[- ]angle" row.Shot)
    [ "moment 2", serious "moment"; "dull by both", any "dull" ]

split
    "The shot has nobody but looks, stands or watches"
    (fun row ->
        turn row
        && has @"\b(look\w*|star\w+|watch\w*|stand\w*|huddl\w*)\b" row.Shot
        && not (
            has
                @"\b(swing\w*|throw\w*|leap\w*|climb\w*|lung\w*|pull\w*|slip\w*|dig\w*|kneel\w*|reach\w*|point\w*|shout\w*|sit\w*|crouch\w*|lean\w*|gestur\w*|hold\w*|examin\w*|grab\w*|flail\w*|walk\w*)\b"
                row.Shot
        ))
    [ "moment 2", serious "moment"
      "dull by both", any "dull"
      "line-up", fun row -> row.Marks |> List.forall (fun line -> line.GetProperty("lineup").GetBoolean()) ]

printfn "\nPages whose shot leaves somebody out:"

rows
|> List.filter leavesOut
|> List.iter (fun row ->
    printfn
        "%s/%s missing %A extra %A moment %A cast %A"
        row.Pack
        row.Page
        (mark "missing" row)
        (mark "extra" row)
        (mark "moment" row)
        row.Cast)

printfn "\nmissing or extra 2:"

rows
|> List.filter people
|> List.iter (fun row -> printfn "%s/%s %A %s" row.Pack row.Page row.Cast row.Shot)
