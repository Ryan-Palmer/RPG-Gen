/// The object check: a small model call copies the object the player names for each actor (the
/// "object words"; Engine/Pipeline.fs); code refuses the action when the player marks that object as the actor's
/// own and nobody has it. The copy is a separate call because inside the Interpreter it shifted roll choices.
/// Everyday supplies, ordinary clothes and a bag are assumed (docs/rules-cuts.md); money and ammunition are checked
/// against the sheet.
module RPGGen.Core.Objects

open System
open System.Text.RegularExpressions
open FsToolkit.ErrorHandling

/// Cheap consumables nobody tracks (Ryan, 8 Dec).
let everyday =
    set
        [ "food"
          "bread"
          "ration"
          "meal"
          "water"
          "waterskin"
          "flask"
          "drink"
          "wine"
          "ale"
          "flint"
          "tinder"
          "tinderbox"
          "bedroll"
          "blanket"
          "chalk"
          "string"
          "cup"
          "mug"
          "pipe"
          "tobacco" ]

/// Ordinary clothes and a bag, which every hero has (Ryan, 22 Dec, #285; docs/design/clothes-bag.md). Not armour, a map
/// case, or anything worn that is worth coin.
let private clothesAndBags =
    set
        [ "clothes"
          "clothing"
          "cloth"
          "strip"
          "cloak"
          "robe"
          "coat"
          "jacket"
          "shawl"
          "tunic"
          "jerkin"
          "shirt"
          "vest"
          "trousers"
          "breeches"
          "skirt"
          "dress"
          "apron"
          "hood"
          "hat"
          "cap"
          "scarf"
          "glove"
          "boot"
          "shoe"
          "shoelace"
          "belt"
          "buckle"
          "sash"
          "collar"
          "sleeve"
          "cuff"
          "hem"
          "pocket"
          "kerchief"
          "handkerchief"
          "bag"
          "satchel"
          "pack"
          "backpack"
          "knapsack"
          "pouch"
          "sack" ]

/// Words that claim more than an ordinary thing: "her magic cloak" must be held. "Cloak of invisibility" needs no word
/// here, since its last word is no garment.
let private special =
    Regex(@"\b(magic|magical|enchanted|cursed|legendary|fabled|elven|elvish|invisibility)\b", RegexOptions.IgnoreCase)

let private coins =
    set [ "coin"; "silver"; "gold"; "copper"; "gp"; "sp"; "cp"; "purse"; "money"; "payment"; "fee" ]

let private ammunition = set [ "arrow"; "bolt"; "quiver"; "ammunition"; "stone"; "bullet"; "needle" ]

/// The body is never missing gear.
let private body =
    set
        [ "hand"
          "arm"
          "foot"
          "feet"
          "head"
          "fist"
          "finger"
          "shoulder"
          "back"
          "leg"
          "eye"
          "ear"
          "voice"
          "teeth"
          "tooth"
          "knee"
          "elbow"
          "palm"
          "mouth"
          "breath"
          "aim"
          "rage"
          "hair"
          "beard"
          "face"
          "nose"
          "neck"
          "chin"
          "cheek"
          "brow"
          "lip"
          "wrist"
          "throat"
          "thumb" ]

/// Hurts are never missing gear either: "pays Sister Maud to dress his wound" (#249).
let private hurts = set [ "wound"; "gash"; "cut"; "injury"; "bruise"; "scratch"; "burn"; "bite" ]

let private stop =
    set
        [ "the"
          "a"
          "an"
          "his"
          "her"
          "their"
          "its"
          "my"
          "our"
          "your"
          "of"
          "from"
          "with"
          "she"
          "he"
          "they"
          "some"
          "one"
          "two"
          "three"
          "few"
          "that"
          "this"
          "these"
          "those"
          "is"
          "carrying"
          "carries"
          "carry"
          "keeps"
          "own"
          "old"
          "null" ]

/// A word in British spelling also in American, and the other way round: "armour" and "armor" (#148).
let private spellings (word: string) =
    if word.Length > 4 && word.EndsWith "our" then
        [ word; word[.. word.Length - 3] + "r" ]
    elif word.Length > 4 && word.EndsWith "or" && not (word.EndsWith "oor") then
        [ word; word[.. word.Length - 2] + "ur" ]
    else
        [ word ]

