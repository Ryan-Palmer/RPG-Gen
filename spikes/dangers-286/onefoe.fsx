// #286 offline (no model): one foe of each stat block that attacks first (Combat.ambush) against the three level-1
// starting pairs, by the rules alone. The party swings its weapons at it every round (no spells, no flight): the
// plainest play, so an upper bound. It answers how strong a foe a filled clock may send.
// Usage: dotnet fsi spikes/dangers-286/onefoe.fsx <seeds> <most XP>
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let seeds, most = int fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2]

let weapon =
    Map
        [ "ysolde", "ysolde-mace"
          "fenn", "fenn-dagger"
          "bram", "bram-longsword"
          "mira", "mira-shortsword"
          "pip", "pip-longbow"
          "hilde", "hilde-warhammer" ]

let starts =
    match Images.readSet "I:/Repos/RPGGen/evals/runs/20261221-235419-105-combat-a/pages.jsonl" with
    | Error error -> failwith error
    | Ok set ->
        [ for name, seed, pages in set do
              if seed = 1 then
                  let world = Evolve.fold Evolve.empty (Evolve.pageEvents pages.Head)
                  // The scenario's own foes leave.
                  name, { world with Characters = world.Characters |> Map.filter (fun _ who -> who.Kind = PlayerCharacter || who.Attitude <> Hostile) } ]

let context: Decide.Context =
    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let withFoe (block: string) world =
    let arrival =
        CreateCharacter
            { Name = "The Danger"; Concept = "a danger"; Visual = "a dark shape"; Description = "a dark shape"
              StatBlock = Some block; Attitude = Hostile; Place = Place "here"; Carrying = [] }

    match Decide.applyOps context world [ arrival ] with
    | after, _, [] -> after, (Encounter.foesAt after after.PartyLocation).Head.Id
    | _, _, rejected -> failwith $"%A{rejected}"

let play scenario start foe seed =
    let storySeed = Rng.scenarioSeed scenario seed
    let begun = Evolve.fold start (fst (Combat.ambush storySeed 1 start [ StartFight([ foe ], false, "the danger") ]))

    let rec go round (world: World) last =
        let orders =
            [ for id in world.Party do
                  let who = world.Characters[id]
                  if who.Life = Alive && Sheet.canAct who then
                      { Actor = id; Intent = ""; Kind = Attack(foe, Some(ItemId weapon[Id.character id])) } ]

        match Combat.playRoundWith None storySeed (round + 1) world [] last orders with
        | None -> failwith "no fight"
        | Some played ->
            let after = Evolve.fold world played.Outcome.Events
            let closing = Combat.close after
            let closed = Evolve.fold after closing
            match played.Outcome.Events @ closing |> List.tryPick (function FightEnded ending -> Some ending | _ -> None) with
            | None when round < 20 -> go (round + 1) closed played.Orders
            | ending -> ending, closed.Party |> List.exists (fun id -> closed.Characters[id].Life = Dead)

    go 1 begun []

for block in Srd.statBlocks |> List.filter (fun block -> block.Xp <= most) |> List.sortBy _.Xp do
    let cells =
        starts
        |> List.toArray
        |> Array.Parallel.map (fun (name, start) ->
            let world, foe = withFoe block.Key start
            let results = [ for seed in 101 .. 100 + seeds -> play name world foe seed ]
            let share test = 100 * (results |> List.filter test |> List.length) / seeds
            $"{name}: fell {share (fun (ending, _) -> ending = Some FightEnd.PartyFell)}%%, a death {share snd}%%")

    printfn "%-18s %4d XP  %s" block.Key block.Xp (String.concat "   " cells)
