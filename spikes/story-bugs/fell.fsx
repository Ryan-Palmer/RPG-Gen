// #389: what follows a fight in which the whole party fell, in saved runs. No model.
//   dotnet fsi spikes/story-bugs/fell.fsx <runs folder>                    (no model: counts, then the aftermath of each)
//   dotnet fsi spikes/story-bugs/fell.fsx <runs folder> pick               (no model: 20 falls to fell-cases.tsv)
//   dotnet fsi spikes/story-bugs/fell.fsx <runs folder> play <out.jsonl>   (Gemma, through gpu.sh: one page after each)
#load "saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let canAct (world: World) =
    world.Party |> List.choose world.Characters.TryFind |> List.exists Sheet.canAct

let falls =
    [ for story in Saved.stories fsi.CommandLineArgs[1] do
          let turns = Saved.turns story
          for index, turn in List.indexed turns do
              if turn.Page.Events |> List.contains (FightEnded FightEnd.PartyFell) then
                  turn, List.skip (index + 1) turns ]

let dead, down = falls |> List.partition (fun (turn, _) -> World.partyDead turn.After)
printfn $"falls {falls.Length} in {falls |> List.distinctBy (fun (turn, _) -> turn.Run, turn.Story) |> List.length} stories; everybody dead {dead.Length}"

let still =
    down
    |> List.filter (fun (_, later) -> not later.IsEmpty)
    |> List.map (fun (turn, later) ->
        let pages = later |> List.takeWhile (fun next -> not (canAct next.After)) |> List.length
        turn, pages, pages = later.Length)

printfn $"some alive with a page after: {still.Length}; pages until somebody can act (0 = the next page):"
for pages, group in still |> List.countBy (fun (_, pages, never) -> min pages 5, never) |> List.sort do printfn $"  {pages}: {group}"

/// Alive, here and no foe of the fight: could tend the party.
let foesOf (turn: Saved.Turn) =
    turn.Before.Combat |> Option.map _.Order |> Option.defaultValue [] |> List.filter (fun c -> c.Side = FoeSide) |> List.map _.Id

let kinds =
    [ for turn, _ in down do
          let foes = foesOf turn |> List.choose turn.After.Characters.TryFind |> List.filter (fun foe -> foe.Life = Alive && foe.Location = turn.After.PartyLocation)
          let friends =
              World.present turn.After
              |> List.filter (fun p -> p.Life = Alive && not (List.contains p.Id turn.After.Party) && p.Attitude <> Hostile)
          let temper = foes |> List.map (fun foe -> $"%A{Srd.temperament foe.StatBlock}") |> List.distinct |> List.sort |> String.concat "+"
          temper, not friends.IsEmpty ]

for kind, count in kinds |> List.countBy id |> List.sortByDescending snd do printfn $"  {kind}: {count}"

// The aftermath code makes of each (Aftermath.fs), on the page after the fall.
let made =
    [ for turn, later in down do
          let seed = Rng.scenarioSeed (turn.Story.Split('/')[0]) (int (turn.Story.Split('/')[1]))
          let seen = PlayersView.seen (turn.Earlier @ [ turn.Page ]) "" turn.After
          let shows = PlayersView.showsExit seen turn.After.PartyLocation
          turn, later, seed, Aftermath.after shows seed (turn.Page.Number + 1) turn.After ]

let kindOf (aftermath: Aftermath.Aftermath option) =
    match aftermath with
    | None -> "none"
    | Some { Kind = Aftermath.Kind.Robbed _ } -> "robbed"
    | Some { Kind = Aftermath.Kind.LeftForDead _ } -> "left"
    | Some { Kind = Aftermath.Kind.Captured } -> "captured"
    | Some { Kind = Aftermath.Kind.AllDied } -> "died"

let after (turn: Saved.Turn) (aftermath: Aftermath.Aftermath option) =
    Evolve.fold turn.After (aftermath |> Option.map _.Events |> Option.defaultValue [])

