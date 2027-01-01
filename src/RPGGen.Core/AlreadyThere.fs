/// "We are already there" (#589, docs/design/already-there.md): the page has the party at a place near by and the log has them
/// where they were. No sign in code is sure of that (log-behind-2.md), so the player says it, on the map or to the DM. It sets the
/// party's place: no page, no time, no dice.
module RPGGen.Core.AlreadyThere

open System
open System.Text.RegularExpressions

/// What a player's words say of where the party is.
type Said =
    | At of LocationId
    /// More than one place that the players know fits the name.
    | OneOf of LocationId list

let private options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant

let private dm = @"(?:gm|dm|(?:game|dungeon)[ -]?master|narrator|storyteller)"

let private said =
    let soft = @"(?:(?:already|still|now|actually|really|all|both|in fact|right|back)\s+)*"
    let opening = @"(?:(?:hey|hi|ok|okay|oh|wait|sorry|no|but|please|actually|look)\b[\s,.!]*)*"

    let is = $@"{soft}(?:are|is|was\s+already|were\s+already|were\s+still)\s+{soft}(?:at|in|on|inside|by)"

    let came =
        $@"{soft}(?:have\s+|has\s+)?{soft}(?:(?:arrived|come|got|gotten)\s+{soft}(?:at|in|on|to|into)|reached|entered)"

    Regex(
        $@"^\W*{opening}(?:{dm}\b[\s,:;.!–—-]*)?{opening}(?:we|the party|all of us|both of us)\s+(?:{is}|{came})\s+(?<place>[^?]+?)(?:,?\s+(?:already|now|again))?(?<tail>,?\s+(?:together\s+|along\s+)?with\s+[^?.!]+?)?(?:,?\s+(?:and\s+)?not\s+(?:at|in|on|inside|by)\s[^.!]+)?(?:,?\s+{dm})?[\s.!]*$",
        options
    )

let private wordsOf (name: string) =
    (Slug.ofName (StoryArc.bareName name)).Split('-', StringSplitOptions.RemoveEmptyEntries)
    |> List.ofArray

/// The places that the players know and mean by this name: the whole name, else its last words ("the landing"). Not
/// others of its words: "we are in the dark" is no Dark Hollow.
let private named (pages: Page list) (world: World) (name: string) : LocationId list =
    let spoken = wordsOf name
    let unknown = (Road.known pages world).Unknown

    let places =
        world.Locations.Values
        |> Seq.filter (fun place -> not (unknown.Contains place.Id))
        |> Seq.map (fun place -> place.Id, wordsOf place.Name)
        |> List.ofSeq

    let endsSo (words: string list) =
        words.Length > spoken.Length && List.skip (words.Length - spoken.Length) words = spoken

    if spoken.IsEmpty then
        []
    else
        [ (=) spoken; endsSo ]
        |> List.map (fun fits -> places |> List.filter (snd >> fits) |> List.map fst)
        |> List.tryFind (List.isEmpty >> not)
        |> Option.defaultValue []

/// Where these words to the DM say that the party is: "GM, we are already at the mill". They say that and nothing else: with an act
/// beside it, or a place that the players do not know, they are read as any others.
let read (pages: Page list) (world: World) (input: string) : Said option =
    let words = Regex.Replace(input.Trim(), @"['’](?=re\b)", " a", options)
    let words = Regex.Replace(words, @"['’](?=ve\b)", " ha", options)
    let found = said.Match words

    if not found.Success then
        None
    else
        let place, tail = found.Groups["place"].Value, found.Groups["tail"].Value

        // A place may have "with" in its name. "We are at the mill with Tam" is at the mill; an act after it is not (`said`).
        let places =
            match named pages world (place + tail) with
            | [] when
                tail <> ""
                && not (
                    Regex.IsMatch(
                        tail,
                        @",|\band\s+(?:we|I|they|he|she|\w+\s+\w+s\s+(?:the|an?|his|her|their|to|at)|\w+(?:s|es))\b",
                        options
                    )
                )
                ->
                named pages world place
            | [] when Regex.IsMatch(tail, @"^,\s+(?:together\s+|along\s+)?with\s+[^,]+$", options) ->
                named pages world place
            | places -> places

        match places with
        | [] -> None
        | [ place ] -> Some(At place)
        | places -> Some(OneOf places)

/// Why they cannot be there.
type Bar =
    | AlreadySo
    | InAFight
    | TaleOver
    /// What holds them where they are, in words that the players know.
    | Held of string
    /// Far, behind a shut or a hard way, or with something that waits there. One answer for all, so that it tells of none.
    | NotReached

