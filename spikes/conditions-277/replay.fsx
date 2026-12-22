/// #277, offline: how long heroes stay Poisoned or Frightened in saved eval stories, under today's rule and under each
/// candidate rule of docs/design/conditions.md §8. It re-reads each page's accepted AddCondition and RemoveCondition
/// ops against the page's saved clock. It cannot show how a story would have gone on once a condition ended.
///   dotnet fsi spikes/conditions-277/replay.fsx [name part ...]    (none: every eval run since 11 Dec)
/// Build src/RPGGen.Eval first. The rules are written out here, not called from Core, so the numbers stay the same
/// after a rule lands.
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = @"I:\Repos\RPGGen\evals\runs"
let parts = fsi.CommandLineArgs |> Array.skip 1

let poison =
    Regex(@"\b(poison|venom|toxi|spore|fume|gas\b|miasma|acrid|caustic|noxious|sting|bite|bitten|fung|drug|vapou?r|sludge|foul|stench|rot)", RegexOptions.IgnoreCase)

let fear = Regex(@"\b(fear|fright|terror|terrif|dread|panic|afraid|horror|scare)", RegexOptions.IgnoreCase)

/// The page has a word for the condition: approximate.
let backed (page: Page) condition =
    (if condition = Condition.Poisoned then poison else fear).IsMatch(page.Beat + " " + page.Narration)

let watched = [ Condition.Poisoned; Condition.Frightened ]

/// The minutes code gives when the model gives none (`Clock.conditionSpan`).
let usualMinutes condition = if condition = Condition.Poisoned then 60 else 1

/// When a condition ends: a minute of the clock, or None (a spell's, or a round timer's).
type Until = int option

type Rule =
    { Name: string
      /// A re-add moves the end if it gives a later one.
      Extends: bool
      /// A rest ends it.
      RestEnds: bool
      /// The most minutes it can last.
      Longest: Condition -> int }

let endless _ = System.Int32.MaxValue

let today = { Name = "today"; Extends = true; RestEnds = false; Longest = endless }
let ruleA = { today with Name = "A no later end"; Extends = false }
let ruleB = { today with Name = "B rest ends them"; RestEnds = true }

let ruleC =
    { ruleA with
        Name = "C A + Frightened 1 min"
        Longest = fun condition -> if condition = Condition.Frightened then 1 else System.Int32.MaxValue }

let ruleD =
    { ruleA with
        Name = "D C + Poisoned 10 min"
        Longest = fun condition -> if condition = Condition.Frightened then 1 else 10 }

let rules = [ today; ruleA; ruleB; ruleC; ruleD ]

/// An accepted AddCondition for a hero outside a fight.
type Give =
    { Page: int
      Who: CharacterId
      Condition: Condition
      Backed: bool
      Had: bool
      /// It gave a later end than the running one.
      Later: bool
      /// The minutes asked for, and the end the hero had before, if they had it.
      Minutes: int option
      Running: Until option
      Ends: Until }

type Step =
    { Page: Page
      Before: World
      After: World
      InFight: bool
      /// The conditions as the rule has them, before the page and at its end.
      Held: Map<CharacterId * Condition, Until>
      Left: Map<CharacterId * Condition, Until>
      Gives: Give list }

let held condition who (world: World) =
    World.tryCharacter who world |> Option.bind (_.Conditions.TryFind(condition))

let spellHolds (world: World) who condition =
    world.Characters.Values
    |> Seq.exists (fun caster ->
        caster.Concentration
        |> Option.exists (fun spell -> spell.Holds |> List.contains { Bearer = who; Effect = condition }))

let expire (clock: int) (state: Map<CharacterId * Condition, Until>) =
    state |> Map.filter (fun _ until -> until |> Option.forall (fun ends -> ends > clock))

let minute (until: GameTime option) = until |> Option.map World.minutes

let rested (page: Page) =
    page.Actions |> List.exists _.Kind.IsTakeRest

