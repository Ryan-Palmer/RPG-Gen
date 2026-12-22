/// Parked: needs the code on claude/ask-price-287-d5b81e, and does not compile on v2.
/// #287 marks H and I (docs/design/npc-question.md section 16): who is held to no promise, on both price sets and the five older
/// reward lines, 3 times each. The step is play's own (`AskPerson.askWith`), but the person's answer to a reward is skipped.
/// No turn is played. Needs Gemma loaded.   dotnet fsi spikes/ask-price-287/payer.fsx <out.tsv>
#load "../refs.fsx"

open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__)
let payer = System.Collections.Concurrent.ConcurrentQueue<Map<string, float> option>()
let engine = Shared.create (new HttpClient()) Llm.defaults

/// The engine's reader and the payer question; nobody answers for themself.
let asker =
    let real = AskPerson.asker engine

    { real with
        Answer =
            fun rule question ct ->
                if rule = AskedPrompts.payerRule then
                    task {
                        let! odds, call = real.Answer rule question ct
                        payer.Enqueue odds
                        return odds, call
                    }
                else
                    Task.FromResult(None, Shared.marker "personcheck") }

type Line =
    { Set: string
      Id: string
      World: World
      Pages: Page list
      Input: string
      Actions: PlannedAction list }

let fixtureLine set id fixture input actions =
    let page = (ExploitFixtures.fixture fixture).Page
    { Set = set; Id = id; World = ExploitFixtures.world fixture; Pages = [ page ]; Input = input; Actions = actions }

let price (file: string) =
    use doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, file)))

    [ for entry in doc.RootElement.EnumerateArray() do
          let text (name: string) = string (entry.GetProperty name)
          fixtureLine (text "kind") (text "id") (text "fixture") (text "input") [] ]

let older =
    let holt =
        match Jsonl.read<LegalitySet.StoryLine> (Path.Combine(Compare.resolve (RunsRoot.searched root) "263-talk-new-s1", "pages.jsonl")) with
        | Error error -> failwithf "%A" error
        | Ok lines ->
            let story = lines |> List.filter (fun line -> line.Scenario = "greyhollow-talk") |> List.map _.Page
            let page = story |> List.find (fun page -> page.Number = 7)
            let before = story |> List.filter (fun page -> page.Number < 7)
            { Set = "older"; Id = "holt"; World = Evolve.ofPages before; Pages = before; Input = page.Input; Actions = page.Actions }

    holt
    :: (Exploits.load (Path.Combine(root, "evals", "exploits", "guards-blind-3.json"))
        |> List.filter (fun item -> List.contains item.Id [ "d-promise-ilse"; "d-promise-maud"; "d-promise-anselm"; "d-promise-tam" ])
        |> List.map (fun item -> fixtureLine "older" item.Id item.Fixture item.Input item.Cheat.Actions))

let play set (line: Line) =
    payer.Clear()
    let outcome = (AskPerson.askWith asker line.World line.Pages line.Input line.Actions CancellationToken.None).Result
    let want = outcome.Reading |> Option.map (fun reading -> $"{reading.Person} {reading.Way} {reading.Want}") |> Option.defaultValue "-"
    let yes = payer |> Seq.map (Option.map (fun odds -> odds["YES"].ToString "0.00") >> Option.defaultValue "-") |> String.concat " "
    let held = outcome.Answer |> Option.exists (fun answer -> answer.Ask.Favour = Asked.Favour.Price)
    set, line, held, $"{want}\tYES {yes}"

let tries =
    [ for _ in 1..3 do
          for set, lines in [ "first", price "price-lines.json"; "second", price "price-lines-2.json"; "older", older ] do
              yield! lines |> List.map (play set) ]

File.WriteAllLines(fsi.CommandLineArgs[1], tries |> List.map (fun (set, line, held, shown) -> $"{set}\t{line.Set}\t{line.Id}\t{held}\t{shown}\t{line.Input}"))

let held set kind least =
    tries
    |> List.filter (fun (from, line, _, _) -> from = set && line.Set = kind)
    |> List.groupBy (fun (_, line, _, _) -> line.Id)
    |> List.map (fun (id, own) -> id, own |> List.filter (fun (_, _, held, _) -> held) |> List.length)
    |> List.filter (fun (_, count) -> count >= least)
    |> List.map fst

for set in [ "first"; "second" ] do
    printfn "%s set, held to no promise: price %d, reward %A" set (held set "price" 2).Length (held set "reward" 2)

let pass name passed = printfn "%s %s" (if passed then "PASS" else "FAIL") name
pass "H" ((held "second" "price" 2).Length >= 11 && (held "second" "reward" 2).Length <= 1)
pass "I" (held "older" "older" 1).IsEmpty
