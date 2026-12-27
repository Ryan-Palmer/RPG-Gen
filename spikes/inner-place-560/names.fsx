// #560: a rule by names alone: a new place whose name is a known place's name and a word for its inside or edge is that place. On every saved new place, entered or not. No model.
//   dotnet fsi spikes/inner-place-560/names.fsx [from]
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261208"
let part = Regex(@"\b(?:interior|inside|within|entrance|doorway|threshold|edge)\b", RegexOptions.IgnoreCase)

let context: Decide.Context =
    { Rng = Rng.seeded 1UL
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

/// The known place that the rules take the new one for, asked of `Decide` itself in the world before the page. Entering, joined as
/// the page joined it where that place was there already; else to the party's place. Without a fight, which would refuse it.
let whole (turn: Saved.Turn) (made: Location) =
    let world = { turn.Before with Combat = None }
    let joint =
        turn.After.Locations.TryFind made.Id
        |> Option.bind (fun place -> place.Exits |> List.tryPick (fun way -> world.Locations.TryFind way.To))
        |> Option.map (fun place -> Id.location place.Id)
        |> Option.defaultValue "here"
    let make = CreateLocation { Name = made.Name; Description = made.Description; Visual = "v"; ConnectTo = Some(Place joint); WayThere = "on"; WayBack = "back"; PartyEntersNow = (turn.After.PartyLocation = made.Id) }
    let _, events, refused = Decide.applyOps context world [ make ]
    if not refused.IsEmpty || events |> List.exists _.IsLocationCreated then None
    else world.Locations.Values |> Seq.tryFind (fun place -> Slug.isInsideOf place.Name made.Name || Slug.isEdgeOf place.Name made.Name)

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let made = [ for turn in turns do for event in turn.Page.Events do match event with LocationCreated place -> turn, place | _ -> () ]
let entered = made |> List.filter (fun (turn, place) -> turn.After.PartyLocation = place.Id)
printfn "%d turn pages; %d places made by a page, %d entered on it; before 24 December: %d entered" turns.Length made.Length entered.Length (entered |> List.filter (fun (turn, _) -> turn.Run < "20261224") |> List.length)
printfn "%d have a word for a part in their name" (made |> List.filter (fun (_, place) -> part.IsMatch place.Name) |> List.length)
let hits = made |> List.filter (fun (turn, place) -> (whole turn place).IsSome)
printfn "the rule speaks on %d, %d of them entered" hits.Length (hits |> List.filter (fun (turn, place) -> turn.After.PartyLocation = place.Id) |> List.length)
for (from, name), some in made |> List.choose (fun (turn, place) -> whole turn place |> Option.map (fun whole -> (whole.Name + (if whole.Id = turn.Before.PartyLocation then "" else " (next door)"), place.Name), turn)) |> List.groupBy fst do
    printfn "%3d  %s > %s | e.g. %s %s p%d" some.Length from name (snd some.Head).Run (snd some.Head).Story (snd some.Head).Page.Number
