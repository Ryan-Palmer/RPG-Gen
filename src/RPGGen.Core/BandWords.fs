/// Words that tell of several people or creatures under one name (docs/design/gangs.md): "The Toll-Takers", "a group of three
/// men in leather aprons", and what kind of fighters a planned band is.
module RPGGen.Core.BandWords

open System
open System.Text.RegularExpressions

let private isMatch pattern (text: string) =
    Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Words for many together.
let private together =
    "band|gang|pack|group|wave|crew|party|squad|patrol|mob|horde|company|pair|trio|handful|dozen|line|cluster|knot|troop|collection"

let private numbers =
    Map
        [ "pair", 2
          "two", 2
          "trio", 3
          "three", 3
          "four", 4
          "five", 5
          "six", 6
          "seven", 7
          "eight", 8
          "nine", 9
          "ten", 10
          "dozen", 12 ]

let private counting =
    "two|three|four|five|six|seven|eight|nine|ten|a dozen|several|many|half a dozen|[2-9]"

let private irregular =
    Map
        [ "wolves", "wolf"
          "men", "man"
          "women", "woman"
          "watchmen", "watchman"
          "guardsmen", "guardsman"
          "thieves", "thief"
          "people", "person"
          "dwarves", "dwarf"
          "elves", "elf"
          "folk", "person" ]

/// One of a word for many: "Toll-Takers" is "Toll-Taker". None: the word is one already ("Voss", "Silas").
let one (word: string) : string option =
    match irregular.TryFind(word.ToLowerInvariant()) with
    | Some single ->
        Some(if Char.IsUpper word[0] then string (Char.ToUpperInvariant single[0]) + single[1..] else single)
    | None when word.Length > 3 && word.EndsWith 's' && not (isMatch "(ss|us|is|as|os|ops|^bones|^hermes)$" word) ->
        Some(if word.EndsWith "ies" then word[.. word.Length - 4] + "y" else word[.. word.Length - 2])
    | None -> None

/// The word that says what a name is: "Raiders" of The Black Silt Raiders, "Pack" of a Pack of Wolves.
let head (name: string) =
    let first = Regex.Split(name, @"\s+(?:of|with|from|in|at|on|by|and)\s+|,|\(") |> Array.head

    first.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)
    |> Array.tryLast
    |> Option.defaultValue ""

/// Words for what people do that `Names.isGeneric` does not have.
let private trades =
    set
        [ "enforcer"
          "collector"
          "keeper"
          "taker"
          "smuggler"
          "raider"
          "thug"
          "robber"
          "scavenger"
          "reaver"
          "marauder"
          "brigand"
          "pirate"
          "outlaw"
          "cutthroat"
          "stalker"
          "slaver"
          "looter"
          "poacher"
          "deserter"
          "trapper"
          "cultist" ]

/// Is one of these a kind of person or creature, and no family name? "Raiders" and "Toll-Takers" are, "Banks" and "Rivers"
/// are not.
let private isKind (head: string) =
    one head
    |> Option.exists (fun single ->
        let last = single.ToLowerInvariant().Split '-' |> Array.last

        irregular.ContainsKey(head.ToLowerInvariant())
        || Names.isGeneric last
        || trades.Contains last
        || (single.Contains '-' && isMatch "[eo]r$" last))

/// Does this name stand for several? Not a person whose name ends in s: "Jon Banks", "Father Giles".
let isName (name: string) =
    let head = head name

    isMatch $"^(?:{together})$" head
    || ((one head).IsSome && (name.StartsWith "The " || not (Names.isNamedPerson name) || isKind head))

/// Words for people that say nothing of what they are.
let private anybody = set [ "man"; "woman"; "person" ]

/// The word for one of them, by the name: "Toll-Taker" of The Toll-Takers, "Smuggler" of a Hooded Smuggler. None when the name
/// has none ("The Black Tide", "Vane's Men").
let noun (name: string) : string option =
    let head = head name
    let single = one head |> Option.defaultValue head
    let last = single.ToLowerInvariant().Split '-' |> Array.last

    if
        single <> ""
        && not (anybody.Contains last || isMatch $"^(?:{together}|figure|stranger|leader)$" last)
        && (isKind head || Names.isGeneric last || trades.Contains last)
    then
        Some(string (Char.ToUpperInvariant single[0]) + single[1..])
    else
        None

/// Words that end the part of a phrase that says who: after one of these come other people ("captain of the guards", "taller
/// than most men").
let private turning = "of|with|in|from|for|by|to|at|on|who|that|than|as|like|among|between|after|before"

