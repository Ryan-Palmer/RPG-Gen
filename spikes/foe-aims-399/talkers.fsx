/// #399, the second play test: ten new fights with a foe who can talk and two spares, cut from saved runs (no model).
///   dotnet fsi spikes/foe-aims-399/talkers.fsx   -> evals/scenarios/rounds-talk-1 and -2, six each. Prints names and counts, no story text.
/// None starts where a fight of an earlier #399 set starts, or on a page that `foes`, `foes-2`, `tune` or `robbers` holds. The
/// order is a hash's. Each replays the saved words of three rounds at most, or until the fight ends. Fights 11 and 12 are spares, in
/// this order, for a fight that never begins in the new build.
#load "sets.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Sets

let scenarioSets = [ "rounds-aims"; "rounds-aims-four"; "rounds-aims-tune"; "rounds-rob"; "rounds-3"; "rounds-4" ]

let spent =
    let ofScenarios =
        scenarioSets
        |> List.collect (fun set -> Runner.loadScenarios (Path.Combine(root, "evals", "scenarios", set)))
        |> List.choose _.From
        |> List.map (fun from -> from.Scenario, from.Seed, from.Page)

    let ofItems =
        [ "tune"; "foes"; "robbers"; "foes-2" ]
        |> List.collect Items.load
        |> List.map (fun item -> item.Scenario, item.Seed, item.Page)

    Set.ofList (ofScenarios @ ofItems)

let spentPages =
    stories
    |> List.collect (fun story -> story.Pages |> List.filter (fun page -> spent.Contains(story.Scenario, story.Seed, page.Number)) |> List.map _.Narration)
    |> Set.ofList

let hash (text: string) =
    Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes("399-talk " + text)) |> Convert.ToHexString

let found =
    [ for story in stories do
          for index, (page, next) in story.Pages |> List.pairwise |> List.indexed do
              let world, after = story.Worlds[index], story.Worlds[index + 1]

              if next.Round = Some 1 && not (spentPages.Contains page.Narration) then
                  let foes =
                      world.Combat
                      |> Option.orElse (next.Events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))
                      |> Option.map (fun fight -> fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map (fun one -> after.Characters[one.Id]))
                      |> Option.defaultValue []

                  // The words of the fight's own rounds.
                  let script = next :: (story.Pages |> List.skip (index + 2) |> List.takeWhile (fun later -> later.Round |> Option.exists (fun round -> round > 1))) |> List.map _.Input |> List.truncate 3

                  if world.Party.Length = 2 && foes |> List.exists (fun foe -> Srd.talks foe.StatBlock) then
                      story, page, foes, script ]
    |> List.distinctBy (fun (_, page, _, _) -> page.Narration)
    |> List.sortBy (fun (_, page, _, _) -> hash page.Narration)

printfn "%d fights to choose from" found.Length

let names (foes: Character list) = foes |> List.map _.Name |> Set.ofList

let picked =
    found
    |> List.fold (fun kept (story, page, foes, script) ->
        let isLike (other: Story, _, others, _) = (other.Scenario, other.Seed) = (story.Scenario, story.Seed) || not (Set.intersect (names others) (names foes)).IsEmpty
        if List.length kept = 12 || kept |> List.exists isLike then kept else kept @ [ story, page, foes, script ]) []

let folder index = Path.Combine(root, "evals", "scenarios", (if index < 6 then "rounds-talk-1" else "rounds-talk-2"))

for index, (story, page, foes, script) in List.indexed picked do
    let title = story.Pages.Head.Events |> List.tryPick (function StoryBegan(bible, _) -> Some bible.Title | _ -> None)
    let opening = Samples.scenarioOpenings |> Map.toList |> List.tryPick (fun (key, spec) -> if Some spec.Bible.Title = title then Some key else None)

    match opening with
    | None -> failwith $"{story.Run} {story.Scenario}: opening not known"
    | Some opening ->
        let name = $"talk-%02d{index + 1}"

        write
            (Path.Combine(folder index, name + ".json"))
            {| from = startOf story.Run story.Scenario story.Seed page.Number
               opening = opening
               script = script
               untilFightEnds = true |}

        printfn "%s: %s, %s, %d words" name opening (foes |> List.map (fun foe -> Option.defaultValue "none" foe.StatBlock) |> String.concat " ") script.Length
