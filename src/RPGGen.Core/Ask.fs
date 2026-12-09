/// Questions to the DM (#120) that code answers from the party's own sheets, with no model call: hit points,
/// conditions and exhaustion, spell slots, hit dice and other uses left, the spells a caster has, and what an SRD
/// spell does. Only the party's sheets are read. A question about anyone else, or one these rules do not cover, gets
/// None and goes to the DM (the model, on the players' view). An answer never passes time or changes the world.
module RPGGen.Core.Ask

open System
open System.Text.RegularExpressions

/// What a rules question asks about.
type Topic =
    | HitPoints
    | Conditions
    | Slots
    | KnownSpells
    | HitDice
    /// One SRD spell, by key.
    | SpellRules of string
    /// A pool on a party member's sheet that is not slots or hit dice, by its Resources name ("second-wind").
    | Uses of string

/// The `/check` command the quill offers when a question needs a roll ("is he lying?" -> `/check insight`). Code
/// writes it, never the model, so it always parses (Commands.parse).
let checkOffer (skill: Skill) =
    $"/check {(Commands.skillName skill).ToLowerInvariant()}"

let private lower (text: string) = text.ToLowerInvariant()

/// The phrase stands as whole words in the text (both lower case).
let private mentions (text: string) (phrase: string) =
    phrase <> "" && Regex.IsMatch(text, $@"(^|[^a-z0-9-]){Regex.Escape phrase}($|[^a-z0-9-])")

/// Ways a character is named: their whole name, and its first word ("Old Tam", "old").
let private namesOf (character: Character) =
    let name = lower (character.Name.Trim())
    let first = name.Split(' ', StringSplitOptions.RemoveEmptyEntries) |> Array.tryHead |> Option.toList
    (name :: first) |> List.distinct |> List.filter (fun word -> word.Length > 1)

let private named (text: string) (character: Character) = namesOf character |> List.exists (mentions text)

let private conditionWords =
    [ Blinded; Charmed; Deafened; Frightened; Grappled; Incapacitated; Invisible; Paralyzed; Petrified; Poisoned; Prone; Restrained; Stunned; Unconscious ]
    |> List.map (string >> lower)

/// A pool's name as words ("second-wind" -> "second wind").
let private poolWords (name: string) = lower (name.Replace('-', ' '))

let private isSlotPool (name: string) =
    name = Spellcasting.pactPool || name.StartsWith "spell-slots-"

/// The SRD spell the question asks about: its name stands in the question, and the question is about a spell
/// ("what does Fire Bolt do?", "can I cast Light?"), so "is there any light?" stays with the DM.
let private spellAsked (text: string) =
    let aboutSpells =
        [ "what does"; "what is"; "what's"; "how does"; "spell"; "cast"; "tell me about" ] |> List.exists text.Contains

    if not aboutSpells then
        None
    else
        Spells.spells
        |> List.filter (fun spell -> mentions text (lower spell.Name))
        |> List.sortByDescending _.Name.Length
        |> List.tryHead
        |> Option.map _.Key

/// The topic of a question, from its words; None when it is not a rules question code answers.
let private topicOf (party: Character list) (text: string) =
    let has (words: string list) = words |> List.exists (mentions text)

    let pool =
        party
        |> List.collect (fun character -> character.Resources |> Map.toList |> List.map fst)
        |> List.filter (fun name -> not (isSlotPool name) && name <> "hit-dice")
        |> List.distinct
        |> List.tryFind (fun name -> mentions text (poolWords name))

    match spellAsked text with
    | Some key -> Some(SpellRules key)
    | None ->
        if has [ "slot"; "slots"; "pact slots" ] then Some Slots
        elif has [ "hit dice"; "hit die" ] then Some HitDice
        elif has [ "hp"; "hit points"; "hit point"; "health" ] then Some HitPoints
        elif has ("condition" :: "conditions" :: "exhaustion" :: "exhausted" :: conditionWords) then Some Conditions
        elif has [ "spells"; "cantrips" ] then Some KnownSpells
        else pool |> Option.map Uses

let private plural (count: int) (one: string) (many: string) = if count = 1 then $"{count} {one}" else $"{count} {many}"

let private ordinal (level: int) =
    match level with
    | 1 -> "1st"
    | 2 -> "2nd"
    | 3 -> "3rd"
    | other -> $"{other}th"