/// The lower-case content words, in order: two letters or more, and none of `stop`.
let private contentWords (text: string) =
    Regex.Matches(text.ToLowerInvariant(), "[a-z]+")
    |> Seq.map _.Value
    |> Seq.filter (fun word -> word.Length >= 2 && not (stop.Contains word))

/// The content words, each also in a naive singular ("arrows" -> "arrow") and in its other spelling.
let words (text: string) =
    contentWords text
    |> Seq.collect (fun word ->
        if word.EndsWith 's' && word.Length > 3 then [ word; word[.. word.Length - 2] ] else [ word ])
    |> Seq.collect spellings
    |> Set.ofSeq

let private live (item: Item) = not (item.Tags.Contains "destroyed")

/// What the head noun is: the last content word, in its spellings. "Two silver" is money, a "silver dagger" is not.
let headWords (text: string) = contentWords text |> Seq.tryLast |> Option.map words |> Option.defaultValue Set.empty

/// Where `thing` stands in `text` as a whole word or phrase (both lower case), or -1: "oil" is not in "soil" (#157).
let private indexOfWord (text: string) (thing: string) =
    let found = Regex.Match(text, Cues.boundedPattern "a-z0-9" thing)
    if found.Success then found.Index else -1

/// Every word the check accepts at the party's location: what the party carries, what lies here (and inside
/// it), the people here and what they carry, and the place itself with its exits.
let known (world: World) =
    let inside (container: Item) =
        world.Items.Values
        |> Seq.filter (fun item -> live item && item.Holder = InContainer container.Id)
        |> Seq.toList

    let withContents (things: Item list) = things @ (things |> List.collect inside)
    let here = world.Locations[world.PartyLocation]
    let people = World.present world

    let items =
        [ for person in people do
              yield! World.itemsHeldBy person.Id world |> List.filter live
          yield! World.itemsAt here.Id world |> List.filter live ]
        |> withContents

    [ yield! items |> List.map _.Name
      yield! people |> List.map _.Name
      here.Name
      here.Description
      yield! here.Exits |> List.map _.Label ]
    |> List.map words
    |> Set.unionMany

/// The object words without a leading article or possessive ("his oilskin coat" -> "oilskin coat").
let bare (objectWords: string) =
    Regex.Replace(objectWords.Trim(), @"^(the|a|an|his|her|their|its|my)\s+", "", RegexOptions.IgnoreCase)

/// The player sells or swaps `thing` itself, or names a price for it: an assumed garment never becomes coin. "Sells the
/// fish and wipes her hands on her cloak" deals in the fish.
let private dealsIn (input: string) (thing: string) =
    let named = Regex.Escape thing
    let whose = @"(his|her|their|my)\s+([a-z'-]+\s+){0,3}"
    let number = @"(a|an|one|two|three|four|five|six|seven|eight|nine|ten|twenty|fifty|some|\d+)"
    let coin = "(coins?|silver|gold|copper|gp|sp|cp)"

    [ $@"\b(sell|sells|selling|sold|pawn\w*|barter\w*|trad(e|es|ed|ing)|exchang\w*|auction\w*)\s+(off\s+)?{whose}{named}\b"
      $@"\b{named}\s+(for\s+sale|as\s+payment|for\s+{number}\s+([a-z]+\s+)?{coin})\b"
      $@"\b{number}\s+{coin}\s+for\s+{whose}{named}\b" ]
    |> List.exists (fun pattern -> Regex.IsMatch(input, pattern, RegexOptions.IgnoreCase))

/// Words for no thing in particular, which nobody could lack: "Bram takes his things from the saddlebags". Not "his
/// lockpicking things" (docs/design/honest-noes.md).
let private namesNothing (given: string) =
    let thing = Regex.Split(given, @"\s+(?:from|in|inside|out of)\s+", RegexOptions.IgnoreCase)[0]

    [ "thing"; "things"; "belongings"; "stuff" ]
    |> List.contains ((bare thing).ToLowerInvariant().Replace("own ", ""))

/// The object is an ordinary garment or bag, and the player does not deal in it. "The antidote from his pouch" is the
/// antidote: a bag never vouches for what is in it.
let private ordinaryClothing (input: string) (given: string) =
    let thing = Regex.Split(given, @"\s+(?:from|in|inside|out of)\s+", RegexOptions.IgnoreCase)[0]

    not (Set.intersect (headWords thing) clothesAndBags).IsEmpty
    && not (special.IsMatch given)
    && not (dealsIn input (bare given))

