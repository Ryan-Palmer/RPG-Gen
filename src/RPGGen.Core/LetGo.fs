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

let private ownWords (item: Item) =
    Cues.namingWords (Cues.ownName item) |> List.map (fun word -> word.ToLowerInvariant().TrimEnd 's')

/// Do these words name the thing itself, by its name or an everyday word for it?
let private byName (item: Item) =
    let own = ownWords item

    fun (text: string) ->
        let spoken = Cues.words text

        Cues.namesThing text item
        || own |> List.exists (endsName spoken)
        || (List.contains "tool" own && (spoken.Contains "pick" || spoken.Contains "picks"))

/// The same, or do they take it in?
let private named (item: Item) =
    fun (text: string) ->
        byName item text
        || everything.IsMatch text
        || (item.Kind.IsWeapon && arms.IsMatch text)
        || (item.Kind.IsArmor && armour.IsMatch text)

let private sentences (texts: string list) =
    texts |> List.collect (fun text -> Regex.Split(text, @"(?<=[.!?;])\s+") |> List.ofArray)

/// Another word for the thing, where something leaves its owner.
let private byOther (item: Item) (sentence: string) =
    leaves sentence
    && others
       |> List.exists (fun (name, words) -> List.contains name (ownWords item) && words.IsMatch sentence)

/// Do these words speak of the thing as one that could leave its owner: by its name, by a word that takes it in, or as what is in a bag
/// that is lost?
let tells (texts: string list) (item: Item) =
    let hinted (sentence: string) =
        (fitsBag item && lost.IsMatch sentence && ownBag.IsMatch sentence) || byOther item sentence

    texts |> List.exists (named item) || sentences texts |> List.exists hinted

/// The heroes' own things, all together or by a loose word.
let private ours =
    wordOf @"(?:my|our) (?:own )?(?:gear|belongings|possessions|equipment|kit|weapons?|arms|steel|armou?r|mail)"

let private blade = wordOf "blades?|swords?"

/// Do these words give the thing itself away (#620)? Words that may as well mean what the other person has ("the bandit's belongings", "his
/// pack") do not count.
let private gives (texts: string list) (item: Item) =
    texts
    |> List.exists (fun text -> byName item text || ours.IsMatch text || (item.Kind.IsWeapon && blade.IsMatch text))
    || sentences texts |> List.exists (byOther item)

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

/// Whether this op hands a thing to somebody who can take nothing: dead, helpless, or beaten and yielded (#620). Only a hero can
/// put it in their hands, and "the bandit's belongings" are not the hero's. Not a thing that was theirs before: "gives him
/// everything back".
let private isToHelpless (world: World) (pages: Page list) (op: Op) =
    match op with
    | TransferItem(id, Destination target) ->
        let wasOf who =
            pages
            |> List.collect Evolve.pageEvents
            |> List.exists (function
                | ItemCreated item -> item.Id = id && item.Holder = HeldBy who
                | ItemTransferred(moved, holder) -> moved = id && holder = HeldBy who
                | _ -> false)

        Denials.holderOf world Set.empty target
        |> Option.bind world.Characters.TryFind
        |> Option.exists (fun taker ->
            (not (Sheet.canAct taker) || Asked.isBeaten world taker.Id) && not (wasOf taker.Id))
    | _ -> false

/// The ops that take a hero's thing nobody spoke of, each with its reason, and the others. `texts`: the player's words, the acts
/// and the plan of the page, never its prose; `input`: the player's words alone. An answer that pays a member coin keeps its ops: the thing
/// may be what was sold. So does a handover beside a payment: the payer's gear question has judged it by now (`PayerGear`, #280; `Settle` runs first).
let dropUntold
    (world: World)
    (pages: Page list)
    (input: string)
    (texts: string list)
    (ops: Op list)
    : Op list * Rejection list =
    let texts = input :: texts

    let paid =
        ops
        |> List.exists (function
            | ChangeGold(who, gold) -> gold > 0 && List.contains who world.Party
            | _ -> false)

    let isTold op item = if isToHelpless world pages op then gives texts item else paid || tells texts item

    let untold op =
        match taken world op with
        | Some(owner, item) when not (isTold op item) && (PayerGear.asked world input ops op).IsNone ->
            Some
                { Op = op
                  Errors =
                    [ $"nothing on this page says that {owner.Name} lost or let go of {item.Name}; it stays with them" ] }
        | _ -> None

    ops |> List.filter (untold >> Option.isNone), ops |> List.choose untold

/// A blow and nothing else, by its words. A verb that is not here makes the order unclear.
let private strikes =
    wordOf
        @"attack\w*|str(?:ikes?|iking|uck)|swing\w*|swung|stab\w*|slash\w*|shoot\w*|shot|fir(?:es?|ed|ing)|loos(?:es?|ed|ing)|lung(?:es?|ed|ing)|thrust\w*|hack\w*|chop\w*|smash\w*|slam\w*|bash\w*|jab\w*|hits?|hitting"

/// A word that may tell of a weapon let go, thrown or lost, whatever else it may mean: "with both hands" is unclear, too.
let private mayPart =
    wordOf (
        @"throw\w*|threw|hurl\w*|toss\w*|fling\w*|flung|lob\w*|chuck\w*|launch\w*|sling\w*|slung|cast\w*|releas\w*|let\w*|drop\w*|giv\w*|gave"
        + @"|(?<!-)hand(?:s|ed|ing)?|pass\w*|offer\w*|surrender\w*|yield\w*|discard\w*|abandon\w*|leav\w*|lay\w*|laid|puts?|putting|sets?|setting|slid\w*|trad\w*|swap\w*|los\w*"
    )

/// The page's own plan has the weapon out of the hero's grip.
let private isLost =
    wordOf
        @"drop\w*|slip\w*|fall\w*|fell|clatter\w*|skitter\w*|tumbl\w*|knock\w*|wrest\w*|wrench\w*|snatch\w*|disarm\w*|los(?:es?|ing|t)|flies|flew|spin\w*|spun"

/// In a fight a hero's weapon does not leave them on a plain blow (#399): the Resolver gives the foe the sword that has just struck
/// it, and no rule disarms a hero. The ops that take one from a hero whose own orders of the round are blows and nothing else, each
/// with its reason, and the others. Whatever is unclear goes through: a weapon lost now and then is better than one kept against
/// the player's word. `orders`: those of the round; `lines`: the Resolver's own lines for the page.
let dropWeapons (world: World) (orders: PlannedAction list) (lines: string list) (ops: Op list) =
    let isPlainBlow (order: PlannedAction) =
        order.Kind.IsAttack && strikes.IsMatch order.Intent && not (mayPart.IsMatch order.Intent)

    let sentences = lines |> List.collect (fun line -> Regex.Split(line, @"(?<=[.!?;])\s+") |> List.ofArray)

    let refused op =
        match op, taken world op with
        | TransferItem _, Some(owner, item) when item.Kind.IsWeapon ->
            let own = orders |> List.filter (fun order -> order.Actor = owner.Id)
            let isTold = sentences |> List.exists (fun sentence -> named item sentence && isLost.IsMatch sentence)

            if not own.IsEmpty && List.forall isPlainBlow own && not isTold then
                Some
                    { Op = op
                      Errors =
                        [ $"{owner.Name} only strikes in this round and does not let go of {item.Name}; it stays with them" ] }
            else
                None
        | _ -> None

    ops |> List.filter (refused >> Option.isNone), ops |> List.choose refused
