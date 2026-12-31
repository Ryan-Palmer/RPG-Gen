// Why a page's words did not set out over the long road, on a saved story: dotnet fsi spikes/nights/road.fsx <stories folder> <story> <page> <goal>
#load "../story-bugs/saved.fsx"

open RPGGen.Core
open RPGGen.Engine

// arguments: <stories folder> <story> <page> <goal>
let root, story, number, goal =
    fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], int fsi.CommandLineArgs[3], LocationId fsi.CommandLineArgs[4]

let pages =
    match Store.load (Store.StoriesRoot root) story with
    | Ok story -> story.Pages
    | Error reason -> failwith reason

let earlier = pages |> List.filter (fun page -> page.Number < number)
let page = pages |> List.find (fun page -> page.Number = number)
let start = Evolve.ofPages earlier

let walked =
    page.Events
    |> List.takeWhile (fun event -> event.IsTimeAdvanced || event.IsPartyMoved || event.IsSecondsPassed)

let near = walked |> List.tryFindIndexBack _.IsPartyMoved |> Option.map (fun at -> List.take (at + 1) walked) |> Option.defaultValue []
let world = Evolve.fold start near
printfn "walk %A" near
printfn "from the start: %A" (Road.alone earlier start goal)
printfn "from the walk:  %A" (Road.alone earlier world goal)
printfn "long march: start %A, walk %A" (Road.longMarch earlier start goal) (Road.longMarch earlier world goal)
printfn "barred: %A / %A; stop %A" (Road.barred false earlier start) (Road.barred false earlier world) (Road.holdsAtStop earlier world |> Option.map _.Name)
printfn "over, start world: %A" (PartyMove.overRoad earlier start page.Actions page.Rolls [] None [ MoveParty goal ])
printfn "over, walked:      %A" (PartyMove.overRoad earlier world page.Actions page.Rolls near None [ MoveParty goal ])
printfn "exits %A" (world.Locations[world.PartyLocation].Exits |> List.map (fun e -> e.To, Road.isNear earlier world e.To))
printfn "setOutFor %A walkFor %A" (PartyMove.setOutFor start page.Input) (PartyMove.walkFor earlier start page.Input)
