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

    /// The pronouns of the next nine people made up, in a shuffled order: 4 she, 4 he and 1 they (#323). A hand and not single
    /// rolls, so the people of one plan are a mix. The shares are here and nowhere else.
    let deal (rng: Rng) : Pronouns list =
        [ yield! List.replicate 4 Pronouns.She; yield! List.replicate 4 Pronouns.He; yield Pronouns.They ]
        |> List.map (fun pronouns -> rng.Next 1_000_000, pronouns)
        |> List.sortBy fst
        |> List.map snd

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