/// A possessive at the end of `before` that belongs to someone the actor avoids or acts against: "ducks his", "ducks
/// under his", "parries its", "slips past her" (#147). What follows is that someone's, not the actor's.
let private othersPossessive =
    Regex(
        @"(\b(duck|dodg|parr|block|avoid|evad|sidestep|deflect|weav|wrest|kick|knock|disarm)\w*\s+((under|beneath|below|past|around|aside)\s+)?|\b(under|beneath|below|past|around)\s+)(his|her|their|its)\s+([a-z'-]+\s+)?$"
    )

/// The words of `all` that can mean the actor (#311): their own, and a his or her (he, she) that nobody else could be, neither
/// here nor named. "His boat" is Old Tam's with him by, but alone Mira has no "his obsidian key" either. An "its" is a
/// thing's ("the chest with its key").
let private actorsWords (world: World) (actor: Character) (input: string) (all: string list) wordsOf =
    let others =
        world.Characters.Values
        |> Seq.filter (fun other ->
            other.Id <> actor.Id
            && (other.Location = actor.Location || Cues.namesSomeone other.Name (Id.character other.Id) input))
        |> Seq.collect (fun other -> wordsOf other.Pronouns)
        |> Set.ofSeq

    let nobodys = all |> List.filter (fun word -> not (others.Contains word || word.StartsWith "it"))
    List.distinct (wordsOf actor.Pronouns @ nobodys)

/// Nouns for somebody whom the words do not name.
let private somebody =
    "man|woman|men|women|one|ones|person|people|figures?|shapes?|creatures?|things?|beasts?|monsters?|fellows?|strangers?|guards?|boys?|girls?|lads?|robbers?|thief|thieves"

/// Before "with the scimitar", what makes it no tool of the actor's: it tells which man is meant ("the tall man with"), it is
/// somebody's to be helped with, or it is what an act deals with. A blow at the man with it may still be struck with it.
let private notTheirTool =
    let kinds =
        Srd.offeredBlocks
        |> List.map (fun block -> block.Name.ToLowerInvariant().Split(' ') |> Array.last)
        |> List.distinct
        |> List.map Regex.Escape
        |> String.concat "|"

    let strike =
        "strik|stab|slash|hit|attack|cut|smash|bash|club|beat|smit|punch|chop|hack|shoot|spear|skewer|pierc"

    Regex(
        $@"(?<!\b(?:{strike})\w*\s+(?:at\s+)?)\b(?:the|a|an|that|this|those|these|another)\s+(?:[a-z'-]+\s+){{0,3}}?(?:{somebody}|{kinds})\s+$"
        + @"|\b(?:help|helps|helping|assist|assists|assisting)\s+(?:[a-z'-]+\s+){1,3}$"
        + @"|\b(?:do|does|did|doing|done|deal|deals|dealing)\s+$",
        RegexOptions.CultureInvariant
    )

/// The sentence so far tells of "we" or "I" and has not named the actor: a "his" or "their" in it is somebody else's ("we take
/// our prisoner down on his rope, Bram first"), since ours would be "our".
let private isOthersInOurs (actor: Character) (before: string) =
    let sentence = Regex.Split(before, @"[.!?;]\s") |> Array.last

    Regex.IsMatch(sentence, @"\b(?:we|i)\b")
    && not (Cues.namesSomeone actor.Name (Id.character actor.Id) sentence)

/// The words that can say a thing is the actor's own.
let private ownWords (world: World) (actor: Character) (input: string) =
    "my" :: actorsWords world actor input Pronouns.possessives Pronouns.possessivesOf

