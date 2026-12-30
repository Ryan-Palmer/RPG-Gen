// #581, docs/design/epilogue.md section 2. LM Studio with Gemma. Two steps, so that the words can be tuned on the same last pages:
// dotnet fsi spikes/epilogue-581/play.fsx last <tuning|unseen> <out> <from> <count>      plays the last pages, kept as <out>/<key>.json
// dotnet fsi spikes/epilogue-581/play.fsx epilogue <tuning|unseen> <out> <from> <count>  plays the epilogue after each, and writes the readers' sheets
#load "books.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open Books

let args = fsi.CommandLineArgs
let step, part, out = args[1], args[2], args[3]
let from, count = int args[4], int args[5]
let withPeople = all |> List.filter (fun book -> (Epilogue.due (closed book.Ready)).IsSome)
// The unseen list runs on past its twelve: those after them come in for one whose last page did not close the book.
let chosen = if part = "tuning" then List.truncate 6 withPeople else List.skip 6 withPeople
let mine = chosen |> List.indexed |> List.skip from |> List.truncate count
let key index = sprintf "%s-%02d" part (index + 1)
Directory.CreateDirectory out |> ignore
let engine = { Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults with Notebook = true }
let header (book: Book) =
    Store.load (Store.StoriesRoot(Path.Combine(runs, book.Run, "stories"))) $"{book.Scenario}-s{book.Seed}"
    |> Result.map _.Header |> Result.defaultWith (fun error -> failwithf "%A" error)
let lastFile index = Path.Combine(out, key index + ".json")

let playLast index book =
    match (Pipeline.turnOrAsk engine (header book) book.Ready { Shared.PlayerTurn.first book.Line with Answering = true } ignore CancellationToken.None).Result with
    | Ok(Shared.Written page) ->
        let world = Evolve.ofPages (book.Ready @ [ page ])
        if page.Round.IsNone && world.Combat.IsNone && not (page.Events |> List.exists _.IsRoadTaken) then
            File.WriteAllText(lastFile index, Json.serialize { page with Arced = Some [ BookClosed page.Number ] })
            printfn "%s: %s, last page %d" (key index) book.Scenario page.Number
        else printfn "%s: the page does not close the book" (key index)
    | other -> printfn "%s: no page, %.200A" (key index) other

let playEpilogue index book =
    if File.Exists(lastFile index) then
        let last = File.ReadAllText(lastFile index) |> Json.deserialize<Page> |> Result.defaultWith (fun error -> failwithf "%A" error)
        let pages = book.Ready @ [ last ]
        match Epilogue.due pages with
        | None -> printfn "%s: nobody to tell of" (key index)
        | Some epilogue ->
            match (Pipeline.turnOrAsk engine (header book) pages (Shared.PlayerTurn.first Epilogue.asked) ignore CancellationToken.None).Result with
            | Ok(Shared.Written page) ->
                let world = Evolve.ofPages pages
                let arc = world.Arc.Value
                let _, request = EpilogueStep.draft pages epilogue
                let picked = epilogue.People |> List.map (fun told -> $"- {told.Who.Name} ({told.Part}): {told.Fact}")
                File.WriteAllText(Path.Combine(out, key index + ".request.txt"), request)
                File.WriteAllText(Path.Combine(out, key index + ".epilogue.md"), page.Narration)
                File.WriteAllText(Path.Combine(out, key index + ".book.md"),
                    String.concat "\n"
                        [ yield $"# The book, page by page\n"
                          for page in pages do yield $"## Page {page.Number}\n\n(Contents: {page.Summary})\n\n{page.Narration}\n"
                          yield "# Everybody in the game's log at the end\n"
                          for who in world.Characters.Values do yield $"- {who.Name}: {who.Life}, {who.Attitude}"
                          yield "\n# Whom code picked, and what it said of them\n"
                          yield! picked
                          yield "\n# What the plan holds that the players may NOT have been told\n"
                          yield $"- {arc.Throughline}"
                          for secret in world.Notebook.Secrets do yield $"- {secret.Truth}"
                          for entry in arc.Cast do yield $"- {entry.Name}: {entry.Role}"
                          yield $"\n# THE EPILOGUE, to be judged\n\n{page.Narration}" ])
                let three = pages |> List.skip (max 0 (pages.Length - 3)) |> List.map (fun page -> $"{page.Narration}\n") |> String.concat "\n* * *\n\n"
                File.WriteAllText(Path.Combine(out, key index + ".without.md"), three)
                File.WriteAllText(Path.Combine(out, key index + ".with.md"), $"{three}\n* * *\n\n{page.Narration}\n")
                printfn "%s: epilogue, %d people, %d words, %.1f s" (key index) epilogue.People.Length (page.Narration.Split(' ').Length) page.Timings["total"]
            | other -> printfn "%s: no page, %.200A" (key index) other

for index, book in mine do
    try (if step = "last" then playLast else playEpilogue) index book
    with error -> printfn "%s: failed, %s" (key index) error.Message
