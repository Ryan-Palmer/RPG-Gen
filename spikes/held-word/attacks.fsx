// Every saved attack made with a weapon the hero holds, put through today's object check with no copied words (then code
// reads the weapon word from the player's text): how many honest attacks would be refused? No model.
//   dotnet fsi spikes/held-word/attacks.fsx <runs folder> <stories folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, stories = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let attempt what fallback work =
    try work ()
    with error ->
        eprintfn "skipped %s: %s" what (error.Message.Split('\n')[0])
        fallback

/// (source, input, actor, thing in hand, refusal today) for each attack with a held thing.
let judged source (world: World) input (answer: PlannedAction list) =
    [ for raw in answer do
          match raw.Kind with
          | Attack(_, Some weapon) ->
              match world.Items.TryFind weapon, world.Characters.TryFind raw.Actor with
              | Some item, Some actor when item.Holder = HeldBy actor.Id ->
                  yield source, input, actor.Name, $"{item.Name} ({item.Kind})".Replace("\n", " "), Objects.checkAction world actor input raw None
              | _ -> ()
          | _ -> () ]

let ofPages source (pages: Page list) =
    pages
    |> List.sortBy _.Number
    |> List.fold
        (fun (world, found) page ->
            let answer = page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions
            let here = if page.Actions.IsEmpty || world.Combat.IsSome then [] else judged $"{source} p{page.Number}" world page.Input answer
            Evolve.fold world page.Events, found @ here)
        (Evolve.empty, [])
    |> snd

let all =
    [ for run in Directory.GetDirectories runs |> Array.sort do
          let path = Path.Combine(run, "pages.jsonl")

          if File.Exists path then
              match attempt run (Error "") (fun () -> Images.readSet path) with
              | Ok read ->
                  for scenario, seed, pages in read do
                      let source = $"{Path.GetFileName run} {scenario}/{seed}"
                      yield! attempt source [] (fun () -> ofPages source pages)
              | Error error -> eprintfn "unread %s: %s" run (error.Split('\n')[0])
      for story in Directory.GetDirectories stories do
          let path = Path.Combine(story, "pages.jsonl")

          if File.Exists path then
              match attempt story (Error "") (fun () -> Jsonl.read<Page> path) with
              | Ok pages -> yield! attempt story [] (fun () -> ofPages $"STORY {Path.GetFileName story}" pages)
              | Error error -> eprintfn "unread %s: %s" story (error.Split('\n')[0]) ]

let distinct = all |> List.distinctBy (fun (_, input, actor, _, _) -> input, actor)
let refused = distinct |> List.filter (fun (_, _, _, _, refusal) -> refusal.IsSome)
printfn "attacks with a held weapon %d, different %d, refused today %d" all.Length distinct.Length refused.Length

for source, input, _, item, refusal in refused do
    printfn "%s | holds %s | %s | %s" refusal.Value item source input