/// May the player say that the party is at this place? Only near by, by ways that ask for nothing, with nobody and nothing to pass:
/// what waits at a place is met by going there. A foe left where the log still has the party bars it only as a danger that must be
/// answered: the page has often gone from the others. Nor does one on the way to a place where they have been, as one who fled: the map's
/// button walks by them too.
let may (pages: Page list) (world: World) (place: LocationId) : Result<unit, Bar> =
    let waiting (world: World) = StoryArc.atParty world |> List.map _.Key |> Set.ofList

    let isReached path =
        (PartyMove.walkStop pages world path).IsNone
        && (Road.enemiesAt world place).IsEmpty
        // What waits here too, as in two parts of one place, is no news of the other.
        && Set.isSubset (waiting (Evolve.fold world (Escorted.moves [] world place))) (waiting world)

    if place = world.PartyLocation then
        Error AlreadySo
    elif World.partyDead world || StoryArc.closed world then
        Error TaleOver
    elif world.Combat.IsSome then
        Error InAFight
    else
        match Road.barred false pages world with
        | Some why -> Error(Held why)
        // Where the last pages plainly have them, whatever waits there and however long the way: the log is behind.
        | None when
            world.Locations.ContainsKey place
            && PageAndLog.hasThem pages world place
            && (Road.walkTo pages world place).IsSome
            ->
            Ok()
        | None when
            world.Locations.ContainsKey place
            && Road.isNear pages world place
            && Road.walkTo pages world place |> Option.exists isReached
            ->
            Ok()
        | None -> Error NotReached

/// The DM's answer to a place, with what it changes: nothing when the party cannot be there. `words`: the player's.
let answer (pages: Page list) (world: World) (words: string) (place: LocationId) : Aside =
    let name = World.placeName world place
    let here = World.placeName world world.PartyLocation

    let told, events =
        match may pages world place with
        | Ok() ->
            $"You are at {name}, then. The map has it so now, and no time has passed.", Escorted.moves [] world place
        | Error AlreadySo -> $"You are at {name}. The map has it so too.", []
        | Error InAFight -> "Not while the fight goes on.", []
        | Error TaleOver -> "The tale has ended.", []
        | Error(Held why) -> $"""Not now: {why.Replace(" them", " you")}.""", []
        | Error NotReached ->
            $"The story has you at {here} still. You have yet to go to {name}: by the map, or in your own words.", []

    { Question = words.Trim()
      Answer = told
      Requested = []
      Rejected = []
      Events = events }

/// The DM's question when more than one place fits.
let which (world: World) (places: LocationId list) : string =
    match places |> List.map (World.placeName world) |> List.distinct with
    | [ name ] -> $"There is more than one {name}. Press the right one on the map, then \"We are already there\"."
    | names ->
        let all = String.concat ", " (List.take (names.Length - 1) names)
        $"Which do you mean: {all} or {List.last names}? Tell me its whole name, or press it on the map, then \"We are already there\"."

/// The DM's answer, unless it has the party at a place where the log has not: "You are standing on Upturned Street" to somebody who says or
/// asks so. Then what is told is where the log has them, and how the player puts it right.
let corrected (pages: Page list) (world: World) (aside: Aside) : Aside =
    let isIn (text: string) (name: string) = Regex.IsMatch(text, $@"\b{Regex.Escape name}\b", options)

    let here = World.placeName world world.PartyLocation

    let asksWhere =
        Regex.IsMatch(aside.Question, @"\bwhere (?:are|exactly are) (?:we|the party)\b", options)

    let saysWhere =
        Regex.IsMatch(aside.Question, @"\b(?:we|the party)(?: \w+)? (?:are|is|have)\b|\bwe['’](?:re|ve)\b", options)

    let unknown = lazy (Road.known pages world).Unknown

    let isTold (place: Location) =
        let name = StoryArc.bareName place.Name

        place.Id <> world.PartyLocation
        && not (isIn here name)
        && (asksWhere || (saysWhere && isIn aside.Question name))
        && Regex.IsMatch(
            aside.Answer,
            $@"\b(?:you|the party)(?: are|['’]re| stand| is| have (?:arrived|come|reached))(?: \w+ly| already| now| still| both| all)*(?: standing| back| gathered| sitting| waiting)?(?: right| just)? (?:at|in|on|inside|to|by)? ?(?:the )?{Regex.Escape name}\b",
            options
        )
        && not (unknown.Value.Contains place.Id)

    match world.Locations.Values |> Seq.tryFind isTold with
    | None -> aside
    | Some place ->
        // Only what will be believed: else the two answers send the player round in a circle.
        let way =
            if (may pages world place.Id).IsOk then
                $"If you are at {place.Name} already, say just that, \"We are already at {place.Name}\", or press it on the map."
            else
                $"You have yet to go to {place.Name}: by the map, or in your own words."

        { aside with
            Answer = $"The story has you at {here}. {way}"
            Requested = []
            Events = [] }
