/// A hero loses a thing only when somebody said so (#284, docs/design/let-go.md): the Resolver sometimes hands over or destroys
/// a thing of a hero's that the page never speaks of (Mira shares her bread, and Wilmot has her dagger). Code leaves such
/// an op out. What is told loosely still counts: a thief who takes "his purse", a satchel that spills in a fall.
module RPGGen.Core.LetGo

open System
open System.Text.RegularExpressions

let private wordOf pattern = Regex($@"\b(?:{pattern})\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Words that take in everything a hero has.
let private everything =
    wordOf (
        @"gear|belongings|possessions|equipment|kit|loot|spoils|everything|valuables"
        + @"|(?:all|what|whatever) (?:that )?(?:he|she|they|\w+) (?:has|have|had|owns?|owned|holds?|held|carr(?:y|ies|ied)|(?:is|are|was|were) carrying)"
    )

let private arms = wordOf "weapons?|blades?|swords?|steel|arms"
let private armour = wordOf "armou?r|mail"

/// A thing leaves its owner, by a mishap or a thief.
let private lost =
    wordOf (
        @"slip\w*|slid\w*|spill\w*|tear\w*|tore|torn|snap\w*|drop\w*|fall\w*|fell|tumbl\w*|sink\w*|sank|sunk|vanish\w*|swallow\w*"
        + @"|sweep\w*|swept|wash\w*|los(?:es?|ing|t)|rip\w*|wrench\w*|cut\w*|snatch\w*|steal\w*|stole\w*|rob(?:s|bed|bing)?|tak(?:es?|ing|en)|took"
        + @"|grab\w*|seiz\w*|yank\w*|pluck\w*|pick(?:s|ed|ing)?|pocket(?:s|ed|ing)|filch\w*|pilfer\w*|lift\w*|strip\w*|reliev\w*|mak(?:es?|ing) off|made off"
    )

/// The same, or the owner lets go of it.
let private leaves =
    let given =
        wordOf
            @"giv\w*|gave|hand(?:s|ed|ing)|offer\w*|pass(?:es|ed|ing)?|leav\w*|left|lay\w*|laid|puts?|putting|sets?|setting|throw\w*|threw|toss\w*|fling\w*|flung|hurl\w*|press\w*"

    fun (text: string) -> lost.IsMatch text || given.IsMatch text

/// A bag that is somebody's: "her heavy satchel", "Pip's pocket"; never "a satchel under the pier".
let private ownBag =
    wordOf
        @"(?:his|her|their|my|our|\w+['’]s?) (?:[\w-]+ ){0,3}(?:satchel|pack|backpack|knapsack|rucksack|bag|pouch|purse|pocket|sack|belt)s?"

/// Other words for a hero's gear, read only where something leaves its owner.
let private others =
    [ "symbol", wordOf "pendants?|amulets?|medallions?|talismans?"
      "spellbook", wordOf "tomes?"
      "lantern", wordOf "lamps?"
      "rope", wordOf "coils?" ]

/// Goes in a bag or on a belt: no armour, and of the weapons only a dagger.
let private fitsBag (item: Item) =
    match item.Kind with
    | Armor _ -> false
    | Weapon key -> key = "dagger"
    | _ -> true

/// "Her bow" is a longbow and "the hammer" a warhammer: the end of a compound, as the object check reads it (`Objects`); but no "word" is a sword.
let private endsName (spoken: Set<string>) (word: string) =
    spoken
    |> Set.exists (fun said ->
        let said = if said.Length > 4 then said.TrimEnd 's' else said

        said <> "word"
        && (said.Length >= 4 || said = "bow" || said = "axe")
        && word.EndsWith(said, StringComparison.Ordinal))

/// Do these words name the thing, or take it in?
let private named (item: Item) =
    let own =
        Cues.namingWords (Cues.ownName item) |> List.map (fun word -> word.ToLowerInvariant().TrimEnd 's')

    fun (text: string) ->
        let spoken = Cues.words text

        Cues.namesThing text item
        || own |> List.exists (endsName spoken)
        || (List.contains "tool" own && (spoken.Contains "pick" || spoken.Contains "picks"))
        || everything.IsMatch text
        || (item.Kind.IsWeapon && arms.IsMatch text)
        || (item.Kind.IsArmor && armour.IsMatch text)

/// Do these words speak of the thing as one that could leave its owner: by its name, by a word that takes it in, or as what is in a bag
/// that is lost?
let tells (texts: string list) (item: Item) =
    let own =
        Cues.namingWords (Cues.ownName item) |> List.map (fun word -> word.ToLowerInvariant().TrimEnd 's')

    let hinted (sentence: string) =
        (fitsBag item && lost.IsMatch sentence && ownBag.IsMatch sentence)
        || (leaves sentence
            && others |> List.exists (fun (name, words) -> List.contains name own && words.IsMatch sentence))

    texts |> List.exists (named item)
    || texts
       |> List.collect (fun text -> Regex.Split(text, @"(?<=[.!?;])\s+") |> List.ofArray)
       |> List.exists hinted

/// The thing of a member's that this op takes out of the party's hands.
let private taken (world: World) (op: Op) =
    let ofMember id =
        world.Items.TryFind id
        |> Option.bind (fun item ->
            match item.Holder with
            | HeldBy who when List.contains who world.Party && not (item.Tags.Contains "destroyed") ->
                world.Characters.TryFind who |> Option.map (fun owner -> owner, item)
            | _ -> None)

    match op with
    | TransferItem(_, Destination target) when List.contains (CharacterId target) world.Party -> None
    | TransferItem(id, _)
    | DestroyItem(id, _) -> ofMember id
    | _ -> None

/// The ops that take a hero's thing nobody spoke of, each with its reason, and the others. `texts`: the player's words, the acts
/// and the plan of the page, never its prose; `input`: the player's words alone. An answer that pays a member coin keeps its ops: the thing
/// may be what was sold. So does a handover beside a payment: the payer's gear question has judged it by now (`PayerGear`, #280; `Settle` runs first).
let dropUntold (world: World) (input: string) (texts: string list) (ops: Op list) : Op list * Rejection list =
    let texts = input :: texts

    let paid =
        ops
        |> List.exists (function
            | ChangeGold(who, gold) -> gold > 0 && List.contains who world.Party
            | _ -> false)

    let untold op =
        match taken world op with
        | Some(owner, item) when not paid && not (tells texts item) && (PayerGear.asked world input ops op).IsNone ->
            Some
                { Op = op
                  Errors =
                    [ $"nothing on this page says that {owner.Name} lost or let go of {item.Name}; it stays with them" ] }
        | _ -> None

    ops |> List.filter (untold >> Option.isNone), ops |> List.choose untold

/// Somebody lets go of what the words after it name, up to the next preposition: "hurls his dagger at the thug", "throws at the wolf
/// her spear", never "throws herself at him with her dagger". To put or slide a thing is so only when it goes down or away: "puts
/// her sword through him" is a blow. A hand is no giving: "with both hands", "her off-hand dagger",
/// "passes her sword to her other hand".
let private letsGoOf =
    let word =
        @"(?!(?:with|at|and|then|to|in|into|for|against|from|by|on|onto|across|through|as|while|using)\b)[\w'’-]+"

    let throws =
        $@"(?:throw(?:s|ing)?|threw|hurl\w*|toss\w*|fling\w*|flung|lob(?:s|bed|bing)?|chuck\w*|launch\w*)(?: (?:at|to|towards?) {word}(?: {word}){{0,2}})?"

    let toOwnHand =
        @"[^.,;]* (?:to|into) (?:his|her|their|my|your|the) (?:other|left|right|off|free)[ -]hand\b"

    let gives =
        @"drop\w*|giv(?:es?|ing)|gave|pass(?:es|ed|ing)?|offer\w*|surrender\w*|yield\w*|discard\w*|leav(?:es?|ing)|let(?:s|ting)? go of|cast(?:s|ing)? (?=down|aside|away)"

    let hands =
        @"(?<!\b(?:both|his|her|their|my|your|two|one|off|free|left|right|other|main|bare|own|each|the|a|in|by|\w+['’]s?) )hand(?:s|ed|ing)?"

    let puts =
        @"(?:lay(?:s|ing)?|laid|put(?:s|ting)?|set(?:s|ting)?|slid(?:es?|ing)?)(?=(?: [\w'’-]+){0,3} (?:down|aside|away|across|on|onto)\b)"

    Regex(
        $@"(?<!-)\b(?!(?:pass|toss|throw){toOwnHand})(?:{throws}|{gives}|{hands}|{puts})((?:(?: |(?<= )){word}){{1,6}})",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private letsGo (item: Item) (text: string) =
    letsGoOf.Matches text
    |> Seq.map _.Groups[1].Value
    |> Seq.exists (fun phrase ->
        named item phrase
        || (named item text && Regex.IsMatch(phrase, @"^ (?:it|them)\b", RegexOptions.IgnoreCase)))

/// In a fight a hero's weapon leaves them only by their own act (#399): no rule disarms a hero, and the Resolver gives the foe
/// the sword that has just struck it. The ops that take one from a hero who does not let go of it, each with its reason, and
/// the others. `orders`: those of the round, where a hero's own words are. An order with no dice that names the weapon hands it to
/// whoever is no enemy, whatever its verb.
let dropWeapons (world: World) (orders: PlannedAction list) (ops: Op list) =
    let refused op =
        match op, taken world op with
        | TransferItem(_, Destination toward), Some(owner, item) when item.Kind.IsWeapon ->
            let own = orders |> List.filter (fun order -> order.Actor = owner.Id)

            let toFriend =
                world.Characters.TryFind(CharacterId toward)
                |> Option.exists (fun other -> other.Attitude <> Hostile)

            let hands (order: PlannedAction) = toFriend && order.Kind.IsNoRoll && named item order.Intent

            if own |> List.exists (fun order -> letsGo item order.Intent || hands order) then
                None
            else
                Some
                    { Op = op
                      Errors =
                        [ $"{owner.Name} does not let go of {item.Name} in this round, and nobody can take it; it stays with them" ] }
        | _ -> None

    ops |> List.filter (refused >> Option.isNone), ops |> List.choose refused
