/// The same act tried again is never harder (docs/design/same-dc.md). The sticky DCs (`Obstacles`) hold only for a check that is
/// tied to a thing, a way or the place, and most are tied to nothing: the plan then picks anew, so that a climb at DC 15 was DC 20 on
/// the next page, and a dig that took the whole afternoon was harder than a hasty one. Here code compares the acts' own words.
/// A lower pick stands: more time or a better way may make it easier.
module RPGGen.Core.Retried

/// How many pages back a try still counts.
let private reach = 12

/// Skills that answer each other for the same act: the plan picks now one, now the other.
let private family (check: CheckKind) =
    match check with
    | SkillCheck Investigation -> Some(SkillCheck Perception)
    | AbilityCheck Strength -> Some(SkillCheck Athletics)
    | AbilityCheck Dexterity -> Some(SkillCheck Acrobatics)
    // Against people the difficulty is new each time (Ryan, 11 Dec): theirs are also the eyes on a quick hand, and the wound that
    // grows worse. And a save resists what happens to a hero.
    | SkillCheck(Persuasion | Deception | Intimidation | Performance | Insight | AnimalHandling | Stealth | SleightOfHand | Medicine)
    | AbilityCheck Charisma
    | SavingThrow _ -> None
    | other -> Some other

/// Words that say how one looks or tries, not at what.
let private plain =
    Pacing.stopWords
    + set
        [ "any"
          "around"
          "attempt"
          "attempts"
          "check"
          "find"
          "look"
          "looking"
          "looks"
          "more"
          "out"
          "search"
          "searches"
          "searching"
          "see"
          "sign"
          "signs"
          "some"
          "this"
          "through"
          "toward"
          "towards"
          "tries"
          "try"
          "trying"
          "what"
          "while"
          "who" ]

/// What an act is about: its words' first five letters, without the names of the party.
let private about (world: World) (intent: string) (reason: string) =
    let own =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.collect (_.Name >> Pacing.words >> List.ofArray)
        |> Set.ofList

    Pacing.words $"{intent} {reason}"
    |> Array.filter (fun word -> word.Length > 2 && not (plain.Contains word || own.Contains word))
    |> Array.map (fun word -> if word.Length > 5 then word[..4] else word)
    |> Set.ofArray

/// Is it the same act, or one very like it? At least half of the shorter one's words are the other's too.
let private isAlike (one: Set<string>) (other: Set<string>) =
    let shared = (Set.intersect one other).Count
    shared >= 2 && 2 * shared >= min one.Count other.Count

/// A check that was rolled at a place and lost. What was won is not tried again: done once more, it is a new act.
type private Try =
    { Family: CheckKind
      About: Set<string>
      Dc: int }

/// The tries at this place on the last pages, since it last changed.
let private tries (pages: Page list) (world: World) =
    let far, near = pages |> List.splitAt (max 0 (pages.Length - reach))

    let worlds =
        near
        |> List.scan (fun before page -> Evolve.fold before (Evolve.pageEvents page)) (Evolve.ofPages far)

    let place = world.PartyLocation

    (List.empty, List.zip (List.truncate near.Length worlds) near)
    ||> List.fold (fun held (before, page) ->
        let rolled =
            if before.PartyLocation <> place || before.Combat.IsSome then
                []
            else
                page.Actions
                |> List.choose (fun action ->
                    match action.Kind with
                    | Check(reason, check, _, _, _) ->
                        let dc =
                            page.Rolls
                            |> List.tryPick (function
                                | Checked(who, kind, dc, _, false) when who = action.Actor && kind = check -> Some dc
                                | _ -> None)

                        Option.map2
                            (fun family dc ->
                                { Family = family
                                  About = about before action.Intent reason
                                  Dc = dc })
                            (family check)
                            dc
                    | _ -> None)

        if Evolve.pageEvents page |> List.exists (Obstacles.changes (Scene place)) then
            []
        else
            held @ rolled)

/// The actions of a turn, with the plan's own picks (before `Mechanics.biasDc`): no check is harder than the same act was here
/// before. Not in a fight, and not for a check on a DC that stands (`Obstacles.holdsDc`).
let settle (story: StoryDifficulty option) (pages: Page list) (world: World) (actions: PlannedAction list) =
    let tried = lazy (tries pages world)
    let rolledAt pick = Rules.dc (StoryDifficulty.biasDc story pick)

    /// The hardest pick that is rolled at `dc` or less. Never very easy: that would be no roll.
    let atMost dc =
        [ VeryHard; Hard; Medium ]
        |> List.tryFind (fun pick -> rolledAt pick <= dc)
        |> Option.defaultValue Easy

    actions
    |> List.map (fun action ->
        match action.Kind with
        | Check(reason, check, pick, advantage, against) when
            world.Combat.IsNone && not (Obstacles.holdsDc world action)
            ->
            let words = about world action.Intent reason

            let before =
                family check
                |> Option.map (fun family ->
                    tried.Value
                    |> List.filter (fun one -> one.Family = family && isAlike one.About words)
                    |> List.map _.Dc)
                |> Option.defaultValue []

            match before with
            | _ :: _ when rolledAt pick > List.min before ->
                { action with
                    Kind = Check(reason, check, atMost (List.min before), advantage, against) }
            | _ -> action
        | _ -> action)
