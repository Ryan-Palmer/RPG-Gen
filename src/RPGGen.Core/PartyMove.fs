/// Party movement as focused questions (#182, docs/design/party-move.md). When an answer shows a move of the party that
/// does not land (a MoveParty to where it already stands, a place made and not entered), two yes/no questions ask whether
/// the whole party has left its place: is any member still there (QuestionPrompts.stillHereQuestion), and, when none is,
/// have they gone or only planned to (QuestionPrompts.goneQuestion; #188). Only when they have gone, and only when the
/// answer made places, another asks where it is now (QuestionPrompts.whereQuestion): one of those places (ONE, TWO, THREE)
/// or NEW. Code then makes the move. Moves that land are the Resolver's own and are never asked about.
module RPGGen.Core.PartyMove

open System
open System.Text.RegularExpressions

/// The answer words. No two in one question share a two-letter prefix (Llm.parseOdds counts a token of two letters or
/// more for every answer it starts).
let yes = "YES"

let no = "NO"

/// The first question's words: is any member still at the party's place? NO (every member is away) is the move.
let stillWords = [ yes; no ]

let gone = "GONE"
let planned = "PLANNED"

/// The second question's words, asked when every member is away: have they gone, or only planned, arranged or tried?
let goneWords = [ gone; planned ]
let somewhereNew = "NEW"
let placeWords = [ "ONE"; "TWO"; "THREE" ]

/// What the questions offer: the party's place, and the places the answer made and did not enter (each with its
/// answer word and name, at most three).
type Question =
    { Here: LocationId
      Created: (string * string) list }

    /// The second question's words: the places made, then NEW. Asked only when there is a place made.
    member question.WhereWords = (question.Created |> List.map fst) @ [ somewhereNew ]

/// A new place for NEW, from its own small call (Settle.newPlace). Code adds the connection and the entering.
type Sketch =
    { Name: string
      Description: string
      Visual: string
      WayThere: string
      WayBack: string }

let private isMemberMove (world: World) (op: Op) =
    match op with
    | MoveCharacter(who, _) ->
        // Not a companion's own move (#224): that one is theirs alone (Mechanics.shapeMoves).
        world.Characters.TryFind who
        |> Option.exists (fun character -> character.Kind <> NonPlayer && character.Joined.IsNone)
    | _ -> false

/// None when nothing is asked: in a fight; when the answer already moves the party (after Mechanics.shapeMoves, a
/// MoveParty or an entering CreateLocation is left); or when it shows no move (no MoveParty that shapeMoves drops and
/// no CreateLocation that is not entered and is joined to here or to nothing).
let question (world: World) (ops: Op list) =
    let shaped, dropped, _ = Mechanics.shapeMoves world ops

    let lands =
        shaped
        |> List.exists (function
            | MoveParty _ -> true
            | CreateLocation location -> location.PartyEntersNow
            | _ -> false)

    let droppedMove = dropped |> List.exists (fun drop -> drop.Op.IsMoveParty)

    // Only a place joined to here (or to nothing, which code joins to here) is offered: entering one joined elsewhere
    // could fail Decide's route check, and a code-made move must never cause a repair.
    let joinedHere (location: NewLocation) =
        match location.ConnectTo with
        | None -> true
        | Some(Place text) ->
            let text = text.Trim().ToLowerInvariant()
            text = "here" || text = Id.location world.PartyLocation

    let created =
        ops
        |> List.choose (function
            | CreateLocation location when not location.PartyEntersNow && joinedHere location -> Some location.Name
            | _ -> None)
        |> List.truncate placeWords.Length

    if world.Combat.IsSome || lands || (not droppedMove && created.IsEmpty) then
        None
    else
        Some
            { Here = world.PartyLocation
              Created = List.zip (List.truncate created.Length placeWords) created }

type Choice =
    | Stay
    | GoNew
    /// Enter the place the answer made with this name (its CreateLocation, the first with that name).
    | Enter of name: string

/// The least share of YES the first question needs, as the mean over the option orders of YES's share of the two
/// words (0.7, as the slip and object checks). The mean, not every order: Gemma's order flips would turn into STAY.
let private threshold = 0.7

/// Each word's mean share over the orders (`Odds.sharesInEveryOrder`); None when any order has no odds or too little
/// mass.
let private meanShares (words: string list) (odds: Map<string, float> option list) =
    Odds.sharesInEveryOrder words odds
    |> Option.map (fun orders ->
        words
        |> List.map (fun word -> word, orders |> List.averageBy (fun order -> order word))
        |> Map.ofList)

/// The first question: is every member away from the party's place? NO's mean share at least the threshold.
let allAway (odds: Map<string, float> option list) =
    meanShares stillWords odds |> Option.exists (fun mean -> mean[no] >= threshold)

/// The second question: have they gone (not only planned)? GONE's mean share at least the threshold.
let private hasGone (odds: Map<string, float> option list) =
    meanShares goneWords odds |> Option.exists (fun mean -> mean[gone] >= threshold)

/// Has the whole party left its place: every member away, and gone. `goneOdds` is empty when the second question was
/// not asked.
let left (stillOdds: Map<string, float> option list) (goneOdds: Map<string, float> option list) =
    allAway stillOdds && hasGone goneOdds

/// The second question's answer: the word with the highest mean share (None as above).
let where (question: Question) (odds: Map<string, float> option list) =
    meanShares question.WhereWords odds
    |> Option.map (fun mean ->
        let word = question.WhereWords |> List.maxBy (fun word -> mean[word])

        if word = somewhereNew then
            GoNew
        else
            question.Created
            |> List.tryFind (fun (answer, _) -> answer = word)
            |> Option.map (snd >> Enter)
            |> Option.defaultValue GoNew)

/// The choice: Stay unless the party has left; then NEW when the answer made no place, else the second answer (Stay
/// when it is unclear).
let choose (question: Question) (hasLeft: bool) (whereOdds: Map<string, float> option list) =
    if not hasLeft then Stay
    elif question.Created.IsEmpty then GoNew
    else where question whereOdds |> Option.defaultValue Stay

/// What the map's button for a place near by comes to (#435).
type Press =
    /// They go: the Resolver is told so, and code makes the move if the answer does not.
    | Goes of toward: LocationId
    /// Nobody goes anywhere on this page: the player's words say that they stay (`staysHere`), or it tells the event that waits here.
    /// The answer's moves of the party go.
    | Remains
    /// They stay here, for this reason: the Resolver is told so.
    | Kept of toward: LocationId * why: string
    /// They walked here from there as the page began, by the player's own words (`walkFor`): the move is made, and the Resolver is
    /// told so.
    /// `isTimed`: the walk's time is counted.
    | Came of from: LocationId * toward: LocationId * isTimed: bool
    /// They walked that way for `goal` and got no further than `stop` (`walkStop`), for this reason.
    | Stopped of from: LocationId * stop: LocationId * goal: LocationId * why: string * isTimed: bool

/// The plan with nothing to roll for.
let private unrolled (actions: PlannedAction list) =
    actions
    |> List.map (fun action ->
        match action.Kind with
        | Check _
        | Contest _ ->
            { action with
                Kind = NoRoll "on the way to a place near by" }
        | _ -> action)

/// The plan of a press for a place near by: the heroes roll for nothing, since its words say nothing but the going, and nobody
/// rolls to walk a known way. Unless something stands against it: a foe here who can attack, a danger in play, or captors.
let withoutRolls (pages: Page list) (world: World) (toward: LocationId) (actions: PlannedAction list) =
    let isOpposed =
        not (Road.enemiesAt world world.PartyLocation).IsEmpty
        || not (Road.captors pages).IsEmpty
        || (Dangers.live pages world).IsSome

    if isOpposed || not (Road.isNear pages world toward) then actions else unrolled actions

