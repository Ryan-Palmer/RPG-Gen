/// #535, the fourth set, for the rule that a thrown weapon is back as the next round begins: six fights of two rounds, against foes that last (a foe has 60 hit points) and heroes of level 3, so that
/// what a hero does after a throw is played. Hilde the paladin can smite from level 2.
///   dotnet fsi spikes/thrown-535/fights-4.fsx
/// -> evals/runs/535-starts-4 (ignored): saved pages, with the levels and the hit points as events on the last page;
/// -> evals/scenarios/rounds-throws-4. Prints names and counts, no story text.
/// Round 1: both heroes throw a weapon (one lays hers down). Round 2: each does the thing that is measured. The words are ours.
#load "../foe-aims-399/sets.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Sets

let spent =
    let starts =
        [ "rounds-aims"; "rounds-aims-four"; "rounds-aims-tune"; "rounds-talk-1"; "rounds-talk-2"; "rounds-3"; "rounds-4"; "rounds-last"; "rounds-last-2"; "rounds-throws"; "rounds-throws-2" ]
        |> List.collect (fun set -> Runner.loadScenarios (Path.Combine(root, "evals", "scenarios", set)))
        |> List.choose _.From
        |> List.map (fun from -> from.Scenario, from.Seed, from.Page)
        |> Set.ofList

    stories
    |> List.collect (fun story -> story.Pages |> List.filter (fun page -> starts.Contains(story.Scenario, story.Seed, page.Number)) |> List.map _.Narration)
    |> Set.ofList

/// The last pages of the third set's starts.
let third =
    Images.readSet (Path.Combine(runs, "535-starts", "pages.jsonl")) |> Result.defaultWith failwith |> List.map (fun (_, _, pages) -> (List.last pages).Narration) |> Set.ofList

let hash (text: string) =
    Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes("535-4 " + text)) |> Convert.ToHexString

let weapons (world: World) id =
    world.Items.Values |> Seq.filter (fun item -> item.Holder = HeldBy id && item.Kind.IsWeapon && item.Quantity = 1) |> Seq.toList

let found =
    [ for story in stories do
          for index, (page, next) in story.Pages |> List.pairwise |> List.indexed do
              let world, after = story.Worlds[index], story.Worlds[index + 1]

              if next.Round = Some 1 && not (spent.Contains page.Narration) && not (third.Contains page.Narration) && world.Party.Length = 2 then
                  let foes =
                      after.Combat
                      |> Option.orElse (next.Events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))
                      |> Option.map (fun fight -> fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map (fun one -> after.Characters[one.Id]))
                      |> Option.defaultValue []

                  if not foes.IsEmpty && foes.Length <= 3 && foes |> List.forall (fun foe -> world.Characters.ContainsKey foe.Id && foe.Life = Alive && foe.StatBlock.IsSome && not (List.contains foe.StatBlock.Value [ "ogre"; "brown-bear"; "bandit-captain"; "shadow"; "ghoul"; "giant-spider" ])) && world.Party |> List.forall (fun id -> world.Characters[id].Life = Alive && not (weapons world id).IsEmpty) then
                      story, page, world, foes ]
    |> List.distinctBy (fun (_, page, _, _) -> page.Narration)
    |> List.sortBy (fun (_, page, _, _) -> hash page.Narration)

/// Two starts for each of the three parties, no start and no foe's name twice.
let picked =
    [ "Hilde"; "Ysolde"; "Bram" ]
    |> List.collect (fun hero ->
        found
        |> List.filter (fun (_, _, world, _) ->
            let holds name thing = world.Party |> List.exists (fun id -> world.Characters[id].Name = name && weapons world id |> List.exists (fun item -> item.Name = thing))

            world.Combat.IsNone
            && match hero with
               | "Hilde" -> holds "Hilde" "Warhammer" && holds "Pip" "Shortsword"
               | "Ysolde" -> holds "Ysolde" "Mace" && holds "Fenn" "Dagger"
               | _ -> holds "Bram" "Longsword" && holds "Mira" "Dagger")
        |> List.fold (fun kept (story, page, world, foes) ->
            let isLike (other: Story, _, _, others: Character list) = (other.Scenario, other.Seed) = (story.Scenario, story.Seed) || others.Head.Name = foes.Head.Name
            if List.length kept = 2 || kept |> List.exists isLike then kept else kept @ [ story, page, world, foes ]) [])

