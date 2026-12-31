/// A false refusal of one plain Bonus Action spell (#614, docs/design/bonus-acts.md section 7): "Vane hexes the robber" refused as
/// one spell too many. Only when the whole line is that spell and whom it is for, so that words which merely speak of a spell
/// never cast it.
module RPGGen.Core.BonusActs

open System
open System.Text.RegularExpressions

let private pattern text = Regex(text, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// A refusal for the count of acts in a turn: false for a spell alone.
let private ofCount =
    pattern
        @"\b(?:in|during|per|within)\s+(?:one|an?|the\s+same|a\s+single)\s+(?:combat\s+)?(?:action|round|turn)\b|\bper\s+(?:round|turn)\b|\balready\b.{0,20}\baction\b|\b(?:one|two|second)\s+(?:actions?|orders?|spells?)\b"

let private ofLacking =
    pattern
        @"\b(?:not|n['’]t|cannot|no)\b.{0,30}\b(?:have|has|know|known|list|possess)\b|\bhas\s+no\b|\bis\s+an?\s+\w+\s+spell\b"

/// Words that say a spell without its name.
let private verbs = Map [ "hunters-mark", "marks?"; "hex", "hexes" ]

let private nameOf (spell: Spells.SpellData) =
    spell.Name.Split ' '
    |> Array.map (fun word -> Regex.Escape(word).Replace("'", "['’]?"))
    |> String.concat @"[\s-]*"

let private wordsOf (text: string) =
    text.ToLowerInvariant().Split([| ' '; '-' |], StringSplitOptions.RemoveEmptyEntries)

/// Whom the line casts this spell on, in the player's words ("" for nobody named). None: the line is anything else.
let private plainly (hero: Character) (spell: Spells.SpellData) (input: string) =
    let names = hero.Name :: List.ofArray (wordsOf hero.Name) |> List.map Regex.Escape |> String.concat "|"
    let said = nameOf spell :: Option.toList (verbs.TryFind spell.Key) |> String.concat "|"

    let line =
        pattern
            $@"^\s*(?:(?:I|{names})\b[\s,:]*)?(?:(?:casts?|uses?|speaks?)\s+)?(?:(?:an?|the|my|his|her|their)\s+)?(?:{said})\b(?:\s+(?:on|upon|at|to|for)\b)?(?:\s+(?:the|that|this))?(?<whom>(?:\s+[\w'’-]+)*)[\s.!]*$"

    let found = line.Match input
    if found.Success then Some(found.Groups["whom"].Value.Trim()) else None

/// Whom those words mean. None: nobody here, or more than one.
let private targetOf (world: World) (hero: Character) (spell: Spells.SpellData) (whom: string) =
    let isFoe (person: Character) = person.Kind = NonPlayer && person.Attitude = Hostile && person.Life = Alive
    let isAtFoe = List.contains spell.Key [ "hunters-mark"; "hex"; "spiritual-weapon" ]

    let able =
        World.present world
        |> List.filter (fun person -> if isAtFoe then isFoe person else person.Life <> Dead && not (isFoe person))

    match wordsOf whom with
    | [||]
    | [| "him" | "her" | "it" | "them" |] when isAtFoe -> List.tryExactlyOne able
    | [||] when not spell.Effect.IsHealing -> Some hero
    | [||] -> None
    | [| "me" | "myself" | "himself" | "herself" | "themself" |] when not isAtFoe -> Some hero
    | said ->
        let holds (own: string array) = said |> Array.forall (fun word -> Array.contains word own)
        let named isNamed = able |> List.filter isNamed |> List.tryExactlyOne

        // By the whole name, by part of it, else by what they are ("the skeleton").
        named (fun person -> wordsOf person.Name = said)
        |> Option.orElse (named (fun person -> holds (wordsOf person.Name)))
        |> Option.orElse (named (_.StatBlock >> Option.exists (wordsOf >> holds)))

/// The spell in place of a refusal for the count of acts, or for the lack of a spell that the hero knows. Only when Core would play
/// it now, and only for a hero whose every order is refused.
let mendRefusal (world: World) (input: string) (actions: PlannedAction list) =
    let mended (order: PlannedAction) (reason: string) =
        World.heroes world
        |> List.tryFind (fun hero -> hero.Id = order.Actor)
        |> Option.bind (fun hero ->
            hero.Spells
            |> Option.defaultValue Set.empty
            |> Set.toList
            |> List.choose Spells.tryFind
            |> List.tryPick (fun spell ->
                let isFalse =
                    ofCount.IsMatch reason || (ofLacking.IsMatch reason && (pattern (nameOf spell)).IsMatch reason)

                if isFalse && isBonusCast (Cast(SpellId spell.Key, [])) then
                    plainly hero spell input
                    |> Option.bind (targetOf world hero spell)
                    |> Option.map (fun target ->
                        { order with
                            Intent = $"{hero.Name} casts {spell.Name} on {target.Name}"
                            Kind = Cast(SpellId spell.Key, [ target.Id ]) })
                    |> Option.filter (Mechanics.isUsable world)
                else
                    None))

    (actions, actions |> List.distinctBy _.Actor)
    ||> List.fold (fun actions first ->
        let own = actions |> List.filter (fun action -> action.Actor = first.Actor)

        match first.Kind with
        | Impossible reason when own |> List.forall _.Kind.IsImpossible ->
            match mended first reason with
            | Some cast ->
                actions
                |> List.choose (fun action ->
                    if obj.ReferenceEquals(action, first) then Some cast
                    elif action.Actor = first.Actor then None
                    else Some action)
            | None -> actions
        | _ -> actions)
