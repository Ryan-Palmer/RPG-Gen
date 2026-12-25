/// #516: does Gemma know, without any search, what the player asks about? Asked as Ask the DM asks (Server's prompt and
/// schema), on a story that has just begun in a private region. The known names stay in the private files.
///   dotnet fsi known.fsx <region file> <lines.tsv,ten.tsv> <times> <out.jsonl> [--dry]
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"

open System.IO
open System.Net.Http
open System.Text.Json.Nodes
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let args = fsi.CommandLineArgs |> List.ofArray |> List.tail
let region = JsonNode.Parse(File.ReadAllText args[0]) |> nonNull
let text (name: string) (node: JsonNode) = match node[name] with null -> "" | value -> value.ToString()
let hub = (nonNull region["Places"]).AsArray() |> Seq.choose Option.ofObj |> Seq.find (fun place -> text "Hub" place = "true")

let story: Store.Story =
    let opening =
        { Samples.compass with
            Bible = { Samples.compass.Bible with Title = text "Name" region; Genre = "fantasy in " + text "World" region; Tone = text "Tone" region }
            StartName = text "Name" hub
            StartDescription = text "See" hub
            Weather = "clear"
            Nearby = [] }

    let events = Setup.opening opening |> Result.defaultWith (failwithf "%A")
    let place = text "Name" hub
    let land = text "Name" region
    let world = text "World" region
    let said = "You have come to " + place + ", in " + land + ", in " + world + ". " + text "Land" region + " " + text "See" hub
    let page = (Store.load (Store.StoriesRoot(Path.Combine(__SOURCE_DIRECTORY__, "../../evals/ask"))) "silver-compass" |> Result.defaultWith failwith).Pages.Head

    { Header = { (Store.load (Store.StoriesRoot(Path.Combine(__SOURCE_DIRECTORY__, "../../evals/ask"))) "silver-compass" |> Result.defaultWith failwith).Header with Title = land }
      Pages = [ { page with Events = events; Requested = []; Rolls = []; Beat = ""; Shot = None; ImagePrompt = None; Image = None; Asides = None; Chronicle = None; Plotted = None; Arced = None; Counter = None; ChapterTitle = None
                            Summary = "The party came to " + place + ", in " + land + ", in " + world + "."
                            Narration = said } ] }

let lines = args[1].Split ',' |> List.ofArray |> List.collect (File.ReadAllLines >> List.ofArray) |> List.map (fun line -> line.Split '\t') |> List.filter (fun cells -> cells[1] <> "-")
let schema = Schema.tableReply (PlayersView.world story.Pages story.World)

if List.contains "--dry" args then
    printfn "%d questions\n%s" lines.Length (Questions.prompt story lines.Head[0])
    for cells in lines do if (Ask.answer story.World (Commands.defaultActor story.World) cells[0]).IsSome then printfn "code answers: %s" cells[0]
else
    let engine = Shared.create (new HttpClient(Timeout = System.TimeSpan.FromMinutes 5.0)) Llm.defaults

    for time in 1 .. int args[2] do
        for cells in lines do
            let kind, answer =
                match (TableCalls.ask engine schema (Questions.prompt story cells[0]) CancellationToken.None).Result with
                | Ok(Schema.Told told) -> "told", told.Answer
                | Ok(Schema.NeedsCheck needed) -> $"roll {needed.Skill}", needed.Answer
                | Error error -> "error", $"{error}"

            File.AppendAllText(args[3], Json.serialize {| Time = time; Asked = cells[0]; Title = cells[1]; Kind = kind; Answer = answer |} + "\n")