let script index foe =
    match index with
    | 0 ->
        [ $"Hilde throws the warhammer at {foe}, and Pip hurls the shortsword at {foe}."
          $"Hilde smites {foe} with all her strength, while Pip snatches up the shortsword and rolls under {foe}'s reach." ]
    | 1 ->
        [ $"Hilde flings the warhammer at {foe}, while Pip shoots at {foe} with the longbow."
          $"Hilde calls on her oath and smites {foe}, while Pip shoots at {foe} again." ]
    | 2 ->
        [ $"Ysolde lays the mace on the ground to show that she means no harm, while Fenn hurls the dagger at {foe}."
          $"Ysolde strikes {foe} with the mace, while Fenn picks up the dagger and scrambles up to higher ground." ]
    | 3 ->
        [ $"Ysolde hurls the mace at {foe}, and Fenn throws the dagger at {foe}."
          $"Ysolde hits {foe}, while Fenn grabs the dagger and shouts at {foe} to yield." ]
    | 4 ->
        [ $"Bram throws the longsword at {foe}, and Mira hurls the dagger at {foe}."
          $"Bram attacks {foe}, while Mira tumbles past {foe}." ]
    | _ ->
        [ $"Mira hurls the dagger at {foe}, and Bram hurls the longsword at {foe}."
          $"Bram swings at {foe}, while Mira stabs {foe} with the dagger." ]

/// Level 3 for the heroes, by the events of play, all in full health; 60 hit points for each foe.
let readied (world: World) (foes: Character list) : Event list =
    [ for id in world.Party do
          let hero = world.Characters[id]
          let points = hero.Hp.Max + 14
          LevelGained(id, 3, { hero.Hp with Current = points; Max = points })
          yield! ClassFeatures.levelUp hero 3
          yield! Spellcasting.levelUp hero 3
      for foe in foes do
          let now = world.Characters[foe.Id]
          LevelGained(foe.Id, now.Level, { now.Hp with Current = 60; Max = 60 }) ]

let starts = "535-starts-4"
let folder = Path.Combine(root, "evals", "scenarios", "rounds-throws-4")
Directory.CreateDirectory folder |> ignore
Directory.CreateDirectory(Path.Combine(runs, starts)) |> ignore
printfn "%d fights to choose from" found.Length

let saved =
    [ for index, (story, page, world, foes) in List.indexed picked do
          let title = story.Pages.Head.Events |> List.tryPick (function StoryBegan(bible, _) -> Some bible.Title | _ -> None)
          let opening = Samples.scenarioOpenings |> Map.toList |> List.pick (fun (key, spec) -> if Some spec.Bible.Title = title then Some key else None)
          let name = $"throw4-%02d{index + 1}"

          write
              (Path.Combine(folder, name + ".json"))
              {| from = startOf starts name 1 page.Number
                 opening = opening
                 script = script index foes.Head.Name
                 untilFightEnds = true |}

          let smites = Evolve.fold world (readied world foes) |> fun ready -> ready.Party |> List.filter (fun id -> Spellcasting.unknownReason ready.Characters[id] (Spells.spells |> List.find (fun spell -> spell.Key = "divine-smite")) |> Option.isNone)
          printfn "%s: %s, %s; can smite %A; from %s %s s%d p%d" name opening (foes |> List.map (fun foe -> foe.StatBlock.Value) |> String.concat " ") smites story.Run story.Scenario story.Seed page.Number

          for old in story.Pages |> List.filter (fun old -> old.Number <= page.Number) do
              let ready = if old.Number = page.Number then { old with Events = old.Events @ readied world foes } else old
              ({ Scenario = name; Seed = 1; Page = ready }: Scorecard.SavedPage) ]

File.WriteAllLines(Path.Combine(runs, starts, "pages.jsonl"), saved |> List.map (fun line -> Json.serialize line))
