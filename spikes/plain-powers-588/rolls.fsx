// #588, faults 33 and 34: over every saved page, the checks that `Mechanics.settlePotion` frees of a roll, the refusals of a
// spell the hero knows, and the Persuasion checks beside somebody who owes the party a reward. No model. Prints story text:
// never commit it. dotnet fsi spikes/plain-powers-588/rolls.fsx <runs folder>
#load "../story-bugs/saved.fsx"

open RPGGen.Core
open RPGGen.Engine

let turns =
    [ for story in Saved.stories fsi.CommandLineArgs[1] do
          yield! Saved.turns story ]
    |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)

let found =
    [ for turn in turns do
          for action in turn.Page.Interpreted |> Option.map _.Answer |> Option.defaultValue [] do
              let world = turn.Before
              let isHero = List.contains action.Actor world.Party

              let isDenied reason =
                  let known =
                      world.Characters.TryFind action.Actor |> Option.bind _.Spells |> Option.defaultValue Set.empty

                  world.Combat.IsNone
                  && not (
                      Set.intersectMany
                          [ known; Spellcasting.namedSpells reason; Spellcasting.namedSpells turn.Page.Input ]
                  )
                      .IsEmpty

              let owes =
                  world.Promises
                  |> List.exists (fun promise ->
                      promise.Open
                      && world.Characters.TryFind promise.From |> Option.exists (fun one -> one.Location = world.PartyLocation))

              match action.Kind with
              | _ when isHero && Mechanics.settlePotion world turn.Page.Input action <> action -> "potion", turn, action
              | Impossible reason when isHero && isDenied reason -> "denied", turn, action
              | Check(_, SkillCheck Persuasion, Easy, _, _) when isHero && world.Combat.IsNone && owes -> "owed", turn, action
              | _ -> () ]

for kind, rows in found |> List.groupBy (fun (kind, _, _) -> kind) do
    printfn "== %s %d of %d pages" kind rows.Length turns.Length

    for _, turn, action in rows |> List.truncate 22 do
        let kind = ($"%A{action.Kind}".Replace("\n", " "))
        printfn "  %s | %s | %s" turn.Page.Input action.Intent kind[.. min 110 (kind.Length - 1)]
