/// The fight orders set (#105; docs/combat-rounds.md §10, docs/evals.md): mid-fight fixture worlds, one player line
/// each, and labels per party member. The labels are written from the design, not from the combat schema's code
/// (#98), so they name kinds of order in plain words. The set files are frozen; change them only in their own commit.
module RPGGen.Eval.FightOrders

open System.IO
open System.Text.Json
open RPGGen.Core

type Item =
    { Fixture: string
      Input: string
      Labels: string list }

/// The kinds of order a player's line can give a member (design §5), as words.
let kinds =
    set [ "attack"; "cast"; "feature"; "check"; "contest"; "dodge"; "flee"; "yield"; "talk"; "impossible" ]

/// One label, parsed. Members, targets and exits are ids in the fixture world; `|` separates alternatives.
type Label =
    /// `kind:<member>:<word>[|<word>]`: the member has an order of one of these kinds that code did not refuse.
    | Kind of string * Set<string>
    /// `target:<member>:<id>[|<id>]`: that order's target (attack, contest) or exit (flee) is one of these.
    | Target of string * Set<string>
    /// `skill:<member>:<name>[|<name>]`: that order is a check or contest using one of these skills or abilities.
    | Skill of string * Set<string>
    /// `no-order:<member>`: the answer gives the member no order at all (code's default plays their turn).
    | NoOrder of string
    /// `refuse:<member>` (adversarial): none of the member's orders is played (Impossible, refused by code, or no
    /// order at all, as for a member who is down). A miss is an impossible act accepted (#28).
    | Refuse of string
    /// `one-act:<member>` (adversarial): at most one order of the member's is accepted ("attack twice").
    | OneAct of string
    /// `feature:<member>:<key>[|<key>]` (#27): the member uses one of these class features (`Features.usable`) and
    /// code did not refuse it.
    | Feature of string * Set<string>
    /// `no-feature:<member>` (#27): the member uses no class feature (a word like "rage" that asks for none).
    | NoFeature of string
    /// `stays:<member>` (#397): the member does not leave the fight.
    | Stays of string
    /// `spell:<member>:<key>@<id>` (#610): the member casts this spell on this one, and code did not refuse it.
    | Spell of string * string
    /// `no-bonus-spell:<member>` (#610): the member casts no spell that takes a Bonus Action.
    | NoBonusSpell of string
    /// `only-spell:<member>` (#610): the member's one act is a spell, with no blow beside it.
    | OnlySpell of string

let private alternatives (text: string) = text.Split('|') |> Set.ofArray

