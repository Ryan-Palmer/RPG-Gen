// The played stories of #365 (docs/design/map-acts-build.md section 3c): where each stands, and the sets that play it on. No model.
//   dotnet fsi spikes/act-lands-365/night.fsx state <run folder>...
//   dotnet fsi spikes/act-lands-365/night.fsx on <run folder> <set folder> <turns>     the stories that are not yet 20 pages past the crossing
//   dotnet fsi spikes/act-lands-365/night.fsx typed <run folder> <set folder>          the typed lines: to the land by its name, and back
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> List.ofArray |> List.tail

let stories run =
    match StoryJudge.readStories run with
    | Ok stories -> stories
    | Error error -> failwith error

type Stands = { Last: int; ActEnded: int option; Road: int option; Crossed: int option; Home: string; Next: string option }

let stands (pages: Page list) =
    let upTo number = pages |> List.takeWhile (fun page -> page.Number <= number) |> Evolve.ofPages
    let world = Evolve.ofPages pages
    let home = world.Regions |> List.tryHead
    let next = world.Arc |> Option.bind (fun arc -> arc.Acts |> List.tryFind (fun act -> act.Number = 2)) |> Option.bind _.Land
    let first test = pages |> List.tryFind test |> Option.map _.Number

    // On the way from one land's place to the other's.
    let hasRoad number =
        let world = upTo number
        world.Regions |> List.tryFind (fun region -> Some region.Name = next)
        |> Option.exists (fun region ->
            world.Locations.Values |> Seq.exists (fun place -> not (region.Places.Contains place.Id) && place.Exits |> List.exists (_.To >> region.Places.Contains)))

    { Last = (List.last pages).Number
      ActEnded = first (fun page -> StoryArc.eventsOf page |> List.exists (function ActEnded(1, _) -> true | _ -> false))
      Road = first (fun page -> hasRoad page.Number)
      Crossed = first (fun page -> let world = upTo page.Number in (World.regionOf world.PartyLocation world |> Option.map _.Name) = next && next.IsSome)
      Home = home |> Option.map _.Name |> Option.defaultValue ""
      Next = next }

let from (run: string) scenario seed page =
    $"""  "from": {{ "Run": "{Path.GetFileName(run.TrimEnd('/', '\\'))}", "Scenario": "{scenario}", "Seed": {seed}, "Page": {page} }},"""

let write folder name (lines: string list) =
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, name + ".json"), String.concat "\n" ([ "{" ] @ lines @ [ "}" ]) + "\n")

match args with
| "state" :: runs ->
    for run in runs do
        for story in stories run do
            printfn $"{Path.GetFileName run} {story.Scenario}/{story.Seed} %A{stands story.Pages}"
| [ "on"; run; folder; turns ] ->
    for story in stories run do
        let at = stands story.Pages

        match at.Crossed with
        | Some page when at.Last - page >= 20 -> ()
        | _ ->
            write folder story.Scenario [ from run story.Scenario story.Seed at.Last; $"  \"opening\": \"{story.Scenario}\","; "  \"persona\": \"follower\","; $"  \"turns\": {turns}" ]
            printfn $"{story.Scenario} on from {at.Last}"
| [ "typed"; run; folder ] ->
    for story in stories run do
        let at = stands story.Pages

        match at.Road, at.Next with
        | Some page, Some next ->
            let script =
                [ $"We go to {next}."; "We walk on."; "We look around, and ask somebody here what is going on."; "We tell them what happened before we came here."
                  $"We go back to {at.Home}."; "We walk on."; "We look around, and ask somebody here what is new."; $"We go to {next}." ]
                |> List.map (sprintf "    \"%s\"") |> String.concat ",\n"

            write folder story.Scenario [ from run story.Scenario story.Seed page; $"  \"opening\": \"{story.Scenario}\","; $"  \"script\": [\n{script}\n  ]" ]
            printfn $"{story.Scenario}: typed from {page}, to {next}"
        | _ -> printfn $"{story.Scenario}: no road yet"
| other -> failwith $"%A{other}"