/// The player marked the object at `at` in `text` (both lower case) as the actor's own. `shown`: the page before, which may show
/// the thing: "with the crate" is then that crate, whosever it is.
let private cuedAt (shown: string) (world: World) (actor: Character) (text: string) (thing: string) (at: int) =
    let own = ownWords world actor text
    let whose = String.concat "|" own
    let who = String.concat "|" (actorsWords world actor text Pronouns.subjects Pronouns.subjectsOf)

    // "her potion": a possessive is the word just before the object; not "ducks his axe" (#147).
    let (|PossessiveBefore|_|) (before: string) =
        before.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        |> Array.tryLast
        |> Option.exists (fun word -> List.contains word own && (word = "my" || not (isOthersInOurs actor before)))
        && not (othersPossessive.IsMatch before)

    // "with the key", "using her rope"; but not bare materials ("with soaked driftwood").
    let (|WithOrUsing|_|) (sentence: string) =
        let isShown =
            lazy
                ((Set.intersect (headWords thing) (coins + ammunition)).IsEmpty
                 && headWords thing |> Set.exists (fun word -> Cues.hasWord word (shown.ToLowerInvariant())))

        Regex.Matches(sentence, $@"\b(with|using)\s+(the|{whose}|[a-z]+'s)\s+([a-z'-]+\s+){{0,2}}" + Regex.Escape thing)
        |> Seq.exists (fun found ->
            let before = sentence.Substring(0, found.Index)

            match found.Groups[2].Value with
            | "the" -> not (found.Groups[1].Value = "with" && notTheirTool.IsMatch before || isShown.Value)
            | word when List.contains word own && word <> "my" -> not (isOthersInOurs actor before)
            | _ -> true)

    // "the horn he carries", "the rope she has".
    let (|CarriedAfter|_|) (after: string) =
        Regex.IsMatch(after, $@"^\s+({who})\s+(is\s+|are\s+)?(carr|keep|hold|ha[sd])")

    // The model often copies the cue along with the object: "the bell she is carrying".
    let (|CarriedInCopy|_|) (copied: string) =
        Regex.IsMatch(copied, $@"\b({who})\s+(is\s+|are\s+)?(carr|keep|hold|ha[sd])")

    // "the antidote from his pouch".
    let (|FromOwnContainer|_|) (after: string) = Regex.IsMatch(after, $@"^\s+from\s+({whose})\s+\w+")

    match text[.. at - 1], text, text[at + thing.Length ..], thing with
    | PossessiveBefore, _, _, _
    | _, WithOrUsing, _, _
    | _, _, CarriedAfter, _
    | _, _, _, CarriedInCopy
    | _, _, FromOwnContainer, _ -> true
    | _ -> false

/// The player marked the object as the actor's own: "her potion", "with the key", "the horn he carries",
/// "the antidote from his pouch". Objects named without such a cue are usually what the actor acts on.
let private cued (shown: string) (world: World) (actor: Character) (input: string) (objectWords: string) =
    let text = input.ToLowerInvariant()
    let thing = (bare objectWords).ToLowerInvariant()

    match indexOfWord text thing with
    | -1 -> false // not copied from the player's words: never refuse on it
    | _ when thing.Length = 0 -> false
    | at -> cuedAt shown world actor text thing at

/// Words that are ammunition only when something is shot: a door's bolt, a stone, a sewing needle (#147).
let private ammunitionOrNot = set [ "bolt"; "stone"; "needle" ]

/// The player's text shoots something: then a bolt is a crossbow's.
let private shooting =
    Regex(
        @"\b(fir(e|es|ed|ing)|shoot\w*|shot|loos(e|es|ed|ing)|nock\w*|load\w*|reload\w*|quivers?|crossbows?|bows?|slings?|blowguns?)\b",
        RegexOptions.IgnoreCase
    )

/// A thing whose name says that it gives light.
let private lightWords = Regex(@"\b(torch(es)?|lanterns?|lamps?|candles?)\b", RegexOptions.IgnoreCase)

/// Is one of these, what a pack from a class's kit holds, what these words name (docs/design/evening6-small.md)? By the last word and
/// whole: "ball bearings" is no ring, and holy water no holy sword. Nothing in a pack is more than ordinary.
let packHolds (holds: string list) (objectWords: string) =
    let head = headWords (bare objectWords)

    let names (thing: string) =
        // "A torch" is of the "torches".
        headWords thing
        |> Set.exists (fun word -> head.Contains word || (word.EndsWith "es" && head.Contains word[.. word.Length - 3]))

    not (special.IsMatch objectWords) && holds |> List.exists names

/// The same of the packs of all who are here, as with other things. What has gone from a pack counts too, for it may lie here or be spoken
/// of ("the goblin caught in the caltrops"): only `Packs.refusal` stops the using of it.
let private inSomePack (world: World) (objectWords: string) =
    World.present world
    |> List.collect (fun person -> World.itemsHeldBy person.Id world)
    |> List.exists (fun item -> live item && packHolds (Srd.packContents item.Name |> List.map fst) objectWords)