/// One page under a rule.
let play (rule: Rule) (world: World, state: Map<CharacterId * Condition, Until>, steps: Step list) (page: Page) =
    let events = Evolve.pageEvents page
    let after = Evolve.fold world events
    let inFight = page.Round.IsSome || world.Combat.IsSome || after.Combat.IsSome
    let rejected = page.Rejected |> List.map _.Op

    let ops =
        page.Requested
        |> List.filter (fun op -> not (List.contains op rejected))
        |> List.filter (function
            | AddCondition(_, condition, _)
            | RemoveCondition(_, condition) -> List.contains condition watched
            | _ -> false)

    let asked who condition =
        ops |> List.exists (function AddCondition(target, wanted, _) -> target = who && wanted = condition | _ -> false)

    // The page's events in order: the clock ends what is due, code's own changes are kept, the ops' come after.
    let _, afterEvents =
        ((world, state), events)
        ||> List.fold (fun (world, state) event ->
            let next = Evolve.fold world [ event ]

            let state =
                match event with
                | TimeAdvanced _
                | SecondsPassed _ -> expire (World.minutes next.Clock) state
                | ConditionAdded(who, condition, until) when
                    List.contains condition watched && (inFight || not (asked who condition))
                    ->
                    state |> Map.add (who, condition) (minute until)
                | ConditionTimed(who, condition, until) when state.ContainsKey(who, condition) ->
                    state |> Map.add (who, condition) (Some(World.minutes until))
                | ConditionRemoved(who, condition) ->
                    match held condition who world with
                    // An end the clock brought: the rule's own end decides.
                    | Some(Some(GameTime ends)) when ends <= World.minutes next.Clock -> state
                    | _ -> state |> Map.remove (who, condition)
                | _ -> state

            next, state)

    let afterRest =
        if rule.RestEnds && rested page then
            afterEvents |> Map.filter (fun (_, condition) _ -> not (List.contains condition watched))
        else
            afterEvents

    let left, gives =
        ((afterRest, []), ops)
        ||> List.fold (fun (state, gives) op ->
            match op with
            | AddCondition(who, condition, _) when inFight ->
                // As played: a hero whose condition the rule ended earlier has it again.
                (match state.TryFind(who, condition), held condition who after with
                 | None, Some until -> state |> Map.add (who, condition) (minute until)
                 | _ -> state),
                gives
            | AddCondition(who, condition, minutes) ->
                let given =
                    match minutes with
                    | Some minutes when minutes > 0 -> minutes
                    | _ -> usualMinutes condition

                let ends = World.startMinute after + min given (rule.Longest condition)
                let running = state.TryFind(who, condition)

                let until =
                    match running with
                    | None -> Some ends
                    | Some None when spellHolds after who condition -> None
                    | Some None -> Some ends
                    | Some(Some current) -> Some(if rule.Extends then max current ends else current)

                state |> Map.add (who, condition) until,
                { Page = page.Number
                  Who = who
                  Condition = condition
                  Backed = backed page condition
                  Had = running.IsSome
                  Later = (match running with Some(Some current) -> ends > current | _ -> false)
                  Minutes = minutes
                  Running = running
                  Ends = until }
                :: gives
            | RemoveCondition(who, condition) -> state |> Map.remove (who, condition), gives
            | _ -> state, gives)

    after,
    left,
    { Page = page
      Before = world
      After = after
      InFight = inFight
      Held = state
      Left = left
      Gives = gives |> List.filter (fun give -> after.Party |> List.contains give.Who) }
    :: steps

let replay rule (pages: Page list) =
    let _, _, steps = ((Evolve.empty, Map.empty, []), pages) ||> List.fold (play rule)
    steps |> List.rev |> List.filter (fun step -> step.Page.Number > 0)

let afflicted (party: CharacterId list) (state: Map<CharacterId * Condition, Until>) =
    state.Keys |> Seq.exists (fun (who, condition) -> List.contains who party && List.contains condition watched)

let afflictedPlayed (world: World) =
    world.Party |> List.exists (fun who -> watched |> List.exists (fun condition -> (held condition who world).IsSome))

/// The heroes' checks on turn pages made while Poisoned or Frightened: (success, success on the first die alone).
let badChecks (steps: Step list) =
    [ for step in steps do
          if not step.InFight then
              for roll in step.Page.Rolls do
                  match roll with
                  | Checked(actor, (SkillCheck _ | AbilityCheck _), dc, die, success) when
                      List.contains actor step.Before.Party
                      && watched |> List.exists (fun condition -> step.Held.ContainsKey(actor, condition))
                      ->
                      success, List.head die.Faces + die.Modifier >= dc
                  | _ -> () ]

let stories =
    Directory.GetDirectories runs
    |> Array.filter (fun folder ->
        let name = Path.GetFileName folder

        File.Exists(Path.Combine(folder, "pages.jsonl"))
        && (if parts.Length = 0 then
                name >= "20261211"
            else
                parts |> Array.exists name.Contains))
    |> Array.Parallel.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.groupBy (fun line -> line.Scenario, line.Seed)
        |> Array.map (fun (_, lines) ->
            let pages = lines |> Array.map _.Page |> Array.toList |> List.sortBy _.Number
            rules |> List.map (fun rule -> replay rule pages)))
    |> Array.toList

