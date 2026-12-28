// #383, part 2: are the drawn points sound, and who else is still needed by the plan. No model. Build first.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

for line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "foes.tsv")) do
    let cells = line.Trim().Split '\t'
    let file = Path.Combine("evals/scenarios/plan-foes", $"{cells[0]}.json")
    let from = (Text.Json.JsonDocument.Parse(File.ReadAllText file)).RootElement.GetProperty "from"
    let text (name: string) = from.GetProperty(name).GetString()
    let number, seed = from.GetProperty("Page").GetInt32(), from.GetProperty("Seed").GetInt32()

    let story =
        match StoryJudge.readStories (Path.Combine(runs, text "Run")) with
        | Ok found -> found |> List.find (fun story -> story.Scenario = text "Scenario" && story.Seed = seed)
        | Error error -> failwith $"{error}"

    // As Runner.startPages: the last page's plot step is taken again.
    let pages =
        story.Pages
        |> List.filter (fun page -> page.Number <= number)
        |> List.map (fun page -> if page.Number = number then { page with Plotted = None; Arced = None } else page)

    let world = Evolve.ofPages pages
    let named = world.Characters.Values |> Seq.filter (fun one -> one.Name = cells[2] && Dangers.mayThreaten one) |> List.ofSeq

    let asked =
        match Dangers.question pages with
        | Some(Dangers.Threatens foe) -> $"asks about {foe.Name}, of the plan {Dangers.isCast world foe.Id}"
        | other -> $"NOT ASKED ({other.IsSome})"

    let ties =
        [ for foe in named do
              match world.Arc with
              | None -> "no arc"
              | Some arc ->
                  let keys = arc.Cast |> List.filter (fun entry -> StoryArc.entityOf entry = Some(Character foe.Id)) |> List.map _.Key
                  let isOpen (beat: Beat) = beat.Reached.IsNone && beat.Lost.IsNone
                  if arc.Beats |> List.exists (fun beat -> isOpen beat && beat.Routes |> List.exists (fun route -> route.Via |> Option.exists (fun key -> List.contains key keys))) then "ROUTE of an open event"
                  if arc.Acts |> List.exists (fun act -> act.Ended.IsNone && act.Front.Owner |> Option.exists (fun key -> List.contains key keys)) then "OWNER of an open front" ]

    printfn "%s p%d/%d %-20s named %d, fight on %b, %s; %A" cells[0] number (List.last pages).Number cells[2] named.Length world.Combat.IsSome asked ties
