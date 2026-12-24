/// Two heroes at one task (#440, docs/design/one-roll.md): the better one rolls, with Advantage for the help (SRD
/// 5.2.1, the Help action). Outside a fight and only on skill checks. When in doubt both roll, as before.
module RPGGen.Core.Helping

/// Each hero does these with their own body: one hero's help does not climb the cliff for the other.
let private ownRoll = set [ Stealth; Athletics; Acrobatics ]

/// Words of an intent that say nothing of the act: trying, whose it is, and small words.
let private empty =
    set
        [ "a"
          "an"
          "the"
          "and"
          "to"
          "of"
          "in"
          "on"
          "at"
          "for"
          "with"
          "is"
          "he"
          "she"
          "they"
          "his"
          "her"
          "their"
          "him"
          "them"
          "s"
          "attempt"
          "attempts"
          "try"
          "tries" ]

/// What the act is, in words: without its hero's name, the empty words and an ending "s" ("offers", "offer").
let private actWords (actor: Character) (intent: string) =
    Cues.words intent - Cues.words actor.Name - Cues.words (Id.character actor.Id) - empty
    |> Set.map (fun word -> if word.Length > 3 then word.TrimEnd 's' else word)

/// One says all that the other says, and neither says anything else instead: "asks Tam about the bell" and "asks Tam",
/// never "searches the crates" and "searches the barrels".
let private sameWords (first: Set<string>) (second: Set<string>) =
    min first.Count second.Count >= 2 && (first.IsSubsetOf second || second.IsSubsetOf first)

/// Are these two checks one act by two heroes: the same skill, DC, thing and advantage, and the same words?
let private sameAct (world: World) (first: PlannedAction) (second: PlannedAction) =
    match first.Kind, second.Kind, world.Characters.TryFind first.Actor, world.Characters.TryFind second.Actor with
    | Check(_, (SkillCheck skill as check), dc, advantage, against),
      Check(_, check', dc', advantage', against'),
      Some actor,
      Some actor' ->
        not (ownRoll.Contains skill)
        && (check, dc, advantage, against) = (check', dc', advantage', against')
        && actor.Id <> actor'.Id
        && Sheet.canAct actor
        && Sheet.canAct actor'
        && List.contains actor.Id world.Party
        && List.contains actor'.Id world.Party
        && not (skill = Medicine && not (Harm.dyingNear world actor @ Harm.dyingNear world actor').IsEmpty)
        && sameWords (actWords actor first.Intent) (actWords actor' second.Intent)
    | _ -> false

let private bonus (world: World) (action: PlannedAction) =
    match action.Kind with
    | Check(_, SkillCheck skill, _, _, _) -> Sheet.skillBonus world.Characters[action.Actor] skill
    | _ -> 0

/// Help gives Advantage; against a Disadvantage the two cancel.
let private helped (action: PlannedAction) =
    match action.Kind with
    | Check(reason, check, dc, advantage, against) ->
        let advantage = if advantage = Disadvantage then Normal else Advantage

        { action with
            Kind = Check(reason, check, dc, advantage, against) }
    | _ -> action

/// The plan with each act that heroes share rolled once: the first of the best at it rolls, the others `Help`, each in
/// their own place in the plan. A hero's second check of the same words is theirs alone.
let joined (world: World) (actions: PlannedAction list) =
    let rec join (taken: Set<int>) (changes: Map<int, PlannedAction>) (rest: (int * PlannedAction) list) =
        match rest with
        | [] -> changes
        | (index, _) :: rest when taken.Contains index -> join taken changes rest
        | (index, action) :: rest ->
            let others =
                rest
                |> List.filter (fun (other, act) -> not (taken.Contains other) && sameAct world action act)
                |> List.distinctBy (fun (_, act) -> act.Actor)

            let group = (index, action) :: others

            if others.IsEmpty then
                join taken changes rest
            else
                let lead, roller = group |> List.maxBy (fun (_, act) -> bonus world act)

                let changed =
                    group
                    |> List.map (fun (place, act) ->
                        place, (if place = lead then helped act else { act with Kind = Help roller.Actor }))

                join
                    (Set.union taken (group |> List.map fst |> Set.ofList))
                    (changed |> List.fold (fun changes (place, act) -> Map.add place act changes) changes)
                    rest

    let indexed = List.indexed actions
    let changes = join Set.empty Map.empty indexed
    indexed |> List.map (fun (index, action) -> changes.TryFind index |> Option.defaultValue action)