/// Words for many people or creatures together, and for many of anything: a pair of eyes, a collection of bones.
let private ofAnything = "pair|line|cluster|knot|collection|wave|handful|dozen"

let private manyBeings =
    "men|women|people|folk|figures|creatures|beasts|goblins|bandits|raiders|guards|watchmen|guardsmen|wolves|thugs|warriors|soldiers|cultists|skeletons|zombies|rats|enforcers|smugglers|scavengers|sailors|thieves|robbers|brigands|hounds|dogs|spiders|spirits|kobolds|orcs|workers|dockworkers|merchants|urchins|children|collectors|brokers|lords|locals|scholars|criminals|outlaws|pirates|mercenaries"

let private startsTogether =
    let start = $@"^\W*(?:an? |the )?(?:(?!(?:{turning})\b)[\w-]+,? ){{0,4}}"

    $@"{start}(?:(?!(?:{ofAnything})\b)(?:{together}) (?:of|that|who|which|working|operating|living)\b|(?:{ofAnything}) of (?:(?!(?:{turning})\b)[\w-]+,? ){{0,4}}(?:{manyBeings})\b)"

/// Do these words, a look or a part in the story, begin with several: "a group of three men", "Rough-looking men with ..."?
let isLook (text: string) =
    isMatch startsTogether text
    || isMatch
        $@"^\W*(?:(?:{counting})\s+)?(?:(?!(?:{turning}|one)\b)[\w-]+,?\s+(?:and\s+)?){{0,3}}(?:men|women|people|figures|creatures|goblins|bandits|raiders|guards|wolves|thugs|warriors|soldiers|cultists|skeletons|zombies|rats)\b"
        text

/// Many of one: "man" gives "men", "wolf" gives "wolves".
let private many (noun: string) =
    let noun = noun.ToLowerInvariant()

    [ noun + "s"
      noun + "es"
      if noun.EndsWith 'f' then
          noun[.. noun.Length - 2] + "ves"
      if noun.EndsWith "man" then
          noun[.. noun.Length - 4] + "men"
      if noun.EndsWith 'y' then
          noun[.. noun.Length - 2] + "ies" ]

/// Two yellow eyes are one creature's.
let private parts =
    "eyes?|hands?|arms?|legs?|heads?|faces?|mouths?|jaws?|tooth|teeth|fangs?|claws?|talons?|paws?|wings?|horns?|tusks?|tails?|tentacles?|bones?|skulls?|beaks?"

/// Where a page counts several of these nouns: "three goblins", "a wave of goblin raiders".
let private counted (nouns: string list) (text: string) =
    let words =
        nouns
        |> List.filter (fun noun -> noun.Length > 2 && not (isMatch $"^(?:{parts})$" noun))
        |> List.collect (fun noun -> (if (one noun).IsSome then [ noun.ToLowerInvariant() ] else []) @ many noun)
        |> List.distinct
        |> List.map Regex.Escape
        |> String.concat "|"

    if words = "" then
        None
    else
        let found =
            Regex.Match(
                text,
                $@"(?<!\b(?:the|other|these|those) )\b(?<count>{counting}|(?:{together}) of)\s+(?:(?!(?:{turning}|the)\b)[\w-]+,?\s+){{0,3}}(?:{words})\b",
                RegexOptions.IgnoreCase
            )

        if found.Success then Some found.Value else None

/// `noun`, or the name's own last word where the text counts several of them: "Bull" of a Black Bull, where three bulls come.
let nounIn (name: string) (text: string) : string option =
    noun name
    |> Option.orElseWith (fun () ->
        let head = head name
        let single = one head |> Option.defaultValue head

        if
            single.Length > 2
            && not (isMatch $"^(?:man|woman|person|{together}|figure|stranger|leader|creature|thing)$" single)
            && (counted [ head ] text).IsSome
        then
            Some(string (Char.ToUpperInvariant single[0]) + single[1..])
        else
            None)

/// A name without its number and what they carry: "Robbers" of Two Robbers with Cudgels.
let bare (name: string) = Regex.Replace(name, $@"^(?:the )?(?:{counting}) |\s+with\s.*$", "", RegexOptions.IgnoreCase)

/// What a page or a look says of a creature that may be several.
type Told =
    {
        IsMany: bool
        /// The number, if one is told.
        Count: int option
    }

let private countIn (text: string) =
    Regex.Matches(text.ToLowerInvariant(), "[a-z]+|[2-9]")
    |> Seq.tryPick (fun found ->
        match Int32.TryParse found.Value with
        | true, count -> Some count
        | _ -> numbers.TryFind found.Value)