let private spanText (span: Spells.Span) =
    match span with
    | Spells.Rounds count -> plural count "round" "rounds"
    | Spells.Minutes count -> plural count "minute" "minutes"
    | Spells.Hours count -> plural count "hour" "hours"
    | Spells.Days count -> plural count "day" "days"

let private castingText (time: Spells.CastingTime) =
    match time with
    | Spells.Action
    | Spells.Reaction -> "an action"
    | Spells.BonusAction -> "a bonus action"
    | Spells.Longer span -> spanText span

let private rangeText (range: Spells.SpellRange) =
    match range with
    | Spells.Self -> "self"
    | Spells.Touch -> "touch"
    | Spells.Feet feet -> $"{feet} feet"
    | Spells.Miles miles -> plural miles "mile" "miles"
    | Spells.Unlimited -> "unlimited"

let private damageText (damage: Spells.SpellDamage) =
    let modifier = if damage.AddModifier then " + spellcasting modifier" else ""
    $"{Dice.format damage.Dice}{modifier} {lower (string damage.Type)} damage"

let private effectText (effect: Spells.SpellEffect) =
    let conditions (list: Condition list) =
        list |> List.map (string >> lower) |> String.concat " and "

    match effect with
    | Spells.SpellAttack attack ->
        let kind = if attack.Melee then "melee" else "ranged"
        let rays = if attack.Rays > 1 then $"{attack.Rays} {kind} spell attacks" else $"a {kind} spell attack"
        let onHit = if attack.OnHit.IsEmpty then "" else $", and the target is {conditions attack.OnHit}"
        $"{rays}: {damageText attack.Damage} on a hit{onHit}."
    | Spells.ForcedSave save ->
        let failed =
            [ yield! save.Damage |> Option.map damageText |> Option.toList
              if not save.OnFail.IsEmpty then $"the target is {conditions save.OnFail}" ]
            |> String.concat " and "

        let half = if save.Half && save.Damage.IsSome then " (half the damage on a success)" else ""
        let outcome = if failed = "" then "" else $": on a failure, {failed}{half}"
        $"a {string save.Ability} saving throw{outcome}."
    | Spells.AutoHit(damage, darts) -> $"""{plural darts "dart" "darts"} that always hit, each {damageText damage}."""
    | Spells.Healing(dice, addModifier) ->
        let modifier = if addModifier then " + spellcasting modifier" else ""
        $"the target regains {Dice.format dice}{modifier} hit points."
    | Spells.Narrated -> "the story says what it does."

let private spellText (party: Character list) (key: string) =
    match Spells.tryFind key with
    | None -> None
    | Some spell ->
        let level =
            let school = lower (string spell.School)
            let article = if "aeiou".Contains school[0] then "an" else "a"
            if spell.Level = 0 then $"{article} {school} cantrip"
            else $"a {ordinal spell.Level}-level {school} spell"

        let duration =
            match spell.Duration with
            | Spells.Instantaneous -> "instantaneous"
            | Spells.UntilDispelled -> "until dispelled"
            | Spells.For span -> (if spell.Concentration then "Concentration, up to " else "") + spanText span

        let knowers =
            party
            |> List.filter (fun character -> character.Spells |> Option.exists (Set.contains key))
            |> List.map _.Name

        let who =
            match knowers with
            | [] -> "Nobody in the party has it ready."
            | names -> $"""{String.concat " and " names} {(if names.Length = 1 then "has" else "have")} it ready."""

        Some
            $"{spell.Name} is {level}. Casting time {castingText spell.CastingTime}, range {rangeText spell.Range}, duration {duration}. It is {effectText spell.Effect} {who}"

let private slotsText (character: Character) =
    let pools =
        character.Resources
        |> Map.toList
        |> List.filter (fst >> isSlotPool)
        |> List.sortBy fst

    if pools.IsEmpty then
        $"{character.Name} casts no spells."
    else
        let level (name: string) =
            if name = Spellcasting.pactPool then
                $"{ordinal (Spellcasting.pactSlotLevel character.Level)}-level pact"
            else
                ordinal (int (name.Substring "spell-slots-".Length)) + "-level"

        let lines = pools |> List.map (fun (name, pool) -> $"{pool.Current} of {pool.Max} {level name}")
        $"""{character.Name} has {String.concat ", " lines} slots left."""

