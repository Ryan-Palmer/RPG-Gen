/// The page and the log have the party at one place (docs/design/page-and-log.md). The Narrator writes from the answer's beat, and the
/// log moves by the answer's orders. Where the two do not agree, code reads the beat: they go where it has them come, or the
/// page is told that they are still here; and a move that nothing on the page tells of is not made.
module RPGGen.Core.PageAndLog

open System.Text.RegularExpressions

let private has (pattern: string) (text: string) =
    Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

let private nameOf (world: World) (place: LocationId) = StoryArc.bareName (World.placeName world place)

/// Do these words have them come to the place: "they finally reach the mill", "inside the mill"? Not "they cannot reach the mill".
let arrives (world: World) (place: LocationId) (text: string) : bool =
    has
        $@"(?<!\b(?:to|not|never|cannot|can['’]t|n['’]t|before|until|could|would|will|must|if|when|once)(?: \w+){{0,2}} )\b(?:reach(?:es|ed)?|arriv(?:e|es|ed|ing) (?:back )?(?:at|in|on)|(?:come|comes|came|get|gets|got|make it|makes it|made it|are|is) (?:back )?(?:to|into|at|in|inside)|enter(?:s|ed)?|step(?:s|ped)? (?:into|onto|inside))(?: (?!but|and|before|toward|towards|for|cannot|not)[\w'’-]+){{0,4}} {Regex.Escape(nameOf world place)}\b(?! (?:road|path|gate)s?\b)"
        text

/// Something or somebody stops them, in the beat.
let private stops =
    has
        @"\b(?:block|bar|stop|pin|corner|surround|ambush|attack|lunge|charge|leap|spring|snarl|seize|refuse)(?:s|es|ed|d|ped|red)?\b|\bcuts? (?:them|him|her) off\b|\bin (?:the|their) way\b|\b(?:bolt|arrow|blade)\b"

/// Where the player's words have the party go, when the answer moves nobody.
type Going =
    /// They get there, with these foes, whom the words lead along tied up.
    | Gets of toward: LocationId * led: CharacterId list
    /// They are here when the page ends, whatever the beat says.
    | Remains of toward: LocationId

let private isMove (op: Op) =
    match op with
    | CreateLocation place -> place.PartyEntersNow
    | op -> op.IsMoveParty

let private leading =
    has @"\b(?:lead|bring|take|march|drag|escort|walk)s? (?:him|her|them|the|our|both)\b"

/// Whom the words lead along, of those who stand against the party: only whoever is tied up when the page ends.
let private ledBy (world: World) (ops: Op list) (input: string) =
    if not (leading input) then
        []
    else
        let isTied (person: Character) =
            person.Conditions.ContainsKey Restrained
            || ops
               |> List.exists (function
                   | AddCondition(who, Restrained, _) -> who = person.Id
                   | _ -> false)

        let along = Escorted.along world |> List.map _.Id

        World.present world
        |> List.filter (fun person ->
            person.Kind = NonPlayer
            && person.Life = Alive
            && not (List.contains person.Id world.Party)
            && not (List.contains person.Id along)
            && isTied person)
        |> List.map _.Id

/// Where the party is as the page ends, when the player's words go to a known place less than a day away and the answer moves nobody.
/// They get there when the beat has them there, or when it has nothing that stops them and no hero lost a roll of the way. None: the
/// answer moves them, a fight is on or begins, or the words go nowhere that code can read. `world`: after the dice.
let going (pages: Page list) (world: World) (input: string) (rolls: RollResult list) (beat: string) (ops: Op list) =
    let before = Evolve.ofPages pages

    let isLost =
        function
        | Checked(who, check, _, _, isWon) -> not isWon && Road.isOnTheWay check && List.contains who world.Party
        | Contested(who, _, _, _, isWon) -> not isWon && List.contains who world.Party
        | _ -> false

    if
        world.Combat.IsSome
        || before.PartyLocation <> world.PartyLocation
        || ops |> List.exists (fun op -> isMove op || op.IsStartFight)
    then
        None
    else
        PartyMove.goalOf pages before input
        |> Option.filter ((Road.known pages before).Unknown.Contains >> not)
        |> Option.map (fun toward ->
            // Whoever holds them, a danger that they must answer, or somebody who cannot walk.
            let isHeld = PartyMove.isKept pages world

            let isThere = arrives world toward beat || (not (List.exists isLost rolls) && not (stops beat))

            if isThere && not isHeld then Gets(toward, ledBy world ops input) else Remains toward)

