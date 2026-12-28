// What a double did: for each pair, the later pages on which either of the two is touched by an event, fights, or is named in the story, and where
// both stand when the story ends. No model. Pairs: a tab-separated file of run, story, page, id of the new one, id of the known one.
//   dotnet fsi spikes/second-self/later.fsx <pairs.tsv>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let cut (text: string) = if text.Length > 230 then text.Substring(0, 230) + "..." else text

let cutEvent (event: Event) = cut (Json.serialize event)

for line in File.ReadAllLines fsi.CommandLineArgs[1] do
    let part = line.Split '\t'
    let run, story, number, made, known = part[0], part[1], int part[2], part[3], part[4]

    let pages =
        match StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with
        | Ok found -> (found |> List.find (fun one -> $"{one.Scenario}/{one.Seed}" = story)).Pages
        | Error problem -> failwithf "%A" problem

    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    let last = List.last worlds
    let holds (id: string) (event: Event) = (Json.serialize event).Contains $"\"{id}\""

    let state (world: World) (id: string) =
        match world.Characters.TryFind(CharacterId id) with
        | Some one ->
            let plans =
                (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)
                |> List.exists (fun entry -> StoryArc.entityOf entry = Some(EntityRef.Character one.Id))
            let block = one.StatBlock |> Option.defaultValue "-"
            $"{one.Name} [{id}] {one.Life} {one.Attitude} {block} at {World.placeName world one.Location}" + (if plans then " PLAN'S" else "")
        | None -> $"{id}: not there"

    printfn $"\n=== {run} {story} p{number} of {pages.Length - 1}\n  then: NEW {state worlds[number + 1] made} | KNOWN {state worlds[number + 1] known}\n  end:  NEW {state last made} | KNOWN {state last known}"

    for page in pages |> List.filter (fun page -> page.Number > number) do
        let events = Evolve.pageEvents page
        let fight = events |> List.tryPick (function FightBegan fight -> Some(fight.Order |> List.map (fun one -> Id.character one.Id)) | _ -> None)
        let isNote (event: Event) = event.IsNotebookUpdated || event.IsArcEdited || event.IsFightBegan
        let touched id = events |> List.filter (fun event -> not (isNote event) && holds id event) |> List.map cutEvent |> String.concat "; "
        let one, two = touched made, touched known
        match fight with
        | Some order when List.contains made order || List.contains known order -> printfn $"  p{page.Number} FIGHT new={List.contains made order} known={List.contains known order}"
        | _ -> ()
        if one <> "" then printfn $"  p{page.Number} new:   {one}"
        if two <> "" then printfn $"  p{page.Number} known: {two}"