let percent part whole = $"{part} of {whole} ({100.0 * float part / float (max 1 whole):F1}%%)"
let count test list = list |> List.filter test |> List.length
let byRule = rules |> List.mapi (fun index rule -> rule, stories |> List.map (List.item index))
let turns (stories: Step list list) = stories |> List.concat |> List.filter (_.InFight >> not)
let _, asToday = byRule.Head

printfn "%d stories, %d turn pages, %d fight pages" stories.Length (turns asToday).Length ((List.concat asToday).Length - (turns asToday).Length)

let agrees (step: Step) = afflicted step.After.Party step.Left = afflictedPlayed step.After
printfn "\nMark 0, the replay of today's rule agrees with the saved world: %s" (percent (turns asToday |> count agrees) (turns asToday).Length)
printfn "as played, turn pages ending Poisoned or Frightened: %s" (percent (turns asToday |> count (fun step -> afflictedPlayed step.After)) (turns asToday).Length)

for rule, stories in byRule do
    let turns = turns stories
    let ending condition = turns |> count (fun step -> step.Left.Keys |> Seq.exists (fun (who, held) -> held = condition && List.contains who step.After.Party))
    let checks = badChecks (List.concat stories)

    // Poisoned given to a hero without it on a page with a word for it: still on at the next page, ended early.
    let bites =
        [ for steps in stories do
              for step, next in List.pairwise steps do
                  for give in step.Gives do
                      if give.Condition = Condition.Poisoned && give.Backed && not give.Had then
                          next.Held.ContainsKey(give.Who, give.Condition) ]

    printfn "\n%s" rule.Name
    printfn "  turn pages ending Poisoned or Frightened: %s" (percent (turns |> count (fun step -> afflicted step.After.Party step.Left)) turns.Length)
    printfn "    Poisoned %s; Frightened %s" (percent (ending Condition.Poisoned) turns.Length) (percent (ending Condition.Frightened) turns.Length)
    printfn "  checks made with either: %d, passed %s; would pass on the first die: %s" checks.Length (percent (count fst checks) checks.Length) (percent (count snd checks) checks.Length)
    printfn "  new Poisoned with a word for it: %d, still on at the next page: %d" bites.Length (count id bites)
    let gives = turns |> List.collect _.Gives
    for condition in watched do
        let gives = gives |> List.filter (fun give -> give.Condition = condition)
        let again, fresh = gives |> List.partition _.Had
        printfn "  %A given: %d new (%s with no word for it), %d to a hero who has it (%d with a later end, %d of those with a word for it)" condition fresh.Length (percent (fresh |> count (_.Backed >> not)) fresh.Length) again.Length (count _.Later again) (again |> count (fun give -> give.Later && give.Backed))

let fightDiffers =
    byRule
    |> List.map (fun (rule, stories) ->
        rule.Name,
        List.zip (List.concat asToday) (List.concat stories)
        |> count (fun (old, fresh) ->
            // Something a fight page itself changed for a condition both had alike before it.
            old.InFight && old.Held = fresh.Held && old.Left <> fresh.Left))

printfn "\nfight pages that start alike and end differently: %A" fightDiffers

let minutesGiven =
    [ for steps in asToday do
          for step in steps do
              for op in step.Page.Requested do
                  match op with
                  | AddCondition(who, condition, minutes) when List.contains condition watched && List.contains who step.After.Party -> condition, minutes
                  | _ -> () ]

for condition in watched do
    printfn "%A minutes asked: %A" condition (minutesGiven |> List.filter (fst >> (=) condition) |> List.countBy snd |> List.sortByDescending snd |> List.truncate 7)

let rests = asToday |> List.concat |> List.filter (fun step -> rested step.Page && afflicted step.Before.Party step.Held)
printfn "rests taken while Poisoned or Frightened: %d; still so at the page's end: %d" rests.Length (rests |> count (fun step -> afflicted step.After.Party step.Left))

// ---------- after the marks were scored: why the conditions stay (a look, not a mark) ----------

/// A finer check of the replay: the end itself, not only whether the condition is there.
let ends =
    [ for step in turns asToday do
          for who in step.After.Party do
              for condition in watched do
                  let saved = held condition who step.After |> Option.map minute
                  let replayed = step.Left.TryFind(who, condition)
                  if saved.IsSome || replayed.IsSome then saved = replayed ]

