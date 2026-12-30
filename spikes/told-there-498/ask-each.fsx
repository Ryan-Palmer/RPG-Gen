// #498, section 6, second wording: each line by itself, where do its words put the thing? NEEDS THE GPU: only through .run/gpu.sh.
// dotnet fsi spikes/told-there-498/ask-each.fsx <set.json> <out.tsv> [wording,...]   (one row: case, line, wording, least share of "here")
#load "../refs.fsx"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Case =
    { Id: string; Run: string; Scenario: string; Page: int; Place: string; About: string; Input: string
      Event: bool; Road: bool; First: bool; Lines: ToldPlace.Telling list; Told: string }

let file, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let wanted = if fsi.CommandLineArgs.Length > 3 then fsi.CommandLineArgs[3].Split ',' |> List.ofArray else [ "where"; "says"; "find" ]
let cases: Case list = File.ReadAllText file |> Json.deserialize |> Result.defaultWith failwith
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)) Llm.defaults
let clock = Diagnostics.Stopwatch.StartNew()

let rule =
    "You help run a D&D storybook game. You read one thing that the heroes were told and say where its words put it. You go by the words alone and never guess."

let said (telling: ToldPlace.Telling) =
    match telling.By with
    | Some who -> $"{who} said: “{telling.Says}”"
    | None -> telling.Says

/// A wording: its question and its options, "here" first.
let wording name (place: string) =
    match name with
    | "where" ->
        "Where do these words put what they tell of?",
        [ $"at {place}, by its name or by plain words for it"; "at some other place"; "they do not say where" ]
    | "says" ->
        $"Do these words say that something is, happened or waits at {place}?",
        [ $"yes, the words themselves point to {place}"; "no, they point somewhere else"; "no, they name no place, though it might fit" ]
    | _ ->
        $"The heroes heard this and now stand at {place}. Is this the spot that the words speak of?",
        [ "yes, this is the spot"; "no, the words speak of another spot"; "no, the words speak of no spot" ]

let ask (case: Case) (telling: ToldPlace.Telling) name =
    let question, options = wording name case.Place
    [ [ 0; 1; 2 ]; [ 2; 1; 0 ] ]
    |> List.map (fun order ->
        let letters = Creatures.letters 3
        let text =
            String.concat "\n"
                [ yield $"The place: {case.Place}. {case.About}"
                  yield $"What the heroes were told: {said telling}"
                  yield question
                  yield! List.zip letters order |> List.map (fun (letter, option) -> $"{letter}: {options[option]}")
                  yield "Answer with one letter: A, B, C." ]
        let odds, _ = ((ToldPlaceStep.asker engine) rule text letters CancellationToken.None).Result
        match Odds.sharesInEveryOrder letters [ odds ] with
        | Some [ share ] -> share letters[List.findIndex ((=) 0) order]
        | _ -> 0.0)
    |> List.min

File.WriteAllText(out, "")
for case in cases do
    for index, telling in List.indexed case.Lines do
        for name in wanted do
            File.AppendAllText(out, $"{case.Id}\t{index + 1}\t{name}\t{ask case telling name:F5}\n")
printfn "%d cases in %.0f s" cases.Length clock.Elapsed.TotalSeconds
