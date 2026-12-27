/// #535, after the review: eight more fights of two rounds, against foes with 20 hit points or more so that a fight has later rounds.
///   dotnet fsi spikes/thrown-535/fights-2.fsx   -> evals/scenarios/rounds-throws-2. Prints names and counts, no story text.
/// Three throw a weapon in round 1; five do something that only sounds like it. The words are ours.
#load "../foe-aims-399/sets.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Sets

let spent =
    let starts =
        [ "rounds-aims"; "rounds-aims-four"; "rounds-aims-tune"; "rounds-talk-1"; "rounds-talk-2"; "rounds-3"; "rounds-4"; "rounds-last"; "rounds-last-2"; "rounds-throws" ]
        |> List.collect (fun set -> Runner.loadScenarios (Path.Combine(root, "evals", "scenarios", set)))
        |> List.choose _.From
        |> List.map (fun from -> from.Scenario, from.Seed, from.Page)
        |> Set.ofList

    stories
    |> List.collect (fun story -> story.Pages |> List.filter (fun page -> starts.Contains(story.Scenario, story.Seed, page.Number)) |> List.map _.Narration)
    |> Set.ofList

let hash (text: string) =
    Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes("535-2 " + text)) |> Convert.ToHexString

let weapons (world: World) id =
    world.Items.Values |> Seq.filter (fun item -> item.Holder = HeldBy id && item.Kind.IsWeapon && item.Quantity = 1) |> Seq.toList

let found =
    [ for story in stories do
          for index, (page, next) in story.Pages |> List.pairwise |> List.indexed do
              let world, after = story.Worlds[index], story.Worlds[index + 1]

              if next.Round = Some 1 && not (spent.Contains page.Narration) && world.Party.Length = 2 then
                  let foes =
                      after.Combat
                      |> Option.orElse (next.Events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))
                      |> Option.map (fun fight -> fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map (fun one -> after.Characters[one.Id]))
                      |> Option.defaultValue []

                  if (foes |> List.sumBy _.Hp.Current) >= 20 && world.Party |> List.forall (fun id -> world.Characters[id].Life = Alive && not (weapons world id).IsEmpty) then
                      story, page, world, foes ]
    |> List.distinctBy (fun (_, page, _, _) -> page.Narration)
    |> List.sortBy (fun (_, page, _, _) -> hash page.Narration)

let picked =
    found
    |> List.fold (fun kept (story, page, world, foes) ->
        let names (foes: Character list) = foes |> List.map _.Name |> Set.ofList
        let isLike (other: Story, _, _, others) = (other.Scenario, other.Seed) = (story.Scenario, story.Seed) || not (Set.intersect (names others) (names foes)).IsEmpty
        if List.length kept = 8 || kept |> List.exists isLike then kept else kept @ [ story, page, world, foes ]) []

let script index (world: World) (foes: Character list) =
    let name id = world.Characters[id].Name
    let isThrown (item: Item) = match item.Kind with Weapon key -> (Srd.tryWeapon key |> Option.exists (fun data -> List.contains "thrown" data.Properties)) | _ -> false
    let one = world.Party |> List.tryFind (weapons world >> List.exists isThrown) |> Option.defaultValue world.Party[index % 2]
    let other = world.Party |> List.find ((<>) one)
    let gone = weapons world one |> List.sortByDescending isThrown |> List.head |> _.Name.ToLowerInvariant()
    let struck = weapons world other |> List.head |> _.Name.ToLowerInvariant()
    let foe = foes.Head.Name
    let both = $"{name one} and {name other} both attack {foe}."

    let strikes = $"{name other} strikes at {foe} with the {struck}"

    match index with
    // Thrown, then a blow that names no weapon.
    | 0 | 1 -> [ $"{name one} hurls the {gone} at {foe}, while {strikes}."; both ]
    // Thrown, then picked up in an act that does more.
    | 2 -> [ $"{name one} throws the {gone} at {foe}, while {strikes}."; $"{name one} snatches up the {gone} and tumbles past {foe} to get behind them, while {strikes}." ]
    // Nothing of these leaves the hand.
    | 3 | 4 -> [ $"{name one} grabs a rock and hurls it at {foe}, while {strikes}."; $"{name one} strikes at {foe} with the {gone}, and {strikes}." ]
    | 5 -> [ $"{name one} pretends to throw the {gone} at {foe}, while {strikes}."; both ]
    | 6 -> [ $"{name one} throws up the {gone} to parry {foe}, while {strikes}."; both ]
    | _ -> [ $"{name one} tosses the {gone} from hand to hand and grins at {foe}, while {strikes}."; both ]

let folder = Path.Combine(root, "evals", "scenarios", "rounds-throws-2")
Directory.CreateDirectory folder |> ignore
printfn "%d fights to choose from" found.Length

for index, (story, page, world, foes) in List.indexed picked do
    let title = story.Pages.Head.Events |> List.tryPick (function StoryBegan(bible, _) -> Some bible.Title | _ -> None)

    match Samples.scenarioOpenings |> Map.toList |> List.tryPick (fun (key, spec) -> if Some spec.Bible.Title = title then Some key else None) with
    | None -> failwith $"{story.Run} {story.Scenario}: opening not known"
    | Some opening ->
        let name = $"throw2-%02d{index + 1}"
        write
            (Path.Combine(folder, name + ".json"))
            {| from = startOf story.Run story.Scenario story.Seed page.Number
               opening = opening
               script = script index world foes
               untilFightEnds = true |}
        printfn "%s: %s, %s" name opening (foes |> List.map (fun foe -> Option.defaultValue "none" foe.StatBlock) |> String.concat " ")
