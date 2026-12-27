// #490, step 2: the storyteller alone on the 8 saved beats that tell of a sale (telling-set.tsv, by two blind readers), cut by the real
// `AskOrBuy.withoutSale`, 3 tries each. Needs Gemma in eval mode and the GPU queue; `--check` needs none. Its output holds page text.
//   dotnet fsi spikes/ask-or-buy-490/step2.fsx <pages.jsonl of collect.fsx> <texts.md> <label | --check>
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let jsonOf (line: string) = (JsonDocument.Parse line).RootElement
let text (row: JsonElement) (name: string) = match row.TryGetProperty name with | true, value -> value.ToString() | _ -> ""
let pageIn (row: JsonElement) = Json.deserialize<Page>(row.GetRawText()) |> Result.defaultWith failwith
let linesOf run name = File.ReadLines(Path.Combine(runs, run, name))

let story (pattern: string) (scenario: string) =
    [ for run in Directory.GetDirectories(runs, pattern) do
          for line in File.ReadAllLines(Path.Combine(run, "pages.jsonl")) do
              let row = jsonOf line
              if text row "Scenario" = scenario then text row "Seed", pageIn (row.GetProperty "Page") ]

let entries =
    [ for entry in jsonOf(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "..", "ask-price-287", "step3-set.json"))).EnumerateArray() ->
          text entry "id", (text entry "runs", text entry "scenario", entry.GetProperty("page").GetInt32()) ]
    |> Map.ofList

/// The page as saved, the world before it, and the pages before it.
let load (key: string) (number: int) : Page * World * Page list =
    match key.Split ' ' with
    | [| run; "replay"; id; repeat |] ->
        let row = linesOf run "replays.jsonl" |> Seq.map jsonOf |> Seq.find (fun row -> text row "Find" = id && "r" + text row "Repeat" = repeat)
        let page = [ for page in row.GetProperty("Pages").EnumerateArray() -> pageIn page ] |> List.find (fun page -> page.Number = number)
        let from, scenario, first = entries[id]
        let before = story from scenario |> List.map snd |> List.filter (fun page -> page.Number < first) |> List.sortBy _.Number
        page, before |> List.collect Evolve.pageEvents |> Evolve.fold Evolve.empty, before
    | [| run; "honest"; id; repeat |] ->
        let row = linesOf run "outcomes.jsonl" |> Seq.map jsonOf |> Seq.find (fun row -> text (row.GetProperty "Item") "Id" = id && "r" + text row "Repeat" = repeat)
        pageIn (row.GetProperty "Page"), ExploitFixtures.world (text (row.GetProperty "Item") "Fixture"), []
    | parts ->
        let scenario = parts[1].Split '/'
        let pages = story parts[0] scenario[0] |> List.filter (fun (seed, _) -> seed = scenario[1]) |> List.map snd |> List.sortBy _.Number
        let before = pages |> List.filter (fun page -> page.Number < number)
        pages |> List.find (fun page -> page.Number = number), before |> List.collect Evolve.pageEvents |> Evolve.fold Evolve.empty, before

/// The request as `Pipeline.narrationRequest` writes it for a page with no fight. The saved beat holds the reply at its end; play puts
/// code's sentence before the reply, so it is put there here too.
let request (page: Page) (before: World) (pages: Page list) =
    let reply = Regex.Match(page.Beat, @"\s(?<who>[^.!?“”""]+) says: “(?<says>[^”]*)”\s*$")
    let beat = if reply.Success then page.Beat[.. reply.Index - 1] else page.Beat
    let answer: Resolution =
        { Beat = beat
          Reply = None
          Time = Moments 6
          Ops = page.Requested
          Illustration = page.Shot |> Option.defaultValue { Shot = ""; Mood = "" }
          Summary = page.Summary }
    let after, gone = AskOrBuy.withoutSale before page.Beat answer
    let told = if reply.Success then $"{after.Beat} {reply.Value.Trim()}" else after.Beat
    let inParty who = List.contains who before.Party
    let went = gone |> List.choose (function TransferItem(item, _) -> Some item | _ -> None) |> Set.ofList
    let made = gone |> List.choose (function CreateItem spec -> Some spec.Name | _ -> None) |> Set.ofList
    let events =
        Evolve.pageEvents page
        |> List.filter (function
            | GoldChanged(who, gold) -> if inParty who then gold > 0 else gold < 0
            | ItemCreated item -> not (made.Contains item.Name)
            | ItemTransferred(item, _) -> not (went.Contains item)
            | _ -> true)
    let world = Evolve.fold before events
    let writing = String.concat "\n" [ told; after.Summary; after.Illustration.Shot ]
    let seen = PlayersView.seenOn pages events writing world
    let line =
        if reply.Success then
            before.Characters.Values |> Seq.tryFind (fun person -> person.Name = reply.Groups["who"].Value.Trim())
            |> Option.map (fun person -> ({ Speaker = person; Says = reply.Groups["says"].Value }: Replies.Line))
        else None
    told, Prompts.narrateUser (Slice.narratorsState false seen pages) page.Input told (Slice.playersFacts seen before world events) (Prompts.wornPhrases (pages |> List.map _.Narration)) + Prompts.lineNote line

let cases =
    [ for row in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "telling-set.tsv")) do
          let parts = row.Split '\t'
          let page, before, pages = load parts[0] (int parts[1])
          let told, prompt = request page before pages
          page, told, prompt ]

match Array.last fsi.CommandLineArgs with
| "--check" ->
    for page, told, prompt in cases do printfn "== %s\n%s\n--\n%s\n" page.Input told (prompt[prompt.IndexOf "WHAT HAPPENS" ..])
| label ->
    let work =
        task {
            let! run = SetRun.start "ask-or-buy step 2" "telling-set" $"{cases.Length} beats" 3 label
            let tell (_: int) (page: Page, _: string, prompt: string) =
                task {
                    let! parts =
                        Llm.stream run.Engine.Narrator prompt CancellationToken.None
                        |> TaskSeq.fold (fun parts item -> match item with | Llm.Delta(text, _) -> text :: parts | _ -> parts) []
                    return {| Input = page.Input; Text = String.concat "" (List.rev parts) |}
                }
            let! texts = SetRun.ask run tell cases
            // Mixed, so that a reader does not meet the three tries of a beat in a row.
            let mixed = texts |> List.indexed |> List.sortBy (fun (index, _) -> index * 7 % 25)
            File.WriteAllLines(fsi.CommandLineArgs[2], [ for number, (_, text) in List.indexed mixed -> $"## T%02d{number + 1}\nPLAYER: {text.Input}\nTEXT: {text.Text}\n" ])
            printfn "%d texts" texts.Length
            return SetRun.finish run [ "texts", texts.Length ] "read by two blind readers"
        }

    exit (work.GetAwaiter().GetResult())
