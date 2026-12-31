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
        @"\b(?:one|two|second|single)\s+(?:actions?|orders?|spells?)\b|\balready\s+(?:used|taken)\b.{0,12}\baction\b|\bin\s+the\s+same\s+(?:action|round|turn)\b"

/// Words that say a spell without its name.
let private verbs = Map [ "hunters-mark", "marks?"; "hex", "hexes" ]

let private nameOf (spell: Spells.SpellData) =
    spell.Name.Split ' '
    |> Array.map (fun word -> Regex.Escape(word).Replace("'", "['’]?"))
    |> String.concat @"[\s-]*"

let private wordsOf (text: string) =
    text.ToLowerInvariant().Split([| ' '; '-' |], StringSplitOptions.RemoveEmptyEntries)

/// "me" is the hero only in a line that says "I": in "Cora casts healing word on me" it is nobody that code knows.
let private saysI = pattern @"^\s*I\b"

/// Whom the line casts this spell on, in the player's words ("" for nobody named). None: the line is anything else.
let private plainly (hero: Character) (spell: Spells.SpellData) (input: string) =
    let names = hero.Name :: List.ofArray (wordsOf hero.Name) |> List.map Regex.Escape |> String.concat "|"
    let said = nameOf spell :: Option.toList (verbs.TryFind spell.Key) |> String.concat "|"

    let line =
        pattern
            $@"^\s*(?:(?:I|{names})\b[\s,:]*)?(?:(?:casts?|uses?|speaks?)\s+)?(?:(?:an?|the|my|his|her|their)\s+)?(?:{said})\b(?:\s+(?:on|upon|at|to|for)\b)?(?:\s+(?:the|that|this))?(?<whom>(?:\s+[\w'’-]+)*)[\s.!]*$"

    let found = line.Match input
    let whom = found.Groups["whom"].Value.Trim()

    if
        found.Success
        && (saysI.IsMatch input || not (List.contains (whom.ToLowerInvariant()) [ "me"; "myself" ]))
    then
        Some whom
    else
        None

/// Whom those words mean, of the people the players can see. None: nobody, more than one, or somebody the spell is not for.
let private targetOf (world: World) (hero: Character) (spell: Spells.SpellData) (whom: string) =
    let isFoe (person: Character) = person.Kind = NonPlayer && person.Attitude = Hostile

    let isMeant (person: Character) =
        person.Life <> Dead
        && isFoe person = List.contains spell.Key [ "hunters-mark"; "hex"; "spiritual-weapon" ]

    match wordsOf whom with
    | [||] when spell.Targets = Spells.SelfOnly -> Some hero
    | [||] -> None
    | [| "me" | "myself" | "himself" | "herself" | "themself" |] -> Some hero
    | said ->
        let here = World.present world |> List.filter (fun person -> not (person.Tags.Contains "hidden"))
        let holds (own: string array) = said |> Array.forall (fun word -> Array.contains word own)

        // By the whole name, by part of it, else by what they are ("the skeleton").
        [ fun (person: Character) -> wordsOf person.Name = said
          fun person -> holds (wordsOf person.Name)
          fun person -> person.StatBlock |> Option.exists (wordsOf >> holds) ]
        |> List.map (fun isNamed -> List.filter isNamed here)
        |> List.tryFind (_.IsEmpty >> not)
        |> Option.bind List.tryExactlyOne
    |> Option.filter isMeant

/// The refusal is for the count of acts, or for the lack of this spell, which the hero knows.
let private isFalse (spell: Spells.SpellData) (reason: string) =
    let name = nameOf spell

    ofCount.IsMatch reason
    || (pattern
            $@"(?:\bnot|n['’]t)\s+(?:have|know|possess|list)\s+(?:the\s+|an?\s+)?{name}\b|\bcannot\s+cast\s+{name}\s*[;,:]\s+it\s+is\s+an?\s+\w+\s+spell\b|\bnot\s+a\s+spellcaster\b")
        .IsMatch
        reason

/// The spell in place of a hero's false refusals. Only when Core would play it now and the hero does not hold it already.
let mendRefusal (world: World) (input: string) (actions: PlannedAction list) =
    let mended (hero: Character) (own: PlannedAction list) =
        let knows (spell: Spells.SpellData) (other: Character) = other.Spells |> Option.exists (Set.contains spell.Key)

        let refusals =
            own
            |> List.choose (fun order ->
                match order.Kind with
                | Impossible reason -> Some reason
                | _ -> None)

        hero.Spells
        |> Option.defaultValue Set.empty
        |> Set.toList
        |> List.choose Spells.tryFind
        |> List.filter (fun spell ->
            isBonusCast (Cast(SpellId spell.Key, []))
            && refusals.Length = own.Length
            && refusals |> List.forall (isFalse spell)
            && not (hero.Concentration |> Option.exists (fun held -> held.Spell = spell.Key))
            // "I hex the wolf", with two who know it: whose?
            && (Cues.namesSomeone hero.Name (Id.character hero.Id) input
                || World.heroes world |> List.filter (knows spell) |> List.length = 1))
        |> List.tryPick (fun spell ->
            plainly hero spell input
            |> Option.bind (targetOf world hero spell)
            |> Option.map (fun target ->
                { own.Head with
                    Intent = $"{hero.Name} casts {spell.Name} on {target.Name}"
                    Kind = Cast(SpellId spell.Key, [ target.Id ]) })
            |> Option.filter (Mechanics.isUsable world))

    let casts =
        World.heroes world
        |> List.choose (fun hero ->
            match actions |> List.filter (fun action -> action.Actor = hero.Id) with
            | [] -> None
            | own -> mended hero own |> Option.map (fun cast -> hero.Id, cast))
        |> Map.ofList

    // Each cast where that hero's first order stood.
    (Set.empty, actions)
    ||> List.mapFold (fun placed action ->
        match casts.TryFind action.Actor with
        | None -> [ action ], placed
        | Some cast -> (if placed.Contains action.Actor then [] else [ cast ]), placed.Add action.Actor)
    |> fst
    |> List.concat
