/// A blow a round page tells that nobody rolled (#210, #400, docs/design/round-pages.md section 6).
module RPGGen.Core.ToldBlows

open System
open System.Text.RegularExpressions

/// Words that tell a weapon attack (#210), present and past: a swing, a blow, a shot, a bite, a missed mark. Not "claws":
/// on round pages it is mostly a member scrabbling at stone.
let private attackWords =
    [ "attack"
      "attacks"
      "attacked"
      "swing"
      "swings"
      "swung"
      "slash"
      "slashes"
      "slashed"
      "strike"
      "strikes"
      "struck"
      "stab"
      "stabs"
      "stabbed"
      "hack"
      "hacks"
      "hacked"
      "cleave"
      "cleaves"
      "cleaved"
      // A lunge is an attack only "at" or "with" something ("lunges toward him" is a move).
      @"lunge[sd]?\s+(?:at|with)"
      @"lunging\s+(?:at|with)"
      "jab"
      "jabs"
      "jabbed"
      "swipe"
      "swipes"
      "swiped"
      "shoot"
      "shoots"
      "shot"
      // Loosing only an arrow or a bolt ("loose grit" is the ground).
      @"loos(?:e|es|ed)\s+(?:\w+\s+){0,2}(?:arrow|arrows|bolt|bolts|shaft)"
      "bite"
      "bites"
      "bit"
      // A miss only of a mark ("misses the subtle shift" is a failed look).
      // Nor the mark of a move ("lunged toward the vessel's edge, but missed his mark", #400).
      @"(?<!\blung(?:e|es|ed|ing)\s+(?:toward|towards|for)\b[^.!?]*)miss(?:es|ed)?\s+(?:his|her|its|their)\s+mark" ]

/// What a blow is struck with, as pages name it.
let private weapons =
    @"(?:\w*sword|dagger|knife|blade|steel|scimitar|rapier|mace|(?:war)?hammer|(?:\w+)?axe|(?:quarter)?staff|spear|club|weapon|arrow|bolt)"

/// Up to three words that may stand between an owner and the weapon: "her heavy, dented".
let private adjectives =
    @"(?:(?!(?:and|but|as|while|the|a|an|to|of|with|from|in|on|for|at|by)\b)[\w-]+,?\s+){0,3}?"

/// A blow told with the weapon in the striker's hand (#400): "thrusting his quarterstaff toward", "lunged forward with her
/// warhammer", and one brought off ("he managed to strike").
let private weaponBlows =
    [ $@"(?:swing|thrust|driv|stabb?|slash|plung|jabb?)(?:s|es|e|ing)?\s+(?:his|her|its|their)\s+{adjectives}{weapons}"
      $@"(?:drove|plunged|thrusts|swung)\s+(?:his|her|its|their)\s+{adjectives}{weapons}"
      $@"lung(?:es|ed|ing)\s+(?:\w+\s+)?with\s+(?:his|her|its|their)\s+{adjectives}{weapons}"
      @"manag(?:es|ed|ing)\s+to\s+(?:strike|swing|slash|stab|hit|land)" ]

/// A blow or a weapon told as doing it by itself (#400): "her strike found only empty air", "her warhammer whistling toward".
/// Not one that is only held, ready or looked back on ("had struck").
let private byItself =
    let things = $@"(?:strike|blow|swing|thrust|slash|stab|shot|attack|{weapons})"

    let doing =
        String.Join(
            "|",
            [ "swung"
              "sw(?:ing|ings|inging)"
              "whistl(?:e|es|ed|ing)"
              "hiss(?:es|ed|ing)?"
              "s(?:ang|ings|inging)"
              "f(?:ound|inds)"
              "m(?:et|eets)"
              "str(?:uck|ikes|iking)"
              "miss(?:es|ed|ing)"
              "connect(?:s|ed|ing)"
              "cut(?:s|ting)?"
              "slic(?:es|ed|ing)"
              "slash(?:es|ed|ing)"
              "bit(?:es|ing)?"
              "arc(?:s|ed|ing)"
              "land(?:s|ed|ing)"
              "crash(?:es|ed|ing)"
              "slam(?:s|med|ming)"
              "glanc(?:es|ed|ing)"
              "skitter(?:s|ed|ing)?"
              "skid(?:s|ded|ding)?"
              "clang(?:s|ed|ing)?"
              "went\\s+wide" ]
        )

    $@"{adjectives}{things}\s+(?:(?!(?:had|has|would|could|might|ready|poised|held|raised|drawn|still)\b)\w+\s+){{0,2}}(?:{doing})"

