// #533, second look: in a fight with two or more standing foes, whom an act falls on beside what the words say, with the
// acts that have no target of their own (checks: `Edges.aimedAt`), and words that number or point ("the second", "the other").
// No model. Build first. dotnet fsi spikes/named-foe-533/numbered.fsx <runs folder> <out.json>
// Prints counts and ids; the lines go to the ignored file.
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let pointing =
    Regex(@"\b(first|second|third|fourth|other|others|another|next|remaining|last|nearest|closest|farthest|furthest|left|right|rear|two|2)\b", RegexOptions.IgnoreCase)

let named (text: string) (foes: Character list) =
    foes |> List.filter (fun foe -> Cues.namesSomeone foe.Name (Id.character foe.Id) text)

let said (text: string) (person: Character) =
    let words = Cues.words text
    Cues.namingWords (person.Name.ToLowerInvariant()) |> List.distinct |> List.filter words.Contains |> List.length

let acts =
    Saved.stories fsi.CommandLineArgs[1]
    |> Seq.collect Saved.turns
    |> Seq.filter _.Page.Round.IsSome
    |> Seq.collect (fun turn ->
        let world = turn.Before
        let fight = world.Combat |> Option.orElseWith (fun () -> turn.Page.Events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))

        match fight with
        | None -> []
        | Some fight ->
            // As the fight stands when the round begins.
            let inFight = { world with Combat = Some fight }
            let ids = Edges.foes inFight fight
            let foes = ids |> List.choose world.Characters.TryFind

            [ if foes.Length > 1 then
                  for act in turn.Page.Actions do
                      if List.contains act.Actor world.Party then
                          let aimed =
                              match act.Kind with
                              | Attack(target, _) -> Some("attack", target)
                              | Contest(SkillCheck Stealth, _, _) -> None
                              | Contest(_, target, _) -> Some("contest", target)
                              | Cast(_, [ target ]) -> Some("cast", target)
                              | UseFeature(_, Some target) -> Some("feature", target)
                              | Check _ -> Edges.asked None inFight ids act |> Option.map (fun (_, foe) -> "check", foe.Id)
                              | _ -> None

                          match aimed |> Option.bind (fun (kind, target) -> foes |> List.tryFind (fun foe -> foe.Id = target) |> Option.map (fun foe -> kind, foe)) with
                          | Some(kind, target) -> turn, act, kind, target, foes
                          | None -> () ])
    |> Seq.distinctBy (fun (turn, act, kind, target, _) -> turn.Page.Input, (List.last turn.Earlier).Narration, act.Actor, kind, target.Id)
    |> List.ofSeq

let rows =
    [ for turn, act, kind, target, foes in acts do
          let others = foes |> List.filter (fun foe -> foe.Id <> target.Id)
          let own = said act.Intent target
          {| Run = turn.Run; Story = turn.Story; Page = turn.Page.Number; Kind = kind; Hero = turn.Before.Characters[act.Actor].Name
             Aimed = target.Name; AimedId = Id.character target.Id
             Foes = foes |> List.map (fun foe -> {| Name = foe.Name; Id = Id.character foe.Id; Look = foe.Visual |})
             Twins = foes |> List.countBy (_.Name >> Names.nameKey) |> List.exists (fun (_, many) -> many > 1)
             NamedInIntent = named act.Intent foes |> List.map (_.Id >> Id.character)
             NamedInInput = named turn.Page.Input foes |> List.map (_.Id >> Id.character)
             IntentOther = others |> List.exists (fun foe -> said act.Intent foe > own)
             InputOther = others |> List.exists (fun foe -> said turn.Page.Input foe > said turn.Page.Input target)
             PointsIntent = [ for found in pointing.Matches act.Intent -> found.Value.ToLowerInvariant() ]
             PointsInput = [ for found in pointing.Matches turn.Page.Input -> found.Value.ToLowerInvariant() ]
             Intent = act.Intent; Input = turn.Page.Input; Before = (List.last turn.Earlier).Narration |} ]

printfn $"{rows.Length} different acts of heroes that fall on a foe, two or more foes standing"

for kind, found in rows |> List.groupBy _.Kind do
    let many test = found |> List.filter test |> List.length
    printfn $"{kind}: {found.Length}; the act names its foe {many (fun row -> List.contains row.AimedId row.NamedInIntent)}; names nobody {many _.NamedInIntent.IsEmpty}; names another more {many _.IntentOther}; the player's line names another more {many _.InputOther}; a pointing word in the act {many (fun row -> not row.PointsIntent.IsEmpty)}, in the line {many (fun row -> not row.PointsInput.IsEmpty)}; foes of one name {many _.Twins}"

File.WriteAllText(fsi.CommandLineArgs[2], Json.serialize rows)
