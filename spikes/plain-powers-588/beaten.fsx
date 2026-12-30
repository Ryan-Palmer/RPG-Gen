// #588: every saved blow outside a fight that was refused at a foe the party had beaten, which `AttackChoice.settle` now lets
// land; and the new people with a body's name for somebody here alive. No model. Prints story text: never commit it.
// dotnet fsi spikes/plain-powers-588/beaten.fsx <runs folder>
#load "../story-bugs/saved.fsx"

open RPGGen.Core
open RPGGen.Engine

let turns =
    [ for story in Saved.stories fsi.CommandLineArgs[1] do
          yield! Saved.turns story ]
    |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)

let blows =
    [ for turn in turns do
          for action in turn.Page.Interpreted |> Option.map _.Answer |> Option.defaultValue [] do
              match action.Kind with
              | Attack(target, _) when
                  turn.Before.Combat.IsNone
                  && List.contains action.Actor turn.Before.Party
                  && turn.Before.PaidFoes.Contains target
                  ->
                  match turn.Before.Characters.TryFind target with
                  | Some foe when
                      foe.Life <> Dead && foe.Attitude <> Hostile && foe.Attitude <> Friendly && foe.Location = turn.Before.PartyLocation ->
                      let kept =
                          turn.Page.Actions
                          |> List.filter (fun one -> one.Actor = action.Actor)
                          |> List.map (fun one -> $"%A{one.Kind}".Replace("\n", " "))

                      printfn "%s p%d | %s | %s | %s | %A" turn.Run turn.Page.Number turn.Page.Input action.Intent foe.Name kept
                      foe
                  | _ -> ()
              | _ -> () ]

let bodies =
    [ for turn in turns do
          for event in turn.Page.Events do
              match event with
              | CharacterCreated body when Names.bodyKey body.Name <> Names.nameKey body.Name ->
                  for living in turn.Before.Characters.Values do
                      if
                          living.Life <> Dead
                          && Names.isNamedPerson living.Name
                          && living.Location = body.Location
                          && Names.nameKey living.Name = Names.bodyKey body.Name
                      then
                          printfn "%s p%d | body %s" turn.Run turn.Page.Number body.Name
                          body
              | _ -> () ]

printfn $"{turns.Length} pages; blows at a beaten foe who is not hostile {blows.Length}; bodies of the living {bodies.Length}"
