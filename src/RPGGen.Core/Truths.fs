/// A truth the party has earned and no page has told yet (#507, docs/design/earned-told.md): whose telling it is once they
/// ask for it, the roll that may not hide it, and the lore that may not give it away unread.
module RPGGen.Core.Truths

/// The truth that the player's words ask for, and who may tell it.
type Asked =
    { Truth: string
      People: Character list }

/// Skills that get an answer out of somebody.
let private getsAnswers =
    function
    | SkillCheck(Persuasion | Deception | Intimidation | Performance | Insight) -> true
    | _ -> false

/// The dice are not asked for what the party has earned: a check or contest to get an answer out of these people, or out
/// of nobody named, needs no roll. Every other act keeps its own, a search on the same page too.
let withoutRoll (world: World) (asked: Asked) (actions: PlannedAction list) =
    let tells (person: CharacterId) = asked.People |> List.exists (fun teller -> teller.Id = person)

    actions
    |> List.map (fun action ->
        let isTheAsking =
            List.contains action.Actor world.Party
            && match action.Kind with
               | Check(_, check, _, _, None) -> getsAnswers check
               | Check(_, check, _, _, Some(ObstacleId target)) -> getsAnswers check && tells (CharacterId target)
               | Contest(check, opponent, _) -> getsAnswers check && tells opponent
               | _ -> false

        if isTheAsking then
            { action with
                Kind = NoRoll "they have earned this answer, no roll needed" }
        else
            action)

/// The run of words that counts as a copy.
let private copied = 5

/// Does the text give this truth in its own words?
let copies (truth: string) (text: string) =
    let truth, text = Pacing.words truth, Pacing.words text

    if truth.Length < copied then
        truth.Length > 0 && Array.forall (fun word -> Array.contains word text) truth
    else
        let runs = Array.windowed copied >> Set.ofArray
        not (Set.intersect (runs truth) (runs text)).IsEmpty

/// The Resolver's ops without the lore that copies a waiting truth: code writes that, once a page has told it.
let withoutLore (waiting: string list) (ops: Op list) =
    ops
    |> List.partition (function
        | AddLore text -> not (waiting |> List.exists (fun truth -> copies truth text))
        | _ -> true)