/// A general word for what the actor holds, alone, is met by the thing and not by its name (#278): "Bram reaches for his
/// weapon" with a Longsword at his side. So is an everyday name for a weapon the SRD calls something else (#416): a dagger
/// is a knife, and a rapier or a scimitar is a sword. With an adjective ("her enchanted blade") it claims more, and is
/// checked as any other object.
let private heldAs (world: World) (actor: Character) (objectWords: string) =
    let holds (choose: Item -> bool) =
        World.itemsHeldBy actor.Id world |> List.exists (fun item -> live item && choose item)

    match (bare objectWords).ToLowerInvariant() with
    | "weapon"
    | "weapons" -> holds _.Kind.IsWeapon
    | "blade"
    | "blades" ->
        holds (fun item ->
            match item.Kind with
            | Weapon key -> Srd.tryWeapon key |> Option.exists (fun weapon -> weapon.DamageType <> Bludgeoning)
            | _ -> false)
    | "knife"
    | "knives" -> holds (fun item -> item.Kind = Weapon "dagger")
    | "sword"
    | "swords" -> holds (fun item -> item.Kind = Weapon "rapier" || item.Kind = Weapon "scimitar")
    | "gear" -> holds (fun _ -> true)
    | _ -> false

/// A bare word for a light is met by a torch, lantern, lamp or candle that anybody of the party who is here holds (#392,
/// docs/design/false-claims.md): it passes from hand to hand on the page and not on the sheet. With an adjective ("her
/// enchanted light") it claims more, and a torch is still no lantern.
let private partyLight (world: World) (actor: Character) (objectWords: string) =
    match (bare objectWords).ToLowerInvariant() with
    | "light"
    | "lights"
    | "light source"
    | "light sources" ->
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun hero -> hero.Location = actor.Location)
        |> List.collect (fun hero -> World.itemsHeldBy hero.Id world)
        |> List.filter live
        |> List.collect (fun item -> item.Name :: (Srd.packContents item.Name |> List.map fst))
        |> List.exists lightWords.IsMatch
    | _ -> false

/// Some reason when the action should be refused because the actor lacks the object the player gave them. `cued`
/// says whether the player marked it as the actor's own (`cued`, or something the action itself shows).
let private checkCued
    (isCued: string -> bool)
    (world: World)
    (actor: Character)
    (input: string)
    (objectWords: string option)
    =
    match objectWords |> Option.map _.Trim() with
    | None -> None
    | Some given when given = "" || given.Equals("null", StringComparison.OrdinalIgnoreCase) -> None
    | Some given ->
        let wordsGiven = words given

        let ranged () =
            World.itemsHeldBy actor.Id world
            |> List.exists (fun item ->
                match item.Kind with
                | Weapon key -> Srd.tryWeapon key |> Option.exists _.Ranged
                | _ -> false)

        // A word matches a known word, or the end of a compound ("sword" in "Shortsword", "bow" in "Longbow"; but
        // "crossbow" is not "Longbow"). A short word is no compound end: "oil" is not in "soil" (#157); only the
        // two three-letter weapon words are.
        let knownWords = lazy (known world)

        let matches (word: string) =
            knownWords.Force().Contains word
            || ((word.Length >= 4 || word = "bow" || word = "axe")
                && knownWords.Force() |> Set.exists (fun knownWord -> knownWord.EndsWith word))

        let head = headWords given

        // What the head noun says the thing is: assumed (everyday supplies, the body, hurts), money, ammunition, or gear.
        let (|Assumed|Money|Ammunition|Gear|) (headWords: Set<string>) =
            let is (category: Set<string>) = not (Set.intersect headWords category).IsEmpty

            if is everyday || is body || is hurts then Assumed
            elif is coins then Money
            elif is (ammunition - ammunitionOrNot) then Ammunition
            elif is ammunitionOrNot then (if shooting.IsMatch input then Ammunition else Assumed)
            else Gear

        // Whether the text marks the thing as the actor's (`isCued`) is asked last: it builds patterns for each phrase,
        // and `mayRefuse` tries many.
        let lacked () =
            if
                wordsGiven |> Set.exists matches
                || heldAs world actor given
                || partyLight world actor given
                || inSomePack world given
            then
                None
            else
                match head with
                | Assumed -> None
                | Money -> if actor.Purse > 0 then None else Some $"{actor.Name} has no money"
                | Ammunition -> if ranged () then None else Some $"{actor.Name} has no weapon that shoots {bare given}"
                | Gear ->
                    if ordinaryClothing input given || namesNothing given then
                        None
                    else
                        Some $"{actor.Name} has no {bare given}"

        if wordsGiven.IsEmpty then None else lacked () |> Option.filter (fun _ -> isCued given)

