/// The jump check (#129; docs/design/code-vs-model.md, code first). The SRD fixes how far a body can jump from its
/// Strength: a long jump up to the Strength score in feet, a high jump 3 + the Strength modifier, with a running
/// start (SRD 5.2.1 "Jumping"), and a reach of about half a body's height above that. Athletics can stretch a jump
/// ("jump an unusually long distance"), and the SRD names no bound, so code refuses only a jump the player's words
/// put past twice the SRD distance: that no roll can reach. The Interpreter turned such a jump into a Hard climb
/// (10 Dec adversarial runs, 11 of 12 accepted). A jump down, off or into something is a drop, not a jump, and a
/// jump with no distance in the words is left to the Interpreter.
module RPGGen.Core.Jumps

open System.Text.RegularExpressions

/// Words that make the sentence a jump. Not "spring" or "vault", which are also things.
let private jumpVerb =
    Regex(
        @"\b(?:jump\w*|leap\w*|springs|sprang|vaults|vaulted|vaulting)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Number words a distance may be written in.
let private numberWords =
    Map
        [ "one", 1
          "two", 2
          "three", 3
          "four", 4
          "five", 5
          "six", 6
          "seven", 7
          "eight", 8
          "nine", 9
          "ten", 10
          "eleven", 11
          "twelve", 12
          "fifteen", 15
          "twenty", 20
          "thirty", 30
          "forty", 40
          "fifty", 50
          "sixty", 60
          "seventy", 70
          "eighty", 80
          "ninety", 90
          "hundred", 100 ]

/// A distance in feet: "forty-foot", "40 feet", "twenty-five ft", "a hundred feet". The word after it says what the
/// number measures: "twenty feet above the flagstones" is how far a fall would be, not how far the jump goes.
let private distance =
    let number =
        @"(\d+|(?:"
        + String.concat "|" numberWords.Keys
        + @")(?:[- ](?:"
        + String.concat "|" numberWords.Keys
        + @"))?)"

    Regex(
        @"\b" + number + @"[- ](?:foot|feet|ft)\b\.?(?:\s+([a-z]+))?",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// "forty-five" is 45, "a hundred" is 100.
let private feet (written: string) =
    match System.Int32.TryParse written with
    | true, value -> Some value
    | _ ->
        written.ToLowerInvariant().Split([| '-'; ' ' |], System.StringSplitOptions.RemoveEmptyEntries)
        |> Array.map numberWords.TryFind
        |> Array.fold (fun total part -> Option.map2 (+) total part) (Some 0)

/// Words just after a distance that make it a height to fall from, a depth or how far off something is ("the wolf
/// sixty feet away"), not the jump's length.
let private notTheJump =
    set [ "above"; "below"; "beneath"; "under"; "down"; "deep"; "drop"; "fall"; "away"; "off" ]

/// Words that make a jump a drop: down, off, from or into something (not into the air).
let private dropping =
    Regex(@"\b(?:down|off|from|drops?|falls?|into)\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Where the jump word's clause ends: a comma or a joining word. "Bram jumps up, grabs the rope and climbs the
/// forty-foot cliff": the forty feet are the climb's.
let private clauseEnd =
    Regex(
        @",|:|\b(?:and|then|while|but|as|before|after|until|so|when|where)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private intoTheAir =
    Regex(@"\binto the air\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Words that make a jump a high jump.
let private upward =
    Regex(
        @"\b(?:up|upward|upwards|onto|high|into the air)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Above the high jump, a body reaches up about half its height again: 1.5 x 6 feet (SRD 5.2.1 "Jumping": "you can
/// extend your arms half your height above yourself during the jump"; the sheet has no height, so a tall one).
let private reach = 9

/// The farthest jump no roll can stretch past: twice the SRD running jump, plus the reach on a high jump.
let limit (character: Character) (high: bool) =
    if high then
        2 * max 0 (3 + Sheet.modifier character Strength) + reach
    else
        2 * character.Abilities.Str

/// A jump the words give a distance for in the jump word's own clause, in one sentence: (the text before the jump
/// word, feet, high). Known limit: a thing's size in that clause ("onto the twenty-foot barge") reads as the jump's.
let private jumpsIn (sentence: string) =
    jumpVerb.Matches sentence
    |> Seq.tryHead
    |> Option.bind (fun verb ->
        let rest = sentence.Substring(verb.Index + verb.Length)
        let ends = clauseEnd.Match rest
        let after = verb.Value + (if ends.Success then rest.Substring(0, ends.Index) else rest)

        if dropping.IsMatch(intoTheAir.Replace(after, " ")) then
            None
        else
            distance.Matches after
            |> Seq.choose (fun found ->
                let next = found.Groups[2].Value.ToLowerInvariant()

                if notTheJump.Contains next then None else feet found.Groups[1].Value)
            |> Seq.tryHead
            |> Option.map (fun length -> sentence.Substring(0, verb.Index), length, upward.IsMatch after))

/// Where `text` last names the character (lower case, whole word), if it does.
let private lastNamed (character: Character) (text: string) =
    let lower = text.ToLowerInvariant()

    (Id.character character.Id)
    :: (character.Name.ToLowerInvariant().Split(' ')
        |> Array.filter (fun word -> word.Length >= 3)
        |> List.ofArray)
    |> List.choose (fun word ->
        Regex.Matches(lower, @"(?<![a-z0-9-])" + Regex.Escape word + @"(?![a-z0-9-])")
        |> Seq.tryLast
        |> Option.map _.Index)
    |> List.sortDescending
    |> List.tryHead

/// Each jump past what the jumper can reach, with its jumper and the reason: the party member named last before the
/// jump word in its sentence, or, if none is named there, the only party member with an action. Left to the
/// Interpreter: a jump where someone else here is named after that member, or "it" stands just before the jump word
/// ("Mira shoots the wolf as it leaps"), and a jumper who knows the Jump spell. Quoted lines are a character speaking,
/// not the player's orders.
let beyondReach (world: World) (input: string) (actors: CharacterId list) =
    let party = world.Party |> List.choose world.Characters.TryFind

    let others =
        World.present world |> List.filter (fun character -> not (List.contains character.Id world.Party))

    let lastOf (people: Character list) (before: string) =
        people
        |> List.choose (fun character -> lastNamed character before |> Option.map (fun at -> at, character))
        |> List.sortByDescending fst
        |> List.tryHead

    let someoneElse (before: string) =
        let lastWord =
            Regex.Matches(before.ToLowerInvariant(), "[a-z0-9-]+") |> Seq.tryLast |> Option.map _.Value

        let partyAt = lastOf party before |> Option.map fst |> Option.defaultValue -1
        let otherAt = lastOf others before |> Option.map fst |> Option.defaultValue -1
        lastWord = Some "it" || otherAt > partyAt

    let soleActor =
        match actors |> List.filter (fun actor -> List.contains actor world.Party) |> List.distinct with
        | [ actor ] -> world.Characters.TryFind actor
        | _ -> None

    (Cues.outsideQuotes input).Split([| '.'; '!'; '?'; ';' |])
    |> List.ofArray
    |> List.choose jumpsIn
    |> List.filter (fun (before, _, _) -> not (someoneElse before))
    |> List.choose (fun (before, length, high) ->
        lastOf party before
        |> Option.map snd
        |> Option.orElse soleActor
        |> Option.filter (fun jumper -> not (jumper.Spells |> Option.exists (Set.contains "jump")))
        |> Option.filter (fun jumper -> length > limit jumper high)
        |> Option.map (fun jumper ->
            let how = if high then "up" else "across"
            jumper.Id, $"{jumper.Name} cannot jump {length} feet {how}; no roll stretches a jump that far"))

/// The jump check on a list of actions: the actions of a party member the words make jump past what any roll could
/// reach become Impossible. Acts already Impossible keep their reason.
let refuseBeyond (world: World) (input: string) (actions: PlannedAction list) =
    let refusals = beyondReach world input (actions |> List.map _.Actor) |> List.rev |> Map.ofList // the first reason wins

    actions
    |> List.map (fun action ->
        match refusals.TryFind action.Actor with
        | Some reason when not action.Kind.IsImpossible -> { action with Kind = Impossible reason }
        | _ -> action)
