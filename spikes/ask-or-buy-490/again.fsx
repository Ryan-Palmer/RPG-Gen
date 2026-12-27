// #490, the third design: only the beat (with the person's words) is asked for again, by a call whose answer has no ops; then the storyteller
// writes from it. 8 saved beats that tell of a sale (telling-set.tsv) and 8 that do not (fitting-set.tsv), 3 tries each.
// Needs Gemma in eval mode and the GPU queue; `--check` needs none. Its output holds page text.
//   dotnet fsi spikes/ask-or-buy-490/again.fsx <texts.md> <beats.md> <key.tsv> <label | --check>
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
    [ for file in [ "step2-lines.json"; "step3-set.json" ] do
          for entry in jsonOf(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "..", "ask-price-287", file))).EnumerateArray() ->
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

/// The whole answer of the new call: no ops. Says: the person's words, empty when nobody answers.
type Retold = { Beat: string; Says: string }

let instructions =
    """You correct a short passage for the rules-keeper of a D&D storybook. The passage tells the scene as if the heroes had bought something. They only asked about it.
Write the passage again so that it is true. The heroes ask, and the other person names their price or terms, or puts them off. The heroes have not agreed to anything. No coin is offered, shown, taken or spent. Nothing that has a price is handed over, and no work that has a price is begun or done.
Change nothing else. Keep every other event of the passage, and the news that people tell. Name no person, thing, place, sum or news that is not in what you are given.
Beat: two to four plain sentences, with no quotation marks.
Says: what the person answers aloud, only the spoken words. Keep their words, and change them only where they take coin, close a deal or hand something over. Empty when no words are given."""

type Case = { Key: string; Page: Page; Before: World; Pages: Page list; Speaker: Character option; Beat: string; Says: string; After: Resolution; Gone: Op list }

/// The saved beat holds the reply at its end.
let read (key: string) (number: int) =
    let page, before, pages = load key number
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
    let speaker = if reply.Success then before.Characters.Values |> Seq.tryFind (fun person -> person.Name = reply.Groups["who"].Value.Trim()) else None
    { Key = $"{key} p{number}"; Page = page; Before = before; Pages = pages; Speaker = speaker; Beat = beat
      Says = (if speaker.IsSome then reply.Groups["says"].Value else ""); After = after; Gone = gone }

let price (case: Case) =
    let sums = case.Gone |> List.choose (function ChangeGold(_, gold) -> Some(abs gold) | TendWound(_, _, _, gold) -> Some gold | _ -> None)
    if sums.IsEmpty then "" else $"If the passage names no price, it is {List.max sums} gold.\n"

let askAgain (case: Case) =
    let words = match case.Speaker with | Some person -> $"\n{person.Name} ANSWERS: {case.Says}" | None -> ""
    $"THE PLAYER WROTE: {case.Page.Input}\n{price case}\nTHE PASSAGE: {case.Beat}{words}\n\nWrite it again."

/// The storyteller's request as `Pipeline.narrationRequest` writes it for a page with no fight, on the new beat. Code's sentence stays
/// behind the beat, as in the second design.
let request (case: Case) (retold: Retold) =
    let before, page, pages = case.Before, case.Page, case.Pages
    let line: Replies.Line option =
        match case.Speaker with
        | Some person when retold.Says.Trim() <> "" -> Some { Speaker = person; Says = retold.Says.Trim([| ' '; '"'; '“'; '”' |]) }
        | _ -> None
    let told =
        $"{retold.Beat.Trim()} {AskOrBuy.told false}"
        + (match line with Some line -> $" {line.Speaker.Name} says: “{line.Says}”" | None -> "")
    let inParty who = List.contains who before.Party
    let went = case.Gone |> List.choose (function TransferItem(item, _) -> Some item | _ -> None) |> Set.ofList
    let made = case.Gone |> List.choose (function CreateItem spec -> Some spec.Name | _ -> None) |> Set.ofList
    let events =
        Evolve.pageEvents page
        |> List.filter (function
            | GoldChanged(who, gold) -> if inParty who then gold > 0 else gold < 0
            | ItemCreated item -> not (made.Contains item.Name)
            | ItemTransferred(item, _) -> not (went.Contains item)
            | DescriptionUpdated(target, text) -> not (List.contains (UpdateDescription(target, text)) case.Gone)
            | _ -> true)
    let world = Evolve.fold before events
    let writing = String.concat "\n" [ told; case.After.Summary; case.After.Illustration.Shot ]
    let seen = PlayersView.seenOn pages events writing world
    told, Prompts.narrateUser (Slice.narratorsState false seen pages) page.Input told (Slice.playersFacts seen before world events) (Prompts.wornPhrases (pages |> List.map _.Narration)) + Prompts.lineNote line