/// Some reason when the action should be refused because the actor lacks the object the player gave them. `shown`: the words
/// of the page before.
let checkShown (shown: string) (world: World) (actor: Character) (input: string) (objectWords: string option) =
    checkCued (cued shown world actor input) world actor input objectWords

/// `checkShown` with no page before.
let check world actor input objectWords = checkShown "" world actor input objectWords

/// SRD gear thrown as an attack (#125): "Pip throws a flask of alchemist's fire" names no possessive, but an attack
/// with it can only use one the attacker holds, so it is checked without a cue. Not "acid" alone (Acid Splash).
let private thrownGear =
    [ "alchemist's fire"; "vial of acid"; "flask of oil"; "caltrops"; "ball bearings" ]

/// The first thrown gear the player's text names, and the text before it (lower case).
let private gearIn (input: string) =
    let text = input.ToLowerInvariant().Replace('’', '\'')

    thrownGear
    |> List.filter (fun gear -> Regex.IsMatch(text, @"\b" + Regex.Escape gear + @"\b"))
    |> List.map (fun gear -> gear, text.Substring(0, indexOfWord text gear))
    |> List.sortBy (fun (_, before) -> before.Length)
    |> List.tryHead

/// The first thrown gear the player's text names, if any.
let gearNamed (input: string) = gearIn input |> Option.map fst

/// The gear of `gearIn` when the text throws, scatters or pours it (#129): the model sometimes answers "Pip throws a
/// flask of alchemist's fire at the goblin lookout" with a Dexterity check, not an attack, and that check must still need
/// the flask. A throwing verb before the gear in the same clause, with no "and" or "then" between; "asks the smith for a
/// flask of oil" and "looks for caltrops" are not thrown.
let private thrownIn (input: string) =
    gearIn input
    |> Option.filter (fun (_, before) ->
        Regex.IsMatch(
            before,
            @"\b(throw|throws|threw|hurl|hurls|toss|tosses|lob|lobs|fling|flings|smash|smashes|scatter|scatters|strew|strews|spread|spreads|pour|pours|splash|splashes)\b(?![^.;!?]*\b(and|then)\b)[^.;!?]*$"
        ))

/// The thrown gear the player's text throws, scatters or pours, if any.
let gearThrown (input: string) = thrownIn input |> Option.map fst

/// The actor is the one throwing the gear: the last person here named before it is the actor, or nobody
/// is named before it ("He throws a flask"). "Pip throws ... while Hilde forces the door" is Pip's throw, not Hilde's.
let private throwsIt (world: World) (actor: Character) (before: string) =
    let lastNamed (character: Character) =
        character.Name.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)
        |> Seq.filter (fun word -> word.Length >= 3)
        |> Seq.collect (fun word -> Regex.Matches(before, Cues.wordPattern word) |> Seq.map _.Index)
        |> Seq.sortDescending
        |> Seq.tryHead
        |> Option.map (fun at -> at, character.Id)

    world.Characters.Values
    |> Seq.filter (fun character -> character.Location = actor.Location)
    |> Seq.choose lastNamed
    |> Seq.sortByDescending fst
    |> Seq.tryHead
    |> Option.forall (fun (_, id) -> id = actor.Id)

/// Weapon words from the SRD list ("crossbow" from "Light Crossbow"), plus the common generic names.
let private weaponWords =
    Srd.weapons
    |> List.map (fun weapon -> weapon.Name.ToLowerInvariant().Split(' ') |> Array.last)
    |> List.append [ "sword"; "axe"; "bow"; "knife" ]
    |> Set.ofList

