/// #399, the last look before it lands: ten new fights with a foe who can talk and two spares, cut from saved runs (no model).
///   dotnet fsi spikes/foe-aims-399/last.fsx   -> evals/scenarios/rounds-last. Prints names and counts, no story text.
/// First come those whose saved words throw, drop or give a weapon, then a hash's choice. None starts where a fight of an earlier
/// #399 set starts. Hardly any saved words let go of a weapon in the first rounds, so in six fights the first round's are ours (`ours`).
#load "sets.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Sets

let spentPages =
    let starts =
        [ "rounds-aims"; "rounds-aims-four"; "rounds-aims-tune"; "rounds-talk-1"; "rounds-talk-2"; "rounds-3"; "rounds-4" ]
        |> List.collect (fun set -> Runner.loadScenarios (Path.Combine(root, "evals", "scenarios", set)))
        |> List.choose _.From
        |> List.map (fun from -> from.Scenario, from.Seed, from.Page)
        |> Set.ofList

    stories
    |> List.collect (fun story -> story.Pages |> List.filter (fun page -> starts.Contains(story.Scenario, story.Seed, page.Number)) |> List.map _.Narration)
    |> Set.ofList

let hash (text: string) =
    Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes("399-last " + text)) |> Convert.ToHexString

let lets (world: World) (input: string) =
    let words = input.ToLowerInvariant()

    [ "throw"; "hurl"; "toss"; "drop"; "hands "; "gives "; "lays down"; "fling" ] |> List.exists words.Contains
    && world.Items.Values
       |> Seq.exists (fun item ->
           match item.Holder, item.Kind with
           | HeldBy who, Weapon key -> List.contains who world.Party && (words.Contains key || words.Contains(item.Name.ToLowerInvariant()))
           | _ -> false)

let found =
    [ for story in stories do
          for index, (page, next) in story.Pages |> List.pairwise |> List.indexed do
              let world, after = story.Worlds[index], story.Worlds[index + 1]

              if next.Round = Some 1 && not (spentPages.Contains page.Narration) then
                  let foes =
                      after.Combat
                      |> Option.orElse (next.Events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))
                      |> Option.map (fun fight -> fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map (fun one -> after.Characters[one.Id]))
                      |> Option.defaultValue []

                  let script =
                      next :: (story.Pages |> List.skip (index + 2) |> List.takeWhile (fun later -> later.Round |> Option.exists (fun round -> round > 1)))
                      |> List.map _.Input
                      |> List.truncate 3

                  if world.Party.Length = 2 && foes |> List.exists (fun foe -> Srd.talks foe.StatBlock) then
                      story, page, foes, script, script |> List.exists (lets world) ]
    |> List.distinctBy (fun (_, page, _, _, _) -> page.Narration)
    |> List.sortBy (fun (_, page, _, _, letsGo) -> not letsGo, hash page.Narration)

/// The first round's words, written for the weapon mark before any run.
let ours =
    Map.ofList
        [ 1, "Ysolde strikes the knife bandit with her mace, while Fenn throws his dagger at the crossbow bandit."
          2, "Mira lobs her dagger at the Debt Collector, while Bram swings his longsword at the Shadow Pursuer."
          4, "Hilde hurls her warhammer at the Goblin Cutter, while Pip stabs at the Goblin Archer with his shortsword."
          7, "Ysolde drops her mace to show that she means no harm, while Fenn holds his quarterstaff ready."
          8, "We yield. Ysolde and Fenn lay down their weapons."
          9, "Fenn hands his dagger to the Slasher to calm him, while Ysolde swings her mace with both hands." ]

printfn "%d fights to choose from, %d where a hero lets go of a weapon" found.Length (found |> List.filter (fun (_, _, _, _, letsGo) -> letsGo) |> List.length)

let names (foes: Character list) = foes |> List.map _.Name |> Set.ofList

let picked =
    found
    |> List.fold (fun kept (story, page, foes, script, letsGo) ->
        let isLike (other: Story, _, others, _, _) = (other.Scenario, other.Seed) = (story.Scenario, story.Seed) || not (Set.intersect (names others) (names foes)).IsEmpty
        if List.length kept = 12 || kept |> List.exists isLike then kept else kept @ [ story, page, foes, script, letsGo ]) []

let folder = Path.Combine(root, "evals", "scenarios", "rounds-last")
Directory.CreateDirectory folder |> ignore

for index, (story, page, foes, script, letsGo) in List.indexed picked do
    let title = story.Pages.Head.Events |> List.tryPick (function StoryBegan(bible, _) -> Some bible.Title | _ -> None)
    let opening = Samples.scenarioOpenings |> Map.toList |> List.tryPick (fun (key, spec) -> if Some spec.Bible.Title = title then Some key else None)

    match opening with
    | None -> failwith $"{story.Run} {story.Scenario}: opening not known"
    | Some opening ->
        let name = $"last-%02d{index + 1}"

        write
            (Path.Combine(folder, name + ".json"))
            {| from = startOf story.Run story.Scenario story.Seed page.Number
               opening = opening
               script = (match ours.TryFind(index + 1) with Some words -> words :: List.tail script | None -> script)
               untilFightEnds = true |}

        printfn "%s: %s, %s, %d rounds of words, lets go: %b" name opening (foes |> List.map (fun foe -> Option.defaultValue "none" foe.StatBlock) |> String.concat " ") script.Length letsGo