/// Words for someone told by no name ("the man", "a second attacker"): a pronoun after them is nobody we can tell (#400).
let private anybody =
    [ "man"
      "men"
      "woman"
      "figure"
      "creature"
      "beast"
      "monster"
      "attacker"
      "assailant"
      "stranger"
      "brute"
      "foe"
      "enemy"
      "killer"
      "thug"
      "thief"
      "bandit"
      "guard"
      "guardsman"
      "soldier"
      "sailor"
      "enforcer"
      "assassin"
      "warrior"
      "scavenger"
      "construct" ]

/// What stands before a name that something is done to: "lunged at Fenn", "caught Hilde", "to shield the wizard" (#400).
let private doneTo =
    let before =
        [ "at"
          "toward"
          "towards"
          "against"
          "into"
          "onto"
          "past"
          "for"
          "from"
          "with"
          "on"
          "over"
          "of"
          "to"
          "behind"
          "beside"
          "near"
          "between"
          "by"
          "around"
          "above"
          "below"
          "through"
          "inside"
          "catch(?:es|ing)"
          "caught"
          "str(?:uck|ikes|iking)"
          "hit(?:s|ting)?"
          "miss(?:es|ed|ing)"
          "bit(?:es|ing)?"
          "find(?:s|ing)"
          "found"
          "knock(?:s|ed|ing)"
          "sen(?:t|ds|ding)"
          "leav(?:es|ing)"
          "left"
          "sho(?:ves|ved|ving)"
          "push(?:es|ed|ing)"
          "attack(?:s|ed|ing)"
          "grab(?:s|bed|bing)"
          "protect(?:s|ed|ing)?" ]
        |> String.concat "|"

    Regex($@"\b(?:{before}|to\s+\w+)\s+(?:the\s+)?$", RegexOptions.IgnoreCase)

/// The peoples a page may call a hero by ("the dwarf").
let private peoples =
    Cues.wholeWords
        [ "dwarf"
          "elf"
          "half-elf"
          "halfling"
          "human"
          "gnome"
          "orc"
          "half-orc"
          "tiefling"
          "dragonborn"
          "goliath" ]

/// A text cut where its subject can change: a sentence end, a semicolon, or a joining word ("but", "as", "while",
/// "and" after a comma).
let private clauseBreak =
    Regex(
        @"[.!?;:]+|,\s*(?:but|and|yet|while|as)\b|\s(?:but|as|while|when|before|until|then)\s",
        RegexOptions.IgnoreCase
    )

/// Who was in a contest by the dice of a round page. A shove told as a shield swung into a wolf is the contest, not an attack
/// the dice lack; a weapon's blow beside it is one (#400), unless their own order is a blow ("swings her warhammer wide to
/// push it back").
let private contestants (rolls: RollResult list) =
    rolls
    |> List.choose (function
        | Contested(actor, _, _, _, _) -> Some actor
        | _ -> None)
    |> Set.ofList

let private weaponWords =
    let blows = String.Join("|", attackWords)
    Regex($@"\b(?:{weapons}|{blows}|striking|swinging|slashing|stabbing)\b", RegexOptions.IgnoreCase)

/// Who struck a blow by the dice of a round page: an attack's attacker, and the caster of a harmful spell whose target rolled
/// a saving throw or whose cast rolled no d20 (#219: a save spell's roll is the dice of that attack).
let private strikers (rolls: RollResult list) (actions: PlannedAction list) =
    let rolled =
        rolls
        |> List.choose (function
            | Attacked(attacker, _, _, _, _, _, _, _) -> Some attacker
            | _ -> None)

    let saved =
        rolls
        |> List.choose (function
            | Checked(target, SavingThrow _, _, _, _) -> Some target
            | _ -> None)
        |> Set.ofList

    let unrolled =
        rolls
        |> List.choose (function
            | Unrolled actor -> Some actor
            | _ -> None)
        |> Set.ofList

    let casters =
        actions
        |> List.choose (fun action ->
            harmfulCast action.Kind
            |> Option.filter (fun targets -> unrolled.Contains action.Actor || targets |> List.exists saved.Contains)
            |> Option.map (fun _ -> action.Actor))

    rolled @ casters |> Set.ofList

/// The combatants of a round page standing at the round's start whose dice have no attack and no contest of theirs
/// (#210): the turns on which a text could tell an attack that did not happen.
let unarmedTurns (before: World) (rolls: RollResult list) (actions: PlannedAction list) (combat: Combat) =
    let attackers = Set.union (strikers rolls actions) (contestants rolls)

    combat.Order
    |> List.map _.Id
    |> List.filter (fun id ->
        not (attackers.Contains id)
        && before.Characters.TryFind id |> Option.exists (fun character -> character.Life = Alive))

