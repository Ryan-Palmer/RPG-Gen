/// Is one hero's act a deed at the story's great moment (docs/design/deed-turns.md)? Asked after the dice and before the page is
/// told, for each act apart, in both option orders. The roll stays out: whether the deed came off is the dice's to say. The
/// moment and the danger are the DM's own plan: these questions are never shown to the players.
module RPGGen.Engine.DeedPrompts

open RPGGen.Core

/// What stands before the heroes; `What` is "" before the act's great moment is told. `Danger`: who or what is behind it and what it wants; "" for none.
type Moment =
    {
        What: string
        Danger: string
        /// The question the whole story answers, in its last act alone: there a deed must act on what that turns on.
        Settles: string option
    }

let rule =
    "You help run a D&D storybook. At a great moment of the story you read what one character does, and say whether it is a deed that may change how the moment goes. Judge what is tried, not whether it can work. Words count when they are meant to make somebody do or stop something. Looking, listening, searching, asking to learn something, planning, waiting, hiding, leaving, only helping somebody else to do the deed, and saying that it is already over are not deeds."

let private lines (moment: Moment) (input: string) (actor: string) (intent: string) =
    [ if moment.What <> "" then
          $"What stands before the characters: {moment.What}"
      if moment.Danger <> "" then
          $"The danger behind it: {moment.Danger}"
      match moment.Settles with
      | Some question -> $"The question it will settle: {question}"
      | None -> ()
      $"The player typed: {input}"
      $"What {actor} does: {intent}"
      "" ]

let question (moment: Moment) (input: string) (actor: string) (intent: string) (order: string list) =
    let asked, yes, no =
        match moment.Settles with
        | None ->
            $"Does {actor} act on something or somebody that the moment put there?",
            $"{actor} does something to it, against it or for it, or helps somebody whom it struck",
            $"{actor} only looks, asks, plans, waits or leaves, or does something that has nothing to do with it"
        | Some _ ->
            $"Does {actor} act on the very thing that the question turns on?",
            $"{actor} acts on the danger, on whoever is behind it, or on the person or thing whose fate is at stake, so that the question may be answered by it",
            $"{actor} only looks, asks, plans, waits or leaves, or does something useful beside it that leaves the danger and what is at stake as they were"

    lines moment input actor intent
    @ asked :: QuestionPrompts.optionLines (Map [ "YES", yes; "NO", no ]) order
    @ [ QuestionPrompts.oneWord order ]
    |> String.concat "\n"

/// What stands before the heroes, as the question reads it. `who`: the owner of a danger, when no told moment is here.
let momentOf (world: World) (facing: Deeds.Facing) : Moment =
    let arc = world.Arc |> Option.get

    let owner =
        facing.Act.Front.Owner |> Option.bind (fun key -> StoryArc.tryCast key arc) |> Option.map _.Name

    let danger =
        $"{owner |> Option.defaultValue facing.Act.Front.Name}, who wants: {facing.Act.Front.Wants}"

    let what =
        match facing.Told with
        | Some beat -> beat.What
        | None ->
            facing.Owners
            |> List.map (fun person -> $"{person.Name} is here: {person.Description}")
            |> String.concat " "

    { What = what
      Danger = danger
      Settles = if facing.IsLast then Some arc.Ending else None }

let private isLost (how: Faced) =
    match how with
    | Faced.Deed(_, _, _, false)
    | Faced.Fought(false, _) -> true
    | _ -> false

/// The Resolver's note on the page that ends an act's great moment: the heroes' own deed is the cause of what comes of it.
let endingNote (world: World) (verdict: Deeds.Verdict) : string =
    let name (id: CharacterId) = World.tryCharacter id world |> Option.map _.Name |> Option.defaultValue "somebody"

    let line how =
        match how with
        | Faced.Deed(who, what, _, _) -> $"- {name who}: {what}"
        | Faced.Fought(true, _) -> "- They have won the fight."
        | Faced.Fought(false, _) -> "- They have lost the fight."
        | Faced.Left
        | Faced.NothingLeft -> ""

    let of' chosen = verdict.Met |> List.filter chosen |> List.map line |> List.distinct |> String.concat "\n"

    match verdict.End with
    | None -> ""
    | Some Deeds.CameOff ->
        $"\n\nTHIS SETTLES WHAT STANDS BEFORE THE PARTY, and it came off:\n{of' (isLost >> not)}\nThe Beat says plainly what this has changed, for good. What comes of it comes from this act and from nothing else: no other person, power or chance does it for them."
    | Some Deeds.AtAPrice ->
        $"\n\nTHIS WAS THE PARTY'S LAST TRY AT WHAT STANDS BEFORE THEM, and it failed:\n{of' isLost}\nThe Beat says plainly what is lost by it, for good, and that it is over. It comes from this act and from nothing else."
