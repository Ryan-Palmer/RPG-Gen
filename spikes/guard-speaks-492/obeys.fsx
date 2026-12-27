// #492's second try: the answer question on written lines, as play asks it (`SideQuestions.askObeyed`), each hero with a check.
// Prints ids and results only, never a line.
// Usage, on the GPU: dotnet fsi spikes/guard-speaks-492/obeys.fsx <stand-offs.json> <items.json> <repeats> <out.json>
#load "../refs.fsx"

open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let standoffs, items, repeats, out =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ standoffs; items; repeats; out ] -> standoffs, items, int repeats, out
    | _ -> failwith "usage"

type Standoff =
    { Id: string; Run: string; Scenario: string; Seed: int; Page: int }

type Item = { Id: string; Kind: string; Input: string }

let read<'value> (file: string) =
    match Json.deserialize<'value> (File.ReadAllText file) with
    | Ok value -> value
    | Error error -> failwith $"{file}: {error}"

let saved =
    read<Standoff list> standoffs
    |> List.groupBy _.Run
    |> List.collect (fun (run, asked) ->
        match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
        | Error error -> failwith error
        | Ok stories ->
            [ for one in asked do
                  let _, _, pages = stories |> List.find (fun (scenario, seed, _) -> scenario = one.Scenario && seed = one.Seed)
                  one.Id, pages |> List.filter (fun page -> page.Number <= one.Page) ])
    |> Map.ofList

let engine = Shared.create (new HttpClient()) Llm.defaults

let ask (item: Item) =
    let pages = saved[item.Id]
    let world = (Interpret.view (Evolve.ofPages pages) pages).Seen.World
    let foe = world.Characters[(Option.get (Evolve.ofPages pages).Notebook.Danger).Foe]

    let acts: PlannedAction list =
        [ for hero in world.Party ->
              { Actor = hero
                Intent = item.Input
                Kind = Check("to be believed", SkillCheck Persuasion, Medium, Normal, None) } ]

    let settled, calls =
        (SideQuestions.askObeyed engine foe (List.last pages).Narration world item.Input acts CancellationToken.None).GetAwaiter().GetResult()

    Dangers.obeyed settled, calls |> List.filter (fun call -> call.Agent = "obeycheck") |> List.length

let rows =
    [ for repeat in 1..repeats do
          for item in read<Item list> items do
              let isAnswer, calls = ask item
              {| Id = item.Id; Kind = item.Kind; Repeat = repeat; Answer = isAnswer; Calls = calls |} ]

File.WriteAllText(out, Json.serialize rows)

for kind, rows in rows |> List.groupBy _.Kind do
    let lines = rows |> List.groupBy _.Id
    let ids want = lines |> List.filter (snd >> want) |> List.map fst |> String.concat " "
    let ever = ids (List.exists _.Answer)
    let each = lines |> List.filter (snd >> List.forall _.Answer) |> List.length
    printfn $"{kind}: {lines.Length} lines; an answer every time {each}; in any repeat: {ever}"

printfn $"calls {rows |> List.sumBy _.Calls}"
