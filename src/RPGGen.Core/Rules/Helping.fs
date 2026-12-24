/// Two heroes at one task (#440, docs/design/one-roll.md): the better one rolls, with Advantage for the help (SRD
/// 5.2.1, the Help action). Outside a fight and only on skill checks. When in doubt both roll, as before.
module RPGGen.Core.Helping

/// Each hero does these with their own body: one hero's help does not climb the cliff for the other.
let private ownRoll = set [ Stealth; Athletics; Acrobatics ]

/// Words that say nothing of the act. Not "his" and "her": Mira's pack is not Bram's.
let private empty =
    set [ "a"; "an"; "the"; "and"; "to"; "he"; "she"; "they"; "attempt"; "attempts"; "try"; "tries" ]

/// What makes two heroes' checks one act: the same skill, DC and thing, and the same words but for the hero's own name.
/// None for a check that is never shared. One asked at Disadvantage is not: with help it would be hard to say what is left.
let private sharedAct (world: World) (action: PlannedAction) =
    match action.Kind, world.Characters.TryFind action.Actor with
    | Check(_, SkillCheck skill, dc, asked, against), Some hero when
        not (ownRoll.Contains skill)
        && asked <> Disadvantage
        && List.contains hero.Id world.Party
        && Sheet.canAct hero
        // Two who tend the dying are two chances to save a life.
        && not (skill = Medicine && not (Harm.dyingNear world hero).IsEmpty)
        ->
        let words = Cues.words action.Intent - Cues.words hero.Name - Cues.words (Id.character hero.Id) - empty

        if words.Count >= 2 then Some(skill, dc, asked, against, words) else None
    | _ -> None

/// How well this hero would roll it, helped.
let private chances (world: World) (action: PlannedAction) =
    match action.Kind with
    | Check(_, check, _, _, _) -> Checks.average world world.Characters[action.Actor] check Advantage
    | _ -> 0.0

let private helped (action: PlannedAction) =
    match action.Kind with
    | Check(reason, check, dc, _, against) ->
        { action with
            Kind = Check(reason, check, dc, Advantage, against) }
    | _ -> action

/// The plan with each act that heroes share rolled once: the one with the best chances rolls (the first of equals), and
/// the others `Help` right after. An act that one hero has twice is not joined.
let joined (world: World) (actions: PlannedAction list) =
    let shared =
        actions
        |> List.indexed
        |> List.groupBy (fun (_, action) -> sharedAct world action)
        |> List.choose (fun (act, group) ->
            let heroes = group |> List.distinctBy (fun (_, action) -> action.Actor)

            if act.IsSome && group.Length > 1 && heroes.Length = group.Length then
                let roller = group |> List.maxBy (fun (_, action) -> chances world action)
                Some(roller, group |> List.filter ((<>) roller))
            else
                None)

    let helpers = shared |> List.collect (snd >> List.map fst) |> Set.ofList

    let rollers =
        shared |> List.map (fun ((index, _), others) -> index, others |> List.map snd) |> Map.ofList

    actions
    |> List.indexed
    |> List.collect (fun (index, action) ->
        match rollers.TryFind index with
        | Some others -> helped action :: (others |> List.map (fun other -> { other with Kind = Help action.Actor }))
        | None when helpers.Contains index -> []
        | None -> [ action ])
