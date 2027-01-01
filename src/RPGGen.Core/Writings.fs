/// A letter, a note, a book: what it says once a hero reads it (docs/design/paper-read.md). Plain writing needs no roll. What it says is
/// a fact of the log from then on (`toldKey`), so that the page tells it, the DM can answer later, and a second reading finds the same.
module RPGGen.Core.Writings

open System.Text.RegularExpressions

let private options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant

/// A map is drawn, a sign or a face is not read as a writing, and a spell scroll has a rule of its own.
let private noun =
    Regex(
        @"(?<!\b(?:spell|prayer|of|a|takes?|making|make) )\b(scroll|letter|note|parchment|paper|document|manifest|ledger|journal|diary|book|logbook|inscription|message|tablet|contract|deed|notice|pamphlet|receipt|warrant|poem|writing)s?\b(?! (?:that|how|where|as|to (?:her|him|them)sel))",
        options
    )

let private reads =
    Regex(
        @"\b(?:reads?|reading|re-?reads?|deciphers?|unseals?|unrolls?|unfolds?|skims?|peruses?|breaks? (?:open )?(?:the |its )?(?:[\w-]+ )?seal)\b"
        + @"|\bopens? (?:the|a|his|her|their|this|that) (?:[\w'’-]+ ){0,3}?(?:letter|scroll|note|journal|ledger|diary)\b"
        + @"|\bwhat (?:it|the [\w'’ -]{2,30}?) says?\b",
        options
    )

/// Not done, or done by somebody else at the hero's word.
let private notReading =
    Regex(
        @"\b(?:not|never|cannot|n['’]t|without|if|before|until) (?:[\w'’-]+ ){0,2}?read|\b(?:asks?|tells?|begs?|orders?|lets?|gets?|wants?|has|have|pays?|watch(?:es)?) (?:[\w'’-]+ ){1,5}?(?:to |who (?:can )?)?read|\bspells?\b|\bready\b",
        options
    )

let private strange =
    @"cipher|ciphered|coded|encoded|in code|runes?|runic|glyphs?|decipher|unknown|foreign|archaic|dead language|old tongue|strange (?:script|language|letters|signs|symbols|hand)"

let private spoilt =
    @"soaked|sodden|soggy|water-?logged|water-damaged|damaged|still legible|drenched|brine-\w+|smudged|smeared|blurred|blurry|faded|illegible|burnt|charred|torn(?![ -](?:off|from|down|open|out))|ruined|ink (?:has|had) run"

/// Why a writing cannot simply be read.
type Hard =
    | Strange
    | Spoilt

/// A hero reads a writing.
type Reading =
    {
        Reader: CharacterId
        /// What the words call it: "letter".
        Called: string
        /// The thing of the log that it is.
        Item: Item option
        Hard: Hard option
    }

let private unspoken (text: string) = Regex.Replace(text, "\"[^\"]*\"|“[^”]*”", "_")

let private singular (word: string) = word.ToLowerInvariant()

let private nounsIn (text: string) =
    [ for found in noun.Matches text -> singular found.Groups[1].Value ] |> List.distinct

/// The thing that is read: one in the reader's hands first, then the party's, then one here, then one that the players know of elsewhere:
/// the page before may have taken it along where the log did not.
let private itemOf (world: World) (seen: PlayersView.Seen) (reader: CharacterId) (words: string) (called: string) =
    let rank (item: Item) =
        match World.keeperOf world item, item.Holder with
        | Some who, _ when who = reader -> 0
        | Some who, _ when List.contains who world.Party -> 1
        | _, InLocation place when place = world.PartyLocation -> 2
        | _ -> 3

    let shared (item: Item) = Set.intersect (Cues.words item.Name) (Cues.words words) |> Set.count

    world.Items.Values
    |> Seq.filter (fun item ->
        not (item.Tags.Contains "destroyed")
        && Cues.hasWord called (item.Name.ToLowerInvariant())
        && (Srd.packContents item.Name).IsEmpty
        && not (Regex.IsMatch(item.Name, @"\b(?:spell|case|spellbook|prayer)\b", options))
        && PlayersView.showsItem seen item.Id)
    |> Seq.sortBy (fun item -> rank item, -(shared item))
    |> Seq.tryHead

let private toldKey (item: Item) = $"what-it-says-{Id.item item.Id}"