/// A blow a text tells: whose, and where in the text it is told.
type ToldBlow = { Who: CharacterId; At: int }

/// The walk through a text's names, pronouns and attack words, in order.
type private Reading =
    {
        /// The latest named.
        Latest: CharacterId list
        /// The latest named as doing something, not as done to.
        Doer: CharacterId list
        /// The latest told of has no name: a pronoun is nobody we can tell.
        IsUnnamed: bool
        /// The clause's subject so far, the likeliest first.
        Subject: (int * CharacterId list list) option
        /// An article, "held her" (a strike), "no", "of", "in", "to", a modal, "not" or a form of "be" came last: the next
        /// attack word is a noun ("a clumsy swing"), not done ("ready to strike", "did not strike"), or done to the subject
        /// ("Hilde is struck").
        IsNoun: bool
        /// Where a blow is told, whether with a weapon, and whose it may be, the likeliest first.
        Told: (int * bool * CharacterId list list) list
    }

/// The weapon attacks a text tells that the round's dice do not have (#210): on a round page, of someone standing at the
/// round's start with no attack of theirs in the dice, written as the subject of an attack word. The subject is the nearest
/// mention before it in its clause: a name (in full, or its first or last word, so "the wolf" stands for every wolf in the
/// fight; "Bram's blade" is Bram; a hero also by class or people) or "he", "she" or "it" ("it" only for foes). Someone named
/// only as struck or approached ("lunged at Fenn") is no subject. A pronoun may mean the last one who did something or the
/// last one named: the blow counts only if neither attacked. After someone told by no name ("the man") it stands for nobody
/// until the next one named as doing something (#400). "his" and "her" are no subject ("her robes ... bit" is a blade), but
/// their own weapon or blow is told of them ("her strike found only air", #400). A word naming several combatants counts only
/// when none of the standing ones attacked. Members down all round are left out (#115's DownedActing). A heuristic.
/// Every blow is given, with whether the dice have it: the likeliest who did not strike, or those who did.
let private read
    (before: World)
    (combat: Combat)
    (rolls: RollResult list)
    (actions: PlannedAction list)
    (text: string)
    =
    let attackers = strikers rolls actions
    let contestants = contestants rolls

    let ordersBlow id = actions |> List.exists (fun action -> action.Actor = id && weaponWords.IsMatch action.Intent)

    let standing id = before.Characters.TryFind id |> Option.exists (fun character -> character.Life = Alive)

    // Each word that names a combatant, and every combatant it names.
    let names =
        combat.Order
        |> List.collect (fun combatant ->
            before.Characters.TryFind combatant.Id
            |> Option.map (fun character ->
                let parts = character.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)

                [ character.Name
                  Array.head parts
                  Array.last parts
                  if combatant.Side = PartySide then
                      yield! Option.toList character.Class

                      for people in peoples.Matches character.Concept do
                          people.Value ]
                |> List.map _.ToLowerInvariant()
                |> List.distinct
                |> List.filter (fun name -> name <> "the" && name <> "a")
                |> List.map (fun name -> name, combatant.Id))
            |> Option.defaultValue [])
        |> List.groupBy fst
        |> List.map (fun (name, pairs) -> name, pairs |> List.map snd |> List.distinct)

    if names.IsEmpty then
        []
    else
        let nameMap = Map.ofList names

        let name =
            names
            |> List.map fst
            |> List.sortByDescending String.length
            |> List.map Regex.Escape
            |> String.concat "|"

        let nameless =
            let words = anybody |> List.filter (nameMap.ContainsKey >> not) |> String.concat "|"
            $@"(?:the|a|an|one|another)\s+(?:[\w-]+\s+)?(?:{words})"

        // A swing of a shield, a torch or a sack is a guard or a look, not a blow.
        let attack =
            let words = String.Join("|", attackWords)
            $@"(?:{words})(?!\s+(?:his|her|its|their|the|a)\s+(?:\w+\s+){{0,2}}(?:shield|torch|lantern|sack)\b)"

        let withWeapon = String.Join("|", weaponBlows)

        let article =
            @"(?:hold|holds|held|holding)\s+(?:his|her|its|their)|a|an|the|another|no|of|in|to|could|would|might|can|cannot|not|never|is|was|are|were|been"

        let token =
            Regex(
                $@"\b(?:(?<own>(?:(?<whose>{name})['’]s|(?<he>his)|her|(?<its>its))\s+{byItself})|(?<name>{name})(?:['’]s)?|(?<nameless>{nameless})(?!['’]s)|(?<person>(?<he>he)|she)|(?<thing>it)|(?<article>{article})|(?<weapon>{withWeapon})|(?<attack>{attack}))\b",
                RegexOptions.IgnoreCase
            )

        let isFoe id = combat.Order |> List.exists (fun combatant -> combatant.Id = id && combatant.Side = FoeSide)

        let breaks = clauseBreak.Matches text |> Seq.map _.Index |> Set.ofSeq

        let clauseOf position = breaks |> Set.filter (fun cut -> cut < position) |> Set.count

        /// Whether "he" or "she" can be them: by their pronouns, where the story knows them; a foe that cannot talk is "it".
        let fits (found: Match) id =
            before.Characters.TryFind id
            |> Option.forall (fun one ->
                match one.Pronouns with
                | Some Pronouns.He -> found.Groups["he"].Success
                | Some Pronouns.She -> not found.Groups["he"].Success
                | _ -> not (isFoe id) || Srd.talks one.StatBlock)

        /// Whom a pronoun may mean: the one who acts first, then the last one named.
        let meant (found: Match) (reading: Reading) =
            if reading.IsUnnamed then
                []
            else
                [ reading.Doer; reading.Latest ]
                |> List.map (List.filter (fits found))
                |> List.filter (List.isEmpty >> not)
                |> List.distinct

        let step (reading: Reading) (found: Match) =
            let has (group: string) = found.Groups[group].Success

            let named (group: string) = nameMap[found.Groups[group].Value.ToLowerInvariant()]

            let clause = clauseOf found.Index
            // A subject from an earlier clause does not carry over.
            let subject = reading.Subject |> Option.filter (fun (at, _) -> at = clause)

            let next =
                { reading with
                    Subject = subject
                    IsNoun = false }

            if has "own" then
                let whose =
                    if has "whose" then [ named "whose" ]
                    elif has "its" then [ reading.Latest |> List.filter isFoe ]
                    else meant found reading

                { next with
                    Told = (found.Index, true, whose) :: reading.Told }
            elif has "name" && doneTo.IsMatch(text.Substring(0, found.Index)) then
                { next with Latest = named "name" }
            elif has "name" then
                { next with
                    Latest = named "name"
                    Doer = named "name"
                    IsUnnamed = false
                    Subject = Some(clause, [ named "name" ]) }
            elif has "nameless" then
                { next with
                    Latest = []
                    Doer = []
                    IsUnnamed = true
                    Subject = None }
            elif has "person" then
                match meant found reading with
                | [] -> next
                | someone ->
                    { next with
                        Subject = Some(clause, someone) }
            elif has "thing" then
                match reading.Latest |> List.filter isFoe with
                | [] -> next
                | foes ->
                    { next with
                        Subject = Some(clause, [ foes ]) }
            elif has "article" then
                { next with IsNoun = true }
            else
                match subject with
                | Some(_, someone) when not reading.IsNoun ->
                    { next with
                        Told = (found.Index, has "weapon", someone) :: reading.Told }
                | _ -> next

        let nothing =
            { Latest = []
              Doer = []
              IsUnnamed = false
              Subject = None
              IsNoun = false
              Told = [] }

        (nothing, token.Matches text)
        ||> Seq.fold step
        |> _.Told
        |> List.rev
        |> List.collect (fun (index, isWeapon, someone) ->
            let up = someone |> List.map (List.filter standing) |> List.filter (List.isEmpty >> not)

            // In a contest, only a weapon's blow that they did not set out to strike is one.
            let hasStruck id = attackers.Contains id || (contestants.Contains id && (not isWeapon || ordersBlow id))

            match up, up |> List.concat |> List.filter hasStruck |> List.distinct with
            | [], _ -> []
            | likeliest :: _, [] -> likeliest |> List.map (fun id -> false, { Who = id; At = index })
            | _, struck -> struck |> List.map (fun id -> true, { Who = id; At = index }))

/// The blows a text tells that the round's dice do not have.
let find before combat rolls actions text =
    read before combat rolls actions text |> List.filter (fst >> not) |> List.map snd

/// The blows a text tells that the dice have, of everyone it may mean.
let rolled before combat rolls actions text = read before combat rolls actions text |> List.filter fst |> List.map snd

/// Who a text writes as attacking without dice (`find`), each once.
let withoutDice before combat rolls actions text =
    find before combat rolls actions text |> List.map _.Who |> List.distinct
