/// #284, offline: if question B had put these things on the ground, what would the hero's later acts with them meet? The long stories'
/// clear losses (docs/design/let-go.md): every later act whose intent names the thing, up to 12 pages on.
///   dotnet fsi spikes/let-go-284/after.fsx
#load "../condition-sources-281/pages.fsx"
open System
open RPGGen.Core
open Pages
let losses =
    [ "20261218-111932-arc-soak-new", "bell-cooperative", 51, "Quarterstaff"
      "20261218-111932-arc-soak-new", "compass-chaotic", 32, "Glowing Fabric Scrap"
      "20261218-111932-arc-soak-new", "compass-chaotic", 52, "Shield"
      "20261218-111932-arc-soak-new", "greyhollow-cooperative", 45, "Shortsword"
      "20261218-111932-arc-soak-new", "greyhollow-cooperative", 49, "Shortsword"
      "20261222-042642-soak32-bell-chaotic", "bell-chaotic", 7, "Silver Locket"
      "20261222-042642-soak32-bell-chaotic", "bell-chaotic", 42, "seaweed rope"
      "20261222-080325-288-head1", "greyhollow-long", 21, "Shortsword"
      "20261222-080325-288-head1", "greyhollow-long", 19, "Shield" ]
let wanted = losses |> List.map (fun (run, _, _, _) -> run) |> Set.ofList
let turns = load wanted.Contains
for run, scenario, page, thing in losses do
    for story in turns |> List.filter (fun turn -> turn.Run = run && turn.Scenario = scenario) |> List.groupBy _.Seed |> List.map snd do
        match story |> List.tryFind (fun turn -> turn.Page.Number = page) with
        | Some turn ->
            match turn.Before.Party |> List.collect (fun who -> World.itemsHeldBy who turn.Before |> List.map (fun item -> who, item)) |> List.tryFind (fun (_, item) -> item.Name = thing) with
            | Some(who, item) ->
                printfn "\n%s s%d p%d %s's %s" scenario turn.Seed page turn.Before.Characters[who].Name thing
                for next in story |> List.filter (fun turn -> turn.Page.Number > page && turn.Page.Number <= page + 12) do
                    for act in next.Page.Actions do
                        if act.Actor = who && (Cues.namesThing act.Intent item || (item.Kind.IsWeapon && Text.RegularExpressions.Regex.IsMatch(act.Intent, "weapon|blade|sword|staff"))) then
                            let at = if next.Before.PartyLocation = turn.Before.PartyLocation then "same place" else "ELSEWHERE"
                            printfn "   p%d [%s] %s ## %s" next.Page.Number at act.Intent next.Page.Input
            | None -> ()
        | None -> ()