/// What keeps the party, in words.
let private why (stuck: Character list) =
    let each =
        stuck
        |> List.map (fun member' ->
            if Sheet.canAct member' then $"{member'.Name} is held fast" else $"{member'.Name} cannot walk")
        |> String.concat " and "

    $"{each} and nobody leaves without them"

/// A hero alive who cannot walk: nobody leaves without them.
let private isStuck (member': Character) = member'.Life <> Dead && (not (Sheet.canAct member') || Sheet.held member')

/// Where a press leaves them: at a place near by, or here, when something bars a road of days (#365). None: as any words would, when foes hold them prisoner, a danger strikes on
/// this page, or a hero lost a roll of the body, which the way asked for (`isOnTheWay`). `now`: after the dice.
let press (pages: Page list) (now: World) (actions: PlannedAction list) (rolls: RollResult list) (toward: LocationId) =
    let isLost =
        function
        | Checked(who, check, _, _, isWon) -> not isWon && Road.isOnTheWay check && List.contains who now.Party
        | Contested(who, _, _, _, isWon) -> not isWon && List.contains who now.Party
        | _ -> false

    let stuck = now.Party |> List.choose now.Characters.TryFind |> List.filter isStuck
    let bar = Road.barred (Dangers.givesWay pages now actions rolls).IsSome pages now

    if bar.IsSome && (Road.longMarch pages now toward).IsSome then
        bar |> Option.map (fun why -> Kept(toward, why))
    elif
        not (Road.isNear pages now toward)
        || not (Road.captors pages).IsEmpty
        || Dangers.strikes pages now actions rolls
    then
        None
    elif not stuck.IsEmpty then
        Some(Kept(toward, why stuck))
    elif List.exists isLost rolls then
        None
    else
        Some(Goes toward)

let private enters (op: Op) =
    match op with
    | CreateLocation place -> place.PartyEntersNow
    | _ -> false

/// The answer's ops with no move of the party: a place that they entered is only made.
let stay (world: World) (ops: Op list) =
    ops
    |> List.choose (function
        | CreateLocation place -> Some(CreateLocation { place with PartyEntersNow = false })
        | op when op.IsMoveParty || isMemberMove world op -> None
        | op -> Some op)

/// Did the party get away in this round's events? Then they are where they ran to, and no question asks whether they went on.
/// `before`: the world as the round began; the walk there that the page opened with (#574) is no getting away.
let isAway (before: World) (events: Event list) =
    events
    |> List.exists (function
        | PartyMoved(place, _) -> place <> before.PartyLocation
        | event -> event = FightEnded FightEnd.Fled)

/// The answer to a round in which the party got away, as far as it makes up where they go on to from there (#585): they are where
/// they ran to. A place it makes for them is made and not entered, and the people they ran from are not made a second time. A move to a
/// place that is there already stands: the words may have run on to it. The ops kept, and those changed or dropped.
let afterFlight (before: World) (world: World) (events: Event list) (ops: Op list) =
    let left =
        World.present before |> List.filter (fun person -> not (List.contains person.Id before.Party))

    let isMadeUp op =
        match op with
        | CreateLocation _ -> enters op
        | CreateCharacter spec -> left |> List.exists (fun person -> Slug.samePlace person.Name spec.Name)
        | MoveParty toward -> not (world.Locations.ContainsKey toward)
        | op -> isMemberMove world op && ops |> List.exists enters

    let dropped = if isAway before events then ops |> List.filter isMadeUp else []

    let kept =
        ops
        |> List.choose (function
            | op when not (List.contains op dropped) -> Some op
            | CreateLocation place -> Some(CreateLocation { place with PartyEntersNow = false })
            | _ -> None)

    kept, dropped

/// Did `afterFlight` take the way on from the answer? Then the party stops where it ran to, whatever the words tell.
let isStopped (dropped: Op list) = dropped |> List.exists (fun op -> op.IsMoveParty || op.IsCreateLocation)

/// Where the player's own words say that the party goes, as the map's button would (#365): on, from a stop by the road ("We walk
/// on."), or to another land by its name, which means its first place ("We go back to Harrowslate."), or to a place there by the
/// place's own. Only words that are the
/// going and nothing else: a plan, a "not", a question or a second act is the page's to tell, and `overRoad` holds there.
let setOutFor (world: World) (input: string) : LocationId option =
    let who =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.collect (fun hero -> [ hero.Name; hero.Name.Split(' ')[0] ])
        |> List.map Regex.Escape
        |> String.concat "|"

    let says (going: string) =
        Regex.IsMatch(
            input,
            $@"^\W*(?:(?:We|I|Let us|Let's|The party|(?:{who})(?:(?:,| and|, and) (?:{who}))*) )?(?:{going})(?: again| now| at once| together)?[\s.!]*$",
            RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
        )

    let verbs =
        "(?:go|goes|head|heads|walk|walks|travel|travels|return|returns|set off|sets off|set out|sets out|journey|journeys|ride|rides|march|marches|press|presses)"

    let isGoing (name: string) =
        says
            $"{verbs}(?: back| on| off| out| straight)? (?:to|toward|towards|for) (?:the )?{Regex.Escape(StoryArc.bareName name)}"

    let atRoadside = World.isRoadside world world.PartyLocation

    let first (region: Region) =
        // By the road, one of the two lands may be the one that the stop belongs to.
        world.Locations[world.PartyLocation].Exits
        |> List.map _.To
        |> List.tryFind (fun place -> atRoadside && region.Places.Contains place)
        |> Option.orElseWith (fun () ->
            CastMade.roadBetween world world.PartyLocation region.Places.MinimumElement |> Option.map _.Gate)

    if world.Combat.IsSome then
        None
    elif atRoadside && says $"{verbs} on(?: our way| their way)?" then
        world.Going
    elif world.Regions.Length < 2 then
        None
    else
        world.Regions
        |> List.filter (fun region -> isGoing region.Name && not region.Places.IsEmpty)
        |> List.tryPick first
        |> Option.orElseWith (fun () ->
            let land place = World.regionOf place world |> Option.map _.Name
            let here = land world.PartyLocation

            world.Locations.Values
            |> Seq.tryFind (fun place -> land place.Id <> here && (land place.Id).IsSome && isGoing place.Name)
            |> Option.map _.Id)

/// Words that take the long road and say how they travel it: "We shoulder our packs and take the long road to Railfoot, and make camp
/// when night comes". Nothing else may be in them, for the journey's page tells nothing else. A camp comes only after the going: "We
/// camp here and take the road tomorrow" is a night here.
let private travels =
    let along = "(?: (?:back|on|off|out|up|down|over|along|straight|home|again|together))*"
    let things = "(?:packs?|bags?|things|gear|belongings|bedrolls?|blankets|boots|cloaks?)"

    let preparing =
        $"(?:(?:shoulder|pack|pack up|gather|pick up|take up|hoist|lift|strap on) (?:up )?(?:our|their|the) {things}(?: up)?(?:,? and then|,? and|,? then|,) (?:we |they )?)?"

    let road =
        "(?:the|this|that|our|their) (?:(?:long|high|low|old|main|great|same|steep|north|south|east|west|coast|mountain|winding|dusty|open) )*(?:road|way|track|path|trail|highway)"

    let verbs =
        "(?:go|goes|head|heads|walk|walks|travel|travels|return|returns|set off|sets off|set out|sets out|set forth|start|starts|start out|journey|journeys|ride|rides|march|marches|press|presses|hike|hikes|trek|treks|tramp|tramps|leave|leaves|make our way|follow|follows|take|takes|carry on|continue|hit)"

    let camping =
        "(?:(?:we|they) )?(?:(?:will|shall) )?(?:mak(?:e|es|ing) (?:our |their |a )?camp|set(?:s|ting)? up (?:a )?camp|pitch(?:es|ing)? (?:our |their |a )?(?:camp|tents?)|camp(?:s|ing)?(?: out)?|sleep(?:s|ing)?|rest(?:s|ing)?|stop(?:s|ping)?(?: to (?:camp|sleep|rest)| for the night)|spend(?:s|ing)? the nights?)"

    // Where and when on the road: no other word, so "camp here", "camp at the mill" and "rest first" are not these.
    let when' =
        "(?: (?:by|on|beside|along|off|under|in|at|for|when|whenever|once|as|if|where|wherever|until|till|each|every|the|a|our|some|any|its|it|we|they|must|can|may|need|needs|needed|necessary|to|be|have|road|roads|roadside|wayside|way|side|verge|hedge|hedges|ditch|stars|sky|trees|open|air|sheltered|shelter|safe|spot|place|somewhere|night|nights|nightfall|dusk|dark|darkness|sundown|sunset|evening|evenings|overnight|falls|fall|comes|come|gets|get|grows|sets|sun|light|fails|fade|fades|tired|dawn|morning|sleep|rest))*"

    let onward =
        "(?:(?:we|they) )?(?:go|goes|going|walk|walks|walking|press|presses|carry|carries|travel|travels|march|marches|set|sets|move|moves) (?:on|off|out)(?: again)?(?: (?:in the morning|at (?:dawn|first light|daybreak|sunrise)|(?:the )?next (?:day|morning)|with the sun))?"

    fun (subject: string) ->
        Regex(
            $@"^\W*(?:(?:so|now|then|right|well|all right|good),? )?(?:{subject}) (?:all )?{preparing}{verbs}{along}(?: {road}{along})? (?:to|toward|towards|for) (?:the )?(?<goal>[^,.;:!?""“”]+?)(?:(?:\s*[,.;]? and then|\s*[,.;]? and|\s*[,.;] then|\s*[,.;]|(?= (?:camping|sleeping|resting|stopping|making camp)\b)) (?:{camping}{when'}|{onward}))*(?: again| now| at once| together)?[\s.!]*$",
            RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
        )

/// The place more than a day's march away for which the player's words set out on the road, with their camps on the way or without:
/// the map's button, whose journey camps by itself. None when something bars it: then the page tells it, as it did.
let travelsTo (pages: Page list) (world: World) (input: string) : LocationId option =
    let heroes = World.heroes world |> List.map (fun hero -> Regex.Escape(hero.Name.Split(' ')[0]))

    // All of them: "Pell takes the road" leaves the others here.
    let named =
        let name = heroes |> String.concat "|"

        if heroes.IsEmpty then
            "we"
        else
            $@"(?:{name})(?: [A-Z][\w'’-]+)?(?:(?:,| and|, and) (?:{name})(?: [A-Z][\w'’-]+)?){{{heroes.Length - 1}}}"

    let found =
        (travels $"we|let us|let['’]s|the party|the group|both of us|all of us|{named}").Match(input.Trim())

    if not found.Success || world.Combat.IsSome then
        None
    else
        let goal = found.Groups["goal"].Value.Trim()
        let unknown = (Road.known pages world).Unknown

        setOutFor world $"We go to {goal}."
        |> Option.orElseWith (fun () ->
            world.Locations.Values
            |> Seq.tryFind (fun place ->
                String.Equals(StoryArc.bareName place.Name, goal, StringComparison.OrdinalIgnoreCase))
            |> Option.map _.Id)
        |> Option.filter (fun place ->
            place <> world.PartyLocation
            && not (unknown.Contains place)
            && (Road.longMarch pages world place).IsSome
            && (Road.alone pages world place).IsSome)

/// Words that ask for a roll on the way, so that the turn stays a normal one and the roll is made.
let private manner =
    Regex(
        @"\b(creep\w*|sneak\w*|steal(s|ing)?|stealth\w*|unseen|unnoticed|hid(e|es|den|ing)|quiet(ly)?|silent(ly)?|soft(ly)?|noiseless(ly)?|soundless(ly)?|secretly|furtive(ly)?|covertly|tip-?toe\w*|careful(ly)?|cautious(ly)?|low|avoid\w*|climb\w*|swim\w*|wad(e|es|ing)|crawl\w*|scrambl\w*|jump\w*|leap\w*|descend\w*)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Words that hold the going back, put it off, or leave somebody behind.
let private holding =
    Regex(
        @"\b(but|first|before|after|if|whether|not|never|later|tomorrow|soon|stays?|staying|waits?|waiting|remains?|behind)\b|n['’]t\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private has (pattern: string) (text: string) =
    Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

let private firstWords (input: string) = (input.Split([| '.'; '!' |], 2)[0]).Trim()

/// "The mill pond" is not the mill: after the name the words end, or go on with a small word or an act.
let private endOfName =
    @"(?=\s*(?:$|[,;:&)\-–—])|\s+(?:and|then|to|for|in|at|by|with|where|through|along|again|now|together|once|while|so|from|as|on|under|over|across|via|\w+ing|\w+ly)\b)"

/// The same after a name that nobody has used yet: "the forest clearing" and "the old assembly hall" are whole names, and "the
/// mill looking for Tam" is not.
let private endOfNewName =
    @"(?=\s*(?:$|[,;:&)\-–—])|\s+(?:(?:and|then|to|for|in|at|by|with|where|through|along|again|now|together|once|while|so|from|as|on|under|over|across|via|(?!(?:assembly|family|lonely|only|holy|early|ugly|chilly|hilly)\b)\w+ly)\b|(?:hoping|trying|wanting|meaning|planning) to\b|\w+ing (?:for|at|a|an|the|our|their|my|his|her|its|this|that|what|who|out|up|around|about|after)\b))"

/// Do the player's words say first that the whole party goes to `there`, a pattern (#288, #574)? What it found. The going comes first: the party, every
/// hero by name, or nobody (an order), and a verb of going that leads to the place. More may follow: what they do there, whoever
/// does it. A question, a going put off or somebody left behind says no: a miss costs little, a wrong move much.
let private goingWhere (world: World) (input: string) (words: string) (there: string) : Match option =
    let first = firstWords input
    let nameOf (hero: Character) = Regex.Escape(hero.Name.Split(' ')[0])
    let living = Harm.livingHeroes world
    let any = living |> List.map nameOf |> String.concat "|"
    let others = living.Length - 1

    // One hero of several who goes leaves the others here.
    let subject =
        let alone = if (living |> List.filter _.Joined.IsNone).Length = 1 then "I|" else ""
        let each = $"(?:{any})(?:(?:,| and|, and) (?:{any})){{{others}}}"
        $"(?<who>{alone}(?:we|they|the party|let us|let's|{each})(?: both| all)?|(?:both|all|the two) of us)"

    let lead =
        @"(?:(?:decide|decides|begin|begins) to )?(?:\w+ly )?(?:(?:turn|turns) back and |(?:leave|get)s?(?: out)?(?: of)? (?:here|this place) and )?"

    let verb =
        @"(?:go|head|walk|return|follow|travel|set out|set off|run|rush|move|continue|hurry|hurrie|retreat|flee|march|race|dash|sprint|creep|sneak|trek|hike|wander|stroll|proceed|sail|row|ride|trudge|take)(?:s|es)?"

    // A climb, a scramble or a swim asks for a roll: it is no verb here. Between the verb and "to" stand only words of how and by what way: with any other, the "to" may belong to a second act or
    // a thing ("run back and bar the door to the cellar").
    let way =
        let how =
            @"on|over|up|down|back|out|off|away|straight|right|across|along|around|again|together|at once|on foot|\w+ly|as \w+ as (?:we|they) can"

        let ground =
            "roads?|paths?|tracks?|trails?|steps|stairs?|staircase|stairway|streets?|lanes?|alleys?|way|route|passage|tunnel|corridor|bank|shore|coast|river|stream|slope|hill|bridge|footprints|prints|marks|mud|fog|mist|rain|snow|woods|trees|beach|ditch|canal|dark|darkness|crowd|gates?|gateway"

        let small = "on|of|by|in|at|to|for|from|with|past|and|or|near|beside|behind"

        let along =
            $@"(?:(?:along|down|up|by|through|across|over|on|from|out of) )?(?:the|this|that|our|its|their) (?:(?!(?:{small})\b)[\w'’-]+ ){{0,3}}(?:{ground})(?: leading)?(?: of \w+(?: and \w+(?: \w+)?)?)?"

        let here = Regex.Escape(StoryArc.bareName (World.placeName world world.PartyLocation))

        $@"(?:(?: and)? (?:{how}|{along}|(?:from|out of) (?:here|(?:the )?{here})))* (?:to|toward|towards|into)"

    // Verbs that are a going only with the way right after them ("get over to", not "get the key to").
    let short =
        @"(?:(?:get|come|step|press|push|slip|charge|makes? (?:our|their|my) way|make|leave)(?:s|es)?(?: here)?|(?:are|['’]re) (?:going|heading|walking|moving|running)) (?:(?:on|over|up|down|back|out|off|away|straight|across|along|\w+ly) )*(?:to|toward|towards|into|for)"

    // No verb at all: "Off to the mill!"
    let bare = @"(?:(?:off|back|on|over|up|down|straight|out) )*to"

    // A place that they do not know yet: "go and find the nearest inn". Not "go find the thief".
    let seeking =
        $@"{lead}(?:go|head|set out|set off)(?:s|es)?(?: out| off)?(?: and| to)? (?:find|look for|seek|search for)s?(?= (?:an?|some|the (?:nearest|closest)) )"

    let going =
        $@"(?:{lead}{verb}(?: for|{way})|{lead}{verb}(?: again| back)*(?<climb> up| down)|{lead}{short}|{lead}(?:visit|enter)s?|{bare}|{seeking}) {there}"

    let found =
        Regex.Match(
            words,
            $@"^\s*(?:(?<lead>(?:[\w'’-]+ ){{0,4}}[\w'’-]+), (?={subject} ))?(?:{subject} ?)?{going}",
            RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
        )

    // "Go to the mill, Tam, and warn them", "Go to the mill, lad": one is sent, and the others stay.
    let isCalled (after: string) =
        let people =
            World.present world
            |> List.filter (fun person -> others > 0 || not (List.contains person.Id world.Party))
            |> List.collect (fun person -> person.Name :: List.ofArray (person.Name.Split ' '))
            |> List.map Regex.Escape
            |> String.concat "|"

        let another =
            @"(?!(?:\w+ly|and|then|now|please|quick|together|again|both|all|everyone|everybody|friends)\b)[\w'’-]+"

        has $@"^\s*,\s*(?:{people}|{another})\s*(?:[,.!]|$)" after
        || (people <> "" && has $@",\s*(?:{people})\W*$" after)

    let isPutOff =
        has
            @"^\W*(after|before|first|if|when|unless|until|next|at (dawn|dusk|noon|midnight|night|nightfall|sun\w+|first light)|in the (morning|afternoon|evening)|(as soon as|once) (?!(?:(?:we|they)(?: are|['’]re| get| come)? )?(?:there|inside|in|arriv\w*|reach\w*)\b))\b"

    // "Tired or not, we go to the mill" is a going; "Tam bars the door, we go to the mill" and "Taking the key, we ..." do something here first.
    let isAct = has $@"\b(?:we|i|they|he|she|tomorrow|tonight|later|soon|\w+ing|{any})\b"

    // "Up the stair to the hall" is a going to the hall, where the hall is a place that the story has.
    let leadsOn (after: string) =
        world.Locations.Values
        |> Seq.exists (fun place ->
            has $@"^\s+(?:to|into|toward|towards) (?:the )?{Regex.Escape(StoryArc.bareName place.Name)}\b" after)

    // What comes before the name must be the plain going; after it, only what puts the going off or leaves somebody here.
    let after = words.Substring found.Length + input.Substring first.Length

    // "We go to the sheds and wait politely until they stop": all who go wait there (#589). "And Fenn waits" leaves one here.
    let afterWaiting =
        Regex.Replace(
            after,
            @"^\s*,?\s+(?:and then|and|then) (?:(?:we|they) (?:both |all )?)?(?:\w+ly )?waits?\b",
            " and",
            RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
        )

    let isPlain =
        found.Success
        && not (found.Groups["climb"].Success && leadsOn after)
        && not (input.Contains '?')
        && not (holding.IsMatch(found.Value.Replace(" or not,", ",")))
        && not (
            has
                @"\b(tomorrow|tonight|later|soon|but|stays?|staying|waits?|waiting|remains?|leaves?|leaving|alone|here|keeps (?:\w+ )?(?:watch|guard))\b"
                afterWaiting
            || has $@"\bwhile (?:{any})\b" after
        )
        && not (isPutOff after)
        && not (isPutOff found.Groups["lead"].Value)
        && not (isAct found.Groups["lead"].Value)
        // There and back again: where that ends is the storyteller's.
        && not (has @"^\W*(?:and|then|and then) (?:straight |right )?back\b" after)
        // An order to one hero: "Go to the mill, Fenn."
        && not (others > 0 && has $@"^\W*(?:{any})\W*$" after)
        && not (not found.Groups["who"].Success && isCalled after)

    if isPlain then Some found else None

/// The words that say first that the whole party goes to this place.
let private goingTo (world: World) (input: string) (place: LocationId) : Match option =
    let name = StoryArc.bareName (World.placeName world place)

    // A longer place name that holds this one ("... Quay") is another place: the longest name wins.
    let words =
        world.Locations.Values
        |> Seq.map (fun other -> StoryArc.bareName other.Name)
        |> Seq.filter (fun other ->
            other.Length > name.Length && other.Contains(name, StringComparison.OrdinalIgnoreCase))
        |> Seq.fold
            (fun (text: string) other -> Regex.Replace(text, Regex.Escape other, "elsewhere", RegexOptions.IgnoreCase))
            (firstWords input)

    goingWhere world input words $@"(?:the )?{Regex.Escape name}\b(?!['’]){endOfName}"

/// Do the player's words say first that the whole party goes to this place?
let private leadsTo (world: World) (input: string) (place: LocationId) = (goingTo world input place).IsSome

/// The words from each later sentence on, without what somebody says aloud: "Tam, is there a rope? We run down to the docks."
let private laterWords (input: string) : string list =
    let sentences =
        Regex.Split(Regex.Replace(input, "\"[^\"]*\"|“[^”]*”", " "), @"(?<=[.!?])\s+")
        |> Array.map _.Trim()
        |> Array.filter ((<>) "")
        |> List.ofArray

    sentences
    |> List.mapi (fun index _ -> sentences |> List.skip index |> String.concat " ")
    |> List.skip (min 1 sentences.Length)

/// Is the going to this place in a later sentence than the first? Then what comes before it happens here, and the page does not begin there.
let isLater (input: string) (name: string) = not ((firstWords input).Contains(name, StringComparison.OrdinalIgnoreCase))

/// The place that the words set out for, in the player's own words, when no place of the story has a word of that name (#502):
/// "the airship dock", "the nearest inn". Code cannot tell whether it is a place at all ("the shore", "our friend"): that is asked.
let unknownNamed (world: World) (input: string) : string option =
    let there =
        $@"(?<place>(?:(?:the|a|an|some|that|this|our|my|his|her|their) )?(?!(?:the|an?)\b)[\w'’-]+(?: (?:(?!(?:and|then|to|for|by|with|where|through|along|again|now|together|once|while|so|from|as|under|over|across|via)\b)[\w'’-]+)){{0,5}}?){endOfNewName}"

    let wordsOf (text: string) =
        (Slug.ofName text).Split '-'
        |> Array.filter (fun word -> word.Length > 2 && word <> "the")
        |> Set.ofArray

    let known = world.Locations.Values |> Seq.map (_.Name >> wordsOf) |> Set.unionMany

    // Later, the party must be named: an order there may be to somebody else.
    let goes isLater text =
        goingWhere world text (firstWords text) there
        |> Option.filter (fun found -> not isLater || found.Groups["who"].Success)
        |> Option.map _.Groups["place"].Value
        |> Option.filter (fun name -> not (wordsOf name).IsEmpty && (Set.intersect (wordsOf name) known).IsEmpty)

    if world.Combat.IsSome then
        None
    else
        goes false input |> Option.orElseWith (fun () -> laterWords input |> List.tryPick (goes true))

/// Where the players last had this person with them, or saw them go to.
let private lastSeen (pages: Page list) (person: CharacterId) : LocationId option =
    let _, _, seen =
        pages
        |> List.collect Evolve.pageEvents
        |> List.fold
            (fun (party, at, seen) event ->
                let nextParty, next =
                    match event with
                    | StoryBegan(_, start) -> Some start, at
                    | PartyMoved(toward, members) ->
                        Some toward, (if List.contains person members then Some toward else at)
                    | CharacterCreated created when created.Id = person -> party, Some created.Location
                    | CharacterMoved(who, toward) when who = person -> party, Some toward
                    | _ -> party, at

                let isSeen = next.IsSome && (next = nextParty || (at.IsSome && at = party && next <> at))
                nextParty, next, (if isSeen then next else seen))
            (None, None, None)

    seen

/// Do they say first that the party goes to somebody at this place: a companion who waits there (#582), or anybody but a foe when they
/// have been there: "we go back to Magnus", "to the Silent Ferryman"? The name has its capital letter and no "the", unless
/// it begins with it ("to the ferryman"), and a verb of going: "To Magnus!" is a toast. With `isLast`, the name is the end of the words.
let private leadsToSomebody
    (pages: Page list)
    (world: World)
    (input: string)
    (isLast: bool)
    (place: LocationId)
    : bool =
    let first = firstWords input
    let hasBeen = (pages |> Seq.collect Evolve.pageEvents |> Evolve.visited).Contains place

    // Not one whom no page has shown, nor one who has moved since unseen: the walk would tell where they are.
    let players = lazy (PlayersView.world pages world)

    let isShown (person: Character) =
        players.Value.Characters.TryFind person.Id
        |> Option.exists (fun seen -> not (seen.Tags.Contains "hidden"))
        && lastSeen pages person.Id = Some person.Location

    let isGoing (name: string, isTitle: bool) =
        // "Magnus Hall" is a place.
        let words =
            world.Locations.Values
            |> Seq.map (fun other -> StoryArc.bareName other.Name)
            |> Seq.filter (has $@"\b{Regex.Escape name}\b")
            |> Seq.fold
                (fun (text: string) other ->
                    Regex.Replace(text, Regex.Escape other, "elsewhere", RegexOptions.IgnoreCase))
                first

        let pattern = if isTitle then $"(?:the )?{Regex.Escape name}" else $"(?-i:{Regex.Escape name})"

        goingWhere world input words $@"{pattern}\b(?!['’]){endOfName}"
        |> Option.exists (fun found ->
            not (has @"^\W*(?:(?:off|back|on|over|up|down|straight|out) )*to\b|\btakes?\b" found.Value))
        && (not isLast || Regex.IsMatch(input, $@"\b{Regex.Escape name}[\s.!]*$"))

    let namesOf (person: Character) =
        let own = PlayersView.ownNames person.Name

        let bare = StoryArc.bareName person.Name
        let last (name: string) = name.Split ' ' |> Array.last

        // Another ferryman may be the one they go to, wherever he is.
        let isShared =
            world.Characters.Values
            |> Seq.exists (fun other ->
                other.Id <> person.Id
                && String.Equals(last other.Name, last bare, StringComparison.OrdinalIgnoreCase))

        if bare <> person.Name then
            [ bare, true
              if not isShared then
                  last bare, true ]
        else
            (person.Name, false)
            :: (person.Name.Split ' '
                |> Array.filter (fun word -> own.Contains(word.ToLowerInvariant()))
                |> Array.map (fun word -> word, false)
                |> Array.toList)

    let living = world.Characters.Values |> Seq.filter (fun person -> person.Life <> Dead) |> List.ofSeq

    // Two Magnuses in two places: which one is meant is not said.
    let isOne name =
        living
        |> List.filter (namesOf >> List.contains name)
        |> List.forall (fun person -> person.Location = place)

    living
    |> List.filter (fun person ->
        person.Location = place
        && not (List.contains person.Id world.Party)
        && (World.isAway world person || (hasBeen && person.Attitude <> Hostile && isShown person)))
    |> List.collect namesOf
    |> List.exists (fun name -> isOne name && isGoing name)

/// May words that lead to this place press the map's button? Not in a fight, nor with a foe named: a press rolls for nothing.
let private mayPress (world: World) (input: string) (place: LocationId) : bool =
    let name = StoryArc.bareName (World.placeName world place)

    let isFoeNamed =
        Road.enemiesAt world place @ Road.enemiesAt world world.PartyLocation
        |> List.collect (fun foe -> foe.Name.Split(' ') |> List.ofArray)
        |> List.filter (fun part -> part.Length > 3 && not (has $@"\b{Regex.Escape part}\b" name))
        |> List.exists (fun part -> has $@"\b{Regex.Escape part}s?\b" input)

    world.Combat.IsNone && not (manner.IsMatch input) && not (holding.IsMatch input) && not isFoeNamed

/// Do the words press the map's button for this place (#288)? A far place takes only words that end at its name, as a journey of
/// its own would lose the rest.
let saysGoingTo (pages: Page list) (world: World) (input: string) (place: LocationId) : bool =
    let name = StoryArc.bareName (World.placeName world place)

    mayPress world input place
    && (Road.isNear pages world place || has $@"\b{Regex.Escape name}[\s.!]*$" input)
    && leadsTo world input place

/// The words without what says nothing: "OK, we go to the mill right away".
let private plain (input: string) =
    let without (pattern: string) (text: string) = Regex.Replace(text, pattern, "", RegexOptions.IgnoreCase)

    input
    |> without @"^\W*(?:ok|okay|all ?right|right|well|yes)(?: then)?,\s*"
    |> without @"^\W*(?:and )?(?:now|then|so),?\s+(?=\w)"
    |> without @",?\s+(?:(?:right|straight) away|immediately)(?=[\s.!]*$)"

/// The words without a short remark before them that nobody does anything in: "Enough of this place. We walk back to the mill."
let private withoutRemark (world: World) (input: string) =
    let remark = Regex.Match(input, @"^\W*[^.!?""“”:;]+[.!]+\s+(?=\S)")

    let people =
        World.present world
        |> List.collect (fun person -> List.ofArray (person.Name.Split ' '))
        |> List.filter (fun name -> name.Length > 2 && name.ToLowerInvariant() <> "the")
        |> List.map Regex.Escape

    let anyone = "we" :: "I" :: "us" :: people |> String.concat "|"
    let isSomebodys = has $@"\b(?:{anyone})\b"

    if
        remark.Success
        && (remark.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Length <= 6
        && not (isSomebodys remark.Value)
        && not (holding.IsMatch remark.Value)
    then
        input.Substring remark.Length
    else
        input

/// The words without a beginning that nobody does anything in (#587): a meal that is over ("After breakfast we go to the mill"), or how
/// things stand with the party or the day ("Ysolde wants to pray, so we visit the shrine"; "It is late, so we go to the mill").
/// Another's reason stays, for they may be the ones who go, and so does an act: it happens here first.
let private withoutBeginning (world: World) (input: string) =
    let heroes =
        Harm.livingHeroes world
        |> List.map (fun hero -> Regex.Escape(hero.Name.Split(' ')[0]))
        |> String.concat "|"

    let who = $"(?:we|they|the party|{heroes})"

    // Not "the evening meal": that one may be still to come.
    let meal =
        @"(?:after|once|when) (?:(?:(?:a|an|the|our|their|this|that) )?(?:(?:quick|short|long|late|light|hot|good|hearty|simple) )?(?:breakfast|lunch|dinner|supper|meal|stew|soup)|we(?: have|['’]ve) eaten)"

    let day = "weather|rain|snow|storm|wind|fog|mist|sun|night|day|light|tide"
    let later = "tomorrow|tonight|next|dawn|dusk|noon|midnight|morning|evening|daybreak"
    let rest = $@"(?:(?!\b(?:and|then|so|for the|{later})\b)[^.!?;:,""“”])+"

    let wish = $@"(?:(?!\b(?:and|then|so|here|this|stay|wait|rest|sleep|{later})\b)[^.!?;:,""“”])"

    // Of the heroes only what cannot be an act here or a wish to stay: "wants to rest here", "is still picking the lock" and "is too tired to
    // come" are left to the page.
    let theirs =
        $@"{who}(?: both| all)? (?:(?:wants?|needs?) (?:(?:a|an|some|more|new) |to (?:pray|buy|sell|ask|learn|know|hear|speak|talk|thank|eat|drink)\b){wish}*?|(?:is|are) (?:very |all |both )?(?:tired|weary|hungry|thirsty|cold|wet|bored|curious|(?:out|short) of [\w ]+?))"

    let state =
        $@"(?:{theirs}|(?:it|the (?:{day}))(?: is| has|['’]s) {rest}|there(?: is|['’]s) (?:nothing|nobody|no) {rest})"

    let found =
        Regex.Match(
            input,
            $@"^\s*(?:(?<meal>{meal}),? |{state},? so )(?=(?:{who}|let us|let's|both of us|all of us)\b)",
            RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
        )

    let isHeld = holding.IsMatch(Regex.Replace(found.Value, @"^\W*after\b", "", RegexOptions.IgnoreCase))

    // "After breakfast" said late in the evening has the night before it, and "after supper" said in the morning has the day.
    let isToCome =
        let hour = World.minutes world.Clock / 60 % 24

        let hours = [ "breakfast", (4, 12); "lunch", (11, 17); "dinner", (11, 24); "supper", (16, 24) ]

        hours
        |> List.exists (fun (meal, (first, last)) ->
            found.Groups["meal"].Value.Contains(meal, StringComparison.OrdinalIgnoreCase)
            && (hour < first || hour >= last))

    if found.Success && not isHeld && not isToCome then input.Substring found.Length else input

/// The words without what they only report of somebody: "ask for our pay: Veshey has signed." takes nobody along. Nothing
/// is left out of words that also speak of going together.
let private withoutReports (world: World) (input: string) =
    let people =
        World.present world
        |> List.collect (fun person -> List.ofArray (person.Name.Split ' '))
        |> List.filter (fun name -> name.Length > 2 && name.ToLowerInvariant() <> "the")
        |> List.map Regex.Escape
        |> String.concat "|"

    if
        people = ""
        || has
            @"\b(?:come|comes|coming|join\w*|follow\w*|with|along|carr\w+|bring\w*|take\w*|lead\w*|beside|guid\w*|show\w*)\b"
            input
    then
        input
    else
        Regex.Replace(
            input,
            $@"(?<=[:;,.!]\s*|\b(?:that|because|since)\s+)(?:(?:{people}) )+has (?:signed|sworn|confessed|testified|paid|spoken|written)(?=\s*(?:[.!;,]|$))",
            "",
            RegexOptions.IgnoreCase
        )

/// Do the player's words say plainly that the party stays where it is: "We stay here at the Sluice."? Then no answer moves them,
/// unless the words themselves go on from here: "We wait here until dawn, then go to the mill."
let staysHere (world: World) (input: string) : bool =
    let name = World.placeName world world.PartyLocation |> StoryArc.bareName

    let names = [ name; Array.last (name.Split ' ') ] |> List.map Regex.Escape |> String.concat "|"

    let party =
        if (Harm.livingHeroes world).Length = 1 then
            "we|I|the party"
        else
            "we|the party|(?:both|all|the two) of us"

    let stays =
        $@"(?:^|[.!?;])\s*(?:{party}|let us|let's)(?: both| all)?(?: will|'ll|’ll)? (?:stay|remain|wait)s?(?: right| put| on)? (?:here|where we are|(?:at|in|by) (?:the )?(?:{names}))\b[^.!?;]*(?![^.!?;]*\?)"

    let goesOn =
        @"\b(?:we|us|party|then|and|let's)(?: \w+ly| both| all| will)? (?:go|head|walk|return|follow|travel|set out|set off|run|leave|move|march|climb|cross|enter|ride|sail|flee|hurry|continue|press on|make for)(?:s|es)?\b"

    has stays input && not (has goesOn input)

/// Does something here stand against a walk: a fight, a foe, captors, a danger, somebody who stands in the way of a job, a hero who
/// cannot walk?
let private isOpposed (pages: Page list) (world: World) =
    world.Combat.IsSome
    || not (Road.enemiesAt world world.PartyLocation).IsEmpty
    || not (Road.captors pages).IsEmpty
    || Dangers.holds pages world
    || (JobVisit.speaker world pages []).IsSome
    || world.Party |> List.choose world.Characters.TryFind |> List.exists isStuck

/// Is the party kept here: by captors, a danger that it must answer, somebody in the way of a job, or a hero who cannot walk? A foe who
/// only stands here does not.
let isKept (pages: Page list) (world: World) =
    not (Road.captors pages).IsEmpty
    || Dangers.holds pages world
    || (JobVisit.speaker world pages []).IsSome
    || world.Party |> List.choose world.Characters.TryFind |> List.exists isStuck

/// Why a walk stops where an event waits.
[<Literal>]
let heldByEvent = "what waits there holds them"

/// Where the walk over this path stops before its end, and why: at a way that asks for a roll, a foe, or an event that waits at a place
/// where they have not been. Only a hard way stops them on the way back to a place where they have been.
let walkStop (pages: Page list) (world: World) (path: LocationId list) : (LocationId * string) option =
    let been = pages |> Seq.collect Evolve.pageEvents |> Evolve.visited
    let goal = List.last path

    let awaits place =
        // With those who go along: an event may need one of them.
        let there = Evolve.fold world (Escorted.moves [] world place)

        if not (Road.enemiesAt world place).IsEmpty then
            let foes = Road.enemiesAt world place |> List.map _.Name
            let names = foes |> List.distinct |> String.concat " and "
            let are = if foes.Length = 1 then "is" else "are"
            Some(place, $"{names} {are} there, between them and {World.placeName world goal}")
        elif
            not (been.Contains place)
            && StoryArc.atParty there |> List.exists (StoryArc.awaited there pages >> List.isEmpty)
        then
            Some(place, heldByEvent)
        else
            None

    let hard = Road.asksForRoll pages world path

    let before =
        match hard with
        | _ when been.Contains goal -> []
        | Some(from, _) when from = world.PartyLocation -> []
        | Some(from, _) -> (path |> List.takeWhile ((<>) from)) @ [ from ]
        | None -> path

    before
    |> List.filter ((<>) goal)
    |> List.tryPick awaits
    |> Option.orElse (
        hard
        |> Option.map (fun (from, next) ->
            from, $"the way on to {World.placeName world next} is a hard one and must be tried")
    )

/// A stair in words, and whether it goes up: "the stone steps down", "climb the stairs", "upstairs".
let private stairs (text: string) : bool option =
    let isStair = has @"\b(?:stairs?|steps|staircase|stairway|ladder|upstairs|downstairs)\b" text
    let isUp = has @"\b(?:up|upstairs|climb\w*|ascend\w*)\b" text
    let isDown = has @"\b(?:down|downstairs|descend\w*)\b" text
    if isStair && isUp <> isDown then Some isUp else None

/// The player's words with a place's name in the stead of the stairs that lead to it, so that the rules for a named going read them
/// (`walkFor`): "Now up the stairs, all of us!" Only when one way from here is a stair in that direction, and the words name no end.
let byStairs (world: World) (input: string) : string option =
    let found =
        Regex.Match(
            input,
            @"\b(?:(?:up|down) (?:(?:the|those|these) )?(?:[\w'’-]+ )?(?:stairs?|steps|staircase|stairway|ladder)|upstairs|downstairs)\b(?! (?:back )?(?:to|toward|towards|into)\b)",
            RegexOptions.IgnoreCase
        )

    let ways =
        world.Locations[world.PartyLocation].Exits
        |> List.filter (fun way -> found.Success && stairs way.Label = stairs found.Value)
        |> List.map _.To
        |> List.distinct

    match ways with
    | [ place ] ->
        let name = StoryArc.bareName (World.placeName world place)
        Some(input.Remove(found.Index, found.Length).Insert(found.Index, $"to {name}"))
    | _ -> None

/// The words without what somebody says aloud in them.
let private unquoted (input: string) = Regex.Replace(input, "\"[^\"]*\"|“[^”]*”", " ")

/// The words without what they make ready for the way: "We light the lantern and go to the mill". It can be done there as well as here.
let private withoutPreparing (input: string) =
    let ready =
        @"(?:light|shoulder|pack(?: up)?|gather(?: up)?|hoist|pick up|take up|don)s? (?:(?:the|our|a|an|their|his|her|new|old|last|two|both) )*(?:lanterns?|torch(?:es)?|lamps?|candles?|packs?|bags?|gear|things|belongings|cloaks?)"

    Regex.Replace(
        input,
        $@"^\s*((?:we|they|the party)(?: both| all)?) {ready}(?:, then|,? and(?: then)?) (?=\w)",
        "$1 ",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The place that the words go on to after this one, in one breath: "down to the beach and out to the wreck". They end there.
let private goesOnTo (world: World) (input: string) (place: LocationId) : LocationId option =
    let nameOf (id: LocationId) = Regex.Escape(StoryArc.bareName (World.placeName world id))

    let onward (next: LocationId) =
        has
            $@"\b{nameOf place},? (?:and then|and|then) (?:(?:on|out|over|up|down|back|along|across|from there|further) )*(?:to|into) (?:the )?{nameOf next}\b(?!['’]){endOfName}"
            (firstWords input)

    world.Locations.Values
    |> Seq.map _.Id
    |> Seq.filter (fun next -> next <> place && next <> world.PartyLocation && onward next)
    |> Seq.sortByDescending (nameOf >> _.Length)
    |> Seq.tryHead

/// `walkFor`, whatever stands against it here.
let private walksTo (pages: Page list) (world: World) (input: string) : LocationId option =
    let whole = Escorted.afterOrders world input |> plain |> withoutRemark world
    let input = withoutBeginning world whole |> unquoted |> withoutPreparing
    // Those who are led along come by code.
    let led = Escorted.along world |> List.map _.Id

    // "The letters for Tolmond" and "Tolmond's letters" take nobody along.
    let withoutOwners (words: string) =
        let people =
            World.present world
            |> List.collect (fun person -> List.ofArray (person.Name.Split ' '))
            |> List.filter (fun name -> name.Length > 2 && name.ToLowerInvariant() <> "the")
            |> List.map Regex.Escape
            |> String.concat "|"

        if people = "" then
            words
        else
            Regex.Replace(
                words,
                $@"\b(?:(?:for|about|from) (?:the )?(?:(?:{people})\b ?)+(?!['’])|(?:(?:{people}) )*(?:{people})['’]s\b)",
                "",
                RegexOptions.IgnoreCase
            )

    // Somebody or something here that the words name may be to come along: the page tells that.
    let takesAlong (place: LocationId) =
        let words =
            Regex.Replace(
                withoutReports world whole |> withoutOwners,
                Regex.Escape(StoryArc.bareName (World.placeName world place)),
                "",
                RegexOptions.IgnoreCase
            )

        World.present world
        |> List.exists (fun person ->
            not (List.contains person.Id world.Party)
            && not (List.contains person.Id led)
            // One of the dead stays where they lie, unless the words are of a body.
            && (person.Life <> Dead || has @"\b(?:dead|body|bodies|corpses?|remains)\b" words)
            && Cues.namesSomeone person.Name (Id.character person.Id) words)
        || world.Items.Values
           |> Seq.exists (fun item -> item.Holder = InLocation world.PartyLocation && Cues.namesThing words item)

    let mayWalk (place: LocationId) =
        not (takesAlong place)
        && Road.walkTo pages world place
           |> Option.exists (fun path ->
               walkStop pages world path |> Option.forall (fun (stop, _) -> stop <> world.PartyLocation))

    world.Locations.Values
    |> Seq.map _.Id
    |> Seq.filter (fun place ->
        place <> world.PartyLocation
        && (leadsTo world input place || leadsToSomebody pages world input false place))
    |> Seq.tryFind mayWalk
    |> Option.map (fun place -> goesOnTo world input place |> Option.filter mayWalk |> Option.defaultValue place)

/// The known place that the player's words walk to first (#574, #544, docs/design/walk-first.md): the page begins there, or where
/// something stops them on the way (`walkStop`), and what else the words do is judged there. None when something here may stop them: a
/// fight, a foe, captors, a danger, somebody who stands in the way of a job, a hero who cannot walk, or a way from here that has asked
/// for a roll. Then the page tells the going, as it did.
let walkFor (pages: Page list) (world: World) (input: string) : LocationId option =
    if isOpposed pages world then None else walksTo pages world input

/// `endsAt`, whatever stands against it here. `isLed`: may they lead somebody along? `isFar`: may it be no place near by?
let private endsWith (isLed: bool) (isFar: bool) (pages: Page list) (world: World) (input: string) : LocationId option =
    let spoken = unquoted (Escorted.afterOrders world input)

    // "Tovey asks at the inn for beds, and we go there": the one place that the words before it name.
    let spoken =
        let there =
            Regex.Match(
                spoken,
                @"(?<=[^.!?]*, (?:and|then|and then|so) (?:we|the party)(?: all| both)? (?:go|walk|head)(?: over| down| up| back)? )there\b",
                RegexOptions.IgnoreCase
            )

        let named =
            world.Locations.Values
            |> Seq.map (_.Name >> StoryArc.bareName)
            |> Seq.filter (fun name -> there.Success && has $@"\b{Regex.Escape name}\b" spoken[.. there.Index - 1])
            |> List.ofSeq

        match named with
        | [ name ] -> spoken.Remove(there.Index, there.Length).Insert(there.Index, $"to {name}")
        | _ -> spoken

    // "We lift the prisoner to his feet and lead him with us back to the street": with somebody whom code leads along.
    let leadsAlong (place: LocationId) =
        let name = Regex.Escape(StoryArc.bareName (World.placeName world place))

        // "Garrow ties their hands, and we lead them back": only where the words are all that is left to go by.
        let start = if isFar then @"(?:^\W*|, and |, then )" else @"^\W*"

        let leading =
            $@"{start}(?:then )?(?:we|the party)\b[^.!?;]*?\b(?:lead|bring|take|march|drag|escort|walk)s? (?:him|her|them|(?:the|our) [\w-]+|[A-Z][\w'’-]+)(?: (?:along|with us|back|down|up|over|out|off|straight|away))* (?:to|into) (?:the )?{name}\b(?!['’]){endOfName}"

        Regex.Split(spoken, @"(?<=[.!?;])\s+")
        |> Array.exists (fun sentence ->
            has leading (sentence.Trim().TrimEnd('.', '!', ';'))
            && not (sentence.Contains '?')
            && not (holding.IsMatch sentence)
            && not (
                has
                    @"\b(?:asks?|tells?|orders?|lets?|want|wants|to|who|that|try|tries) (?:(?:him|her|them|\w+) )?(?:to )?(?:lead|bring|take|march|drag|escort|walk)\b"
                    sentence
            ))

    let sentences = Regex.Split(spoken, @"(?<=[.!?;])\s+") |> List.ofArray

    // Beside "we", "they" are others: "We tell the guards. They go to the mill."
    let isParty clause =
        has @"^\W*(?:then )?(?:we|the party)\b" clause
        || (has @"^\W*(?:then )?they\b" clause && not (has @"\b(?:we|us|our|I|me|my)\b" spoken))

    let namesAnother (text: string) =
        world.Characters.Values
        |> Seq.exists (fun person ->
            not (List.contains person.Id world.Party)
            && Cues.namesSomeone person.Name (Id.character person.Id) text)

    // From each later sentence on, and from each "and" of a sentence whose subject is the party.
    let clauses =
        [ for index, _ in List.indexed sentences do
              let rest = sentences |> List.skip index |> String.concat " "

              if index > 0 then
                  let clause =
                      Regex.Replace(rest, @"^\W*(?:and |so |then |now |after that,? )+", "", RegexOptions.IgnoreCase)

                  if isParty clause || not (has @"^they\b" clause) then
                      clause

              for joint in Regex.Matches(firstWords rest, @",? (?:and then|and|then|so) (?=\w)") do
                  let head, clause = rest.Substring(0, joint.Index), rest.Substring(joint.Index + joint.Length)

                  // "If Tam agrees, then we go to the mill."
                  if holding.IsMatch head then
                      ()
                  elif isParty clause then
                      clause
                  elif
                      isParty head
                      && not (has @"\b(?:to|him|her|them|you|who|that|let|how)\b" head)
                      && not (namesAnother head)
                      // "We watch the monks as they rise and go to the mill."
                      && not (has @"^\W*\w+ .*\b(?:we|they|as|while)\b" (Regex.Replace(head, @"^\W*then ", "")))
                  then
                      "they " + clause ]

    world.Locations.Values
    |> Seq.map _.Id
    |> Seq.tryFind (fun place ->
        place <> world.PartyLocation
        && (isFar || Road.isNear pages world place)
        && (Road.walkTo pages world place |> Option.exists (fun path -> (walkStop pages world path).IsNone))
        && ((isLed && leadsAlong place)
            || clauses
               |> List.exists (fun clause ->
                   goingTo world clause place |> Option.exists (fun found -> found.Groups["who"].Success))))

/// The place near by that the player's words go to after something else: "They thank him. Then they go to the mill", "We take the rope
/// and go to the mill". What comes first happens here, and the page ends there. The party must be named, and nobody be told to go.
let endsAt (pages: Page list) (world: World) (input: string) : LocationId option =
    if isOpposed pages world then
        None
    else
        endsWith (not (Escorted.along world).IsEmpty) false pages world input

/// The known place, less than a day away, where the player's words have the whole party end this page, whoever or whatever is here.
let goalOf (pages: Page list) (world: World) (input: string) : LocationId option =
    walksTo pages world input |> Option.orElseWith (fun () -> endsWith true true pages world input)

/// Are words that walk to this place (`walkFor`) the going and nothing more? Then there is nothing to plan or roll for there, and
/// they press the map's button. A manner ("we creep to the mill") may be rolled for, and so may the following of tracks, so they
/// are more.
let isOnlyGoing (world: World) (input: string) (place: LocationId) : bool =
    let name = Regex.Escape(StoryArc.bareName (World.placeName world place))

    let before =
        Regex.Match(
            plain input |> withoutRemark world,
            $@"^((?:(?!\b{name}\b)[^.!;:])*)\b{name}(?: again| now| at once| together)?[\s.!]*$",
            RegexOptions.IgnoreCase
        )

    let going = before.Groups[1].Value

    before.Success
    && not (manner.IsMatch going)
    && not (has @"\bfollow\w*\b.*\b(tracks?|trails?|marks?|\w*prints?|scuffs?|splashes|drops|blood)\b" going)

/// The plan of words that are only the going, where the map has no button for it: the place is known, and another lies between. The
/// answer makes the move, and nobody rolls for it either.
let withoutWalksRolls (pages: Page list) (world: World) (input: string) (actions: PlannedAction list) =
    match walkFor pages world input with
    | Some place when isOnlyGoing world input place && not ((Road.known pages world).Unknown.Contains place) ->
        withoutRolls pages world place actions
    | _ -> actions

/// The plan after a walk that the page began with: nothing to roll for, when the words were only the going. `world`: before the walk.
let afterWalk (world: World) (input: string) (toward: LocationId) (actions: PlannedAction list) =
    if isOnlyGoing world input toward then unrolled actions else actions

/// What the walk does as the page begins, way by way: its time, and the party there or where something stopped it, with those whom a
/// quest has them bring. And what the page is told of it.
let walk (pages: Page list) (world: World) (input: string) (toward: LocationId) : Event list * Press =
    let path = Road.walkTo pages world toward |> Option.defaultValue [ toward ]
    let stop = walkStop pages world path

    let walked =
        match stop with
        | Some(stop, _) -> (path |> List.takeWhile ((<>) stop)) @ [ stop ]
        | None -> path

    let time =
        if walked.Length > 1 || stop.IsSome then
            TimeTold.marchOver world input walked
        else
            TimeTold.marchTo world input toward

    let step (world: World, events) (from, next) =
        let made = Escorted.movesOver [ from; next ] [] world next
        Evolve.fold world made, events @ made

    let _, moves =
        List.pairwise (world.PartyLocation :: walked) |> List.fold step (Evolve.fold world time, [])

    let press =
        match stop with
        | Some(stop, why) -> Stopped(world.PartyLocation, stop, toward, why, not time.IsEmpty)
        | None -> Came(world.PartyLocation, toward, not time.IsEmpty)

    time @ moves, press

/// The place that a way was told to and that the player's words set out for (#288): the press of the map's button. So is a far
/// place where a companion waits, by his name (#582); one near by is `walkFor`'s, which looks at what stands against it.
let goingFor (pages: Page list) (world: World) (input: string) : LocationId option =
    let told =
        match world.Arc with
        | Some arc ->
            pages
            |> List.collect _.Events
            |> List.choose (function
                | WayFound(key, _, _) -> StoryArc.tryBeat key arc |> Option.bind (StoryArc.placeOf arc)
                | _ -> None)
        | None -> []

    let isElsewhere place = place <> world.PartyLocation && world.Locations.ContainsKey place

    told
    |> List.distinct
    |> List.filter isElsewhere
    |> List.tryFind (saysGoingTo pages world input)
    |> Option.orElseWith (fun () ->
        world.Characters.Values
        |> Seq.filter (World.isAway world)
        |> Seq.map _.Location
        |> Seq.distinct
        |> Seq.tryFind (fun place ->
            isElsewhere place
            && not (Road.isNear pages world place)
            && mayPress world input place
            && leadsToSomebody pages world input true place))

/// Something is taken, and what: "takes one pair of the slippers", "picks up the lantern". A thing with "her" or "our" before it is
/// theirs already.
let private taking =
    Regex(
        @"(?<!\b(?:not|never|to|can|could|will|would) )\b(?:takes?|picks? up|grabs?|collects?|gathers?|pockets?|buys?) (?<thing>(?:up )?(?:the|an?|one|two|three|some|that|this|these|those|all|\w+['’]s) (?:(?!and\b|then\b)[\w'’-]+ ?)+)",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// What is taken and is no thing to have: a way, what they travel with, a look or a breath, or their company.
let private noThing =
    has
        @"\b(?:road|path|way|track|trail|streets?|lane|bridge|pass|passage|gates?|fork|tunnel|door|turning|crossing|short ?cut|corner|left|right|stairs?|steps?|ferry|boat|leave|river|coast|route|cart|wagon|train|horses?|mules?|pony|ponies|donkeys?|packs?|bags?|gear|things|belongings|supplies|look|glance|breath|breather|moment|minute|while|rest|break|nap|seat|bow|lead|point|pace|scent|hand|arm|drink|sip|swig|bite|others|party|group|companions?|friends?|turn|chance|risk|time|air|to|have|need)\b"

/// Someone is asked for something, and the answer is worth waiting for: not "asks the others to hurry".
let private asking =
    has @"(?<!\b(?:not|never|to|can|could|will|would) )\basks? (?![\w' ]+? to (?:go|come|follow|hurry|keep|get|move)\b)"

/// Do the words have somebody take a thing that is not the party's yet, or ask something, before the going: "Pell takes the slippers
/// along. Then we go on to the mill"? Nothing else holds the party back: an act that is missed is cheaper than a party that does not
/// set out ("Pell takes her staff", "Mira says goodbye", "Hobb gives a nod").
let private doesMoreFirst (world: World) (input: string) : bool =
    let words = Escorted.afterOrders world input

    let going =
        Regex(
            @"\b(?:go|goes|walk|walks|head|heads|travel|travels|return|returns|journey|journeys|ride|rides|march|marches|press on|presses on|set out|sets out|set off|sets off|leave for|leaves for|start for|make for|follow|follows|hike|hikes|move on|moves on)\b",
            RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
        )

    // Of the same length, so that a place in the one is that place in the other.
    let unspoken =
        Regex.Replace(words, "\"[^\"]*\"|“[^”]*”", fun (quote: Match) -> String('_', quote.Length))

    match going.Matches unspoken |> Seq.tryLast with
    | None -> false
    | Some last ->
        let before = unspoken[.. last.Index - 1]

        let isCallToGo =
            has
                @"\b(?:go|going|come on|come along|let['’]?s|shall we|off|move|onward|onwards|on our way|the road|ready|time)\b"

        let held =
            world.Party
            |> List.collect (fun member' -> World.itemsHeldBy member' world)
            |> List.map (_.Name >> Objects.words)
            |> Set.unionMany

        let takesNew =
            taking.Matches before
            |> Seq.map _.Groups["thing"].Value
            |> Seq.exists (fun thing -> not (noThing thing) && (Set.intersect held (Objects.headWords thing)).IsEmpty)

        let asked = words[.. last.Index - 1]

        takesNew || asking before || (asked.Contains '?' && not (isCallToGo asked))

/// An answer that takes the party over a road of days (#365).
type Far =
    /// A journey's own page tells it, in place of this one.
    | SetsOut of Road.Journey
    /// They are still here when the page ends: these words say why.
    | Stays of told: string

/// Whether the answer takes the party more than a day's march, whatever brings it about: the player's words, somebody who
/// leads them, or a new place made at the other end. They set out when nothing bars it and the page holds nothing else that the
/// journey's page would lose. `events`: the page's dice.
/// `reply`: somebody's answer to the heroes on this page.
/// A foe that this page's acts answered lets them go, but not on this page: the journey's would lose the answer (#492). Nor when the
/// player's words do something before the going.
let overRoad
    (pages: Page list)
    (world: World)
    (input: string)
    (actions: PlannedAction list)
    (rolls: RollResult list)
    (events: Event list)
    (reply: Reply option)
    (ops: Op list)
    : Far option =
    // One who already gave way before this page holds nobody.
    let isAnswered =
        match Dangers.givesWay pages world actions rolls with
        | Some(Dangers.Reason.Won | Dangers.Reason.Hidden) -> true
        | _ -> false

    let shaped, _, _ = Mechanics.shapeMoves world ops

    let toward =
        shaped
        |> List.tryFindBack (fun op -> op.IsMoveParty || enters op)
        |> Option.bind (fun op ->
            match Decide.goesTo world op, op with
            | Some toward, _ -> Some toward
            | None, CreateLocation { ConnectTo = Some(Place beside) } ->
                Some(LocationId(beside.Trim().ToLowerInvariant()))
            | _ -> None)
        |> Option.filter world.Locations.ContainsKey

    let isLight (op: Op) =
        match op with
        | MoveParty _
        | MoveCharacter _
        | CreateLocation _
        | CreateCharacter _
        | CreateItem _
        | SetTag _
        | RemoveTag _
        | SetFact _
        | AddLore _
        | SetWeather _
        | UpdateQuest _
        | UpdateDescription _ -> true
        | _ -> false

    // A ritual leaves only its minutes, which look like a roll's. The journey's page would lose what came of it.
    let isRitual (act: PlannedAction) =
        match act.Kind with
        | Cast(spell, _) -> Spells.rituals.Contains(Id.spell spell)
        | _ -> false

    // The walk that the page opened with (`walkFor`) is the road's first steps: the journey starts where the page did, and goes there
    // with whoever goes along. Not when they did more at the place than pass it: a talk, a roll, or anything the answer writes down.
    let isOnlyPassing =
        reply.IsNone
        && rolls |> List.forall _.IsUnrolled
        && ops |> List.forall (fun op -> op.IsMoveParty || isMemberMove world op)

    let isOnTheWay (place: LocationId) =
        isOnlyPassing
        && toward
           |> Option.bind (Road.alone pages (Evolve.ofPages pages))
           |> Option.exists (fun journey -> List.contains place journey.Path)

    let isQuiet =
        not (List.exists isRitual actions)
        && ops |> List.forall isLight
        && events
           |> List.forall (fun event ->
               // What a roll alone leaves: the road asks for none.
               // The road itself, told of on this page, is behind them when they go.
               event.IsTimeAdvanced
               || event.IsSecondsPassed
               || event.IsDcSet
               || event.IsWaitSet
               || event.IsPackUsed
               || event.IsWayFound
               || event.IsExitAdded
               || (match event with
                   | PartyMoved(place, _)
                   | CharacterMoved(_, place) -> isOnTheWay place
                   | _ -> false))

    match
        toward
        |> Option.bind (fun goal -> Road.longMarch pages world goal |> Option.map (fun far -> goal, far))
    with
    | _ when world.Combat.IsSome || ops |> List.exists _.IsStartFight -> None
    | None -> None
    | Some(goal, minutes) ->
        let name = World.placeName world goal

        // The road has to be there before this page: the journey's page is written on the pages before it.
        let inTheWay = Road.holdsAtStop pages world

        match Road.barred isAnswered pages world, Road.alone pages (Evolve.ofPages pages) goal with
        | Some why, _ -> Some(Stays $"They do not get to {name}: {why}.")
        | None, _ when inTheWay.IsSome -> Some(Stays $"They do not get to {name}: {inTheWay.Value.Name} is in the way.")
        // They set out for the place where this march ends: the map can take them on to that one after a stop.
        | None, Some journey when isQuiet && not isAnswered && not (doesMoreFirst world input) ->
            Some(
                SetsOut
                    { journey with
                        Goal = List.last journey.Path }
            )
        | None, _ -> Some(Stays $"They have not set out for {name} yet: it is {Road.onFoot minutes}.")

/// Does the op make a thing or a place "here" that is new to the story, and that no other op of the answer names? Not a person: the rules for
/// somebody who is here already, or who strikes, are read where the party stands.
let private isFoundThere (world: World) (ops: Op list) (op: Op) =
    let isHere (text: string) = text.Trim().ToLowerInvariant() = "here"

    let made =
        match op with
        | CreateItem { Name = name
                       Destination = Destination toward } when isHere toward -> Some name
        | CreateLocation { Name = name
                           ConnectTo = Some(Place from) } when isHere from -> Some name
        | _ -> None

    // An id stands in quotes in an op as it prints.
    let names (id: string) (other: Op) = $"%A{other}".Contains $"\"{id}\""

    made
    |> Option.map Slug.ofName
    |> Option.exists (fun id ->
        not (World.idTaken world id) && ops |> List.forall (fun other -> other = op || not (names id other)))

/// The answer's ops with that move made; None when they end there already, or a fight begins. The answer's other moves go,
/// so that the way there is the one that leads from here and the rules never refuse it. An answer without a move has it last, but for what it
/// makes "here" and does nothing with (#582): that is where they come to. In the saved stories the party picked such a thing up there or left it,
/// and never went back for one (docs/design/travel-read.md).
let goTo (world: World) (toward: LocationId) (ops: Op list) =
    let isMove (op: Op) = op.IsMoveParty || isMemberMove world op || enters op
    let shaped, _, _ = Mechanics.shapeMoves world ops
    let last = shaped |> List.tryFindBack (fun (op: Op) -> op.IsMoveParty || enters op)

    if last = Some(MoveParty toward) || ops |> List.exists _.IsStartFight then
        None
    else
        let here, there =
            match ops |> List.tryFindIndex isMove with
            | Some first -> List.splitAt first ops
            | None -> ops |> List.partition (isFoundThere world ops >> not)

        Some(here @ [ MoveParty toward ] @ stay world there)

/// The answer of a page on which `who` stops the party (#334): nobody goes anywhere, and when the answer took them to a known
/// place, the page is told that they do not get there (#552: a repair told them away while the log kept them). The place is
/// named only when the players know it, or the answer itself tells of it: what a beat names, they know from then on.
let stoppedBy (who: string) (pages: Page list) (world: World) (answer: Resolution) : Resolution =
    let shaped, _, _ = Mechanics.shapeMoves world answer.Ops

    let kept =
        shaped
        |> List.tryFindBack (fun op -> op.IsMoveParty || enters op)
        |> Option.bind (function
            | MoveParty toward ->
                let isKnown =
                    world.Locations.ContainsKey toward
                    && not ((PlayersView.seen pages answer.Beat world).Unknown.Contains toward)

                let there = if isKnown then $"to {World.placeName world toward}" else "there"
                Some $" They do not get {there}: {who} stops them."
            | _ -> None)
        |> Option.defaultValue ""

    { answer with
        Ops = JobVisit.stopped world answer.Ops
        Beat = answer.Beat + kept
        Summary = answer.Summary + kept }

/// The sketch as a CreateLocation that enters, joined to the party's place; None when Decide would refuse it (a
/// blank name or visual, or a name that gives no id), so a code-made place never causes a repair.
let newPlace (sketch: Sketch) =
    if sketch.Name.Trim() = "" || sketch.Visual.Trim() = "" || Slug.ofName sketch.Name = "" then
        None
    else
        Some(
            CreateLocation
                { Name = sketch.Name.Trim()
                  Description = sketch.Description
                  Visual = sketch.Visual
                  ConnectTo = Some(Place "here")
                  WayThere = sketch.WayThere
                  WayBack = sketch.WayBack
                  PartyEntersNow = true }
        )

/// The answer's ops with the move made: None when nothing changes (Stay, or a new place that cannot be made). The
/// answer's MoveParty and party members' MoveCharacter ops go (when the question was asked, every one of them was a
/// move to where the party stood, which shapeMoves drops anyway). Enter: that CreateLocation enters, joined to "here"
/// if it was joined to nothing. GoNew: the new place goes where the first MoveParty stood, so ops before it happen
/// where the party was and ops after it where it arrives (at the end if there was none).
let rewrite (world: World) (ops: Op list) (choice: Choice) (made: Op option) =
    let isMove (op: Op) = op.IsMoveParty || isMemberMove world op

    match choice, made with
    | Stay, _
    | GoNew, None -> None
    | Enter name, _ ->
        let entered =
            ops
            |> List.filter (isMove >> not)
            |> List.mapFold
                (fun pending op ->
                    match op with
                    | CreateLocation location when pending && location.Name = name && not location.PartyEntersNow ->
                        CreateLocation
                            { location with
                                PartyEntersNow = true
                                ConnectTo = location.ConnectTo |> Option.orElse (Some(Place "here")) },
                        false
                    | other -> other, pending)
                true

        match entered with
        | changed, false -> Some changed
        | _, true -> None
    | GoNew, Some place ->
        let anchor = ops |> List.tryFindIndex _.IsMoveParty

        let before, after =
            match anchor with
            | Some index -> List.splitAt index ops
            | None -> ops, []

        Some((before |> List.filter (isMove >> not)) @ [ place ] @ (after |> List.filter (isMove >> not)))
