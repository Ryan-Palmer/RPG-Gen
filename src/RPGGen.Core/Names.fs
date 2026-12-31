/// Who counts as the same person, and who counts as a person at all: names compared ignoring case, numbers, filler
/// words and order, and the kinds, roles and looks that are not names. The Recreations metric (Eval) scores the fault;
/// Decide refuses it (#55).
module RPGGen.Core.Names

open System.Text.RegularExpressions

/// "Mira or Bram", "Ysolde, Fenn or Tam".
let joinWith (word: string) (list: string list) =
    match List.rev list with
    | [] -> ""
    | [ one ] -> one
    | last :: rest -> $"""{rest |> List.rev |> String.concat ", "} {word} {last}"""

/// "Mira and Bram", "Ysolde, Fenn and Tam".
let joinAnd = joinWith "and"

let private fillers = set [ "the"; "a"; "an" ]

/// A name's words that are no article: "the" of "The Salt Cask" is no part of what it is called.
let withoutArticles (words: seq<string>) = words |> Seq.filter (fillers.Contains >> not)

/// A thing's name as an id has it, without its article: "The Salt Cask" -> "salt-cask".
let thingKey (name: string) =
    match (Slug.ofName name).Split '-' |> withoutArticles |> String.concat "-" with
    | "" -> Slug.ofName name
    | key -> key

/// The one rule for two names of one thing (#510): capitals, marks and an article do not count; numbers and the words' order do.
let isSameThing (first: string) (second: string) = thingKey first <> "" && thingKey first = thingKey second

/// A name's words ignoring case, numbers, "the"/"a"/"an" and order: "The Chapel Keeper 2" -> "chapel keeper".
let nameKey (name: string) = Text.words name |> withoutArticles |> Seq.sort |> String.concat " "

/// Is this person's name the same as `name`, or the one their band had together ("The Toll-Takers" is its leader now,
/// docs/design/gangs.md)?
let answersTo (world: World) (person: Character) (name: string) =
    nameKey person.Name = nameKey name
    || world.Bands
       |> List.exists (fun band -> band.Leader = person.Id && nameKey band.Called = nameKey name)

let private deathWords =
    set [ "dead"; "slain"; "fallen"; "lifeless"; "body"; "corpse"; "carcass"; "remains"; "of" ]

/// The `nameKey` of whose body a name tells: "Dead Grey Wolf" and "Body of the Grey Wolf" -> "grey wolf". A name of such
/// words alone ("The Corpse") keeps them.
let bodyKey (name: string) =
    let whole = Regex.Replace(name, @"['’]s\b", "") // "Cob's Body"

    match Text.words whole |> Seq.filter (deathWords.Contains >> not) |> String.concat " " |> nameKey with
    | "" -> nameKey name
    | key -> key

/// The name of a body, and not of somebody: it ends with such a word or begins with one ("Waterlogged Corpse", "Dead Sailor").
/// Not "Body" alone, which may live ("Unconscious Body"), nor "The Fallen Guard", who walks, nor a "Whispering Corpse"; nor
/// Dead-Eye Jack.
let isBody (name: string) =
    let words = Text.words name |> withoutArticles |> List.ofSeq
    let isOneOf (told: string list) = Option.exists (fun word -> List.contains word told)

    (List.tryLast words |> isOneOf [ "corpse"; "carcass"; "remains" ]
     || List.tryHead words |> isOneOf [ "dead"; "slain"; "lifeless" ])
    && not (name.Contains '-' || words |> List.exists _.EndsWith("ing"))

/// Whether `name` is that of the body of the dead `earlier`: the same name with or without the words of death, or, under a
/// name that begins with such a word, some of its words ("Dead Wolf", of a Lean Wolf). "Drowned Corpse" is no
/// "Drowned Hand": there the word is a kind of monster.
let isBodyOf (earlier: string) (name: string) =
    let words key = Text.words key |> Set.ofSeq
    let body = bodyKey name

    body = bodyKey earlier
    || (Text.words name |> withoutArticles |> Seq.tryHead |> Option.exists deathWords.Contains
        && body <> nameKey name
        && Set.isSubset (words body) (words (nameKey earlier)))

/// Words that tell how somebody looks, or where they are from, and not who they are.
let private looks =
    set
        [ "old"
          "young"
          "dread"
          "dreadful"
          "shadowy"
          "shadowed"
          "shadows"
          "wet"
          "pale"
          "grey"
          "gray"
          "black"
          "hooded"
          "veiled"
          "black-veiled"
          "watchful"
          "scraping"
          "scavenging"
          "drowned"
          "cave"
          "woods"
          "salt"
          "silent"
          "weary"
          "grizzled"
          "large"
          "small"
          "lean"
          "hungry"
          "quiet"
          "weathered"
          "lone"
          "lost" ]

/// Is this word (lower case) only about a look or a place?
let isLook (word: string) = looks.Contains word

/// Words that describe a kind, a role or a look, not a person (docs/evals.md, Recreations, 9 Dec, #58): the keys and
/// names of the stat blocks on offer, plus the creature, role and descriptor words the saved dev runs use in names.
let private genericWords =
    let statBlockWords =
        Srd.offeredBlocks
        |> List.collect (fun block -> [ block.Key; block.Name ])
        |> List.collect (fun text -> Regex.Matches(text.ToLowerInvariant(), "[a-z]+") |> Seq.map _.Value |> Seq.toList)

    let listed =
        [ // kinds
          "goblin"
          "wolf"
          "skeleton"
          "zombie"
          "rat"
          "spider"
          "bandit"
          "thug"
          "cultist"
          "ghoul"
          "beast"
          "bear"
          "boar"
          "orc"
          "kobold"
          "bat"
          "crab"
          "snake"
          "scout"
          "ogre"
          "dwarf"
          "guard"
          "monster"
          "creature"
          "predator"
          "horror"
          "sentry"
          "warrior"
          "captain"
          "noble"
          "priest"
          "knight"
          "commoner"
          // roles and kinds of person
          "man"
          "woman"
          "person"
          "stranger"
          "figure"
          "silhouette"
          "thief"
          "intruder"
          "scavenger"
          "gondolier"
          "fisherman"
          "officer"
          "customs"
          "keeper"
          "watcher"
          "whistler"
          "dweller"
          "lurker"
          "stalker"
          "skulker"
          "skitterer"
          "crawler"
          "shadow"
          "cloak"
          "hermit"
          "local"
          "villager"
          "merchant"
          "sailor"
          "dockworker" ]

    set (statBlockWords @ listed) + looks

/// Is this word (lower case, singular) a kind, a role or a look, and no name?
let isGeneric (word: string) = genericWords.Contains word

/// A named person: a name with at least one word that is not generic. "Goblin", "Goblin 2", "Cave Dweller",
/// "Hooded Figure", "The Watcher" and "Gondolier" are kinds, roles or epithets; "Barnaby" and "Old Man Kaelen" are
/// names. (The stat block is no test: every NPC has one, a commoner when none is chosen.)
let isNamedPerson (name: string) =
    Regex.Matches(name.ToLowerInvariant(), "[a-z]+")
    |> Seq.map _.Value
    |> Seq.exists (fun word -> not (fillers.Contains word) && not (isGeneric word))