for kind, group in made |> List.groupBy (fun (_, _, _, aftermath) -> kindOf aftermath) do
    let able = group |> List.filter (fun (turn, _, _, aftermath) -> canAct (after turn aftermath)) |> List.length
    let broken = group |> List.sumBy (fun (turn, _, _, aftermath) -> (Invariants.check turn.After (after turn aftermath)).Length)
    printfn $"aftermath {kind}: {group.Length}; somebody can act {able}; broken invariants {broken}"

// The second set of 20. The first (fell-cases.tsv) was read on 24 December and is spent.
let cases = Path.Combine(__SOURCE_DIRECTORY__, "fell-cases-2.tsv")
let spent = Path.Combine(__SOURCE_DIRECTORY__, "fell-cases.tsv") |> File.ReadAllLines |> Set.ofArray
let line (turn: Saved.Turn) = String.Join("\t", turn.Run, turn.Story, turn.Page.Number)
let read = made |> List.filter (fun (turn, _, _, _) -> spent.Contains(line turn))

/// The same words in the same story name are one saved story played on from the same page: one of them only.
let words (turn: Saved.Turn, later: Saved.Turn list, _, _) =
    turn.Story, later |> List.tryHead |> Option.map _.Page.Input

type Told =
    { Case: string
      Kind: string
      Foes: string
      Way: string
      Taken: string
      Heroes: string
      Input: string
      Beat: string
      Page: string }

match List.ofArray fsi.CommandLineArgs |> List.skip 2 with
| [ "pick" ] ->
    // The player's words are those of the page that followed in the saved story, written with the party down.
    let from kind count =
        made
        |> List.filter (fun (_, later, _, aftermath) -> kindOf aftermath = kind && not later.IsEmpty)
        |> List.filter (fun case -> not (read |> List.exists (fun old -> words old = words case)))
        |> List.distinctBy words
        |> fun left ->
            printfn $"{kind}: {left.Length} unread"
            left |> List.randomSampleWith (Random 3892) (min count left.Length)

    File.WriteAllLines(
        cases,
        from "robbed" 8 @ from "left" 6 @ from "captured" 6
        |> List.map (fun (turn, _, _, _) -> String.Join("\t", turn.Run, turn.Story, turn.Page.Number))
    )
| [ "kinds" ] ->
    for line in File.ReadAllLines cases do
        let turn, _, _, aftermath =
            made |> List.find (fun (turn, _, _, _) -> String.Join("\t", turn.Run, turn.Story, turn.Page.Number) = line)

        printfn $"case {kindOf aftermath}; ways out {turn.After.Locations[turn.After.PartyLocation].Exits.Length}"
| [ "play"; out ] ->
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

    for line in File.ReadAllLines cases do
        let turn, later, seed, aftermath =
            made |> List.find (fun (turn, _, _, _) -> String.Join("\t", turn.Run, turn.Story, turn.Page.Number) = line)

        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = turn.Story
              Title = turn.After.Bible.Title
              Seed = seed
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        let input = later.Head.Page.Input

        match (Pipeline.turn engine header (turn.Earlier @ [ turn.Page ]) input ignore CancellationToken.None).Result with
        | Ok page ->
            let names items = String.concat ", " items

            let told =
                { Case = line
                  Kind = kindOf aftermath
                  Foes = aftermath.Value.Foes |> List.map _.Name |> names
                  Way =
                    match aftermath.Value.Kind with
                    | Aftermath.Kind.Robbed way
                    | Aftermath.Kind.LeftForDead(Some way) -> way.Label
                    | _ -> ""
                  Taken = aftermath.Value.Taken |> List.map _.Name |> names
                  Heroes =
                    let after = after turn aftermath

                    after.Party
                    |> List.map (fun id ->
                        let hero = after.Characters[id]
                        let state = if hero.Life = Dead then "dead" elif Sheet.canAct hero then "awake" else "alive, not awake"
                        $"{hero.Name} {state}")
                    |> names
                  Input = input
                  Beat = page.Beat
                  Page = page.Narration }

            File.AppendAllText(out, Json.serialize told + "\n")
        | Error error -> printfn $"{line}: {error}"
| _ -> ()