/// Words of a going, in what the player typed or in the beat.
let private travels =
    has
        @"\b(?:go|goes|going|gone|went|walk\w*|head(?:s|ed|ing)?|return\w*|back|leav(?:e|es|ing)|left|sets? (?:off|out|foot)|travel\w*|trek\w*|trudg\w*|march\w*|journey\w*|cross\w*|follow\w*|towards?|arriv\w*|reach\w* (?:the|it|its|their|safety|another)|camp\w*|shelter\w*|sleep\w*|night|approach\w*|climb\w*|descen\w*|ascen\w*|ride|rides|row|rows|sail\w*|swim\w*|flee\w*|run|runs|rush\w*|retreat\w*|escort\w*|lead|leads|drag\w*|swept|sweep\w*|carr(?:y|ies|ied)|mov(?:e|es|ing)|way|path|road|enter\w*|into|out of|down|up|away|behind them|step(?:s|ping)?|chas\w*|pursu\w*|slip(?:s|ping)?|hurr\w*|navigat\w*|push\w*|emerg\w*|onward|deeper|further|ahead|home|visit\w*)\b"

/// The answer takes the party to another place of the story, and neither the player's words nor the beat tells of it: no word of a going
/// and no word of the place's name is there, but for what somebody says aloud. Where to.
let untold (pages: Page list) (world: World) (input: string) (beat: string) (ops: Op list) : LocationId option =
    let before = Evolve.ofPages pages
    // What somebody says aloud is no going: "to keep my head above the tide".
    let text = Regex.Replace($"{input} {beat}", "\"[^\"]*\"|“[^”]*”", " ")

    let isNamed place =
        (nameOf world place).Split ' '
        |> Array.exists (fun word -> word.Length > 3 && has $@"\b{Regex.Escape word}\b" text)

    ops
    |> List.tryPick (function
        | MoveParty toward -> Some toward
        | _ -> None)
    |> Option.filter (fun toward ->
        world.Combat.IsNone
        && before.PartyLocation = world.PartyLocation
        && toward <> world.PartyLocation
        && before.Locations.ContainsKey toward
        && not (travels text)
        && not (isNamed toward))

/// The answer as the page and the log both have it, with a counter's name for what code changed.
let agree
    (pages: Page list)
    (world: World)
    (input: string)
    (rolls: RollResult list)
    (answer: Resolution)
    : Resolution * string option =
    let telling words =
        { answer with
            Beat = $"{answer.Beat} {words}"
            Summary = $"{answer.Summary} {words}" }

    let here = World.placeName world world.PartyLocation

    match going pages world input rolls answer.Beat answer.Ops with
    | Some(Gets(toward, led)) ->
        let walk = Road.walkTo pages world toward |> Option.map (Road.walking world) |> Option.defaultValue 0

        let time =
            match answer.Time with
            | Moments _ when walk > 0 -> Minutes walk
            | Minutes count when count < walk -> Minutes walk
            | time -> time

        { telling $"The party comes to {World.placeName world toward}." with
            Ops =
                answer.Ops
                @ [ for who in led -> MoveCharacter(who, Place(Id.location toward)) ]
                @ [ MoveParty toward ]
            Time = time },
        Some "wordswent"
    | Some(Remains toward) ->
        telling $"But they do not get to {World.placeName world toward}: when the page ends they are still at {here}.",
        Some "wordsstayed"
    | None ->
        match untold pages world input answer.Beat answer.Ops with
        | Some _ ->
            { answer with
                Ops = PartyMove.stay world answer.Ops
                Time = (if answer.Time.IsTravel then Minutes 10 else answer.Time) },
            Some "untoldmove"
        | None -> answer, None

/// Do the last pages plainly have the party at this place, where the log has not? One of the pages since it last moved has them come there, and
/// none after it has them come to another place that the story has; or the last page names it, and not where the log has them.
let hasThem (pages: Page list) (world: World) (place: LocationId) : bool =
    let since =
        pages
        |> List.rev
        |> List.takeWhile (fun page -> not (Evolve.pageEvents page |> List.exists _.IsPartyMoved))

    let told (page: Page) = $"{page.Beat} {page.Narration}"

    let last =
        since
        |> List.tryPick (fun page ->
            world.Locations.Values
            |> Seq.map _.Id
            |> Seq.filter (fun other -> arrives world other (told page))
            |> List.ofSeq
            |> function
                | [] -> None
                | places -> Some(List.contains place places))

    let names place page = has $@"\b{Regex.Escape(nameOf world place)}\b" (told page)

    match last, since with
    | Some isThere, _ -> isThere
    | None, page :: _ ->
        names place page
        && not (names world.PartyLocation page)
        && has @"\b(?:at|in|on|inside)\b" (told page)
    | None, [] -> false