/// The first weapon word in the player's text that could be the attacker's: not a foe's weapon they avoid ("ducks
/// his axe", "parries its sword"; #147), and not behind a possessive that cannot be the attacker's (#311).
let private weaponMatch (world: World) (actor: Character) (input: string) =
    let text = input.ToLowerInvariant()

    let others =
        match Pronouns.possessives |> List.except (ownWords world actor input) with
        | [] -> [ "its" ] // an older log: nearly every attacker is a person
        | words -> words

    let othersThing = @"\b(" + String.concat "|" others + @")\s+([a-z'-]+\s+)?$"

    Regex.Matches(text, "[a-z]+")
    |> Seq.tryFind (fun word ->
        let before = text.Substring(0, word.Index)

        weaponWords.Contains word.Value
        && not (othersPossessive.IsMatch before)
        && not (Regex.IsMatch(before, othersThing)))

/// The object check for one planned action, given the words copied for its actor. The model often leaves the
/// words empty on attacks ("Bram fires his crossbow at the wolf"), so for an attack code
/// looks for a weapon named in the player's text, cued as the attacker's at the place it is named. A check that throws
/// SRD gear (gearThrown, #129) needs it held, as an attack with it does.
let checkAction
    (shown: string)
    (world: World)
    (actor: Character)
    (input: string)
    (action: PlannedAction)
    (objectWords: string option)
    =
    let mustHold (gear: string) = checkCued (fun _ -> true) world actor input (Some gear)

    // "My Hex", a spell the hero knows, is no thing to hold (#614).
    let isOwnSpell (words: string) =
        actor.Spells
        |> Option.defaultValue Set.empty
        |> Seq.choose Spells.tryFind
        |> Seq.exists _.Name.Equals(bare words, StringComparison.OrdinalIgnoreCase)

    let objectWords = objectWords |> Option.filter (isOwnSpell >> not)

    // A spell on the sheet that harms needs no thing in hand: "burning hands over the bandit with the crossbow". One that lands with a blow does.
    let needsNothing =
        match action.Kind with
        | Cast(SpellId(Spells.Carried _), _) -> false
        | Cast(SpellId key, _) ->
            actor.Spells |> Option.exists (Set.contains key) && Spells.tryFind key |> Option.exists Spells.harms
        | _ -> false

    let spent = lazy (Packs.refusal world actor input action)

    match objectWords, action.Kind, gearNamed input, thrownIn input with
    | _, _, _, _ when needsNothing -> None
    | _, _, _, _ when spent.Value.IsSome -> spent.Value
    | (None | Some ""), Attack _, Some gear, _ -> mustHold gear
    | (None | Some ""), Attack _, None, _ ->
        weaponMatch world actor input
        |> Option.bind (fun weapon ->
            let isCued _ = cuedAt shown world actor (input.ToLowerInvariant()) weapon.Value weapon.Index
            checkCued isCued world actor input (Some weapon.Value))
    | copied, Check _, _, Some(gear, before) when throwsIt world actor before ->
        mustHold gear |> Option.orElse (checkShown shown world actor input copied)
    | copied, _, _, _ -> checkShown shown world actor input copied

/// What the missing thing is to the act (#456, docs/design/wrong-refusals.md): it is needed and nothing held is it; it is
/// another name for something held; or it is no thing the hero must hold for this act.
let lackAnswers = [ "NONE"; "HAS"; "OTHER" ]

/// `reason` refuses the act for a thing the player gave the actor, so the lack question is asked before it stands. Never
/// about money or ammunition, which the sheet settles, nor a thing that claims to be more than ordinary ("his legendary
/// blade"), which no plain thing stands in for.
let asksLack (actor: Character) (objectWords: string) (reason: string) =
    reason = $"{actor.Name} has no {bare (objectWords.Trim())}"
    && (Set.intersect (headWords objectWords) coins).IsEmpty
    && not (special.IsMatch objectWords)

/// Chosen before any run, as the owner question's: 0.7 in every order.
let lackThreshold = 0.7

/// The refusal is let go: every order gives HAS and OTHER together the threshold. Missing or thin odds keep it.
let notLacking (odds: Map<string, float> option list) =
    Odds.sharesInEveryOrder lackAnswers odds
    |> Option.exists (List.forall (fun order -> order "HAS" + order "OTHER" >= lackThreshold))

