/// Who is out cold is Core's to say, never the words' (#400): an order or its reason may call a hero unconscious who is up
/// (the player's words, or an old page's, said so).
module RPGGen.Engine.Awake

open System.Text.RegularExpressions
open RPGGen.Core

/// Whether this person is up and awake.
let isUp (world: World) id =
    world.Characters.TryFind id
    |> Option.exists (fun one -> one.Life = Alive && not (one.Conditions.ContainsKey Unconscious))

let private outCold = "(?:unconscious|unresponsive|senseless|dead|dying|knocked out|out cold)"

let private regex pattern = Regex(pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// "is unconscious", "lies unresponsive", "Fenn is prone and unconscious", or "unconscious" to open with.
let private claim =
    regex
        $@"(?:^|\b(?:is|are|lies|lying|remains|stays|now|currently|still|already|and|not)\s+(?:currently\s+|still\s+|already\s+)?){outCold}\b"

let private named (world: World) (text: string) =
    world.Party
    |> List.filter (fun id ->
        world.Characters.TryFind id
        |> Option.exists (fun hero -> Cues.namesSomeone hero.Name (Id.character id) text))

/// Whether the words say that `who` is out cold while they are up. Words that name no hero are about `who`.
let isFalseOf (world: World) (who: CharacterId) (words: string) =
    let named = named world words
    isUp world who && claim.IsMatch(words.Trim()) && (named.IsEmpty || List.contains who named)

/// Whether a reason rests on some hero being out cold who is up.
let isFalseReason (world: World) (who: CharacterId) (reason: string) =
    let named = named world reason

    claim.IsMatch(reason.Trim())
    && (if named.IsEmpty then isUp world who else named |> List.exists (isUp world))

/// The words with nobody called unconscious who is up: "tends to the unconscious Mira" is "tends to Mira". One who comes to is
/// awake already, so that act is keeping a clear head.
let told (world: World) (who: CharacterId) (words: string) =
    let others = world.Party |> List.filter ((<>) who) |> List.choose world.Characters.TryFind
    let up = others |> List.filter (fun hero -> isUp world hero.Id)
    let adjective = "(?:unconscious|unresponsive|senseless|dying|fallen)"
    let replace pattern (into: string) (text: string) = (regex pattern).Replace(text, into)

    let ofHero (text: string) (hero: Character) =
        let first = Regex.Escape(hero.Name.Split(' ')[0])

        let byName =
            text
            |> replace $@"\b(?:the |his |her |their )?{adjective} (?={first}\b)" ""
            |> replace $@"\b({first})['’]s {adjective} (?:body|form|figure)\b" "$1"

        match hero.Class with
        | Some calling -> byName |> replace $@"\b{adjective} (?={Regex.Escape calling}\b)" ""
        | None -> byName

    let named = up |> List.fold ofHero words

    // One who has died is dead, and no longer unconscious.
    let named =
        others
        |> List.filter (fun hero -> hero.Life = Dead)
        |> List.fold
            (fun text hero ->
                let first = Regex.Escape(hero.Name.Split(' ')[0])

                text
                |> replace $@"\b{adjective} (?={first}\b)" "dead "
                |> replace $@"\b({first}['’]s) {adjective} (?=body|form|figure)" "$1 ")
            named

    // With every other hero up, a fallen friend is only a friend.
    let friends =
        if up.IsEmpty || up.Length < others.Length then
            named
        else
            named
            |> replace $@"\b{adjective} (?=(?:companions?|friends?|ally|allies|comrades?)\b)" ""
            |> replace $@"\b(his|her|their) {adjective} (?:body|form|figure)\b" "$1 friend"

    if isUp world who then
        friends
        |> replace
            @"\b(?:struggles?|tries|try|attempts?|fights?) to (?:regain|recover) (?:her footing and |his footing and |their footing and )?consciousness\b"
            "fights to keep a clear head"
        |> replace @"\b(?:regains?|recovers?) consciousness\b" "keeps a clear head"
        |> replace @"\bfrom (?:her|his|their) unconsciousness\b" ""
        |> replace @"\s{2,}" " "
    else
        friends
