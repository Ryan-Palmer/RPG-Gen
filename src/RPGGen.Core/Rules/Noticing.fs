/// What sharp eyes see though the roll failed (#511, docs/design/slow-exploring.md): outside a fight, a party member's
/// failed look (Perception or Investigation) is won after all when the passive score of a hero there reaches its DC.
/// A house rule: the SRD has the score for what is noticed without looking, and for Perception only.
/// Contests (somebody sneaking), a round's checks and a danger's strike do not come here.
module RPGGen.Core.Noticing

let isLook =
    function
    | SkillCheck(Perception | Investigation) -> true
    | _ -> false

/// Who notices what this failed roll missed, if anybody does: the roller when their own score reaches the DC, else the
/// hero there with the best score. `asked`: the check's circumstances. What hinders one look (the dark) hinders all;
/// what helps the roller is theirs alone.
let afterFailed (world: World) (asked: Advantage) (roll: RollResult) : RollResult option =
    match roll with
    | Checked(rollerId, check, dc, _, false) when
        isLook check && world.Combat.IsNone && List.contains rollerId world.Party
        ->
        let score (hero: Character) =
            let circumstances = if hero.Id <> rollerId && asked = Advantage then Normal else asked
            Checks.passive world hero check circumstances

        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun hero -> hero.Location = world.PartyLocation && Sheet.canAct hero)
        |> List.map (fun hero -> hero.Id, score hero)
        |> List.filter (fun (_, reached) -> reached >= dc)
        |> List.sortBy (fun (hero, reached) -> hero <> rollerId, -reached)
        |> List.tryHead
        |> Option.map (fun (hero, reached) -> Noticed(hero, rollerId, check, dc, reached))
    | _ -> None

/// The rolls without the failed looks that somebody noticed after all: a `Noticed` stands right after its look.
let withoutMissed (rolls: RollResult list) =
    List.foldBack
        (fun roll next ->
            match roll, next with
            | Checked _, Noticed _ :: _ -> next
            | _ -> roll :: next)
        rolls
        []
