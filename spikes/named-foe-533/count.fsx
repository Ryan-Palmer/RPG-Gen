// #533: in a saved fight, an act of a hero that the game aims at one person while its words name another who is here. No model.
// Build first. Usage: dotnet fsi spikes/named-foe-533/count.fsx <runs folder> <sheet.txt>
// Prints counts and ids only; the sheet holds story text and stays in the ignored .run folder.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs

type Act =
    { Turn: Saved.Turn
      Aimed: Character
      Kind: string
      Refused: bool
      Order: PlannedAction
      Foes: Character list
      Outside: Character list }

let aim (kind: ActionKind) =
    match kind with
    | Attack(target, _) -> Some("attack", target)
    | Contest(_, target, _) -> Some("contest", target)
    | Cast(_, [ target ]) -> Some("cast", target)
    | _ -> None

/// How many words of the name the text says.
let said (text: string) (person: Character) =
    let words = Cues.words text
    Cues.namingWords (person.Name.ToLowerInvariant()) |> List.distinct |> List.filter words.Contains |> List.length

let actsOf (turn: Saved.Turn) =
    let world = turn.Before

    let order =
        world.Combat
        |> Option.orElseWith (fun () -> turn.Page.Events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))
        |> Option.map _.Order
        |> Option.defaultValue []

    let isIn (person: Character) = order |> List.exists (fun combatant -> combatant.Id = person.Id)

    let foes, outside =
        World.present world
        |> List.filter (fun person -> person.Life = Alive && not (List.contains person.Id world.Party) && not (person.Tags.Contains "hidden"))
        |> List.partition isIn

    let answered = turn.Page.Interpreted |> Option.map _.Answer |> Option.defaultValue []

    [ for order in turn.Page.Actions do
          if List.contains order.Actor world.Party then
              // A refused act: whom the model had aimed it at.
              let own = answered |> List.filter (fun answer -> answer.Actor = order.Actor)

              let found =
                  match aim order.Kind with
                  | Some found -> Some(found, false)
                  | None when order.Kind.IsImpossible -> own |> List.tryPick (fun answer -> aim answer.Kind) |> Option.map (fun found -> found, true)
                  | None -> None

              match found with
              | Some((kind, target), refused) when world.Characters.ContainsKey target && not (List.contains target world.Party) ->
                  { Turn = turn
                    Aimed = world.Characters[target]
                    Kind = kind
                    Refused = refused
                    Order = order
                    Foes = foes
                    Outside = outside }
              | _ -> () ]

let acts =
    Saved.stories args[1]
    |> Seq.collect Saved.turns
    |> Seq.filter _.Page.Round.IsSome
    |> Seq.collect actsOf
    |> Seq.distinctBy (fun act -> act.Turn.Page.Input, (List.last act.Turn.Earlier).Narration, act.Order.Actor, act.Kind, act.Aimed.Id)
    |> Seq.toList

/// Whom the intent says more of than of the one aimed at, among these.
let better among act =
    let own = said act.Order.Intent act.Aimed
    among |> List.filter (fun (person: Character) -> person.Id <> act.Aimed.Id && said act.Order.Intent person > own)

let several = acts |> List.filter (fun act -> act.Foes.Length > 1)
let inside = several |> List.filter (fun act -> not (better act.Foes act).IsEmpty)
let outside = acts |> List.filter (fun act -> not (better act.Outside act).IsEmpty)
let lines (found: Act list) = found |> List.distinctBy (fun act -> act.Turn.Page.Input, act.Order.Actor)
let scenes (found: Act list) = found |> List.distinctBy (fun act -> act.Aimed.Name, (better (act.Foes @ act.Outside) act).Head.Name)

printfn $"{acts.Length} aimed acts of heroes on different round pages ({acts |> List.filter _.Refused |> List.length} refused); {several.Length} with two or more foes in the fight"
printfn $"words name another foe IN the fight: {inside.Length} acts, {(lines inside).Length} lines"
printfn $"words name somebody here OUTSIDE it: {outside.Length} acts, {(lines outside).Length} lines, {(scenes outside).Length} scenes"

for title, found in [ "IN", inside; "OUT", outside ] do
    for act in lines found do
        let names = better (if title = "IN" then act.Foes else act.Outside) act |> List.map (fun person -> $"{person.Name} ({person.Attitude})") |> String.concat ", "
        printfn $"{title} {act.Turn.Run} {act.Turn.Story} p{act.Turn.Page.Number} {act.Kind} refused={act.Refused} aimed={act.Aimed.Name} named={names}"

/// The lines for the readers: who is there, in a fixed order that does not say who fights, never whom the game chose.
let sheet =
    (lines inside @ lines outside)
    |> List.randomShuffleWith (Random 533)
    |> List.mapi (fun index act ->
        let people = act.Foes @ act.Outside |> List.map _.Name |> List.sort |> String.concat "; "
        let actor = act.Turn.Before.Characters[act.Order.Actor].Name
        let page = (List.last act.Turn.Earlier).Narration
        $"### {index + 1:D2}\nPage before: {page}\nPeople and creatures there besides the heroes: {people}\nThe player writes: {act.Turn.Page.Input}\nHero: {actor}\n", $"{index + 1:D2}\t{act.Turn.Run}\t{act.Turn.Story}\t{act.Turn.Page.Number}\t{act.Kind}\t{act.Aimed.Name}\t{act.Order.Intent}")

File.WriteAllLines(args[2], sheet |> List.map fst)
File.WriteAllLines(args[2] + ".key", sheet |> List.map snd)