/// The key of what this writing says. One that is no thing of the log has the page's number: another letter may come.
let key (number: int) (reading: Reading) =
    match reading.Item with
    | Some item -> toldKey item
    | None -> $"what-it-says-{reading.Called}-{number}"

let name (reading: Reading) = reading.Item |> Option.map _.Name |> Option.defaultValue $"the {reading.Called}"

/// What the writing says, if a page has told it.
let known (world: World) (reading: Reading) =
    reading.Item |> Option.bind (fun item -> world.Facts.TryFind(toldKey item))

/// All that the party has read, for the DM's answers.
let all (world: World) =
    [ for KeyValue(key, said) in world.Facts do
          if key.StartsWith "what-it-says-" then
              said ]

/// The writing that this act reads, by the player's words when it is the only act of theirs, else by what the act is.
let readingOf
    (world: World)
    (pages: Page list)
    (input: string)
    (isOnly: bool)
    (action: PlannedAction)
    : Reading option =
    let line = unspoken input
    let isRead (text: string) = reads.IsMatch text && not (notReading.IsMatch text)

    let isByLine = isOnly && isRead line && not (line.TrimEnd().EndsWith '?')

    if not (List.contains action.Actor world.Party) || notReading.IsMatch line && isOnly then
        None
    elif not (isByLine || isRead action.Intent) then
        None
    else
        let nouns = nounsIn action.Intent @ (if isOnly then nounsIn line @ nounsIn input else [])
        // "The parchment of the scroll": the thing that the log has.
        let seen = PlayersView.seen pages "" world

        let item =
            nouns
            |> List.tryPick (fun called ->
                itemOf world seen action.Actor $"{action.Intent} {input}" called
                |> Option.map (fun item -> called, item))

        match item, nouns with
        | None, [] -> None
        | _ ->
            let called = item |> Option.map fst |> Option.defaultWith (fun () -> nouns.Head)
            let item = item |> Option.map snd

            let looks =
                item
                |> Option.map (fun item -> $"""{item.Name} {item.Description} {String.concat " " item.Tags}""")
                |> Option.defaultValue ""

            let last = pages |> List.rev |> List.truncate 2 |> List.map _.Narration |> String.concat " "

            // "Pulsing runes" of a wall are not the letter's: on the pages the word stands by the thing's.
            let isSo (hard: string) =
                Regex.IsMatch($"{line} {looks}", $@"\b(?:{hard})\b", options)
                || Regex.IsMatch(
                    last,
                    $@"\b(?:{hard})\b(?: [\w'’-]+){{0,2}} {called}|\b{called}(?: [\w'’-]+){{0,4}} (?:{hard})\b",
                    options
                )

            let reading =
                { Reader = action.Actor
                  Called = called
                  Item = item
                  Hard =
                    if isSo strange then Some Strange
                    elif isSo spoilt then Some Spoilt
                    else None }

            // Read once, it can be read again.
            Some(if (known world reading).IsSome then { reading with Hard = None } else reading)

let private isOnlyAct (actions: PlannedAction list) = (actions |> List.map _.Actor |> List.distinct).Length = 1

/// Plain writing is read without a roll.
let settle (world: World) (pages: Page list) (input: string) (actions: PlannedAction list) : PlannedAction list =
    let isOnly = isOnlyAct actions

    actions
    |> List.map (fun action ->
        match action.Kind with
        | Check(_,
                (SkillCheck(Investigation | Perception | Insight | Religion | History | Arcana | Nature) | AbilityCheck(Intelligence | Wisdom)),
                _,
                _,
                _) when readingOf world pages input isOnly action |> Option.exists (fun reading -> reading.Hard.IsNone) ->
            { action with
                Kind = NoRoll "plain writing is read without a roll" }
        | _ -> action)

/// The writings that the page's acts read, and whether each could be read: not when its roll was lost.
let onPage
    (world: World)
    (pages: Page list)
    (input: string)
    (played: (PlannedAction * RollResult list) list)
    : (Reading * bool) list =
    let isOnly = isOnlyAct (List.map fst played)

    [ for action, rolls in played do
          match readingOf world pages input isOnly action with
          | Some reading when not (rolls |> List.exists _.IsRefused) && not action.Kind.IsImpossible ->
              reading,
              rolls
              |> List.forall (function
                  | Checked(who, _, _, _, isWon) when who = action.Actor -> isWon
                  | _ -> true)
          | _ -> () ]
    |> List.distinctBy (fun (reading, _) -> reading.Item |> Option.map _.Id, reading.Called)