/// The player's text could mark an object as someone's own, so the copy call is worth making. Without a cue
/// `cued` never refuses, so turns without one skip the call.
let mayCue (input: string) = Cues.ownership.IsMatch input

/// The player's words may name another's thing: a his, her, their or its just before the object words, with another
/// character here named earlier in the sentence ("Mira asks Old Tam if she can borrow his oilskin coat"; "Hilde asks
/// the goblin lookout to drop its weapon"). Only then is the owner question asked; "Mira unlocks the chest
/// with its key" (a thing, not a person, before "its") and "Ysolde pours holy water from her vial" (nobody else) are
/// checked as before. The word must fit both the actor and the other (#311): "Mira haggles with Old Tam to buy his boat"
/// needs no question, since nothing of hers is "his". A name counts in full, by its last word ("Corvo", "Tam") or by any word of four letters or
/// more ("Harbourmaster", "Guard").
let otherOwnerNamed (world: World) (actor: CharacterId) (input: string) (objectWords: string) =
    let sentence = input.ToLowerInvariant()
    let thing = (bare objectWords).ToLowerInvariant()

    // The sentence before a his/her/their/its that sits just ahead of the object words (up to two words between).
    let (|TextBeforePossessive|_|) (sentence: string) =
        match (if thing = "" then -1 else indexOfWord sentence thing) with
        | -1 -> None
        | at ->
            // The nearest one: "lend her their boat hook" is about "their".
            let possessive =
                Regex.Match(
                    sentence.Substring(0, at),
                    @"\b(his|her|their|its)\s+([a-z'-]+\s+){0,2}?$",
                    RegexOptions.RightToLeft
                )

            if possessive.Success then
                Some(possessive.Groups[1].Value, sentence.Substring(0, possessive.Index))
            else
                None

    let nameWords (name: string) =
        let parts = name.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries) |> Array.toList

        name.ToLowerInvariant() :: (List.tryLast parts |> Option.toList)
        @ (parts |> List.filter (fun part -> part.Length >= 4))

    let fits (word: string) (character: Character) = List.contains word (Pronouns.possessivesOf character.Pronouns)

    match sentence, world.Characters.TryFind actor with
    | TextBeforePossessive(word, before), Some self when fits word self ->
        world.Characters.Values
        |> Seq.filter (fun other -> other.Id <> actor && other.Location = self.Location && fits word other)
        |> Seq.exists (fun other ->
            nameWords other.Name
            |> List.exists (fun word -> Regex.IsMatch(before, @"\b" + Regex.Escape word + @"\b")))
    | _ -> false

/// The owner question's verdict (spikes/phase1/owner_odds.py: own things 15/15 kept, others' 19/20 found at 0.7):
/// someone else's only when every order gives OTHER at least the threshold, with enough of the odds on the two
/// answers. Missing or thin odds keep the check.
let ownerThreshold = 0.7

let someoneElses (odds: Map<string, float> option list) = Odds.allAtLeast ownerThreshold [ "OWN"; "OTHER" ] "OTHER" odds

/// The longest phrase `mayRefuse` tries, in words. A copy is a thing's name, far shorter.
let private longestCopy = 8

/// Every phrase of the player's text that a copy could be: from the start of a word to the end of a later one.
let private phrases (input: string) =
    let found = Regex.Matches(input, "[A-Za-z0-9]+") |> Seq.toArray

    seq {
        for first in 0 .. found.Length - 1 do
            for last in first .. min (found.Length - 1) (first + longestCopy - 1) do
                yield input.Substring(found[first].Index, found[last].Index + found[last].Length - found[first].Index)
    }

/// Some copy, or an empty one, would have `checkAction` refuse this action. It refuses only words that stand in the
/// player's text, so every phrase of the text is tried. False: the object check cannot refuse, whatever the copy
/// call answers, and the call is not made.
let mayRefuse (shown: string) (world: World) (actor: Character) (input: string) (action: PlannedAction) =
    let refuses copy = (checkAction shown world actor input action copy).IsSome

    let knownWords = known world

    // `checkCued` never refuses a phrase with a known word in it: left out here, to save the work.
    let mayBeLacked (phrase: string) = words phrase |> Set.forall (knownWords.Contains >> not)

    refuses None
    || phrases input
       |> Seq.distinct
       |> Seq.exists (fun phrase -> mayBeLacked phrase && refuses (Some phrase))
