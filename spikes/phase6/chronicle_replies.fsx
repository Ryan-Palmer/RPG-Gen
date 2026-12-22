// #269: the chronicler's own answers against the new rule. Offline, no model. The replies come from LM Studio's server
// log (one JSON object per line: finish, reply, ...); they are generated story text, so the file stays outside the
// repository. Each reply is matched to a due page of a saved run by the length log.txt gave when it was refused, then
// put through TablePrompts.tidyChronicle with that run's pages.
//
// Build first (`dotnet build RPGGen.slnx`), then: dotnet fsi spikes/phase6/chronicle_replies.fsx <replies> <run folder>...
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let replies, folders =
    match fsi.CommandLineArgs |> Array.tail |> Array.toList with
    | replies :: folders -> replies, folders
    | [] -> failwith "usage: <replies.jsonl> <run folder>..."

let private oneLine (text: string) =
    String.Join(" ", text.Split([| ' '; '\t'; '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries))

/// Every readable reply, by its whole story's length on one line.
let answers =
    File.ReadAllLines replies
    |> Array.choose (fun line ->
        let reply = JsonDocument.Parse(line).RootElement.GetProperty("reply").GetString()

        match Json.deserialize<Schema.ChronicleReply> reply with
        | Ok answer -> Some((oneLine answer.WholeStory).Length, answer)
        | Error _ -> None)
    |> Array.groupBy fst
    |> Map.ofArray

let private refusal =
    Regex(@"^\s*\S+ s\d+ p(\d+) NO CHRONICLE: the chronicler's whole story is (\d+) characters")

/// Each refused answer found: its page, the pages to it, and the answer.
let matched =
    [ for folder in folders do
          let pages =
              File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
              |> Array.filter (fun line -> line.Trim() <> "")
              |> Array.map (fun line ->
                  match Json.deserialize<Scorecard.SavedPage> line with
                  | Ok saved -> saved.Page
                  | Error error -> failwith error)
              |> Array.toList

          for line in File.ReadAllLines(Path.Combine(folder, "log.txt")) do
              let found = refusal.Match line

              if found.Success then
                  let number, length = int found.Groups[1].Value, int found.Groups[2].Value

                  match answers.TryFind length with
                  | Some [| _, answer |] ->
                      yield number, pages |> List.filter (fun page -> page.Number <= number), answer
                  | _ -> () ]

/// The share of `pages`' summaries (those after the last entry) that the answer holds word for word.
let copied (pages: Page list) (answer: Schema.ChronicleReply) =
    let after =
        Slice.latestChronicle pages |> Option.map (fun (page, _) -> page.Number) |> Option.defaultValue -1

    let since = pages |> List.filter (fun page -> page.Number > after)
    let story = oneLine answer.WholeStory

    let held =
        since
        |> List.filter (fun page -> story.Contains(page.Summary.Trim().TrimEnd('.'), StringComparison.OrdinalIgnoreCase))

    float held.Length / float since.Length

let kept, over =
    matched
    |> List.partition (fun (_, pages, answer) -> Result.isOk (TablePrompts.tidyChronicle pages answer))

let lengths (group: (int * Page list * Schema.ChronicleReply) list) =
    group |> List.map (fun (_, _, answer) -> (oneLine answer.WholeStory).Length) |> List.sort

let median (values: 'a list) = values |> List.sort |> List.item (values.Length / 2)

printfn "refused answers matched to a reply: %d" matched.Length

/// Pages since the latest entry: 8 is a first attempt, the only kind the new rule makes.
let lag (pages: Page list) =
    let after =
        Slice.latestChronicle pages |> Option.map (fun (page, _) -> page.Number) |> Option.defaultValue -1

    (List.last pages).Number - after

let firsts (group: (int * Page list * Schema.ChronicleReply) list) =
    group |> List.filter (fun (_, pages, _) -> lag pages = 8) |> List.length

printfn "first attempts among them: %d kept, %d still over" (firsts kept) (firsts over)

for name, group in [ "kept under the new limit", kept; "still over, code writes", over ] do
    if not group.IsEmpty then
        let chars = lengths group

        printfn
            "%s: %d; characters median %d, max %d; summaries since the entry held word for word, median %.0f%%"
            name
            group.Length
            (median chars)
            (List.max chars)
            (100.0 * median (group |> List.map (fun (_, pages, answer) -> copied pages answer)))
