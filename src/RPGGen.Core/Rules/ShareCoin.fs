/// A plain order to share coin between the heroes, and a part of a purse that is handed back (docs/design/share-coin.md). Read from the log
/// once the rules have judged the answer. Sums come from the log, never from the words; in any doubt the answer stands.
module RPGGen.Core.ShareCoin

open System.Text.RegularExpressions

let private words pattern = Regex(pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

let private coin =
    @"(?:gold|silver|coppers?|coins?|money|cash|purses?|pouch(?:es)?|takings|winnings|reward|pay)"

/// "splits the gold", "shares out her coins", "divide it", "a quarter each". Not "his share of the gold".
let private shares =
    let few = @"(?:(?!and\b|then\b|but\b)[\w'’-]+\s+){0,5}?"
    let part = @"(?:half|halves|a\s+third|a\s+quarter|(?:an\s+)?equal\s+(?:shares?|parts?|third))"

    words
        $@"(?<!\b(?:an?|the|my|our|his|her|their|equal|even|fair|own|to)\s)\b(?:splits?|shares?|divides?|divv(?:y|ies)|halves?|deals?\s+out)\s+(?:(?:out|up)\s+)?(?:{few}{coin}|it|them)\b|\b{part}\s+each\b|\beach\s+(?:of\s+us\s+)?(?:takes?|pockets?)\s+{part}\b"

let private isOfCoin = words $@"\b{coin}\b"

/// What makes the sentence no plain order for now. One too many only leaves the answer as it is.
let private doubt =
    words
        @"\?|n['’]t\b|['’]ll\b|['’]d\b|\b(?:no|not|never|nobody|none|if|unless|until|till|when|once|later|soon|tomorrow|tonight|yesterday|earlier|already|before|after|next|would|will|could|might|may|should|shall|must|can|wants?|wish\w*|hop(?:es?|ing)|plans?|need\w*|asks?|says?|suggests?|propos\w*|offer\w*|promis\w*|agree\w*|swears?|argu\w*|thinks?|pretends?|tr(?:y|ies)|refus\w*|bread|food|meal|supper|rations?|cheese|stew|ale|wine|water|drinks?|tale|story|news|load|costs?|price|bill)\b"

/// Coin that goes elsewhere, anywhere in the line.
let private elsewhere =
    words
        @"\b(?:except|minus|less|apart|rest|remainder|left|leav(?:es?|ing)|too|also|as\s+well|another|more|gives?|giving|hands?|presse[sd]|pays?|paying|gets?|slips?|slides?|flips?|drops?|toss\w*|buys?|spends?|owes?|returns?|keeps?(?!\s+(?:watch|an\s+eye)))\b|\b(?:for|to)\s+(?:his|her|their|him|them|those|any|every\w*)\b"

let private quoted = words "[\"“][^\"”]*[\"”]"

/// The sentences of the player's line that order a share, without what somebody says in them.
let private orders (input: string) =
    Regex.Split(quoted.Replace(input, " "), @"(?<=[.!?;])\s+")
    |> Array.filter shares.IsMatch
    |> Array.toList

/// Whom it is shared with, where that is no hero by name.
let private among =
    words
        @"\b(?:with|between|among(?:st)?)\s+(?!(?:us|ourselves|themselves|each\s+other|one\s+another|both|the\s+(?:two|three|four|five|party|heroes))\b)(?<who>[\w'’-]+)"

let private ways =
    words @"\b(?:(?<two>two|2|half|halves|middle|fifty)|(?<three>three|3|thirds?)|(?<four>four|4|quarters?))\b"

let private number = words $@"\b{Text.number}\b"

/// The living heroes here; who only goes along with them has no share.
let private sharers (world: World) =
    World.heroes world
    |> List.filter (fun hero -> hero.Joined.IsNone && hero.Life = Alive && hero.Location = world.PartyLocation)

let private names (person: Character) text = Cues.namesSomeone person.Name (Id.character person.Id) text

/// The words name somebody who is no hero: one who lives and is here, or a name that the log has for nobody and nothing.
let private bringsOther (world: World) (heroes: Character list) (input: string) =
    let isHero (person: Character) = heroes |> List.exists (fun hero -> hero.Id = person.Id)

    let isKnown (word: string) =
        heroes |> List.exists (fun hero -> names hero word)
        || world.Characters.Values |> Seq.exists (fun person -> person.Life = Dead && names person word)
        || world.Items.Values |> Seq.exists (fun item -> Cues.namesThing word item)

    World.present world
    |> List.exists (fun person -> person.Life <> Dead && not (isHero person) && names person input)
    || Regex.Matches(input, @"(?<=[\w,’']\s)\p{Lu}[\p{Ll}]+")
       |> Seq.exists (fun found -> not (isKnown found.Value))

/// The heroes who share, when the line is a plain order for it.
let private ordered (world: World) (input: string) : Character list option =
    let heroes = sharers world
    let named = heroes |> List.filter (fun hero -> names hero input)
    let isUs = Regex.IsMatch(input, @"\b(?:we|us|our|ourselves|all|party)\b", RegexOptions.IgnoreCase)

    let isOfHeroes =
        among.Matches input
        |> Seq.forall (fun found -> heroes |> List.exists (fun hero -> names hero found.Groups["who"].Value))

    let areWays =
        ways.Matches input
        |> Seq.forall (fun found ->
            [ "two", 2; "three", 3; "four", 4 ]
            |> List.forall (fun (name, count) -> not found.Groups[name].Success || count = heroes.Length))

    if
        heroes.Length > 1
        && not (orders input).IsEmpty
        && isOfCoin.IsMatch input
        && not (orders input |> List.exists doubt.IsMatch)
        && not (elsewhere.IsMatch input)
        && isOfHeroes
        && areWays
        && (isUs || named.Length < 2 || named.Length = heroes.Length)
        && not (bringsOther world heroes input)
    then
        Some heroes
    else
        None

/// Equal shares, with what is over to the one who held it.
let private divided (heroes: Character list) (holder: CharacterId) (sum: int) =
    let share = sum / heroes.Length

    heroes
    |> List.map (fun hero -> hero.Id, (if hero.Id = holder then sum - share * (heroes.Length - 1) else share))

/// The numbers of the words are those of this coin: the sum, a share of it, or how many share.
let private fits (input: string) (heroes: Character list) (sum: int) =
    let share = sum / heroes.Length

    let mine =
        [ 1
          sum
          heroes.Length
          // "Ten each"; "we split ten gold" of twenty is another sum.
          if Regex.IsMatch(input, @"\b(?:each|apiece)\b", RegexOptions.IgnoreCase) then
              share
              sum - share * (heroes.Length - 1) ]

    share > 0
    && number.Matches(Regex.Replace(orders input |> String.concat " ", @"\b(?:50|fifty)\W(?:50|fifty)\b", " "))
       |> Seq.choose (fun found -> Text.numberOf found.Value)
       |> Seq.forall (fun said -> List.contains said mine)

/// A live purse or heap of coin that holds nothing else. A worth of 1 gold is a keepsake, as in `FoundCoin`.
let private isPurse (world: World) (item: Item) =
    not (item.Tags.Contains "destroyed")
    && Worth.treasure item > 1
    && FoundCoin.isCoin item
    && world.Items.Values |> Seq.forall (fun other -> other.Holder <> InContainer item.Id)

/// Somebody else has a claim to it: promised, brought by a companion, asked for by a quest, or named after somebody who lives.
let private isClaimed (world: World) (heroes: Character list) (item: Item) =
    world.Promises |> List.exists (fun promise -> promise.Open && promise.Item = Some item.Id)
    || world.Quests.Values
       |> Seq.exists (fun quest -> quest.Status = Active && Cues.namesThing quest.Goal item)
    || world.Characters.Values
       |> Seq.exists (fun person ->
           person.Brought |> Option.exists (Set.contains item.Id)
           || (person.Life <> Dead
               && not (heroes |> List.exists (fun hero -> hero.Id = person.Id))
               && names person item.Name))

let private coinOf (events: Event list) =
    events
    |> List.choose (function
        | GoldChanged(who, gold) -> Some(who, gold)
        | _ -> None)

/// What one hero alone got when the heroes last had coin, on the last two pages.
let private gotLately (world: World) (pages: Page list) =
    pages
    |> List.skip (max 0 (pages.Length - 2))
    |> List.rev
    |> List.map (fun page ->
        Evolve.pageEvents page |> coinOf |> List.filter (fun (who, _) -> List.contains who world.Party))
    |> List.tryFind (List.isEmpty >> not)
    |> Option.bind (function
        | [ who, gold ] when gold > 0 && world.Characters[who].Purse >= gold -> Some(who, gold)
        | _ -> None)

/// The answer's events with the coin shared out. `start`: the world before them; `pages`: the story before this one. Not for a round page.
let settle (start: World) (pages: Page list) (input: string) (events: Event list) : Event list =
    let after = Evolve.fold start events

    match ordered after input with
    | None -> events
    | Some heroes ->
        let isHero who = heroes |> List.exists (fun hero -> hero.Id = who)
        let moved = coinOf events
        let isOurs = moved |> List.forall (fst >> isHero)
        let others = events |> List.filter (_.IsGoldChanged >> not)
        let paid shares = shares |> List.filter (snd >> (<>) 0) |> List.map GoldChanged

        let held =
            after.Items.Values
            |> Seq.filter (fun item -> isPurse after item && not (isClaimed after heroes item))
            |> Seq.choose (fun item ->
                World.keeperOf after item |> Option.filter isHero |> Option.map (fun who -> item, who))
            |> Seq.toList

        let lately = gotLately start pages

        let purse =
            let isMoved (item: Item, _) =
                events
                |> List.exists (function
                    | ItemTransferred(id, _) -> id = item.Id
                    | ItemCreated made -> made.Id = item.Id
                    | _ -> false)

            match List.filter isMoved held, held |> List.filter (fst >> Cues.namesThing input), held with
            | [ one ], _, _
            | [], [ one ], _ -> Some one
            // "We share the gold out": the only coin that is not yet in anybody's own purse.
            | [], [], [ one ] when moved.IsEmpty && lately.IsNone -> Some one
            | _ -> None

        match purse, moved, lately with
        // Shares that the answer wrote beside the purse are the purse's own coin.
        | Some(item, who), _, _ when isOurs && moved |> List.forall (fun (_, gold) -> gold > 0) ->
            let sum = Worth.treasure item

            if moved |> List.sumBy snd <= sum && fits input heroes sum then
                others @ paid (divided heroes who sum) @ [ ItemDestroyed(item.Id, FoundCoin.takenOut) ]
            else
                events
        // Nothing comes in: what the one hero got before is shared, whatever the answer moved between them.
        | None, _, Some(who, sum) when isOurs && moved |> List.sumBy snd = 0 && fits input heroes sum ->
            others
            @ paid (
                divided heroes who sum
                |> List.map (fun (hero, gold) -> hero, (if hero = who then gold - sum else gold))
            )
        | None, _, _ ->
            match moved |> List.filter (fst >> isHero) with
            | [ who, sum ] when sum > 0 && fits input heroes sum ->
                (events |> List.filter ((<>) (GoldChanged(who, sum)))) @ paid (divided heroes who sum)
            | _ -> events
        | _ -> events

/// "takes the purse off him and gives him three of it back".
let private outOf =
    words
        @"\b(?:purse|pouch)\b.*\b(?:of\s+it|of\s+them|of\s+those|back)\b|\b(?:out\s+of|from)\s+(?:the|that|this|\w+['’]s)\s+(?:\w+\s+){0,2}(?:purse|pouch)\b"

let private notOut = words @"\?|n['’]t\b|\b(?:not|never|if|own|offer\w*|promis\w*|would|will|could)\b"

/// A hero pays somebody out of a purse that is itself a thing: the coin comes from it once, and the hero has what is left of it.
let handBack (start: World) (input: string) (events: Event list) : Event list =
    let isHero who = List.contains who start.Party
    let after = Evolve.fold start events

    match coinOf events |> List.partition (fst >> isHero) with
    | [ payer, lost ], [ taker, got ] when lost < 0 && got = -lost && outOf.IsMatch input && not (notOut.IsMatch input) ->
        let isTheirs (item: Item) =
            let was = start.Items.TryFind item.Id |> Option.bind (World.keeperOf start)
            let now = World.keeperOf after item

            // The hero's before this page or after it, or a prisoner's, from whom the words have it.
            (was = Some payer || now = Some payer && was <> Some taker || now = Some taker && was.IsNone)
            || (was = Some taker && start.Characters[taker].Conditions.ContainsKey Restrained)

        let purses =
            after.Items.Values
            |> Seq.filter (fun item ->
                isPurse after item && start.Items.ContainsKey item.Id && Worth.treasure item >= got && isTheirs item)
            |> Seq.toList

        match purses with
        | [ purse ] ->
            (events
             |> List.choose (function
                 | GoldChanged(who, _) when who = payer -> None
                 | ItemTransferred(id, _) when id = purse.Id -> None
                 | event -> Some event))
            @ (match Worth.treasure purse - got with
               | 0 -> []
               | left -> [ GoldChanged(payer, left) ])
            @ [ ItemDestroyed(purse.Id, FoundCoin.takenOut) ]
        | _ -> events
    | _ -> events