/// Is this creature told as several: by its name, by its look or part, or by the page's own words about its kind?
let told (name: string) (looks: string list) (statBlock: string option) (page: string) : Told =
    let kind = (defaultArg statBlock "").Split('-') |> Array.head

    let onPage =
        counted [ head name; kind ] page
        // The Toll-Takers of a page are often "five men".
        |> Option.orElseWith (fun () -> if isName name then counted [ "man"; "figure" ] page else None)

    let look = looks |> List.tryFind isLook

    { IsMany = isName name || look.IsSome || onPage.IsSome
      Count =
        look
        |> Option.bind (fun look -> countIn (look.Split([| ','; '.'; ';' |]) |> Array.head))
        |> Option.orElse (onPage |> Option.bind countIn) }

// ---------- a planned band ----------

/// They fight nobody, whatever they are called.
let private harmless =
    @"\b(?:workers?|labou?rers?|dockworkers|merchants|scribes?|clerks?|registrars?|survivors?|refugees?|villagers?|families|pilgrims?|informants?|miners?|farmers?|monks?|nuns?|fishermen|healers?|actors?|weavers?|musicians?|performers?|craftsmen|art collectors?)\b"

/// Nor do these, though they steal.
let private children = @"\b(?:urchins?|child(?:ren)?|orphans?|boys|girls|kids)\b"

/// Do these words tell of children? They are never a gang.
let areChildren (words: string list) = words |> List.exists (isMatch children)

/// Not people: a page chooses their stat block.
let private uncanny =
    @"\b(?:spirits?|ghosts?|shades?|spectral|spectres?|specters?|animated|undead|dead|drowned|remains|remnants|suits|skulls?|wights?|wraiths?|sentinels?|skeletons?|zombies?|elementals?|kobold\S*|beasts?|creatures?)\b"

let private outlaws =
    @"(?:\b|-)(?:bandits?|brigands?|robbers?|raiders?|reavers?|marauders?|smugglers?|smuggling|thie(?:f|ves)\S*|thugs?|cutthroats?|slavers?|pirates?|looters?|poachers?|criminals?|deserters?|mercenaries|outlaws?|black[- ]market)\b|\b(?:outside|evade|unofficial)\b.*\blaws?\b"

let private lawful =
    @"\b(?:watch|watchmen|guards?|guardsmen|constables?|soldiers?|patrol\w*|police|law(?:men|-\S+| enforcement)|sentries|garrison|militia)\b|'s laws?\b"

/// Those whom they hunt, fear or suffer from are other people.
let private others =
    Regex(
        @"\b(?:robbed|attacked|chased|driven out|ruined|threatened|hunts?|hunting|fears?|fearing|hides?|hiding|tends?|tending|fights?|fighting|against|flee(?:s|ing)?)\b.*$",
        RegexOptions.IgnoreCase ||| RegexOptions.Singleline
    )

/// They may be the law's or their own.
let private rough =
    @"(?:\b|-)(?:extort\w*|muscle|gangs?|ruthless|enforcers?|enforcement|collectors?|scavengers?|contraband)\b|\btoll-?takers?\b"

let private fighters =
    @"^\W*(?:[\w'-]+,? ){0,4}(?:thugs|enforcers|criminals|soldiers|sailors|guards|police|enforcement|muscle)\b"

/// Is somebody of this name and this part in the story a band of several?
let isPlanned (name: string) (role: string) =
    isMatch startsTogether role
    || ((isName name || isMatch @"^(?:watch|guard|militia|garrison)$" (head name))
        && (isLook role || (one (head role)).IsSome || isMatch fighters role))

/// The stat block of somebody planned as a band: outlaws are bandits, a watch is guards. None: they are one person, or no
/// fighters, or not people.
let block (name: string) (whole: string) : string option =
    let role = others.Replace(whole, "")

    // "A band of healers who tend raiders": who they are comes first.
    let theirPart = Regex.Split(role, @"\b(?:who|that|which)\b") |> Array.head

    if not (isPlanned name whole) || isMatch children role then None
    elif isMatch @"\bgoblins?\b" role then Some "goblin-warrior"
    elif isMatch uncanny role then None
    elif isMatch harmless theirPart && not (isMatch outlaws theirPart) then None
    elif isMatch outlaws role then Some "bandit"
    elif isMatch harmless role then None
    elif isMatch lawful role then Some "guard"
    elif isMatch lawful name then Some "guard"
    elif isMatch rough role then Some "bandit"
    elif isMatch outlaws name || isMatch rough name then Some "bandit"
    else None
