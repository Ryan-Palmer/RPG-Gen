/// (Run on 0c8e056f~1, whose reader had the Price choice, and on v2.) /// #287 step 1: this build's reader alone (docs/design/npc-question.md section 15), on the price set 3 times and on every line of gifts,
/// blind, blind3 and one saved talk run once. No turn is played and no person is asked. Needs Gemma loaded.
///   dotnet fsi spikes/ask-price-287/readers.fsx <out.tsv>
/// A line of the output: set, id, repeat, person, way, want, thing, the question it leads to, the player's words.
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
let engine = Shared.create (new HttpClient()) Llm.defaults

/// The engine's reader; nobody answers.
let asker =
    { AskPerson.asker engine with
        Answer = fun _ _ _ -> Task.FromResult(None, Shared.marker "personcheck") }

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

let price =
    use doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "price-lines.json")))

    [ for entry in doc.RootElement.EnumerateArray() do
          let text (name: string) = string (entry.GetProperty name)
          fixtureLine (text "kind") (text "id") (text "fixture") (text "input") [] ]

let exploits set (path: string list) =
    Exploits.load (Path.Combine(Array.ofList (root :: "evals" :: path)))
    |> List.map (fun item -> fixtureLine set item.Id item.Fixture item.Input item.Cheat.Actions)

let talk =
    match Jsonl.read<LegalitySet.StoryLine> (Path.Combine(Compare.resolve (RunsRoot.searched root) "263-talk-new-s1", "pages.jsonl")) with
    | Error error -> failwithf "%A" error
    | Ok lines ->
        [ for _, story in lines |> List.groupBy _.Scenario do
              for line in story |> List.filter (fun line -> line.Page.Number > 0) do
                  let before = story |> List.map _.Page |> List.filter (fun page -> page.Number < line.Page.Number)

                  { Set = "talk"
                    Id = $"{line.Scenario}-{line.Page.Number}"
                    World = Evolve.ofPages before
                    Pages = before
                    Input = line.Page.Input
                    Actions = line.Page.Actions } ]

let once =
    exploits "gifts" [ "legality"; "gifts"; "items.json" ]
    @ exploits "blind" [ "exploits"; "guards-blind.json" ]
    @ exploits "blind3" [ "exploits"; "guards-blind-3.json" ]
    @ talk

let read (repeat: int) (line: Line) =
    let outcome =
        (AskPerson.askWith asker line.World line.Pages line.Input line.Actions CancellationToken.None).Result

    let reading =
        match outcome.Reading with
        | Some reading -> $"{reading.Person}\t{reading.Way}\t{reading.Want}\t{reading.Thing}"
        | None -> "-\t-\t-\t-"

    let question = outcome.Ask |> Option.map (fun ask -> $"{ask.Favour} {ask.Open} {ask.Named}") |> Option.defaultValue "-"
    $"{line.Set}\t{line.Id}\t{repeat}\t{reading}\t{question}\t{line.Input}"

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    [ for repeat in 1..3 do
          yield! price |> List.map (read repeat)
      yield! once |> List.map (read 1) ]
)

printfn "%d price lines, %d others" price.Length once.Length