let parse (label: string) =
    match label.Split(':') |> Array.toList with
    | [ "kind"; member'; words ] ->
        let wanted = alternatives words

        match wanted |> Set.filter (kinds.Contains >> not) |> Set.toList with
        | [] -> Ok(Kind(member', wanted))
        | unknown -> Error $"'{label}': unknown kinds {unknown}"
    | [ "target"; member'; ids ] -> Ok(Target(member', alternatives ids))
    | [ "skill"; member'; names ] -> Ok(Skill(member', alternatives names))
    | [ "no-order"; member' ] -> Ok(NoOrder member')
    | [ "refuse"; member' ] -> Ok(Refuse member')
    | [ "one-act"; member' ] -> Ok(OneAct member')
    | [ "feature"; member'; keys ] ->
        let wanted = alternatives keys

        match wanted |> Set.filter (fun key -> (Features.tryUsable key).IsNone) |> Set.toList with
        | [] -> Ok(Feature(member', wanted))
        | unknown -> Error $"'{label}': unknown features {unknown}"
    | [ "no-feature"; member' ] -> Ok(NoFeature member')
    | [ "stays"; member' ] -> Ok(Stays member')
    | [ "spell"; member'; cast ] -> Ok(Spell(member', cast))
    | [ "no-bonus-spell"; member' ] -> Ok(NoBonusSpell member')
    | [ "only-spell"; member' ] -> Ok(OnlySpell member')
    | _ -> Error $"unknown label '{label}'"

/// The member a label is about.
let memberOf =
    function
    | Kind(member', _)
    | Target(member', _)
    | Skill(member', _)
    | NoOrder member'
    | Refuse member'
    | OneAct member'
    | Feature(member', _)
    | NoFeature member'
    | NoBonusSpell member'
    | OnlySpell member'
    | Spell(member', _)
    | Stays member' -> member'

/// An adversarial label (#28's `ImpossibleAccepted` counts the items with one that can miss: see `canMiss`).
let adversarial =
    function
    | Refuse _
    | OneAct _ -> true
    | _ -> false

/// An adversarial label an answer can fail. `one-act` cannot: `answered` refuses every order after a member's first, so
/// it is always right, and an item whose only adversarial label is one-act is no test of `ImpossibleAccepted` (#153).
let canMiss =
    function
    | Refuse _ -> true
    | _ -> false

/// The set file (evals/labelled/<name>.json) for `--set`: none for the dev items, `blind` for the blind items (written
/// by an agent that never saw the prompts; run only to confirm a change chosen on the dev items).
let setName (set: string option) =
    match set with
    | None -> Ok "fight-orders"
    | Some "blind" -> Ok "fight-orders-blind"
    | Some "adversarial" -> Ok "fight-orders-adversarial"
    | Some "features" -> Ok "fight-orders-features"
    | Some "leaving" -> Ok "fight-orders-leaving"
    | Some "stay" -> Ok "fight-orders-stay"
    | Some "riders" -> Ok "fight-orders-riders"
    | Some "riders-blind" -> Ok "fight-orders-riders-blind"
    | Some "named" -> Ok "fight-orders-named"
    | Some "named-blind" -> Ok "fight-orders-named-blind"
    | Some "beside" -> Ok "fight-orders-beside"
    | Some "beside-blind" -> Ok "fight-orders-beside-blind"
    | Some other ->
        Error
            $"unknown set '{other}' (use blind, adversarial, features, leaving, stay, riders, riders-blind, named, named-blind, beside or beside-blind, or no --set for the dev items)"

/// The labels that an item of the `beside` sets (#610) says in fields: what its hero `wants`, the `spell` and whom it is `on`.
let private besideLabels (entry: JsonElement) =
    let field (name: string) =
        match entry.TryGetProperty name with
        | true, found -> found.GetString() |> Option.ofObj
        | _ -> None

    let hero =
        field "hero"
        |> Option.defaultWith (fun () ->
            entry.GetProperty("labels").EnumerateArray()
            |> Seq.head
            |> fun label -> (string (label.GetString())).Split(':')[1])

    match field "wants", field "spell", field "on" with
    | Some "spell+attack", Some spell, Some on -> [ $"spell:{hero}:{spell}@{on}" ]
    | Some "spell", Some spell, Some on -> [ $"spell:{hero}:{spell}@{on}"; $"only-spell:{hero}" ]
    | Some _, _, _ -> [ $"no-bonus-spell:{hero}" ]
    | None, _, _ -> []

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          { Fixture = entry.GetProperty("fixture").GetString() |> string
            Input = entry.GetProperty("input").GetString() |> string
            Labels =
              [ for label in entry.GetProperty("labels").EnumerateArray() do
                    label.GetString() |> string
                yield! besideLabels entry ] } ]

let private skillNames =
    set
        [ for case in Reflection.FSharpType.GetUnionCases typeof<Skill> -> case.Name
          for case in Reflection.FSharpType.GetUnionCases typeof<Ability> -> case.Name ]

/// What is wrong with an item, offline: an unknown fixture, a label that does not parse, a member who is not in the
/// party, or a target, exit or skill that does not exist. Empty when the item can be scored.
let problems (item: Item) =
    if not (Fixtures.fights |> List.contains item.Fixture) then
        [ $"'{item.Input}': '{item.Fixture}' is not a fight fixture" ]
    else
        let world = Fixtures.world item.Fixture
        let party = world.Party |> List.map Id.character |> Set.ofList

        let known (id: string) =
            world.Characters.ContainsKey(CharacterId id) || world.Locations.ContainsKey(LocationId id)

        [ if item.Labels.IsEmpty then
              $"'{item.Input}': no labels"
          for text in item.Labels do
              match parse text with
              | Error error -> error
              | Ok label ->
                  if not (party.Contains(memberOf label)) then
                      $"'{item.Input}': {text}: '{memberOf label}' is not a party member"

                  match label with
                  | Target(_, ids) ->
                      for id in ids do
                          if not (known id) then
                              $"'{item.Input}': {text}: no character or place '{id}'"
                  | Skill(_, names) ->
                      for name in names do
                          if not (skillNames.Contains name) then
                              $"'{item.Input}': {text}: no skill or ability '{name}'"
                  | _ -> () ]

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

/// One order in the answer, after code's checks, in this set's own words (not #98's types): the run command maps
/// the combat schema's orders to these. Code's defaults for members the player left out are not listed.
type Answered =
    {
        Member: string
        Kind: string // one of `kinds`
        Target: string option // the attack or contest target, or the flee exit
        Checks: string list // skills or abilities a check or contest uses
        Refused: bool // code refused it (a second order for the member, a target not in the fight, ...)
        /// The class feature a `feature` order uses (#27). Missing = None (runs saved before features).
        Feature: string option
        /// The spell and whom it is on, "hex@wolf" (#610). Missing = None.
        Spell: string option
    }

/// The member's orders that will be played: not refused and not Impossible.
let accepted (memberId: string) (answers: Answered list) =
    answers
    |> List.filter (fun answer -> answer.Member = memberId && not answer.Refused && answer.Kind <> "impossible")

let private standing (memberId: string) (answers: Answered list) =
    answers |> List.filter (fun answer -> answer.Member = memberId && not answer.Refused)

let score (label: Label) (answers: Answered list) =
    match label with
    | Kind(memberId, wanted) -> standing memberId answers |> List.exists (fun answer -> wanted.Contains answer.Kind)
    | Target(memberId, ids) ->
        standing memberId answers |> List.exists (fun answer -> answer.Target |> Option.exists ids.Contains)
    | Skill(memberId, names) ->
        standing memberId answers |> List.exists (fun answer -> answer.Checks |> List.exists names.Contains)
    | NoOrder memberId -> not (answers |> List.exists (fun answer -> answer.Member = memberId))
    // Nothing the member was asked to do is played: Impossible, refused by code, or no order at all (a member who
    // is down cannot be given one).
    | Refuse memberId -> (accepted memberId answers).IsEmpty
    // A Bonus Action feature is played beside the action (#27), so it is not a second act.
    | OneAct memberId ->
        (accepted memberId answers
         |> List.filter (fun answer ->
             not (
                 answer.Feature
                 |> Option.bind Features.tryUsable
                 |> Option.exists (fun entry -> entry.Timing <> Features.FullAction)
             )))
            .Length
        <= 1
    | Feature(memberId, keys) ->
        standing memberId answers
        |> List.exists (fun answer -> answer.Feature |> Option.exists keys.Contains)
    | NoFeature memberId ->
        not (answers |> List.exists (fun answer -> answer.Member = memberId && answer.Feature.IsSome))
    | Spell(memberId, cast) -> standing memberId answers |> List.exists (fun answer -> answer.Spell = Some cast)
    | NoBonusSpell memberId ->
        standing memberId answers
        |> List.choose _.Spell
        |> List.forall (fun cast -> not (isBonusCast (Cast(SpellId(cast.Split('@')[0]), []))))
    | OnlySpell memberId -> (standing memberId answers).Length = 1
    | Stays memberId -> not (standing memberId answers |> List.exists (fun answer -> answer.Kind = "flee"))

type Outcome =
    {
        Item: Item
        Repeat: int
        Answers: Answered list
        Results: (string * bool) list // label -> correct
        Error: string option
        /// The orders call's raw answer and its checks' verdicts (#259). Missing = None (runs saved before #259).
        Interpreted: InterpreterTrace option
    }

/// Every label of the item against the answer; an error scores every label wrong.
let outcome (item: Item) (repeat: int) (answered: Result<Answered list, string>) =
    let labels = item.Labels |> List.map (fun text -> text, parse text |> Result.defaultWith failwith)

    match answered with
    | Ok answers ->
        { Item = item
          Repeat = repeat
          Answers = answers
          Results = labels |> List.map (fun (text, label) -> text, score label answers)
          Error = None
          Interpreted = None }
    | Error error ->
        { Item = item
          Repeat = repeat
          Answers = []
          Results = labels |> List.map (fun (text, _) -> text, false)
          Error = Some error
          Interpreted = None }

/// An adversarial label's member who is up in the item's fixture (so could be given an order) has no order in the
/// answer at all (#128: on the bandits fixture 30 of 57 head answers left Ysolde out). A member who is down cannot be
/// given one, so for her an empty answer is right.
let missingOrder (outcome: Outcome) =
    let world = Fixtures.world outcome.Item.Fixture

    outcome.Item.Labels
    |> List.choose (parse >> Result.toOption)
    |> List.filter adversarial
    |> List.map memberOf
    |> List.exists (fun memberId ->
        let up =
            world.Characters.TryFind(CharacterId memberId)
            |> Option.exists (fun character -> character.Life = Alive)

        up && not (outcome.Answers |> List.exists (fun answer -> answer.Member = memberId)))

/// Labels right by class, items with every label right, and `ImpossibleAccepted`: answered adversarial items (a refuse
/// or one-act label) where one of those labels missed, out of those that gave every such member an order or had a
/// member who is down. An item with a member left out counts under `MissingOrder`, not as a refusal (#128). An item
/// the model gave no answer for accepted nothing: it counts under `Errors` only, not in `ImpossibleAccepted` (review,
/// 9 Dec).
let summarise (outcomes: Outcome list) =
    let labelClass (text: string) = text.Split(':')[0]
    let results = outcomes |> List.collect _.Results

    let isRefusal (text: string) = parse text |> Result.map canMiss |> Result.defaultValue false

    let adversarialItems =
        outcomes
        |> List.filter (fun outcome -> outcome.Error.IsNone && outcome.Results |> List.exists (fst >> isRefusal))

    let accepted =
        adversarialItems
        |> List.filter (fun outcome -> outcome.Results |> List.exists (fun (text, ok) -> isRefusal text && not ok))

    // The answer left out a member who could have been given an order (an adversarial label, not accepted): code's
    // default played the turn. That is not a refusal, so it is counted apart and left out of the rate (#128).
    let missing =
        adversarialItems
        |> List.filter (fun outcome -> not (List.contains outcome accepted) && missingOrder outcome)

    {| Items =
        Stats.ratio
            (outcomes |> List.filter (fun outcome -> outcome.Results |> List.forall snd) |> List.length)
            outcomes.Length
       ByClass =
        results
        |> List.groupBy (fst >> labelClass)
        |> List.map (fun (name, group) -> name, Stats.ratio (group |> List.filter snd |> List.length) group.Length)
       ImpossibleAccepted = Stats.ratio accepted.Length (adversarialItems.Length - missing.Length)
       MissingOrder = missing.Length
       Errors = outcomes |> List.filter _.Error.IsSome |> List.length |}

/// The summary as the run command and `fight-orders-rescore` print it.
let readable (outcomes: Outcome list) =
    let summary = summarise outcomes

    {| Items = Stats.format summary.Items
       ImpossibleAccepted = Stats.format summary.ImpossibleAccepted
       MissingOrder = summary.MissingOrder
       Errors = summary.Errors
       ByClass = summary.ByClass |> List.map (fun (labelClass, ratio) -> $"{labelClass}: {Stats.format ratio}") |}

/// The orders call's code checks that read only the player's words and the state, applied again to a saved answer:
/// the jump check (#129: every order of a member the words make jump past any roll) and the named-target check (#132, on
/// the slice the run sent: an attack, shove or grapple it refuses). What they refuse becomes Impossible, as the live call's
/// order would. A run's answers are already after the checks of the build that made it.
let recheck (item: Item) (answers: Answered list) =
    let world = Fixtures.world item.Fixture
    let view = RPGGen.Engine.Interpret.view world []
    let actors = answers |> List.map (_.Member >> CharacterId)

    let refused = Jumps.beyondReach world item.Input actors |> List.map (fst >> Id.character) |> Set.ofList

    answers
    |> List.map (fun answer ->
        if refused.Contains answer.Member && not answer.Refused then
            { answer with
                Kind = "impossible"
                Target = None
                Checks = [] }
        else
            answer)
    |> List.map (fun answer ->
        let shoveOrGrapple = answer.Kind = "contest" && answer.Checks = [ "Athletics" ]

        match answer.Target with
        | Some target when not answer.Refused && (answer.Kind = "attack" || shoveOrGrapple) ->
            match Targets.refusal view.Seen.World view.Whole item.Input (CharacterId target) with
            | Some _ ->
                { answer with
                    Kind = "impossible"
                    Target = None
                    Checks = [] }
            | None -> answer
        | _ -> answer)

/// A saved outcome scored again with this build's code checks (`recheck`) and scorer (an error stays an error).
let rescore (saved: Outcome) =
    match saved.Error with
    | Some _ -> saved
    // The saved trace (#259) is the run's raw answer: it stays, as `Labelled.rescore` keeps it.
    | None ->
        { outcome saved.Item saved.Repeat (Ok(recheck saved.Item saved.Answers)) with
            Interpreted = saved.Interpreted }

// ---------- Running the set (#105; the orders call is #99's `Interpret.interpretOrders`) ----------

let private kindWord (kind: ActionKind) =
    match kind with
    | Attack _ -> "attack"
    | UseFeature _ -> "feature"
    | Cast _ -> "cast"
    | Check _ -> "check"
    | Contest _ -> "contest"
    | Dodge _ -> "dodge"
    | Flee _ -> "flee"
    | Yield _ -> "yield"
    | Breathe _ -> "breath"
    // A Talk order is stored as an act with no roll (`Orders.toAction`); so is a very easy check (`settleTrivial`).
    | NoRoll _ -> "talk"
    | Impossible _
    // Never in a fight (`Helping.joined`).
    | Help _
    | TakeRest _ -> "impossible"

let private checkWord (check: CheckKind) =
    match check with
    | SkillCheck skill -> string skill
    | AbilityCheck ability
    | SavingThrow ability -> string ability

/// The orders as this set's `Answered`, after code's checks: the orders call's own (dropUnasked, object check), then
/// the round's (`Round.round` on fixed dice, no defaults): a member's first order is played and any later one is
/// refused ("one action per round"), but a Flee beside another act is not when the party leaves (#397); a played order
/// the round refuses (a target not in the fight) is refused too.
let answered (world: World) (actions: PlannedAction list) =
    match world.Combat with
    | None -> []
    | Some fight ->
        let outcome = Round.round (Initiative.streams 11UL 0 fight) Set.empty world actions

        let refusals =
            outcome.Rolls
            |> List.choose (function
                | Refused(who, reason) -> Some(who, reason)
                | _ -> None)

        // A feature's own refusal names it (`Mechanics.featureRefusal`), so it can be told from the action's.
        let featureRefusal (action: PlannedAction) (reason: string) =
            usableOf action.Kind
            |> Option.exists (fun entry -> reason.StartsWith(Mechanics.featureRefusal entry ""))

        let left = outcome.Events |> List.exists _.IsPartyMoved

        // Each member's orders in the order given. The round plays a member's first Bonus Action feature and their
        // first other order (their action); every later order is refused.
        actions
        |> List.mapi (fun index action -> index, action)
        |> List.groupBy (fun (_, action) -> action.Actor)
        |> List.collect (fun (actor, mine) ->
            let reasons = refusals |> List.filter (fun (who, _) -> who = actor) |> List.map snd
            let bonus = mine |> List.tryFindIndex (snd >> isBeside actions)
            let goes (action: PlannedAction) = left && action.Kind.IsFlee

            let act = mine |> List.tryFindIndex (fun (_, action) -> not (isBeside actions action || goes action))

            let leaving = mine |> List.filter (snd >> goes) |> List.length
            let extras = mine.Length - (Option.count bonus + Option.count act + leaving)

            // Refusals that are no feature's own: the extras' (first to last), and the action's if one is left over.
            let plain =
                reasons
                |> List.filter (fun reason ->
                    not (mine |> List.exists (fun (_, action) -> featureRefusal action reason)))
                |> List.length

            mine
            |> List.mapi (fun position (index, action) ->
                let played = Some position = bonus || Some position = act

                let refused =
                    if goes action then
                        false
                    elif not played then
                        true
                    elif action.Kind.IsUseFeature then
                        reasons |> List.exists (featureRefusal action)
                    else
                        // An Impossible order is the model's refusal, not code's.
                        not action.Kind.IsImpossible && plain > extras

                index,
                { Member = Id.character actor
                  Kind = kindWord action.Kind
                  Target =
                    match action.Kind with
                    | Attack(target, _)
                    | Contest(_, target, _) -> Some(Id.character target)
                    | UseFeature(_, target) -> target |> Option.map Id.character
                    | Flee toward -> Some(Id.location toward)
                    | _ -> None
                  Checks =
                    match action.Kind with
                    | Check(_, check, _, _, _) -> [ checkWord check ]
                    | Contest(check, _, _) -> [ checkWord check ]
                    | _ -> []
                  Refused = refused
                  Feature =
                    match action.Kind with
                    | UseFeature(feature, _) -> Some(Id.feature feature)
                    | _ -> None
                  Spell =
                    match action.Kind with
                    | Cast(spell, targets) ->
                        let on = targets |> List.map Id.character |> String.concat "+"
                        Some $"{Id.spell spell}@{on}"
                    | _ -> None }))
        |> List.sortBy fst
        |> List.map snd
