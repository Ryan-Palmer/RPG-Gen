/// What a lost look leaves the party with (#568, docs/design/lost-look.md): why it did not settle the matter, and what
/// would do better. One closed question picks what it lacked; code owns the words, and makes them true: the party's next
/// look has Advantage. A line says neither that something is there nor that nothing is, so a failed look still gives no
/// clue (#382).
module RPGGen.Core.LostLook

/// What the look wanted.
type Lack =
    /// The thing is at hand: a slower look.
    | Slow
    /// It is further off: a nearer look, or a better place.
    | Near
    /// A watch or a wait: doing something.
    | Act

/// The question's answer words (docs/design/answer-words.md); any other answer, or none that is clear, gives no line.
let answers = [ "SLOW", Slow; "NEAR", Near; "ACT", Act ]

let private ways (lack: Lack) =
    match lack with
    | Slow ->
        [ "One quick look does not settle it. Gone over slowly, it might be settled."
          "It does not show at a glance. It would have to be gone over from every side."
          "They have had only a first look at it. More time with it would help." ]
    | Near ->
        [ "It cannot be told from where they are. Somebody who goes closer would have a better chance."
          "This is as much as can be made out from here. A better place would help."
          "They are badly placed for it. From closer, or from another side, it would be easier." ]
    | Act ->
        [ "Watching alone does not tell. They would have to do something, and see what comes of it."
          "Waiting settles nothing. A call, a question or a step forward might."
          "Nobody can tell by standing still. One small move of theirs would tell more." ]

/// The answer that is clear in every order, if it gives a line.
let verdict (odds: Map<string, float> option list) =
    Odds.verdict 0.7 ((answers |> List.map fst) @ [ "NONE" ]) odds
    |> Option.bind (fun word -> answers |> List.tryFind (fst >> (=) word) |> Option.map snd)

/// The words for `lack` on page `number`: the ways to say it come in turn, and `place` keeps two on one page apart.
let words (number: int) (place: int) (lack: Lack) =
    let ways = ways lack
    ways[(number + place) % ways.Length]

/// The acts whose look was lost, by the party.
let lost (before: World) (played: (PlannedAction * RollResult list) list) =
    played
    |> List.filter (fun (action, rolls) -> action.Kind.IsCheck && Denials.failedLook before.Party action.Actor rolls)
    |> List.map fst

/// How many pages a lost look helps the next one for.
let private pagesKept = 2

/// Whether somebody's look was lost on the last page that had one, if that is not long ago.
let private isOwed (party: CharacterId list) (pages: Page list) =
    let looks (page: Page) =
        page.Rolls
        |> List.choose (function
            | Checked(who, SkillCheck(Perception | Investigation), _, _, isWon) when List.contains who party ->
                Some isWon
            | _ -> None)

    pages
    |> List.rev
    |> List.truncate pagesKept
    |> List.map looks
    |> List.tryFind (List.isEmpty >> not)
    |> Option.exists (List.contains false)

/// The plans with what the page said made true: after a lost look the party's next one has Advantage. Never in a fight.
let eased (before: World) (pages: Page list) (actions: PlannedAction list) =
    if before.Combat.IsSome || not (isOwed before.Party pages) then
        actions
    else
        actions
        |> List.map (fun action ->
            match action.Kind with
            | Check(reason, (SkillCheck(Perception | Investigation) as check), difficulty, asked, against) when
                List.contains action.Actor before.Party
                ->
                { action with
                    Kind = Check(reason, check, difficulty, Rules.combine [ asked; Advantage ], against) }
            | _ -> action)