printfn "\nends of held conditions that the replay gives exactly: %s" (percent (count id ends) ends.Length)

let medianOf (numbers: int list) =
    match List.sort numbers with
    | [] -> 0
    | sorted -> sorted[sorted.Length / 2]

let clocks = turns asToday |> List.map (fun step -> World.minutes step.After.Clock - World.minutes step.Before.Clock)
printfn "minutes a turn page takes: median %d; under 1 minute on %s" (medianOf clocks) (percent (count ((=) 0) clocks) clocks.Length)

for rule, stories in byRule do
    // Pages after the last time the hero had it ended, for each new give to a hero who had it before.
    let gaps =
        [ for steps in stories do
              for step in steps do
                  for give in step.Gives do
                      if not give.Had then
                          steps
                          |> List.filter (fun earlier -> earlier.Page.Number < step.Page.Number && earlier.Left.ContainsKey(give.Who, give.Condition))
                          |> List.tryLast
                          |> Option.map (fun last -> step.Page.Number - last.Page.Number) ]

    let back = gaps |> List.choose id
    printfn "%s: %d new gives; %d to a hero who had it before; %d of those within 3 pages of its end" rule.Name gaps.Length back.Length (count (fun gap -> gap <= 3) back)

// Rule C covers everyone, not only the heroes, and "no later end" covers every condition: the later ends today's rule
// gave outside a fight that it would not.
let moved =
    [ for steps in asToday do
          for step in steps do
              if not step.InFight then
                  for event in step.Page.Events do
                      match event with
                      | ConditionAdded(who, condition, Some later) ->
                          match held condition who step.Before with
                          // Not one that ended on this page and began again.
                          | Some(Some running) when later > running && running > step.After.Clock ->
                              (condition, (if List.contains who step.Before.Party then "hero" else "other")), World.minutes later - World.minutes running
                          | _ -> ()
                      | _ -> () ]

printfn "\nlater ends given outside a fight, by condition (count, median minutes added):"

for (condition, who), some in moved |> List.groupBy fst |> List.sortByDescending (snd >> List.length) do
    printfn "  %A, %s: %d, %d" condition who some.Length (some |> List.map snd |> medianOf)

// Rule C here against the code that ships: each give outside a fight through `Clock.addCondition`, from the end the replay
// has for the hero.
let _, asC = byRule |> List.find (fun (rule, _) -> rule.Name = ruleC.Name)

let codeAgrees =
    [ for steps in asC do
          for step in steps do
              for give in step.Gives do
                  match World.tryCharacter give.Who step.After with
                  | Some character when give.Running <> Some None && character.Life <> Dead ->
                      let others = character.Conditions.Remove give.Condition

                      let start =
                          { character with
                              Conditions =
                                  match give.Running with
                                  | Some(Some ends) -> others.Add(give.Condition, Some(GameTime ends))
                                  | _ -> others }

                      let world = { step.After with Characters = step.After.Characters.Add(give.Who, start) }
                      let result = Evolve.fold world (Clock.addCondition world start give.Condition give.Minutes)
                      (held give.Condition give.Who result |> Option.map minute) = Some give.Ends
                  | _ -> () ]

printfn "\nrule C, gives where Clock.addCondition gives the same end: %s" (percent (count id codeAgrees) codeAgrees.Length)

// Turn pages under C whose condition began in a fight: held on every page back to a fight page.
let fromFight =
    [ for steps in asC do
          for step in steps do
              if not step.InFight then
                  step.Left.Keys
                  |> Seq.exists (fun key ->
                      List.contains (fst key) step.After.Party
                      && (steps
                          |> List.filter (fun earlier -> earlier.Page.Number <= step.Page.Number)
                          |> List.rev
                          |> List.takeWhile _.Left.ContainsKey(key)
                          |> List.exists _.InFight)) ]

printfn "rule C, turn pages with one that was on in a fight: %s" (percent (count id fromFight) fromFight.Length)

// Mark 3's second half: a new Poisoned with a word for it that was not ended by a cure ends under C no earlier than its time.
let cutShort =
    [ for steps in asC do
          for step in steps do
              for give in step.Gives do
                  if give.Condition = Condition.Poisoned && give.Backed && not give.Had then
                      let given = match give.Minutes with Some minutes when minutes > 0 -> minutes | _ -> usualMinutes give.Condition
                      give.Ends < Some(World.startMinute step.After + given) ]

printfn "rule C, new Poisoned with a word for it that got less than its own time: %s" (percent (count id cutShort) cutShort.Length)
