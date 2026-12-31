/// A hero who is only spoken to in a fight has not acted (docs/design/spoken-to.md): "Pip, mind your footing!" is Hilde's to say, and Pip
/// strikes on as they did. Whether the words tell Pip to do something ("Pip, get down!") only the words know, so one closed question says.
module RPGGen.Core.SpokenTo

open System.Text.RegularExpressions

/// The question's answers.
let answers = [ "ACT"; "NONE" ]

/// Somebody speaks, by the player's words. Without it nothing is asked, and the orders stand.
let private speech =
    Regex(
        @"[""“”]|\b(?:tell|told|say|said|ask|warn|call|shout|yell|cry|cries|cried|whisper|mutter|murmur|remind|promise|thank|assure|order|urge|begs|begged|begging|growl|bellow|roar|jok|grumbl|complain|laugh|hiss|snap)\w*",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The hero's name set off by a comma: "Pip, get down", "nice shot, Pip".
let private isAddressed (name: string) (input: string) =
    let name = Regex.Escape(name.Split(' ')[0])

    Regex.IsMatch(input, $@"\b{name}\s*[,!?]|,\s*{name}\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// The hero does something in the words, talk too: "Lisk tells Torva", "Pip keeps the arrow nocked", "says Lisk". The question reads
/// such a one as only spoken to (4 of 12), so they are never asked about.
let private isDoing (name: string) (input: string) =
    let name = Regex.Escape(name.Split(' ')[0])

    Regex.IsMatch(
        input,
        $@"(?<!\b(?:to|tells?|told|have|has)\s)\b{name}(?:,\s+\w+ing\b|\s+(?:\w+\s+)?(?:\w+(?:s|ed)|said|told)\b)|\b(?:say|ask|call|shout|yell|cr(?:y|ie)|whisper|mutter|growl|roar)s?\s+{name}\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The heroes whose order may be made up from what is said to them: named in words that hold speech, beside another hero's order, with
/// nothing but a check, words or a dodge of their own.
let asks (world: World) (input: string) (orders: PlannedAction list) =
    let isSoft (order: PlannedAction) =
        match order.Kind with
        // The hero talks somebody round: their own act.
        | Check(_, SkillCheck(Persuasion | Deception | Intimidation | Performance), _, _, _) -> false
        | Check _
        | NoRoll _
        | Dodge _ -> true
        | _ -> false

    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter (fun hero ->
        let own, others = orders |> List.partition (fun order -> order.Actor = hero.Id)

        not own.IsEmpty
        && not others.IsEmpty
        && own |> List.forall isSoft
        && Cues.namesSomeone hero.Name (Id.character hero.Id) input
        && (speech.IsMatch input || isAddressed hero.Name input)
        && not (isDoing hero.Name input))

/// NONE by at least 0.9 in both orders. Anything less leaves the hero's order as it is.
let isOnlySpokenTo (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 answers "NONE" odds
