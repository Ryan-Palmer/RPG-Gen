/// The words of the questions about the plan's dangers (docs/design/real-dangers.md section 6): what is this in a fight, and
/// would it attack. Core/Menaces.fs decides whom they are asked about and what an answer does.
module RPGGen.Engine.MenacePrompts

open System
open RPGGen.Core

/// What somebody of the plan is when it comes to blows.
[<RequireQualifiedAccess>]
type Kind =
    | Creature
    | Fighter
    | Magic
    /// Dangerous by office, money or lies, or not at all.
    | Plain
    /// Nothing that a blow can meet.
    | Bodiless

let kinds = [ Kind.Creature; Kind.Fighter; Kind.Magic; Kind.Plain; Kind.Bodiless ]

/// What they do of themselves when the heroes come to them.
[<RequireQualifiedAccess>]
type Aim =
    | Attacks
    | IfCrossed
    | Never

let aims = [ Aim.Attacks; Aim.IfCrossed; Aim.Never ]

let rule =
    "You help run a D&D storybook game. You read the storyteller's secret note about somebody or something in the story and answer one question about it. Go by what the note says they are and do. A name is often only a mood: a \"Captain\" may be a clerk, and a \"Shadow\" may be a spy."

let private kindText (kind: Kind) =
    match kind with
    | Kind.Creature ->
        "a creature, or a thing that moves by itself: a beast, a monster, a walking corpse, a spirit that haunts and harms, armour or stone that walks"
    | Kind.Fighter ->
        "a person who uses weapons or force: a guard or soldier, an enforcer, a robber, the leader of a violent crew"
    | Kind.Magic -> "a person who works magic, or leads dark rites"
    | Kind.Plain ->
        "a person who does not fight: an official, a merchant, a scholar, an artisan, a thief or a schemer who works by money, lies or secrets"
    | Kind.Bodiless -> "nothing with a body: a sickness, a fog, a sound, a curse"

let private aimText (aim: Aim) =
    match aim with
    | Aim.Attacks ->
        "attack them: it hunts or kills, keeps everybody out of a place by force, or silences whoever has seen too much"
    | Aim.IfCrossed -> "fight only if the heroes strike first, corner them, or take what is theirs"
    | Aim.Never -> "not fight at all"

let private described (entry: CastEntry) =
    [ $"Name: {entry.Name}"
      $"Who or what: {entry.Role}"
      match entry.Wants with
      | Some wants when not (String.IsNullOrWhiteSpace wants) -> $"Wants: {wants}"
      | _ -> () ]
    |> String.concat "\n"

let private question text ask options =
    let letters = Creatures.letters (List.length options)

    let lines =
        List.zip letters options
        |> List.map (fun (letter, option) -> $"{letter}: {option}")
        |> String.concat "\n"

    $"""{text}

{ask}
{lines}
Answer with one letter: {String.concat ", " letters}."""

let kindQuestion entry (order: Kind list) = question (described entry) "What is this?" (order |> List.map kindText)

let aimQuestion entry (order: Aim list) =
    question
        (described entry)
        "The heroes come to where this is. What does it do of itself?"
        (order |> List.map aimText)
