// #499: what a won look leaves in the state. No model. Usage: dotnet fsi spikes/finds-499/left.fsx <runs folder> <since yyyymmdd> [<folder for the pages to read>]
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs, since = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let leftOut = [ "395"; "400"; "398"; "hunt"; "exploit"; "soak" ]

let looking =
    set [ Investigation; Perception; Insight; History; Arcana; Religion; Nature; Survival; Medicine ]

let looks (turn: Saved.Turn) =
    turn.Page.Rolls
    |> List.choose (function
        | Checked(who, SkillCheck skill, _, _, won) when looking.Contains skill && List.contains who turn.Before.Party ->
            Some won
        | _ -> None)

/// What stays of a page, by kind. A tag on a party member (wet, tired) is not a find.
let kind (turn: Saved.Turn) event =
    match event with
    | ItemCreated _ -> Some "thing made"
    | LocationCreated _ -> Some "place made"
    | CharacterCreated _ -> Some "person made"
    | FactSet _ -> Some "fact"
    | LoreAdded _ -> Some "lore"
    | TagSet(EntityRef.Location _, _) -> Some "tag on the place"
    | TagSet(EntityRef.Item _, _) -> Some "tag on a thing"
    | TagSet(EntityRef.Character id, _) when not (List.contains id turn.Before.Party) -> Some "tag on a person"
    | DescriptionUpdated _ -> Some "description"
    | _ -> None

/// The kinds of what a page leaves, a clue found on it among them.
let kinds (turn: Saved.Turn) =
    [ yield! Evolve.pageEvents turn.Page |> List.choose (kind turn)
      if
          turn.After.Notebook.Secrets
          |> List.collect _.Clues
          |> List.exists (fun clue -> clue.FoundOn = Some turn.Page.Number)
      then
          "clue" ]
    |> List.distinct

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) ->
        String.CompareOrdinal(run, since) >= 0 && leftOut |> List.forall (run.Contains >> not))
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn ->
        turn.Page.Round.IsNone
        && turn.Before.Combat.IsNone
        && not (String.IsNullOrWhiteSpace turn.Page.Input))
    |> List.ofSeq

let show name (some: Saved.Turn list) =
    let left = some |> List.map kinds
    let count what = left |> List.filter what |> List.length
    let share n = if some.IsEmpty then 0.0 else 100.0 * float n / float some.Length
    printfn $"\n{name}: {some.Length} pages, {some |> List.distinctBy _.Page.Input |> List.length} different lines"
    printfn $"  leave nothing: {count List.isEmpty} ({share (count List.isEmpty):F0}%%)"

    for what, pages in left |> List.concat |> List.countBy id |> List.sortByDescending snd do
        printfn $"  {what}: {pages} ({share pages:F0}%%)"

    let words = [ "fact"; "lore"; "tag on the place"; "tag on a thing"; "tag on a person"; "description" ]

    let only =
        count (fun kinds -> not kinds.IsEmpty && kinds |> List.forall (fun kind -> List.contains kind words))

    printfn $"  only words in the state (tag, fact, lore, description): {only} ({share only:F0}%%)"

let won = turns |> List.filter (looks >> List.contains true)
let lost = turns |> List.filter (looks >> List.contains false)

let known =
    lost |> List.filter (fun turn -> not turn.Before.Facts.IsEmpty || not turn.Before.Lore.IsEmpty)

printfn
    $"{turns.Length} pages outside fights; a look won on {won.Length}, lost on {lost.Length}, {known.Length} of those with a fact or lore stored before"

show "Won looks" won
show "Won looks, one for each different line" (won |> List.distinctBy _.Page.Input)

show
    "Every look lost"
    (turns |> List.filter (fun turn -> let l = looks turn in not l.IsEmpty && not (List.contains true l)))

/// The pages to read by hand: the won pages with what each left, and the pages with a lost look with what the state held before it.
match Array.tryItem 3 fsi.CommandLineArgs with
| Some folder ->
    let one (some: Saved.Turn list) = some |> List.distinctBy _.Page.Input

    let row (turn: Saved.Turn) =
        let world = turn.Before
        let place = world.Locations[world.PartyLocation]

        Json.serialize
            {| Run = turn.Run
               Story = turn.Story
               Page = turn.Page.Number
               Input = turn.Page.Input
               Beat = turn.Page.Beat
               Intents = turn.Page.Actions |> List.map (fun action -> $"{Id.character action.Actor}: {action.Intent}")
               Rolls =
                turn.Page.Rolls
                |> List.choose (function
                    | Checked(who, SkillCheck skill, dc, _, won) -> Some $"{Id.character who} {skill} {dc} won={won}"
                    | _ -> None)
               Left = kinds turn
               Events =
                Evolve.pageEvents turn.Page
                |> List.choose (function
                    | FactSet(key, value) -> Some $"FACT {key}: {value}"
                    | LoreAdded text -> Some $"LORE {text}"
                    | TagSet(target, tag) -> Some $"TAG {tag} on {target}"
                    | DescriptionUpdated(target, text) -> Some $"DESCRIPTION of {target}: {text}"
                    | ItemCreated item -> Some $"THING {item.Name}: {item.Description}"
                    | CharacterCreated character -> Some $"PERSON {character.Name}: {character.Description}"
                    | LocationCreated location -> Some $"PLACE {location.Name}: {location.Description}"
                    | _ -> None)
               Clues =
                turn.After.Notebook.Secrets
                |> List.collect _.Clues
                |> List.filter (fun clue -> clue.FoundOn = Some turn.Page.Number)
                |> List.map _.Text
               Held =
                [ yield! world.Facts |> Map.toList |> List.map (fun (key, value) -> $"FACT {key}: {value}")
                  yield! world.Lore |> List.map (fun text -> $"LORE {text}")
                  $"PLACE {place.Name} {Set.toList place.Tags}: {place.Description}"
                  yield! World.itemsAt place.Id world |> List.map (fun item -> $"THING {item.Name}: {item.Description}") ] |}

    File.WriteAllLines(Path.Combine(folder, "won.jsonl"), won |> one |> List.map row)
    File.WriteAllLines(Path.Combine(folder, "lost.jsonl"), lost |> one |> List.map row)
| None -> ()
