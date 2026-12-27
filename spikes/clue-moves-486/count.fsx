// What is lost when the holder of a waiting clue dies, goes or turns on the party (#486). No model. Prints no story's words.
//   dotnet fsi spikes/clue-moves-486/count.fsx [from]
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261217"

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= from && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.sort
    |> Array.Parallel.collect (fun run ->
        try
            match RPGGen.Eval.StoryJudge.readStories run with
            | Ok found -> [| for story in found -> $"{Path.GetFileName run} {story.Scenario}/{story.Seed}", List.ofSeq story.Pages |]
            | Error _ -> [||]
        with _ -> [||])
    |> Array.filter (fun (_, pages) -> pages.Length > 6 && pages.Head.Number = 0)
    |> Array.sortByDescending (fun (_, pages) -> pages.Length)
    |> Array.distinctBy (fun (_, pages) -> pages |> List.truncate 3 |> List.map _.Narration)

/// Why this holder cannot give a clue now.
let fate (world: World) site =
    match site with
    | WithPerson id ->
        match World.tryCharacter id world with
        | None -> Some "person not in the world"
        | Some who when who.Life = Dead -> Some "dead"
        | Some who when who.Tags.Contains "fled" -> Some "fled"
        | Some who when who.Attitude = Hostile -> Some "hostile"
        | Some _ -> None
    | OnThing id ->
        match World.tryItem id world with
        | None -> Some "thing not in the world"
        | Some item when item.Tags.Contains "destroyed" -> Some "destroyed"
        | Some _ -> None
    | _ -> None

let ofParty (world: World) site =
    match site with
    | OnThing id -> World.tryItem id world |> Option.bind (World.keeperOf world) |> Option.exists (fun who -> List.contains who world.Party)
    | WithPerson id -> List.contains id world.Party
    | _ -> false

/// The clues that wait: in the notebook, and those the current act's plan still holds. With the beat, if one is behind.
let waiting (world: World) =
    let parked = World.parked world
    let beats = world.Arc |> Option.map _.Beats |> Option.defaultValue []
    let ofBeat truth = beats |> List.tryFind (fun beat -> beat.Lead = truth)

    let notebook =
        [ for secret in Notebook.openSecrets parked world.Notebook do
              for clue in secret.Clues do
                  if clue.FoundOn.IsNone && ofBeat secret.Truth |> Option.forall StoryArc.waiting then
                      (secret.Truth, clue.Text), ("notebook", clue.Site, ofBeat secret.Truth) ]

    let plan =
        [ match world.Arc with
          | Some arc when arc.Closed.IsNone ->
              match StoryArc.current arc with
              | Some act ->
                  for beat in StoryArc.beatsOf act.Number arc do
                      if StoryArc.waiting beat && beat.Opened.IsNone && (StoryArc.secretOf world.Notebook beat).IsNone then
                          for route in beat.Routes do
                              match route.Via |> Option.bind (fun key -> StoryArc.tryCast key arc) |> Option.bind (StoryArc.siteOf world) with
                              | Some site -> (beat.Lead, route.Text), ("plan", site, Some beat)
                              | None -> ()
              | None -> ()
          | _ -> () ]

    Map.ofList (plan @ notebook)

type Loss = { Story: string; Page: int; Left: int; Kind: string; Where: string; Own: bool; Beat: Beat option; Truth: string; Others: int; After: World; Last: World; Offered: bool }

let losses =
    stories
    |> Array.Parallel.collect (fun (name, pages) ->
        let worlds = Pacing.worldsOf pages |> Array.ofList
        let last = Array.last worlds
        [| for index in 1 .. worlds.Length - 1 do
               let was = waiting worlds[index - 1]
               for KeyValue((truth, text), (place, site, beat)) in waiting worlds[index] do
                   match was.TryFind(truth, text), fate worlds[index] site with
                   | Some(_, held, _), Some kind when held = site && (fate worlds[index - 1] site).IsNone ->
                       let others = waiting worlds[index] |> Map.toList |> List.filter (fun ((other, words), (_, site, _)) -> other = truth && words <> text && (fate worlds[index] site).IsNone) |> List.length
                       { Story = name; Page = index; Left = worlds.Length - 1 - index; Kind = kind; Where = place; Own = ofParty worlds[index - 1] site; Beat = beat; Truth = truth; Others = others; After = worlds[index]; Last = last; Offered = false }
                   | _ -> () |])

let mostly count = Seq.countBy id >> Seq.sortByDescending snd >> Seq.truncate count >> List.ofSeq
printfn "%d stories, %d turn pages, from %s" stories.Length (stories |> Array.sumBy (fun (_, pages) -> pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone) |> List.length)) from
printfn "with an act's plan: %d" (stories |> Array.filter (fun (_, pages) -> (Evolve.ofPages pages).Arc.IsSome) |> Array.length)
let held = stories |> Array.Parallel.map (fun (_, pages) -> Pacing.worldsOf pages |> List.collect (waiting >> Map.toList) |> List.distinctBy fst |> List.map (fun (_, (_, site, _)) -> match site with WithPerson _ -> "person" | OnThing _ -> "thing" | AtPlace _ -> "place" | Anywhere _ -> "anywhere")) 
printfn "clues that waited, by holder: %A" (held |> Seq.collect id |> mostly 9)
printfn "holders lost: %d clues in %d stories: %A" losses.Length (losses |> Seq.distinctBy _.Story |> Seq.length) (losses |> Seq.map (fun loss -> loss.Kind, (if loss.Own then "the party's own" else "")) |> mostly 20)

for loss in losses |> Array.filter (fun loss -> not loss.Own) do
    let secret = loss.Last.Notebook.Secrets |> List.tryFind (fun secret -> secret.Truth = loss.Truth)
    let beat = loss.Beat |> Option.bind (fun beat -> loss.Last.Arc |> Option.bind (StoryArc.tryBeat beat.Key))
    let hasPlace = loss.Beat |> Option.bind (fun beat -> loss.After.Arc |> Option.bind (fun arc -> StoryArc.placeNeed arc.Cast beat)) |> Option.isSome
    printfn "%s p%d (+%d) | %s, %s | other clues %d | %s | earned %A | beat %s" loss.Story loss.Page loss.Left loss.Kind loss.Where loss.Others (match loss.Beat with None -> "plotter's" | Some beat when hasPlace -> $"act {beat.Act}, has a place" | Some beat -> $"act {beat.Act}, no place") (secret |> Option.bind _.EarnedOn) (match beat with None -> "-" | Some beat -> $"reached {beat.Reached} lost {beat.Lost}")
