// How often a page tells of a dangerous creature that the log does not have: the candidates, for readers. No model.
//   dotnet fsi spikes/real-monsters/count.fsx <runs folder> <from, such as 20261227> <out folder>
// Each different page once, off a fight. The texts go to <out> alone, never to the repo.
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs, from, out =
    fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> run >= from)
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone)
    |> List.ofSeq

let isBudget (rejection: Rejection) = rejection.Errors |> List.exists _.StartsWith("over the encounter budget")

/// Those refused for the budget on the page: who, their stat block, and what the page has of them in the end.
let refusedFor (turn: Saved.Turn) =
    (turn.Page.FirstRejected |> Option.defaultValue []) @ turn.Page.Rejected
    |> List.filter isBudget
    |> List.choose (fun rejection ->
        match rejection.Op with
        | CreateCharacter spec -> Some(spec.Name, spec.StatBlock)
        | _ -> None)
    |> List.distinctBy (fst >> Names.nameKey)
    |> List.map (fun (name, block) ->
        let made =
            turn.Page.Events
            |> List.tryPick (function
                | CharacterCreated made when Names.nameKey made.Name = Names.nameKey name -> Some made
                | _ -> None)

        let others =
            turn.Page.Events
            |> List.choose (function
                | CharacterCreated made -> Some made.Name
                | _ -> None)

        let state =
            match made with
            | Some foe when foe.Attitude = Hostile -> "fits"
            | Some _ -> "calmed"
            | None when others.IsEmpty -> "left out"
            | None -> "left out, another made"

        name, block, state)

let isBlow (action: PlannedAction) =
    match action.Kind with
    | Attack _ -> true
    | Cast(SpellId key, _) -> Spells.tryFind key |> Option.exists Spells.harms
    | _ -> false

/// The heroes' blows that the rules refused, with the reason, and those played as a blow at a thing.
let refusedBlows (turn: Saved.Turn) =
    [ for roll in turn.Page.Rolls do
          match roll with
          | Refused(who, why) when List.contains who turn.Before.Party ->
              if
                  why.Contains "nobody here is its target"
                  || why.Contains "no such foe here"
                  || (why.EndsWith "is not here"
                      && turn.Page.Actions |> List.exists (fun act -> act.Actor = who && isBlow act))
              then
                  why
          | _ -> ()
      for action in turn.Page.Actions do
          match action.Kind with
          | Check(AttackChoice.ThingReason, _, _, _, _) -> $"played at a thing: {action.Intent}"
          | _ -> () ]

let hostileHere (world: World) =
    World.present world |> List.exists (fun person -> person.Attitude = Hostile && person.Life = Alive)

let strikes =
    Regex(
        @"\b(creature|beast|monster|thing|horror|tentacles?|claws?|jaws|maw|fangs|mass|entity|shape|wolf|spider|serpent|corpse|skeletal|ghoul|abomination)\b[^.]{0,80}\b(lung\w+|strik\w+|slam\w+|lash\w+|claw\w+|bit(e|es|ing)|snap\w*|charg\w+|leap\w*|swip\w+|attack\w*|grab\w*|seiz\w+|rear\w*|surg\w+|burst\w*)\b",
        RegexOptions.IgnoreCase
    )

let budget = turns |> List.collect (fun turn -> refusedFor turn |> List.map (fun one -> turn, one))
let blows = turns |> List.filter (refusedBlows >> List.isEmpty >> not)

let told =
    turns
    |> List.filter (fun turn ->
        not (hostileHere turn.Before)
        && not (hostileHere turn.After)
        && strikes.IsMatch(Cues.outsideQuotes turn.Page.Narration)
        && (refusedBlows turn).IsEmpty
        && (refusedFor turn).IsEmpty)

printfn "%d different pages off a fight, %d stories" turns.Length (turns |> List.distinctBy (fun turn -> turn.Run, turn.Story) |> List.length)
printfn "refused for the budget: %d on %d pages" budget.Length (budget |> List.distinctBy fst |> List.length)

for state, found in budget |> List.countBy (fun (_, (_, _, state)) -> state) do
    printfn "  %s %d" state found

for block, found in budget |> List.countBy (fun (_, (_, block, _)) -> block) |> List.sortByDescending snd do
    printfn "  block %A %d" block found

printfn "pages with a blow refused for want of a target, or played at a thing: %d" blows.Length
printfn "pages with nobody hostile here and words of a strike by a creature: %d" told.Length

let sheet (kind: string) (index: int) (turn: Saved.Turn) =
    let here (world: World) =
        World.present world
        |> List.filter (fun person -> not (List.contains person.Id world.Party))
        |> List.map (fun person -> $"{person.Name} ({person.Concept}; {person.Attitude}; {person.Life})")
        |> String.concat "; "

    let heroes = turn.Before.Party |> List.map (fun id -> turn.Before.Characters[id].Name) |> String.concat ", "

    let before = turn.Earlier |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

    String.concat
        "\n"
        [ $"=== {kind}-{index} | {turn.Run} | {turn.Story} | page {turn.Page.Number}"
          $"HEROES: {heroes}"
          $"THE PAGE BEFORE: {before}"
          $"THE PLAYER WROTE: {turn.Page.Input}"
          $"THE PAGE: {turn.Page.Narration}"
          $"LISTED HERE, before: {here turn.Before}"
          $"LISTED HERE, after: {here turn.After}"
          "" ]

let sample count items =
    // The same draw on every run: .NET's own string hash is not.
    let key (turn: Saved.Turn) =
        System.Convert.ToHexString(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(turn.Page.Input + turn.Page.Narration)))

    items |> List.sortBy key |> List.truncate count

let write kind items =
    File.WriteAllText(Path.Combine(out, $"{kind}.txt"), items |> List.mapi (sheet kind) |> String.concat "\n")

write "budget" (budget |> List.filter (fun (_, (_, _, state)) -> state <> "fits") |> List.map fst |> List.distinct)
write "blow" blows
write "told" (sample 150 told)

File.WriteAllLines(
    Path.Combine(out, "why.tsv"),
    [ for index, turn in List.indexed blows -> $"""blow-{index}	{refusedBlows turn |> String.concat " | "}""" ]
)

File.WriteAllLines(
    Path.Combine(out, "states.tsv"),
    [ for index, turn in budget |> List.filter (fun (_, (_, _, state)) -> state <> "fits") |> List.map fst |> List.distinct |> List.indexed ->
          $"""budget-{index}	{refusedFor turn |> List.map (fun (name, block, state) -> $"{name}/{block}/{state}") |> String.concat " | "}""" ]
)
