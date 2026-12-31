// The casts outside a fight in the saved story runs, each played again by this build's rules beside what the page did. No model.
//   dotnet build src/RPGGen.Eval, then: dotnet fsi spikes/read-magic/scan.fsx [first run stamp]
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Line = { Scenario: string; Seed: int; Page: Page }
type Replay = { Key: string; Input: string; Intent: string; Targets: string; Was: string; Now: string }

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261220"
let refusalOf who rolls = rolls |> List.tryPick (function Refused(actor, why) when actor = who -> Some why | _ -> None)

let slotsOf who (world: World) =
    world.Characters[who].Resources
    |> Map.toList
    |> List.filter (fun (pool, _) -> Spellcasting.isSlotPool pool || pool = Features.Pools.favoredEnemy)
    |> List.sumBy (fun (_, pool) -> pool.Current)

let onWhom events =
    events
    |> List.choose (function
        | FeatureStarted(who, { Feature = Spelled _ }) -> Some("on " + Id.character who)
        | Damaged(who, _, _, _, _) -> Some("hurts " + Id.character who)
        | _ -> None)
    |> List.distinct

let replay (world: World) (page: Page) (action: PlannedAction) key targets =
    let now = Mechanics.run (Rng.seeded 7UL) world [ action ]
    let spent = slotsOf action.Actor world - slotsOf action.Actor now.World
    let fight = Combat.partyAttacks 1UL page.Number world [ action ] |> Combat.startingFoes world
    let tell refused events more =
        match refused with
        | Some(why: string) -> "REFUSED " + why
        | None -> String.concat ", " ("cast" :: onWhom events @ more)
    { Key = key
      Input = page.Input
      Intent = action.Intent
      Targets = targets |> List.map Id.character |> String.concat "+"
      Was = tell (refusalOf action.Actor page.Rolls) (Evolve.pageEvents page) []
      Now = tell (refusalOf action.Actor now.Rolls) now.Events [ $"slots {spent}"; (if fight.IsEmpty then "no fight" else "FIGHT") ] }

let castsOn (world: World) (page: Page) =
    if world.Combat.IsSome || page.Round.IsSome || world.Characters.IsEmpty then
        []
    else
        page.Actions
        |> List.choose (fun action ->
            match action.Kind with
            | Cast(SpellId key, targets) when List.contains action.Actor world.Party && (Spells.tryFind key).IsSome ->
                Some(replay world page action key targets)
            | _ -> None)

let read (path: string) =
    File.ReadAllLines path
    |> Array.filter ((<>) "")
    |> Array.choose (fun line -> try Json.deserialize<Line> line |> Result.toOption with _ -> None)

let casts =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> not (run.Contains "blind") && String.Compare(Path.GetFileName run, from) > 0 && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.collect (fun run ->
        read (Path.Combine(run, "pages.jsonl"))
        |> Array.groupBy (fun line -> line.Scenario, line.Seed)
        |> Array.collect (fun (_, lines) ->
            ((Evolve.empty, []), lines)
            ||> Array.fold (fun (world, found) line ->
                let after = try Evolve.fold world (Evolve.pageEvents line.Page) with _ -> world
                after, castsOn world line.Page @ found)
            |> snd
            |> Array.ofList))

let isRefused (told: string) = told.StartsWith "REFUSED"
printfn "%d casts" casts.Length
for (was, now), group in casts |> Array.countBy (fun cast -> isRefused cast.Was, isRefused cast.Now) do
    printfn "  refused then %b, refused now %b: %d" was now group
for cast, count in casts |> Array.countBy id |> Array.sortBy (fun (cast, _) -> isRefused cast.Was = isRefused cast.Now, cast.Key) do
    printfn "\n%dx %s [%s] %s\n   input:  %s\n   intent: %s\n   was: %s\n   now: %s" count cast.Key cast.Targets (if isRefused cast.Was = isRefused cast.Now then "" else "CHANGED") (cast.Input.Replace('\n', ' ')) cast.Intent cast.Was cast.Now
