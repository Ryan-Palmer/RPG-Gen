// #534: at each difficulty, fights with armed foes come out the same before and after the rule, and how a foe without its first weapon rolls. No model.
#load "../fight-study-357/play.fsx"

open RPGGen.Core
open Play

/// Foes with names of their own: the guard on doubled names refuses "guard 1" beside "guard 0".
let facing (foes: string list) (world: World) =
    let context: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]; AttackedThisPage = Set.empty; Denials = None; MayStopFighting = Set.empty
          RoundPage = false; Budget = Decide.Budget.Unchecked }

    List.zip (List.truncate foes.Length [ "Alder"; "Birch"; "Cedar"; "Dogwood"; "Elder"; "Fern"; "Gorse"; "Hazel" ]) foes
    |> List.fold
        (fun world (name, block) ->
            let after, _, rejected =
                Decide.applyOps
                    context
                    world
                    [ CreateCharacter
                          { Name = name; Pronouns = Some Pronouns.It; Concept = block; Visual = block; Description = block
                            StatBlock = Some block; Attitude = Hostile; Place = Place "here"; Carrying = [] } ]
            if not rejected.IsEmpty then failwithf "%A" rejected
            after)
        world

for difficulty in difficulties do
    let results =
        [ for classes in [ [ "fighter"; "cleric" ]; [ "rogue"; "wizard" ] ] do
              for level in [ 1; 3 ] do
                  let world = party level 1.0 classes
                  for foes in lineUps (budgetOf difficulty world) 2 do
                      let start = facing foes world
                      for seed in 1..10 do play Able (Some difficulty) start (uint64 seed) ]

    printfn "%A: %d fights, lost %.2f%%, rounds %.3f, hit points left %.5f" difficulty results.Length (percent lost results) (average _.Rounds results) (average _.Left results)

let start = withFoes [ "bandit-captain" ] (party 3 1.0 [ "fighter"; "cleric" ])
let foe = (Encounter.foesAt start start.PartyLocation).Head.Id
let taken =
    World.itemsHeldBy foe start |> List.find (fun item -> item.Name = "Scimitar") |> fun item -> Evolve.fold start [ ItemTransferred(item.Id, HeldBy start.Party.Head) ]

for name, world in [ "with its scimitar", start; "without it", taken ] do
    let rolls =
        [ for seed in 1..200 do
              match Combat.playRoundWith (Some StoryDifficulty.Hard) (uint64 seed) 2 world [ (foe, Close) ] [] [] with
              | Some played ->
                  for roll in played.Outcome.Rolls do
                      match roll with
                      | Attacked(who, _, weapon, roll, _, _, _, _) when who = foe -> weapon, string roll.Advantage
                      | _ -> ()
              | None -> () ]
    printfn "%s: %A" name (List.countBy id rolls)
