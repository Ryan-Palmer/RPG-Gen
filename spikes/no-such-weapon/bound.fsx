// How often could a rule for "a weapon that nobody has became a punch" act at all? No model. The output holds story text: never commit it.
// dotnet fsi spikes/no-such-weapon/bound.fsx <runs folder> <out.txt>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let turns =
    [ for story in Saved.stories runs do yield! Saved.turns story ]
    |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)

// Every name of the tables, and the short ones a player says.
let names =
    (Srd.weapons |> List.map (_.Name.ToLowerInvariant())) @ [ "bow"; "crossbow"; "sword"; "axe"; "hammer"; "staff"; "knife"; "blade"; "gun" ]

let blows =
    [ for turn in turns do
          for act in turn.Page.Actions do
              match act.Kind, turn.Before.Characters.TryFind act.Actor with
              | Attack(_, weapon), Some hero when List.contains hero.Id turn.Before.Party && not (World.isAnimal hero) -> turn, act, hero, weapon
              | _ -> () ]

let bare = blows |> List.filter (fun (_, _, _, weapon) -> weapon.IsNone)

let named =
    [ for turn, act, hero, _ in bare do
          let words = (Cues.outsideQuotes turn.Page.Input).ToLowerInvariant()
          let own = AttackChoice.offeredWeapons turn.Before hero |> List.map (_.Name.ToLowerInvariant()) |> String.concat " "
          let said = names |> List.filter (fun name -> Cues.hasWord name words && not (own.Contains name))
          if not said.IsEmpty then
              let list = String.concat "," said
              $"{turn.Run} | {hero.Name} has: {own} | said: {list} | {act.Intent} | {turn.Page.Input}" ]

File.WriteAllLines(out, named)
printfn $"{turns.Length} pages, {blows.Length} heroes' blows, {bare.Length} with no weapon, {named.Length} of them where the words name a weapon the hero lacks"
