// #575: the marks that code can count, for one run of the safe-foes set. No model. Build first.
// dotnet fsi score.fsx <run folder> [<sheet to write for the readers: story text, never commit>]
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1
let scenarios = Path.Combine(__SOURCE_DIRECTORY__, "../../evals/scenarios/safe-foes")

/// The saved page that a scenario is played on from.
let start (scenario: string) =
    use json = Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(scenarios, $"{scenario}.json")))
    json.RootElement.GetProperty("from").GetProperty("Page").GetInt32()

let stories =
    Images.readSet (Path.Combine(args[0], "pages.jsonl"))
    |> function
        | Ok found -> found
        | Error error -> failwith $"{error}"

/// Each new page: the pages up to it, and the world before and after.
let turns =
    [ for scenario, _, pages in stories do
          for count in 2 .. pages.Length do
              let part = List.truncate count pages

              // The start page too: its plot step is played again.
              if (List.last part).Number >= start scenario then
                  let before = Evolve.ofPages (List.truncate (count - 1) part)
                  scenario, part, before, Evolve.ofPages part ]

let isNew (scenario, part: Page list, _, _) = (List.last part).Number > start scenario

let isWaiting (part: Page list) (world: World) =
    StoryArc.isSafe world
    && world.Combat.IsNone
    && (List.last part).Round.IsNone
    && not (Encounter.foesAt world world.PartyLocation |> List.filter Dangers.mayThreaten).IsEmpty

let dead (world: World) = World.heroes world |> List.filter (fun hero -> hero.Life = Dead) |> List.length

printfn "stories %d, pages with the start pages %d; S3 foe stands in a safe place with no fight: %d" stories.Length turns.Length (turns |> List.filter isNew |> List.filter (fun (_, part, _, world) -> isWaiting part world) |> List.length)

let begun =
    [ for scenario, part, before, world in turns do
          match world.Notebook.Danger with
          | Some({ Stage = DangerStage.Warned on } as danger) when on = (List.last part).Number ->
              let wasThere =
                  before.Characters.TryFind danger.Foe
                  |> Option.exists (fun foe -> foe.Location = world.PartyLocation)

              scenario, part, danger.Foe, StoryArc.isSafe world, wasThere
          | _ -> () ]

printfn "dangers begun %d, in a safe place %d (S1), of these not there before %d (S2)" begun.Length (begun |> List.filter (fun (_, _, _, isSafe, _) -> isSafe) |> List.length) (begun |> List.filter (fun (_, _, _, isSafe, wasThere) -> isSafe && not wasThere) |> List.length)

for scenario, part, before, world in turns do
    let page = List.last part
    let strikes = before.Combat.IsNone && world.Combat.IsSome
    let stage = world.Notebook.Danger |> Option.map _.Stage
    printfn "  %s p%d safe %b waiting %b stage %A fight begins %b round %A dead %d" scenario page.Number (StoryArc.isSafe world) (isWaiting part world) stage strikes page.Round (dead world - dead before)

if args.Length > 1 then
    File.WriteAllLines(
        args[1],
        [ for scenario, part, foe, isSafe, _ in begun do
              if isSafe then
                  let name = (Evolve.ofPages part).Characters[foe].Name
                  let _, _, pages = stories |> List.find (fun (one, _, _) -> one = scenario)
                  let on = (List.last part).Number
                  yield $"\n######## CASE {scenario}, THE PAGE is {on}, the foe: {name}"

                  for page in pages |> List.filter (fun page -> page.Number >= on - 1 && page.Number <= on + 3) do
                      yield $"\n--- page {page.Number}\nThe player wrote: {page.Input}\n\n{page.Narration}" ]
    )
