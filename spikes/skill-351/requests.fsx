// #351: the Interpreter's request for each line of a set, as the build beside this script makes it. No model.
//   dotnet fsi spikes/skill-351/requests.fsx <runs folder> <set.tsv> <out.jsonl>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, lines, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

type Line =
    { Label: string
      Where: string
      Actor: string
      Input: string
      World: World
      Pages: Page list }

let stories = System.Collections.Concurrent.ConcurrentDictionary<string, (string * int * Page list) list>()

let storiesOf run =
    stories.GetOrAdd(
        run,
        fun run ->
            match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
            | Ok read -> read
            | Error error -> failwith error
    )

let lineOf (text: string) =
    match text.Split '\t' with
    | [| label; "fixture"; fixture; _; actor; input |] ->
        { Label = label; Where = fixture; Actor = actor; Input = input; World = Fixtures.world fixture; Pages = Fixtures.pages fixture }
    | [| label; run; story; number; actor; _ |] ->
        let _, _, all = storiesOf run |> List.find (fun (name, seed, _) -> $"{name}/{seed}" = story)
        let before = all |> List.filter (fun page -> page.Number < int number)
        let input = (all |> List.find (fun page -> page.Number = int number)).Input
        { Label = label; Where = $"{story} p{number}"; Actor = actor; Input = input; World = Evolve.ofPages before; Pages = before }
    | cells -> failwith $"{cells.Length} cells: {text}"

let requests =
    File.ReadAllLines lines
    |> Array.map (fun text ->
        let line = lineOf text
        let schema, user = Interpret.interpretRequest line.World (Interpret.view line.World line.Pages) line.Input

        Json.serialize
            {| Label = line.Label
               Where = line.Where
               Actor = line.Actor
               Input = line.Input
               System = Prompts.interpreter
               Schema = schema
               User = user |})

File.WriteAllLines(out, requests)
printfn "%d requests" requests.Length
