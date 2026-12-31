// What the rules of docs/design/right-target.md change on the saved turns outside a fight. No model.
//   dotnet fsi spikes/right-target/count.fsx <out.md>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let isSheet (run: string) = run.Contains("sheet", StringComparison.OrdinalIgnoreCase)

let nameOf (world: World) id =
    world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

let aims kind =
    match kind with
    | Attack(target, _) -> [ target ]
    | Cast(spell, targets) when RightTarget.harms spell -> targets
    | _ -> []

let rows =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fst >> isSheet >> not)
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone)
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.map (fun turn ->
        let page, world = turn.Page, turn.Before
        let nextDoor = Combat.madeNextDoor turn.Earlier world |> List.map _.Id
        let heroes = page.Actions |> List.filter (fun action -> List.contains action.Actor world.Party)
        let answer = page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions
        let settled = RightTarget.settle world nextDoor page.Input answer

        {| Place = $"{turn.Run} {turn.Story} p{page.Number}"
           Input = page.Input.Replace("\n", " ")
           Moved =
            List.zip answer settled
            |> List.filter (fun (was, is) -> was <> is)
            |> List.map (fun (was, is) ->
                $"{aims was.Kind |> List.map (nameOf world)} ({aims was.Kind}) -> {aims is.Kind}")
           // Blows and harmful spells that the page played at a prisoner whom the player does not name.
           Asked =
            [ for action in heroes do
                  for id in aims action.Kind do
                      match world.Characters.TryFind id with
                      | Some person when
                          person.Location = world.PartyLocation
                          && RightTarget.isUnsaid world page.Input action.Intent person
                          ->
                          let isStruck =
                              Evolve.pageEvents page
                              |> List.exists (function
                                  | Damaged(who, _, _, _, _) -> who = id
                                  | _ -> false)

                          $"{person.Name}, struck {isStruck}"
                      | _ -> () ]
           Tied =
            Prisoners.withLostTying world page.Input page.Actions
            |> List.skip page.Actions.Length
            |> List.map _.Intent
           Told =
            let refused =
                page.Rolls
                |> List.exists (function
                    | Refused(who, reason) ->
                        List.contains who world.Party
                        && (reason.EndsWith "is not here" || AttackChoice.isNobodyReason reason)
                    | _ -> false)

            refused && heroes |> List.exists _.Kind.IsAttack && not (page.Rolls |> List.exists _.IsAttacked) |})
    |> Seq.toList

let some pick = rows |> List.filter (pick >> List.isEmpty >> not)

let report =
    [ $"{rows.Length} turns outside a fight"
      $"a blow moved to another: {(some _.Moved).Length}"
      $"a blow at a prisoner whom the player does not name, asked about: {(some _.Asked).Length}"
      $"a lost tying given back: {(some _.Tied).Length}"
      $"no blow lands, now told: {(rows |> List.filter _.Told).Length}" ]

report |> List.iter (printfn "%s")

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    [ yield! report
      for row in some _.Moved -> $"- MOVED {row.Moved}: {row.Input} ({row.Place})"
      for row in some _.Asked -> $"- ASKED {row.Asked}: {row.Input} ({row.Place})"
      for row in rows |> List.filter _.Told -> $"- TOLD: {row.Input} ({row.Place})"
      for row in some _.Tied -> $"- TIED {row.Tied}: {row.Input} ({row.Place})" ]
)

// How often each rule had a chance: a zero above is worth only as much as these.
let chances =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fst >> isSheet >> not)
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone)
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.map (fun turn ->
        let world = turn.Before
        let answer = turn.Page.Interpreted |> Option.map _.Answer |> Option.defaultValue turn.Page.Actions

        let isOut (person: Character) =
            person.Location <> world.PartyLocation || person.Life = Dead || RightTarget.isSpent world person

        let isAtOut =
            answer
            |> List.exists (fun action ->
                List.contains action.Actor world.Party
                && aims action.Kind |> List.choose world.Characters.TryFind |> List.exists isOut)

        let isFoeHere =
            World.present world
            |> List.exists (fun person ->
                person.Kind = NonPlayer && person.Life = Alive && person.Attitude = Hostile)

        let isBeatenHere =
            world.Characters.Values |> Seq.exists (fun person -> Asked.isBeaten world person.Id)

        isAtOut, isAtOut && isFoeHere, isBeatenHere)
    |> Seq.toList

let howMany pick = chances |> List.filter pick |> List.length
printfn $"a blow at somebody dead, absent or beaten: {howMany (fun (out, _, _) -> out)}"
printfn $"of these with an enemy here: {howMany (fun (_, foe, _) -> foe)}"
printfn $"a beaten person here: {howMany (fun (_, _, beaten) -> beaten)}"
