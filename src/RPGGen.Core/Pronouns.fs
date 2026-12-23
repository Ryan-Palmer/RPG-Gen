namespace RPGGen.Core

/// A character's pronouns (#311, docs/design/pronouns.md). `They` is a choice like the others and never means "not
/// known": a character of an older log has none at all (`Character.Pronouns` is None).
[<RequireQualifiedAccess>]
type Pronouns =
    | She
    | He
    | They
    | It

module Pronouns =
    let subject (pronouns: Pronouns) =
        match pronouns with
        | Pronouns.She -> "she"
        | Pronouns.He -> "he"
        | Pronouns.They -> "they"
        | Pronouns.It -> "it"

    let possessive (pronouns: Pronouns) =
        match pronouns with
        | Pronouns.She -> "her"
        | Pronouns.He -> "his"
        | Pronouns.They -> "their"
        | Pronouns.It -> "its"

    /// As people write them after a name: "they/them".
    let written (pronouns: Pronouns) =
        match pronouns with
        | Pronouns.She -> "she/her"
        | Pronouns.He -> "he/him"
        | Pronouns.They -> "they/them"
        | Pronouns.It -> "it/its"

    /// Every subject word and every possessive.
    let subjects = [ "she"; "he"; "they"; "it" ]

    let possessives = [ "her"; "his"; "their"; "its" ]

    /// The words that can stand for this person as a sentence's subject. "They" always can: several people are "they".
    let subjectsOf (pronouns: Pronouns option) =
        match pronouns with
        | Some known -> List.distinct [ subject known; "they" ]
        | None -> subjects

    /// The words that can say a thing is this person's ("her rope"; "their rope" may be the party's).
    let possessivesOf (pronouns: Pronouns option) =
        match pronouns with
        | Some known -> List.distinct [ possessive known; "their" ]
        | None -> possessives