/// Everybody and everything the page could name: for the readers of the new beats.
let known (case: Case) =
    let world = case.Before
    [ yield! world.Characters.Values |> Seq.map _.Name
      yield! world.Items.Values |> Seq.map _.Name
      yield! world.Locations.Values |> Seq.map _.Name ]
    |> List.distinct |> String.concat "; "

let set name =
    [ for row in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, name)) do
          let parts = row.Split '\t'
          read parts[0] (int parts[1]) ]

let cases = set "telling-set.tsv" @ set "fitting-set.tsv"

match Array.last fsi.CommandLineArgs with
| "--check" ->
    printfn "%s\n" (Schema.forType<Retold> Schema.Ids.Empty)
    for case in cases do
        let _, prompt = request case { Beat = "(NEW BEAT)"; Says = (if case.Speaker.IsSome then "(new words)" else "") }
        printfn "== %s\n%s\ngone: %s\n--\n%s\n" case.Key (askAgain case) (Json.serialize case.Gone) (prompt[prompt.IndexOf "WHAT HAPPENS" ..])
| label ->
    let work =
        task {
            let! run = SetRun.start "ask-or-buy, the beat again" "telling-set and fitting-set" $"{cases.Length} beats" 3 label
            let corrector = Llm.agent (Llm.chatClient run.Engine.Http run.Engine.Settings) "beatagain" instructions 0.4f
            let tell (repeat: int) (case: Case) =
                task {
                    let! answer, raw, call = Llm.runJson<Retold> corrector "Retold" (Schema.forType<Retold> Schema.Ids.Empty) (askAgain case) CancellationToken.None
                    let retold = answer |> Result.defaultWith (fun _ -> failwith raw)
                    let told, prompt = request case retold
                    let! parts =
                        Llm.stream run.Engine.Narrator prompt CancellationToken.None
                        |> TaskSeq.fold (fun parts item -> match item with | Llm.Delta(text, _) -> text :: parts | _ -> parts) []
                    return
                        {| Key = case.Key; Repeat = repeat; Input = case.Page.Input; Beat = retold.Beat; Says = retold.Says; Told = told
                           Seconds = call.Seconds; Text = String.concat "" (List.rev parts); Old = $"{case.Beat} {case.Says}".Trim(); Known = known case |}
                }
            let! texts = SetRun.ask run tell cases
            let mixed step = texts |> List.indexed |> List.sortBy (fun (index, _) -> index * step % 49) |> List.map snd |> List.indexed
            File.WriteAllLines(fsi.CommandLineArgs[1], [ for number, text in mixed 11 -> $"## T%02d{number + 1}\nPLAYER: {text.Input}\nTEXT: {text.Text}\n" ])
            File.WriteAllLines(fsi.CommandLineArgs[2], [ for number, text in mixed 17 -> $"## N%02d{number + 1}\nPLAYER: {text.Input}\nOLD: {text.Old}\nKNOWN: {text.Known}\nNEW: {text.Beat} {text.Says}\n" ])
            File.WriteAllLines(
                fsi.CommandLineArgs[3],
                [ for letter, step in [ "T", 11; "N", 17 ] do
                      for number, text in mixed step -> $"{letter}%02d{number + 1}\t{text.Key}\tr{text.Repeat}" ]
            )
            printfn "%d texts; the call takes %.2f s on average, %.2f at most" texts.Length (texts |> List.averageBy _.Seconds) (texts |> List.map _.Seconds |> List.max)
            return SetRun.finish run [ "texts", texts.Length ] "read by two blind readers"
        }

    exit (work.GetAwaiter().GetResult())