let private hpText (character: Character) =
    let temp = if character.Hp.Temp > 0 then $" (and {character.Hp.Temp} temporary)" else ""

    let life =
        match character.Life with
        | Alive -> ""
        | Down -> " and is down"
        | Dead -> " and is dead"

    $"{character.Name} has {character.Hp.Current} of {character.Hp.Max} hit points{temp}{life}."

let private conditionsText (character: Character) =
    let conditions = character.Conditions |> Map.toList |> List.map (fst >> string >> lower)
    let exhaustion = if character.Exhaustion > 0 then [ $"exhaustion level {character.Exhaustion}" ] else []

    match conditions @ exhaustion with
    | [] -> $"{character.Name} has no conditions."
    | all -> $"""{character.Name} is {String.concat ", " all}."""

let private spellsText (character: Character) =
    match character.Spells with
    | None -> $"{character.Name} casts no spells."
    | Some keys ->
        let names level =
            keys
            |> Set.toList
            |> List.choose Spells.tryFind
            |> List.filter level
            |> List.map _.Name
            |> List.sort

        let cantrips = names (fun spell -> spell.Level = 0)
        let levelled = names (fun spell -> spell.Level > 0)

        let part title (list: string list) =
            if list.IsEmpty then [] else [ $"""{title}: {String.concat ", " list}""" ]

        match part "cantrips" cantrips @ part "spells" levelled with
        | [] -> $"{character.Name} has no spells ready."
        | parts -> $"""{character.Name} has {String.concat "; " parts}."""

let private poolText (name: string) (character: Character) =
    match character.Resources.TryFind name with
    | Some pool ->
        let back =
            match pool.Recharge with
            | OnShortRest -> " They come back on a short or long rest."
            | OnLongRest -> " They come back on a long rest."
            | Never -> ""

        Some $"{character.Name} has {pool.Current} of {pool.Max} uses of {poolWords name} left.{back}"
    | None -> None

let private hitDiceText (character: Character) =
    $"{character.Name} has {character.HitDice.Current} of {character.HitDice.Max} hit dice (d{character.HitDie}) left."

/// The answer code gives to a question about the party's sheets, or None when it is for the DM. Asked about named
/// party members, it answers for them; "I", "me" or "my" means `speaker`; otherwise the whole party. A question that
/// names anyone outside the party is the DM's (code never reads another character's sheet).
let answer (world: World) (speaker: CharacterId option) (question: string) : string option =
    let text = lower (question.Trim())
    let party = world.Party |> List.choose world.Characters.TryFind

    let outsiders =
        world.Characters.Values
        |> Seq.filter (fun character -> not (world.Party |> List.contains character.Id))
        |> Seq.exists (named text)

    if text = "" || outsiders then
        None
    else
        let speakers =
            match party |> List.filter (named text) with
            | [] when [ "i"; "me"; "my"; "am" ] |> List.exists (mentions text) ->
                speaker |> Option.bind world.Characters.TryFind |> Option.toList
            | [] -> party
            | some -> some

        let each (line: Character -> string) =
            match speakers |> List.map line with
            | [] -> None
            | lines -> Some(String.concat " " lines)

        match topicOf party text with
        | None -> None
        | Some(SpellRules key) -> spellText party key
        | Some HitPoints -> each hpText
        | Some Conditions -> each conditionsText
        | Some HitDice -> each hitDiceText
        | Some Slots ->
            // Asked of the whole party, only the casters answer (unless nobody casts).
            let casters = speakers |> List.filter (fun character -> character.Resources |> Map.exists (fun name _ -> isSlotPool name))
            let asked = if speakers = party && not casters.IsEmpty then casters else speakers
            Some(asked |> List.map slotsText |> String.concat " ")
        | Some KnownSpells ->
            let casters = speakers |> List.filter (fun character -> character.Spells.IsSome)
            let asked = if speakers = party && not casters.IsEmpty then casters else speakers
            Some(asked |> List.map spellsText |> String.concat " ")
        | Some(Uses name) ->
            match speakers |> List.choose (poolText name) with
            | [] -> None
            | lines -> Some(String.concat " " lines)
