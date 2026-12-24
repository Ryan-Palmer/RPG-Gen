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

/// Someone told by no name ("the man", "the heavy creature"): "he" and "it" after it are nobody we can tell (#400).
let private nameless =
    @"the\s+(?:\w+\s+)?(?:man|woman|figure|creature|beast|attacker|assailant|stranger|brute)"

/// A text cut where its subject can change: a sentence end, a semicolon, or a joining word ("but", "as", "while",
/// "and" after a comma).
let private clauseBreak =
    Regex(
        @"[.!?;:]+|,\s*(?:but|and|yet|while|as)\b|\s(?:but|as|while|when|before|until|then)\s",
        RegexOptions.IgnoreCase
    )

/// Who struck a blow by the dice of a round page: an attack's attacker or a contest's actor (a shove told as a shield
/// swung into a wolf is the contest, not an attack the dice lack), and the caster of a harmful spell whose target rolled
/// a saving throw or whose cast rolled no d20 (#219: a save spell's roll is the dice of that attack).
let private strikers (rolls: RollResult list) (actions: PlannedAction list) =
    let rolled =
        rolls
        |> List.choose (function
            | Attacked(attacker, _, _, _, _, _, _, _) -> Some attacker
            | Contested(actor, _, _, _, _) -> Some actor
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
    let attackers = strikers rolls actions

    combat.Order
    |> List.map _.Id
    |> List.filter (fun id ->
        not (attackers.Contains id)
        && before.Characters.TryFind id |> Option.exists (fun character -> character.Life = Alive))

/// The combatants a text writes as making a weapon attack that the round's dice do not give them (#210): on a round
/// page, someone standing at the round's start with no attack or contest of theirs in the dice (`unarmedTurns`),
/// written as the subject of an attack word. The subject of an attack word is the nearest mention before it in its
/// clause: a name (in full, or its first or last word, so "the wolf" stands for every wolf in the fight; "Bram's
/// blade" is Bram) or "he", "she" or "it", which stand for the latest named mention in the text ("it" only for foes).
/// After someone told by no name ("the man") a pronoun stands for nobody until the next name (#400).
/// "his" and "her" are no subject: "her robes ... bit" is a blade. A word naming several
/// combatants counts only when none of the standing ones attacked. Members down all round are left out (#115's
/// DownedActing). A heuristic: information, read by hand before it is trusted.
let withoutDice (before: World) (combat: Combat) (rolls: RollResult list) (actions: PlannedAction list) (text: string) =
    let attackers = strikers rolls actions

    let standing id = before.Characters.TryFind id |> Option.exists (fun character -> character.Life = Alive)

    let sideOf id = combat.Order |> List.tryFind (fun combatant -> combatant.Id = id) |> Option.map _.Side

    // Each word that names a combatant, and every combatant it names.
    let names =
        combat.Order
        |> List.collect (fun combatant ->
            before.Characters.TryFind combatant.Id
            |> Option.map (fun character ->
                let parts = character.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)

                [ character.Name; Array.head parts; Array.last parts ]
                |> List.map _.ToLowerInvariant()
                |> List.distinct
                |> List.filter (fun name -> name <> "the" && name <> "a")
                |> List.map (fun name -> name, combatant.Id))
            |> Option.defaultValue [])
        |> List.groupBy fst
        |> List.map (fun (name, pairs) -> name, pairs |> List.map snd |> List.distinct)

    let nameAlternatives =
        names
        |> List.map fst
        |> List.sortByDescending String.length
        |> List.map Regex.Escape
        |> String.concat "|"

    // A swing of a shield, a torch or a sack is a guard or a look, not a blow.
    let words = String.Join("|", attackWords)

    let attackAlternatives =
        $@"(?:{words})(?!\s+(?:his|her|its|their|the|a)\s+(?:\w+\s+){{0,2}}(?:shield|torch|lantern|sack)\b)"

    if names.IsEmpty then
        []
    else
        let token =
            Regex(
                $@"\b(?:(?<name>{nameAlternatives})(?:['’]s)?|(?<nameless>{nameless})|(?<person>he|she)|(?<thing>it)|(?<article>(?:hold|holds|held|holding)\s+(?:his|her|its|their)|a|an|the|another|no|of|in|to|could|would|might|can|cannot|not|never|is|was|are|were|been)|(?<attack>{attackAlternatives}))\b",
                RegexOptions.IgnoreCase
            )

        let nameMap = Map.ofList names

        let isFoe id = sideOf id = Some FoeSide

        // Walk the text's tokens in order, carrying the latest named mention (for pronouns) and, inside a clause,
        // the nearest subject before an attack word.
        let breaks = clauseBreak.Matches text |> Seq.map (fun found -> found.Index) |> Seq.toList |> Set.ofList

        let tokens = token.Matches text |> Seq.map (fun found -> found.Index, found) |> Seq.toList

        let clauseOf position = breaks |> Set.filter (fun cut -> cut < position) |> Set.count

        // The fold's state: the latest named mention (for pronouns), the clause's subject so far, whether an article,
        // "held her" (a strike), "no", "of", "in", "to", a modal, "not" or a form of "be" came after it (then the next attack word is a noun, "a
        // clumsy swing", or not done, "ready to strike", "before he could swing", "did not strike", or done to the
        // subject, "Hilde is struck"), and the subjects told attacking.
        let folder
            (
                latest: CharacterId list,
                subject: (int * CharacterId list) option,
                article: bool,
                hits: CharacterId list list
            )
            (index: int, found: Match)
            =
            let clause = clauseOf index
            // A subject from an earlier clause does not carry over.
            let subject = subject |> Option.filter (fun (at, _) -> at = clause)

            if found.Groups["name"].Success then
                let ids = nameMap[found.Groups["name"].Value.ToLowerInvariant()]
                ids, Some(clause, ids), false, hits
            elif found.Groups["nameless"].Success then
                [], None, false, hits
            elif found.Groups["person"].Success then
                latest, (if latest.IsEmpty then subject else Some(clause, latest)), false, hits
            elif found.Groups["thing"].Success then
                let foes = latest |> List.filter isFoe
                latest, (if foes.IsEmpty then subject else Some(clause, foes)), false, hits
            elif found.Groups["article"].Success then
                latest, subject, true, hits
            else
                match subject with
                | Some(_, ids) when not article -> latest, subject, false, ids :: hits
                | _ -> latest, subject, false, hits

        let _, _, _, told = tokens |> List.fold folder ([], None, false, [])

        told
        |> List.choose (fun ids ->
            let up = ids |> List.filter standing

            if up.IsEmpty || up |> List.exists attackers.Contains then None else Some up)
        |> List.concat
        |> List.distinct
