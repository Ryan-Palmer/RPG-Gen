/// The story arc's steps (#211, docs/design/story-arc.md §6 to §8): the arc writer's calls before the opening and
/// at act breaks, and the arc's part of the plot step after each page. Code decides when each call is made and checks
/// every draft (StoryArc); the model writes words and answers narrow questions.
module RPGGen.Engine.ArcStep

open System
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared

/// The arc writer's calls, so a fake can stand in for them (the server's fake engine, the tests). Each takes the
/// request text.
type ArcWriter =
    {
        /// Where a sequel may start (#223).
        Places: string -> CancellationToken -> Task<Result<ArcDraft.NewPlaces, string>>
        Spine: string -> CancellationToken -> Task<Result<ArcDraft.Spine, string>>
        /// The act's node beats (StoryArc.nodesOf).
        Detail: int -> string -> CancellationToken -> Task<Result<ArcDraft.Detail, string>>
        /// An act with a land of its own (#365): how many events, and the places they may be at.
        Act: int -> string list -> string -> CancellationToken -> Task<Result<ArcDraft.PlacedDetail, string>>
        /// The beat keys and the sites (cast names) the routes may use.
        Routes: string list -> string list -> string -> CancellationToken -> Task<Result<ArcDraft.Routes, string>>
        Revise: Schema.ReviseIds -> string -> CancellationToken -> Task<Result<ArcDraft.Revision, string>>
        /// An act's events in the night (#338): what each may wait for and who may come, in words.
        Nights:
            string list -> string list -> string -> CancellationToken -> Task<Result<Night.NightDraft.Nights, string>>
        /// One event's sentence, written again.
        Reword: string -> CancellationToken -> Task<Result<ArcDraft.Reworded, string>>
        /// "Where does this event happen?" (#469): the question and its answer words; the odds of each.
        Where: string -> string list -> CancellationToken -> Task<Result<Map<string, float>, string>>
        /// Which of several jobs did a page take: the words that may answer, and the question for an option order; the odds in
        /// each order.
        Which: string list -> (string list -> string) -> CancellationToken -> Task<Map<string, float> option list>
        /// A yes/no question on the draft (the agent's name, the rule, the question for an option order): the odds in
        /// each order (QuestionPrompts.yesNoOrders).
        Odds: string -> string -> (string list -> string) -> CancellationToken -> Task<Map<string, float> option list>
        /// What the draft's checks did, one word line each ("onePlace fired", "onePlace fixed", "onePlace kept"), for
        /// the spike and the trace.
        Noted: string -> unit
        /// `Engine.Published`.
        Published: string list
        /// `Engine.KnownLands`.
        KnownLands: StoryLand list
    }

let private run<'T> (engine: Engine) (name: string) (schema: string) (prompt: string) (ct: CancellationToken) =
    task {
        use span = Telemetry.span "arc"
        span.Tag("rpggen.call", name)
        // A transport error or the step's deadline is the call's failure, not the step's (#191): the step goes on
        // without this part of the arc.
        let! result =
            task {
                try
                    let! result, _, _ = Llm.runJson<'T> engine.ArcWriter name schema prompt ct
                    return result
                with
                | :? OperationCanceledException -> return Error "the call was cancelled"
                | error -> return Error $"transport: {error.Message}"
            }

        match result with
        | Error error -> span.Fail error
        | Ok _ -> ()

        return result |> Result.mapError firstLine
    }

/// `ArcWriter.Which` against the model.
let jobChoice (engine: Engine) (words: string list) (question: string list -> string) (ct: CancellationToken) =
    task {
        // A failed question has no odds, so no job is taken.
        try
            let! answers =
                askClosed
                    engine
                    "takencheck"
                    ArcPrompts.takenRule
                    words
                    everyOrder
                    question
                    [ words; List.rev words ]
                    ct

            return answers |> List.map fst
        with _ ->
            return []
    }

/// The arc writer's calls against the model.
let writer (engine: Engine) : ArcWriter =
    { Places = fun prompt ct -> run<ArcDraft.NewPlaces> engine "places" Schema.newPlaces prompt ct
      Spine = fun prompt ct -> run<ArcDraft.Spine> engine "spine" Schema.arcSpine prompt ct
      Detail = fun nodes prompt ct -> run<ArcDraft.Detail> engine "detail" (Schema.arcDetail nodes) prompt ct
      Act = fun nodes places prompt ct -> run<ArcDraft.PlacedDetail> engine "act" (Schema.arcAct nodes places) prompt ct
      Routes =
        fun beats sites prompt ct -> run<ArcDraft.Routes> engine "routes" (Schema.arcRoutes beats sites) prompt ct
      Revise = fun ids prompt ct -> run<ArcDraft.Revision> engine "revise" (Schema.arcRevision ids) prompt ct
      Nights =
        fun afters people prompt ct ->
            run<Night.NightDraft.Nights> engine "nights" (Schema.nights afters people) prompt ct
      Reword = fun prompt ct -> run<ArcDraft.Reworded> engine "reword" Schema.reworded prompt ct
      Where =
        fun question answers ct ->
            task {
                // With no odds the event is put where the story starts, and the step says why.
                try
                    let! odds, _ = askSecretOdds engine "wherecheck" ArcPrompts.whereRule question answers ct

                    return
                        match odds with
                        | Some odds -> Ok odds
                        | None -> Error "the model gave no odds"
                with
                | :? OperationCanceledException -> return Error "the call was cancelled"
                | error -> return Error $"transport: {error.Message}"
            }
      Which = jobChoice engine
      Odds =
        fun agent rule question ct ->
            task {
                // A failed question has no odds in either order, so nothing is accepted.
                try
                    return! yesNoOdds engine agent rule question ct
                with _ ->
                    return QuestionPrompts.yesNoOrders |> List.map (fun _ -> None)
            }
      Noted =
        fun line ->
            // A point span: ended at once, so later spans do not nest under it.
            use span = Telemetry.span "arccheck"
            span.Tag("rpggen.check", line)
      Published = engine.Published
      KnownLands = engine.KnownLands }

/// What the writer is told in place of the next land's name. It reads as a name, for the writer has to tell of that land by
/// name: told of "the next land", it made up a name of its own in 24 acts of 24 (docs/design/known-lands.md section 11).
let private nextLand = "Farland"

/// The writer's calls for an act of a story in a known land (#516): told such a land's name, it writes the published story of
/// that land. So its request says "this land" and `nextLand`, and code puts the next one's name into the answer. The questions keep the names: their answers are one word. `calls` itself for every other story.
let unnamed (calls: ArcWriter) (world: World) (number: int) : ArcWriter =
    if not (World.isKnownLand world) then
        calls
    else
        let landOf number =
            if number = 1 then
                world.Regions |> List.tryHead |> Option.map _.Name
            else
                world.Arc |> Option.bind (StoryArc.tryAct number) |> Option.bind _.Land

        let here = landOf number
        let next = landOf (number + 1) |> Option.filter (fun land -> Some land <> here)

        let hidden =
            [ for name in Option.toList here -> name, "this land"
              for name in Option.toList next -> name, nextLand
              for region in world.Regions -> region.Name, "a land behind them" ]
            |> List.distinctBy fst

        // Each with its "The" or without. Ids, in small letters, stay.
        let withoutNames (prompt: string) =
            hidden
            |> List.collect (fun (name, other) -> [ name, other; StoryArc.bareName name, other ])
            |> List.fold (fun (words: string) (name, other) -> words.Replace(name, other)) prompt

        let named (made: Result<'made, string>) : Result<'made, string> =
            match made, next with
            | Ok made, Some name ->
                // The name as it stands inside a JSON string.
                let written = (Json.serialize name).Trim '"'

                Regex.Replace(Json.serialize made, $@"\b([Tt]he )?{nextLand}\b", (fun (_: Match) -> written))
                |> Json.deserialize<'made>
            | _ -> made

        let asked (call: string -> CancellationToken -> Task<Result<'made, string>>) prompt ct =
            task {
                let! made = call (withoutNames prompt) ct
                return named made
            }

        { calls with
            Spine = asked calls.Spine
            Detail = fun nodes -> asked (calls.Detail nodes)
            Act = fun nodes places -> asked (calls.Act nodes places)
            Routes = fun beats sites -> asked (calls.Routes beats sites)
            Revise = fun ids -> asked (calls.Revise ids)
            Nights = fun afters people -> asked (calls.Nights afters people) }

/// A call checked by code, tried once more on a failure or a refusal (§6), the second time with code's problems.
let twiceThen
    (call: string -> CancellationToken -> Task<Result<'draft, string>>)
    (check: 'draft -> Result<'made, string list>)
    (last: 'draft -> Result<'made, string list>)
    (prompt: string)
    (ct: CancellationToken)
    : Task<Result<'made, string>> =
    let once (check: 'draft -> Result<'made, string list>) (prompt: string) =
        task {
            let! drafted = call prompt ct

            return
                match drafted with
                | Error error -> Error [ error ]
                | Ok draft -> check draft
        }

    task {
        match! once check prompt with
        | Ok made -> return Ok made
        | Error problems ->
            let again =
                prompt
                + "\n\nYOUR LAST DRAFT HAD THESE PROBLEMS; WRITE IT AGAIN WITHOUT THEM:\n"
                + String.concat "\n" (problems |> List.map (fun problem -> $"- {problem}"))

            match! once last again with
            | Ok made -> return Ok made
            | Error problems -> return Error(String.concat "; " problems)
    }

/// `twiceThen` with the same check for both.
let twice call check = twiceThen call check check

// ---------- The draft's checks (Ryan, 17 Dec: "Add beat checks") ----------

/// A check on a drafted part.
type Check =
    | OnePlace
    | Situation
    | UnderWay
    /// The turning point does not tell of the next land, this one (#365). Code's own finding, with no question.
    | WayOn of string

let checkName (check: Check) =
    match check with
    | OnePlace -> "onePlace"
    | Situation -> "situation"
    | UnderWay -> "underWay"
    | WayOn _ -> "wayOn"

/// Each check's YES threshold (both orders), from the tune set of step 1's reads (docs/design/story-arc-step1.md,
/// spikes/phase7/beat_checks_20261217.txt), by the notebook's rule: 0.8 unless a NO is accepted there. One place:
/// at 0.8 one of 2 NO passes (0.84), at 0.9 none, and all 72 YES kept. Situation (10 of 11 NO caught, 67 of 72 YES
/// kept) and under way (2 of 3, 12 of 12): the NO each misses has a YES share of 1.0 and 0.998, past any threshold.
let threshold (check: Check) =
    match check with
    | OnePlace -> 0.9
    | Situation -> 0.8
    | UnderWay -> 0.8
    | WayOn _ -> 1.0

let private question (check: Check) (text: string) =
    match check with
    | OnePlace -> ArcPrompts.onePlaceQuestion text
    | Situation -> ArcPrompts.situationQuestion text
    | UnderWay -> ArcPrompts.underWayQuestion text
    | WayOn _ -> fun _ -> ""

let private failedWords (check: Check) =
    match check with
    | OnePlace -> ArcPrompts.onePlaceFailed
    | Situation -> ArcPrompts.situationFailed
    | UnderWay -> ArcPrompts.underWayFailed
    | WayOn land -> ArcPrompts.wayOnFailed land

/// Whether a part passes a check: YES in both orders at the check's threshold. A failed call passes it (the draft is
/// never held back by a check that could not be asked).
let passes (calls: ArcWriter) (check: Check) (text: string) (ct: CancellationToken) =
    task {
        try
            let! odds = calls.Odds "arccheck" ArcPrompts.checkRule (question check text) ct
            return Odds.allAtLeast (threshold check) [ "YES"; "NO" ] "YES" odds
        with
        | :? OperationCanceledException when ct.IsCancellationRequested -> return raise (OperationCanceledException ct)
        | _ -> return true
    }

let private failures (calls: ArcWriter) (parts: (string * Check * string) list) (ct: CancellationToken) =
    task {
        let! failed =
            parts
            |> inOrder (fun (name, check, text) ->
                task {
                    let! ok =
                        match check with
                        | WayOn _ -> Task.FromResult false
                        | _ -> passes calls check text ct

                    return if ok then None else Some(name, check)
                })

        return List.choose id failed
    }

/// The spine's checked parts: the opening's situation, and each turning point.
let spineParts (arc: Arc) =
    ("the opening's situation", UnderWay, arc.Opening.Situation)
    :: [ for beat in arc.Beats |> List.filter _.Turn do
             let name = $"act {beat.Act}'s turning point ({beat.What})"
             yield name, OnePlace, beat.What
             yield name, Situation, beat.What ]

/// An act's node beats' checked parts.
let nodeParts (beats: Beat list) =
    [ for index, beat in List.indexed beats do
          let name = $"beat {index + 1} ({beat.What})"
          yield name, OnePlace, beat.What
          yield name, Situation, beat.What ]

/// The draft after its checks: a part that fails is redrafted once (the whole call, with the failed question named);
/// the redraft is kept if it passes code's checks, whether or not its parts pass now (no loop). Every check that
/// fired is noted, and whether the redraft fixed it.
let private checkedDraft
    (calls: ArcWriter)
    (parts: 'made -> (string * Check * string) list)
    (redraft: string -> Task<Result<'made, string>>)
    (made: 'made)
    (ct: CancellationToken)
    =
    task {
        let! failed = failures calls (parts made) ct

        for _, check in failed do
            calls.Noted $"{checkName check} fired"

        if failed.IsEmpty then
            return made
        else
            let note =
                "\n\nSOME PARTS OF YOUR LAST DRAFT FAILED A CHECK; WRITE THE WHOLE DRAFT AGAIN WITH THEM FIXED:\n"
                + String.concat "\n" (failed |> List.map (fun (name, check) -> $"- {name}: {failedWords check}"))

            match! redraft note with
            | Error _ ->
                for _, check in failed do
                    calls.Noted $"{checkName check} kept"

                return made
            | Ok remade ->
                let! still = failures calls (parts remade) ct
                let count check (list: (string * Check) list) = list |> List.filter (snd >> (=) check) |> List.length

                for check in failed |> List.map snd |> List.distinct do
                    let fixedCount = max 0 (count check failed - count check still)

                    for _ in 1..fixedCount do
                        calls.Noted $"{checkName check} fixed"

                    for _ in 1 .. (count check failed - fixedCount) do
                        calls.Noted $"{checkName check} kept"

                return remade
    }

/// How much of the answer, over both orders of the lands, puts an event's words in a land left behind before they count as
/// happening there (#365; evals/lands).
let behindFrom = 0.5

/// The share of the answer that puts these words in a land left behind, over both orders of the lands. None: it could not be
/// asked.
let behindShare (calls: ArcWriter) (where: ArcPrompts.Where) (place: string) (what: string) (ct: CancellationToken) =
    task {
        let here = where.Name, where.Places

        let! shares =
            [ where.Behind @ [ here ]; here :: List.rev where.Behind ]
            |> inOrder (fun lands ->
                task {
                    let words = List.truncate lands.Length [ "ONE"; "TWO"; "THREE" ]
                    let! odds = calls.Where (ArcPrompts.landQuestion lands words place what) words ct

                    return
                        odds
                        |> Result.toOption
                        |> Option.map (fun odds ->
                            List.zip words lands
                            |> List.filter (snd >> (<>) here)
                            |> List.sumBy (fun (word, _) -> odds.TryFind word |> Option.defaultValue 0.0))
                })

        return if List.forall Option.isSome shares then Some(shares |> List.choose id |> List.average) else None
    }

/// Whether an event's words happen in a land left behind. An event is never held back by a question that could not be asked.
let private happensBehind (calls: ArcWriter) (where: ArcPrompts.Where) (place: string) (what: string) ct =
    task {
        if where.Behind.IsEmpty then
            return false
        else
            let! share = behindShare calls where place what ct
            return share |> Option.exists (fun share -> share >= behindFrom)
    }

let private placeWords = [ "ONE"; "TWO"; "THREE"; "FOUR"; "FIVE"; "SIX" ]

/// The beat with a place among its needs (#469, docs/design/way-to-event.md): one that has none is asked about, over
/// where the story starts and the cast's places, in both orders. NONE is not taken: the place with the best odds is.
let private placed
    (calls: ArcWriter)
    (world: World)
    (arc: Arc)
    (cast: CastEntry list)
    (ct: CancellationToken)
    (beat: Beat)
    =
    task {
        // The start's name, and what is there.
        let start =
            match StoryArc.tryCast arc.Opening.Place arc with
            | Some entry ->
                match StoryArc.entityOf entry with
                | Some(Location id) when world.Locations.ContainsKey id -> entry.Name, world.Locations[id].Description
                | _ -> entry.Name, entry.Role
            | None -> "", ""

        let places = StoryArc.eventPlaces arc.Opening.Place cast |> List.truncate placeWords.Length

        if (StoryArc.placeNeed cast beat).IsSome || places.IsEmpty then
            return beat, []
        else
            let words = List.truncate places.Length placeWords

            let ask (order: CastEntry list) =
                task {
                    let question = ArcPrompts.whereQuestion arc start cast order words beat.What
                    let! odds = calls.Where question (words @ [ ArcPrompts.whereNone ]) ct

                    return
                        odds
                        |> Result.map (fun found ->
                            [ for word, place in List.zip words order ->
                                  place.Key, found.TryFind word |> Option.defaultValue 0.0 ])
                }

            let! first = ask places
            let! second = ask (List.rev places)

            let best =
                match [ first; second ] |> List.collect (Result.defaultValue []) with
                | [] -> places.Head.Key
                | odds -> odds |> List.groupBy fst |> List.maxBy (snd >> List.sumBy snd) |> fst

            let problems =
                [ first; second ]
                |> List.choose (fun answer ->
                    match answer with
                    | Error error -> Some $"the place of {StoryArc.beatKey beat.Key}: {error}"
                    | Ok _ -> None)
                |> List.distinct

            return
                { beat with
                    Needs = beat.Needs @ [ best ] },
                problems
    }

/// Does the plan of a story in a known land have somebody of a published story (#516)? Whoever lives there is no fault.
let private copies (published: string list) (world: World) (cast: CastEntry list) =
    World.isKnownLand world
    && cast
       |> List.exists (fun entry ->
           (entry.Kind.IsCastPerson || entry.Kind.IsCastCreature)
           && not (world.Residents |> List.exists (fun resident -> Residents.isSame entry.Name resident.Name))
           && published |> List.exists (Residents.isSame entry.Name))

/// The events and routes of an act with a land of its own (#365), its turning point too, as one `ActDetailed`. Its writer has
/// the places of that land only, and a need of anything else is dropped. An event whose words put it in another act's land is a
/// fault of the draft; there after the redraft too, it is left out.
let private writeAct
    (calls: ArcWriter)
    (world: World)
    (pages: Page list)
    (arc: Arc)
    (act: Act)
    (where: ArcPrompts.Where)
    (page: int)
    (ct: CancellationToken)
    =
    task {
        let cast = NextLand.available calls.KnownLands world arc act page
        let planned = StoryArc.turnOf act.Number arc

        let idea =
            planned
            |> Option.map _.What
            |> Option.filter (NextLand.namesElsewhere calls.KnownLands world arc act >> not)

        let prompt = ArcPrompts.actUser world pages arc act where cast idea
        let count = StoryArc.nodesOf world + 1

        let whole =
            { arc with
                Cast = arc.Cast @ List.except arc.Cast cast }

        let checkOf longest count (drafted: ArcDraft.PlacedDetail) =
            let detail: ArcDraft.Detail =
                { Cast = drafted.Cast
                  Beats =
                    drafted.Beats
                    |> List.map (fun beat ->
                        { What = beat.What
                          Lead = beat.Lead
                          Needs = beat.Needs }) }

            StoryArc.ofDetailOf longest count world page act.Number whole detail
            |> Result.map (fun (beats, added) ->
                let cast = NextLand.available calls.KnownLands world { whole with Cast = whole.Cast @ added } act page
                // A place is not needed but given.
                let keys = cast |> List.filter (_.Kind >> (<>) CastPlace) |> List.map _.Key |> Set.ofList

                List.zip beats (List.truncate beats.Length drafted.Beats)
                |> List.mapi (fun index (beat, draft) ->
                    let place =
                        cast
                        |> List.tryFind (fun entry ->
                            entry.Kind = CastPlace && StoryArc.sameName entry.Name draft.Place)

                    { beat with
                        Turn = index = beats.Length - 1
                        Needs =
                            (place |> Option.map _.Key |> Option.toList) @ (beat.Needs |> List.filter keys.Contains) }),
                cast)

        // Its place, when its words do not name it.
        let unnamedPlace (cast: CastEntry list) (beat: Beat) =
            StoryArc.placeNeed cast beat
            |> Option.map _.Name
            |> Option.filter (fun name -> not (StoryArc.repeats (StoryArc.bareName name) beat.What))

        let isStray (cast: CastEntry list) (beat: Beat) =
            (NextLand.strayPlace calls.KnownLands world arc cast beat).IsSome

        let tellsOf (words: string) = NextLand.withoutOnward arc act.Number words <> words

        let parts (made: Beat list * CastEntry list) =
            let beats = fst made

            nodeParts beats
            @ [ match where.Onward, List.tryLast beats with
                | Some onward, Some turn when not (tellsOf turn.What) ->
                    yield $"the turning point ({turn.What})", WayOn onward.Land, turn.What
                | _ -> () ]

        let write = calls.Act count (where.Places |> List.map fst)
        // The turning point is the last.
        let longest index = if index = count - 1 then StoryArc.maxTurn else StoryArc.maxWhat

        let any _ = StoryArc.anyLength
        let drafted note = twiceThen write (checkOf longest count) (checkOf any count) (prompt + note) ct

        // An event whose words happen in another land is asked for again, alone and once; then it is left out.
        let inItsLand (cast: CastEntry list) (beat: Beat) =
            task {
                let place = StoryArc.placeNeed cast beat |> Option.map _.Name |> Option.defaultValue where.Name

                let isAway (beat: Beat) =
                    task {
                        if isStray cast beat then return true else return! happensBehind calls where place beat.What ct
                    }

                match! isAway beat with
                | false -> return Ok beat
                | true ->
                    calls.Noted "elsewhere fired"
                    let again = prompt + ArcPrompts.oneAgain where place beat.What

                    let most = if beat.Turn then StoryArc.maxTurn else StoryArc.maxWhat

                    match! twiceThen (calls.Act 1 [ place ]) (checkOf (fun _ -> most) 1) (checkOf any 1) again ct with
                    | Error _ -> return Error beat
                    | Ok(remade, _) ->
                        let known = cast |> List.map _.Key |> Set.ofList

                        let mended =
                            { beat with
                                What = remade.Head.What
                                Lead = remade.Head.Lead
                                Needs = remade.Head.Needs |> List.filter known.Contains }

                        match! isAway mended with
                        | true ->
                            calls.Noted(if beat.Turn then "elsewhere kept (turning point)" else "elsewhere kept")
                            return Error mended
                        | false ->
                            calls.Noted "elsewhere fixed"
                            return Ok mended
            }

        let! first = drafted ""

        let! made =
            match first with
            // Once, as for the plan.
            | Ok(_, cast) when copies calls.Published world (List.except whole.Cast cast) ->
                task {
                    calls.Noted "published fired"
                    let! again = drafted ""
                    return if again.IsOk then again else first
                }
            | _ -> Task.FromResult first

        match made with
        | Error error -> return Error $"act {act.Number}'s beats: {error}"
        | Ok made ->
            let! beats, cast = checkedDraft calls parts drafted made ct

            let! judged = beats |> inOrder (inItsLand cast)

            let kept = judged |> List.choose Result.toOption

            let left =
                judged
                |> List.choose (function
                    | Error beat -> Some $"left out, in another act's land: {beat.What}"
                    | Ok _ -> None)

            let kept =
                kept
                |> List.map (fun beat ->
                    match unnamedPlace cast beat with
                    | Some name ->
                        { beat with
                            What = ArcPrompts.withPlace name beat.What }
                    | None -> beat)

            match List.rev kept with
            | last :: (_ :: _ as smaller) ->
                // Its writer may have left the way on out twice.
                let last =
                    match where.Onward with
                    | Some onward when not (tellsOf last.What) ->
                        { last with
                            What = ArcPrompts.withWayOn onward last.What }
                    | _ -> last

                // In the place of the planner's, with what it has been through.
                let turn =
                    match planned with
                    | Some held ->
                        { last with
                            Key = held.Key
                            Turn = true
                            Opened = held.Opened
                            Pushed = held.Pushed }
                    | None -> { last with Turn = true }

                // The reviser may have moved one here before the act began.
                let moved =
                    StoryArc.beatsOf act.Number arc
                    |> List.filter (fun beat ->
                        StoryArc.waiting beat
                        && not beat.Turn
                        && (NextLand.strayPlace calls.KnownLands world arc cast beat).IsNone)

                let there = NextLand.onItsMap world arc act

                let! placed =
                    moved @ List.rev smaller @ [ turn ]
                    |> TaskSeq.ofList
                    |> TaskSeq.mapAsync (fun beat ->
                        // By the event's own words (#551), else by the question of #469: over this land's places.
                        match StoryArc.placedByWords there page cast beat |> fst with
                        | beat when (StoryArc.placeNeed cast beat).IsSome -> Task.FromResult(beat, [])
                        | beat ->
                            task {
                                let! asked, problems =
                                    placed
                                        calls
                                        world
                                        arc
                                        cast
                                        ct
                                        { beat with
                                            What = NextLand.withoutOnward arc act.Number beat.What }

                                return { asked with What = beat.What }, problems
                            })
                    |> TaskSeq.toListAsync

                let beats = List.map fst placed
                let sites = cast |> List.map _.Name |> List.distinct
                let keys = beats |> List.map (_.Key >> StoryArc.beatKey)

                // Only the turning point tells of the next land.
                let routesCheck (drafted: ArcDraft.Routes) =
                    { drafted with
                        Beats =
                            drafted.Beats
                            |> List.map (fun beat ->
                                { beat with
                                    Routes = beat.Routes |> List.filter (fun route -> not (tellsOf route.Text)) }) }
                    |> StoryArc.withRoutes cast beats

                // So their writer is not told its name.
                let routesPrompt =
                    let unnamed = NextLand.withoutOnward arc act.Number

                    beats
                    |> List.map (fun beat ->
                        { beat with
                            What = unnamed beat.What
                            Lead = unnamed beat.Lead })
                    |> ArcPrompts.actRoutesUser world pages arc act where cast


                match! twice (calls.Routes keys sites) routesCheck routesPrompt ct with
                | Error error -> return Error $"act {act.Number}'s routes: {error}"
                | Ok beats ->
                    let used =
                        beats |> List.collect (fun beat -> beat.Needs @ List.choose _.Via beat.Routes) |> Set.ofList

                    let added = cast |> List.except arc.Cast |> List.filter (fun entry -> used.Contains entry.Key)

                    return Ok(ActDetailed(act.Number, beats, added), left @ List.collect snd placed)
            | _ -> return Error $"act {act.Number}'s beats: too few of them are in its land"
    }

/// An act's node beats and routes (calls 2 and 3), as one `ActDetailed`. `about`: what a sequel's opening tells the
/// writer in place of the world's state (ArcPrompts.sequelAbout).
let private detailWith
    (about: string option)
    (calls: ArcWriter)
    (world: World)
    (pages: Page list)
    (number: int)
    (page: int)
    (ct: CancellationToken)
    =
    task {
        let world =
            { world with
                Arc = world.Arc |> Option.map (NextLand.settled calls.KnownLands world) }

        let calls = unnamed calls world number
        let whereabouts = NextLand.whereabouts calls.KnownLands world

        match world.Arc |> Option.bind (fun arc -> StoryArc.tryAct number arc |> Option.map (fun act -> arc, act)) with
        | None -> return Error $"there is no act {number}"
        | Some(arc, act) when (whereabouts arc act).IsSome ->
            return! writeAct calls world pages arc act (whereabouts arc act).Value page ct
        | Some(_, act) when act.Land.IsSome -> return Error $"act {number}'s land is not made"
        | Some(arc, act) ->
            let detailPrompt = ArcPrompts.detailUser about world pages arc act
            let detailCheck = StoryArc.ofDetail world page number arc

            let lastCheck =
                StoryArc.ofDetailOf (fun _ -> StoryArc.anyLength) (StoryArc.nodesOf world) world page number arc

            let write = calls.Detail(StoryArc.nodesOf world)
            let! first = twiceThen write detailCheck lastCheck detailPrompt ct

            let! detailed =
                match first with
                | Error error -> Task.FromResult(Error error)
                | Ok made ->
                    task {
                        let! kept =
                            checkedDraft
                                calls
                                (fst >> nodeParts)
                                (fun note -> twiceThen write detailCheck lastCheck (detailPrompt + note) ct)
                                made
                                ct

                        return Ok kept
                    }

            match detailed with
            | Error error -> return Error $"act {number}'s beats: {error}"
            | Ok(nodes, added) ->
                let planned = arc.Cast @ added

                // First by the event's own words (#551), over the plan's places and the world's. Two events may share a new entry.
                let drafted, told =
                    nodes @ (StoryArc.turnOf number arc |> Option.filter StoryArc.waiting |> Option.toList)
                    |> List.mapFold
                        (fun told beat ->
                            let beat, more = StoryArc.placedByWords world page (planned @ told) beat
                            beat, told @ more)
                        []

                let added = added @ told
                let cast = planned @ told

                // Act 1 only: the question speaks of where the party starts.
                let! withPlaces =
                    drafted
                    |> TaskSeq.ofList
                    |> TaskSeq.mapAsync (fun beat ->
                        if number = 1 && (StoryArc.placeNeed cast beat).IsNone then
                            placed calls world arc planned ct beat
                        else
                            Task.FromResult(beat, []))
                    |> TaskSeq.toListAsync

                let beats = List.map fst withPlaces
                let placeProblems = List.collect snd withPlaces

                let keys = beats |> List.map (_.Key >> StoryArc.beatKey)
                // A place and a thing may share a name.
                let sites = cast |> List.map _.Name |> List.distinct

                let shown =
                    { arc with
                        Cast = cast
                        Beats = arc.Beats @ nodes }

                let prompt = ArcPrompts.routesUser about world pages shown beats

                let! routed = twice (calls.Routes keys sites) (StoryArc.withRoutes cast beats) prompt ct

                match routed with
                | Error error -> return Error $"act {number}'s routes: {error}"
                | Ok beats -> return Ok(ActDetailed(number, beats, added), placeProblems)
    }

let detailAct (calls: ArcWriter) = detailWith None calls

/// The arc's events for a story that starts (or, with no arc yet, stands) at `start` (§6): the spine as
/// `ArcDrafted`, then act 1 in detail, then the writer's hub answers for places already here (#508). A failed spine is
/// an error (the story goes on without an arc, and it is asked for after the next turn page); a failed detail keeps the
/// spine (the detail is asked for after the next page).
/// `about` as for `detailWith`.
let draftWith
    (about: string option)
    (calls: ArcWriter)
    (world: World)
    (pages: Page list)
    (start: LocationId)
    (page: int)
    (ct: CancellationToken)
    =
    task {
        // The opening's arc is written outside the plot step: its calls are the DM's too (#238).
        use _draft = Telemetry.spoilerSpan "arcdraft"

        match World.tryLocation start world with
        | None -> return Error "the start place is not in the world"
        | Some place ->
            // The lands of the later acts (#365). The planner is told that there are some, and no more.
            let lands = if about.IsNone then NextLand.drawn calls.KnownLands world start else []

            let spinePrompt =
                ArcPrompts.spineUser about world pages place
                + (match World.regionOf start world with
                   | Some home when not lands.IsEmpty -> ArcPrompts.landsNote home.Name
                   | _ -> "")

            // The turning points are written again by the writer of each act: only the opening is checked.
            let parts = if lands.IsEmpty then spineParts else spineParts >> List.truncate 1
            let spineCheck = StoryArc.ofSpine world start page
            let planner = unnamed calls world 1

            let drawn () =
                task {
                    match! twice planner.Spine spineCheck spinePrompt ct with
                    | Error error -> return Error error
                    | Ok made ->
                        let! kept =
                            checkedDraft
                                calls
                                parts
                                (fun note -> twice planner.Spine spineCheck (spinePrompt + note) ct)
                                made
                                ct

                        return Ok kept
                }

            let! first = drawn ()

            let! spine =
                match first with
                | Ok arc when copies calls.Published world arc.Cast ->
                    task {
                        // Once, and the writer is not told why: the name would call the published story up again.
                        calls.Noted "published fired"
                        let! again = drawn ()
                        return if again.IsOk then again else first
                    }
                | _ -> Task.FromResult first

            match spine with
            | Error error -> return Error $"the spine: {error}"
            | Ok arc ->
                let arc =
                    { arc with
                        Acts =
                            arc.Acts
                            |> List.map (fun act ->
                                { act with
                                    Land = lands |> List.tryItem (act.Number - 2) }) }

                let drafted = Evolve.fold world [ ArcDrafted arc ]
                let! detail = detailWith about calls drafted pages 1 page ct

                match detail with
                | Ok(ActDetailed(number, beats, added), problems) ->
                    let problem =
                        match problems with
                        | [] -> None
                        | some -> Some(String.concat "; " some)

                    // Extras the writer named that nothing uses are dropped (StoryArc.unused).
                    let unused = StoryArc.unused (Evolve.fold drafted [ ActDetailed(number, beats, added) ]).Arc.Value
                    let keep (entry: CastEntry) = not (unused.Contains entry.Key) || StoryArc.askedFor world entry

                    let cast = arc.Cast |> List.filter keep
                    let added = added |> List.filter keep

                    return
                        Ok(
                            [ ArcDrafted { arc with Cast = cast }
                              ActDetailed(number, beats, added)
                              yield! StoryArc.hubsHeld world (cast @ added) ],
                            problem
                        )
                | Ok(detailed, _) ->
                    return Ok([ ArcDrafted arc; detailed; yield! StoryArc.hubsHeld world arc.Cast ], None)
                | Error error -> return Ok([ ArcDrafted arc; yield! StoryArc.hubsHeld world arc.Cast ], Some error)
    }

let draft (calls: ArcWriter) = draftWith None calls

/// The finished book's kinds of threat (#223): each that gets a YES in either order, since a kind too many costs nothing.
/// A question with no answer is a NO.
let private oldThreats (calls: ArcWriter) (finished: Arc) (ct: CancellationToken) =
    task {
        let! asked =
            Sequel.threats
            |> inOrder (fun threat ->
                task {
                    let! odds =
                        calls.Odds "threatcheck" ArcPrompts.threatRule (ArcPrompts.threatQuestion finished threat) ct

                    let yes (order: Map<string, float> option) = Odds.allAtLeast 0.5 [ "YES"; "NO" ] "YES" [ order ]

                    return if List.exists yes odds then Some threat else None
                })

        return List.choose id asked
    }

/// The kind of trouble of a new story in a world where stories have been told (#482), picked by `seed`; None when none
/// has been.
let pickTrouble (calls: ArcWriter) (seed: uint64) (told: Sequel.Told) (ct: CancellationToken) : Task<Event option> =
    task {
        if told = Sequel.noneTold then
            return None
        else
            // The questions hold earlier stories' arcs, and the pick is the DM's: a spoiler on the DM screen (#238).
            use span = Telemetry.spoilerSpan "troublepick"
            let! asked = told.Unknown |> inOrder (fun arc -> oldThreats calls arc ct)
            let trouble, earlier = Sequel.pickTrouble seed (List.concat asked @ told.Known)
            span.Tag("rpggen.old_threats", String.concat "; " earlier)
            span.Tag("rpggen.picks", trouble)
            return Some(TroublePicked(trouble, earlier))
    }

/// A sequel ready for its opening (#223, docs/design/sequel-books.md §9): what code picks for the story by `seed`, and the
/// party at the new place it starts at (Sequel.wayside when no place offered would do).
let beginSequel (calls: ArcWriter) (seed: uint64) (sequel: Sequel.Sequel) (ct: CancellationToken) =
    task {
        // The questions hold the finished arc and the picks are the DM's: a spoiler on the DM screen (#238).
        use span = Telemetry.spoilerSpan "sequelpicks"
        let! old = oldThreats calls sequel.Finished ct
        let picks = Sequel.pick seed old sequel

        let! place =
            twice
                calls.Places
                (fun offered -> Sequel.choosePlace seed sequel offered.Places)
                (ArcPrompts.newPlacesUser sequel.World)
                ct

        span.Tag("rpggen.old_threats", String.concat "; " picks.Earlier)
        span.Tag("rpggen.picks", $"{picks.Threat}; {picks.Stake}")
        place |> Result.mapError (fun problem -> span.Tag("rpggen.place_problem", problem)) |> ignore
        return picks, Sequel.startingAt (place |> Result.defaultWith (fun _ -> Sequel.wayside sequel)) sequel
    }

/// `calls` with every draft held to a sequel's picks (Sequel.heldSpine, heldDetail), and a plan whose dangers sound like the
/// finished book's sent back once (Sequel.echoes).
let holding (picks: Sequel.Picks) (sequel: Sequel.Sequel) (calls: ArcWriter) : ArcWriter =
    let held hold (drafted: Task<Result<'draft, string>>) =
        task {
            let! draft = drafted
            return Result.map hold draft
        }

    { calls with
        Spine =
            fun prompt ct ->
                let write prompt = calls.Spine prompt ct |> held (Sequel.heldSpine picks sequel)

                task {
                    let! first = write prompt

                    match first |> Result.map (Sequel.echoes picks sequel) with
                    | Error _
                    | Ok [] -> return first
                    | Ok echoes ->
                        let! second = write (prompt + ArcPrompts.echoNote echoes)

                        let isBetter =
                            match second with
                            | Ok spine -> (Sequel.echoes picks sequel spine).Length < echoes.Length
                            | Error _ -> false

                        calls.Noted(if isBetter then "echo fixed" else "echo kept")
                        return if isBetter then second else first
                }
        Detail = fun nodes prompt ct -> calls.Detail nodes prompt ct |> held (Sequel.heldDetail picks sequel) }

/// The people of the arc's opening who are in the world already but somewhere else (a sequel's, #223), brought to where
/// the story starts, and no longer hidden.
let private openingArrivals (world: World) (arc: Arc) : Event list =
    arc.Opening.Present
    |> List.choose (fun key -> StoryArc.tryCast key arc |> Option.bind StoryArc.entityOf)
    |> List.distinct
    |> List.collect (fun entity ->
        match entity with
        | Character id ->
            [ match World.tryCharacter id world with
              | Some who when who.Life = Alive && not (World.isAway world who) ->
                  if who.Location <> world.PartyLocation then
                      CharacterMoved(id, world.PartyLocation)

                  if who.Tags.Contains "hidden" then
                      TagRemoved(entity, "hidden")
              | _ -> () ]
        | _ -> [])

/// The people of the arc's opening, made where the story starts (§6), and their binds: the ops are decided like the
/// setup's. Cast people already in the world are only brought there.
let openingPeople (world: World) : Event list =
    match world.Arc with
    | None -> []
    | Some arc ->
        let entries =
            arc.Opening.Present
            |> List.choose (fun key -> StoryArc.tryCast key arc)
            |> List.filter (fun entry -> entry.Bound.IsNone && StoryArc.canAct entry.Kind)

        if entries.IsEmpty then
            openingArrivals world arc
        else
            let events = CastMade.made 11UL world entries
            let after = Evolve.fold world events
            events @ StoryArc.bind after 0 events @ openingArrivals world arc

/// The aim's unsited route entries, and the places of the events (#469), made or
/// picked now (Ryan, 17 Dec: "Site clues at once"), with their binds: an
/// entry whose namesake is in the world is bound to it; a person or thing is made where the party is, a place with an
/// exit from it. Decided like the setup's ops. Page `page`.
let siteRoutes (world: World) (page: int) : Event list =
    // What the events of an act with a land of its own need is made there (#365).
    let there =
        world.Arc
        |> Option.bind StoryArc.current
        |> Option.map (NextLand.peopled world page)
        |> Option.defaultValue []

    let world = Evolve.fold world there
    let entries = StoryArc.unsited world @ StoryArc.unmadePlaces world |> List.distinctBy _.Key

    let picked =
        entries
        |> List.choose (fun entry -> StoryArc.namesake world entry |> Option.map (fun entity -> entry, entity))

    let made =
        entries
        |> List.filter (fun entry -> not (picked |> List.exists (fun (held, _) -> held.Key = entry.Key)))

    let created = CastMade.made (uint64 (13 + page)) world made

    let pickedBinds =
        picked
        |> List.collect (fun (entry, entity) ->
            CastBound(entry.Key, entity, page)
            :: (match entity with
                | Location place -> StoryArc.choices world entry place
                | _ -> []))

    let afterMade = Evolve.fold world created
    there @ pickedBinds @ created @ StoryArc.bind afterMade page created

/// What the arc's part of the plot step asks the model: the side questions (an agent name, a rule and the question
/// for an option order, answered YES or not by the notebook's rule) and the arc writer.
type Calls =
    {
        Ask: string -> string -> (string list -> string) -> Task<bool>
        /// The same, answered YES only when the model is sure (#469: "are the heroes there?").
        Sure: string -> string -> (string list -> string) -> Task<bool>
        Writer: ArcWriter
    }

let private holderName (world: World) (hook: Hook) =
    match hook.Holder with
    | ContactPerson id -> world.Characters[id].Name
    | ContactPlace id -> world.Locations[id].Name

/// Which of several jobs did the party take on `page`? None: none, or no clear answer. `read`: the page before it.
let private which ask (shown: World) (read: string) (page: Page) (hooks: Hook list) =
    task {
        let words = ArcPrompts.chosenWords hooks.Length
        let jobs = hooks |> List.map (fun hook -> hook.Title, hook.Goal, holderName shown hook)
        let! odds = ask words (ArcPrompts.chosenQuestion jobs read page.Input page.Beat)

        return
            Odds.verdict Notebook.threshold words odds
            |> Option.bind (fun word ->
                List.zip (List.truncate hooks.Length words) hooks |> List.tryFind (fst >> (=) word))
            |> Option.map snd
    }

/// The job the party took on `page`, of those that were in its note (`shown`: the world before the page): one is asked about
/// alone, several in one question. `waits`: those that may be meant (`JobOffer.mayBeTaken`). `world`: after the page; `read`: the page before it.
let taking
    (waits: Hook -> bool)
    (ask: string -> string -> (string list -> string) -> Task<bool>)
    (choose: string list -> (string list -> string) -> Task<Map<string, float> option list>)
    (shown: World)
    (world: World)
    (read: string)
    (page: Page)
    =
    task {
        let! agreed =
            // Told on an earlier page: nobody agrees to what they have not read yet.
            let here = SideQuests.known shown page.Number |> List.filter waits

            match here @ JobOffer.answeredAway shown page.Number page.Input |> List.truncate SideQuests.maxOffered with
            | [] -> Task.FromResult None
            | [ hook ] ->
                task {
                    let question =
                        ArcPrompts.takenQuestion hook.Title hook.Goal (holderName shown hook) page.Input page.Beat

                    let! yes = ask "takencheck" ArcPrompts.takenRule question
                    return if yes then Some hook else None
                }
            | hooks -> which choose shown read page hooks

        return agreed |> Option.map (SideQuests.take world page.Number) |> Option.defaultValue []
    }

/// The jobs of the town the party is in, from the rows that suit its land.
let private deal ask (world: World) (page: int) =
    task {
        let town = world.Locations[world.PartyLocation]

        let! lands =
            LandPrompts.lands
            |> inOrder (fun land ->
                task {
                    let! isThere =
                        ask "landcheck" LandPrompts.rule (LandPrompts.question town.Name town.Description land)

                    return if isThere then Some land else None
                })

        return JobDeal.dealt world page (lands |> List.choose id |> Set.ofList)
    }

let private turnPage (pages: Page list) = (List.last pages).Number > 0 && not (Aftermath.outsidePlot pages)

/// The most pages of a stay that are read for an event that has happened already.
let private stayPages = 8

/// The pages since the party came to where it stands, the one that brought them and the opening included, and whether
/// they had stood here before that and gone away.
let private stay (pages: Page list) : Page list * bool =
    let places =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail
        |> List.map _.PartyLocation

    let here = List.last places
    let since = places |> List.rev |> List.takeWhile ((=) here) |> List.length
    let before = List.truncate (places.Length - since) places
    List.skip (places.Length - since) pages, List.contains here before

/// The event that waits where the party stands, after a turn page (#469, docs/design/event-given-once.md): when the page
/// has the heroes at the place and no page of their stay tells it already, the next page may be given it. Nothing is
/// asked after a page that was given one: one event a page, and never one on the heels of another. While a person it
/// needs is elsewhere it waits, until the party comes back and finds them still gone. `world`: after `pages`.
let arrival (calls: Calls) (world: World) (pages: Page list) : Task<Event list> =
    task {
        let last = List.last pages

        // The first here that waits for nobody: one that does must not hold the others back.
        let here =
            let beats = StoryArc.atParty world

            beats
            |> List.tryFind (StoryArc.awaited world pages >> List.isEmpty)
            |> Option.orElse (List.tryHead beats)

        match world.Arc, here with
        | Some arc, Some beat when
            world.Combat.IsNone
            && not (Dangers.holds pages world)
            && not (last.Events |> List.exists _.IsBeatGiven)
            ->
            let place = world.Locations[world.PartyLocation].Name

            let! there =
                calls.Sure
                    "eventcheck"
                    ArrivalPrompts.rule
                    (ArrivalPrompts.thereQuestion place last.Input last.Narration)

            if not there then
                return []
            else
                let here, returned = stay pages
                let read = here |> List.skip (max 0 (here.Length - stayPages))

                let! already =
                    calls.Sure
                        "eventcheck"
                        ArrivalPrompts.shownRule
                        (ArrivalPrompts.shownQuestion
                            beat.What
                            (read |> List.map _.Input |> List.filter ((<>) "") |> String.concat " ")
                            (read |> List.map _.Narration |> String.concat "\n\n"))

                if already then
                    return StoryArc.reached arc last.Number beat
                elif returned || (StoryArc.awaited world pages beat).IsEmpty then
                    return [ BeatDue(beat.Key, last.Number) ]
                else
                    return []
        | _ -> return []
    }

/// The last act's moment, read once for whether it leaves the story's question open, and written again when it settles it
/// (docs/design/deed-turns.md). A new sentence that settles it too is not kept: a deed ends the act either way.
let weigh (calls: ArcWriter) (world: World) (page: int) (ct: CancellationToken) : Task<Event list> =
    task {
        match StoryArc.unweighed world page with
        | None -> return []
        | Some(arc, beat) ->
            let settles (what: string) =
                calls.Odds "opencheck" ArcPrompts.openRule (ArcPrompts.openQuestion arc.Ending what) ct

            let! odds = settles beat.What

            if odds.IsEmpty || odds |> List.contains None then
                // Not asked, so not read.
                return []
            elif not (Odds.allAtLeast 0.8 [ "YES"; "NO" ] "YES" odds) then
                return [ MomentWeighed(beat.Key, None, page) ]
            else
                let! drafted = calls.Reword (ArcPrompts.rewordUser arc.Ending beat.What) ct

                match drafted |> Result.map (_.What.Trim()) with
                | Ok what when
                    (StoryArc.refusal world (Drift page) (RewordBeat(beat.Key, what))).IsNone
                    && (StoryArc.lineProblems "the moment" StoryArc.maxLine what).IsEmpty
                    ->
                    let! again = settles what

                    let isOpen = not (List.contains None again) && not (Odds.allAtLeast 0.8 [ "YES"; "NO" ] "YES" again)

                    calls.Noted(if isOpen then "openEnd fixed" else "openEnd kept")
                    return [ MomentWeighed(beat.Key, (if isOpen then Some what else None), page) ]
                | _ ->
                    calls.Noted "openEnd kept"
                    return [ MomentWeighed(beat.Key, None, page) ]
    }

/// The arc's events after the last of `pages`, before the notebook moves (§7, steps 1 to 3): the arc drafted if
/// there is none yet (after a turn page), cast bound, places judged, the beat question, the act's end, the book closed,
/// lost beats, the current act detailed if it is not, and another turning point for one that is lost. The problems of failed calls are returned for the log.
let before (calls: Calls) (pages: Page list) (ct: CancellationToken) : Task<Event list * string list> =
    task {
        match List.tryLast pages with
        | None -> return [], []
        | Some last ->
            let world = Evolve.ofPages pages
            let shown = Evolve.ofPages (List.truncate (pages.Length - 1) pages)
            let turnPage = turnPage pages

            let! drafted, draftProblems =
                if world.Arc.IsNone && turnPage then
                    task {
                        let! result = draft calls.Writer world pages world.PartyLocation last.Number ct

                        return
                            match result with
                            | Ok(events, problem) -> events, Option.toList problem
                            | Error error -> [], [ error ]
                    }
                else
                    Task.FromResult([], [])

            let world = Evolve.fold world drafted
            let bound = StoryArc.bind world last.Number last.Events
            let world = Evolve.fold world bound

            let! judged =
                StoryArc.unjudged world.Judged world last.Events
                |> inOrder (fun place ->
                    task {
                        let location = world.Locations[place]
                        let! safe = calls.Ask "safecheck" ArcPrompts.safeRule (ArcPrompts.safeQuestion location)
                        return PlaceJudged(place, safe)
                    })

            let! hubs =
                StoryArc.unjudged world.Hubs world last.Events
                |> inOrder (fun place ->
                    task {
                        let location = world.Locations[place]
                        let question = ArcPrompts.hubQuestion location.Name location.Description
                        let! hub = calls.Ask "hubcheck" ArcPrompts.hubRule question
                        return HubJudged(place, hub)
                    })

            let judged = judged @ hubs
            let world = Evolve.fold world judged
            let beforeEvents = world

            let! reached =
                // A page that was given an event (#469) had that as the story's turn.
                match shown.Arc, StoryArc.nextTurn shown with
                | Some arc, Some beat when
                    turnPage && not (last.Events |> List.exists _.IsBeatGiven) && not (StoryArc.waitsAtPlace shown beat)
                    ->
                    task {
                        let! happened =
                            calls.Ask
                                "beatcheck"
                                ArcPrompts.beatRule
                                (ArcPrompts.beatQuestion beat last.Input last.Beat)

                        return
                            match World.servedSide shown with
                            | _ when not happened -> []
                            | Some side -> SideQuests.reached side last.Number beat
                            | None -> StoryArc.reached arc last.Number beat
                    }
                | _ -> Task.FromResult []

            let world = Evolve.fold world reached

            // Before the event that waits is looked for: they may stand in a part of its place (#560).
            let! parts =
                match (if turnPage then StoryArc.mayHoldParty world pages else None) with
                | None -> Task.FromResult []
                | Some(wholes, made) ->
                    wholes
                    |> inOrder (fun whole ->
                        task {
                            let place = world.Locations[world.PartyLocation]
                            let whole = world.Locations[whole]

                            let! isPart =
                                calls.Sure
                                    "withincheck"
                                    ArrivalPrompts.withinRule
                                    (ArrivalPrompts.withinQuestion whole.Name place made.Beat)

                            return PartJudged(place.Id, whole.Id, isPart)
                        })

            let world = Evolve.fold world parts

            let! arrived = if turnPage then arrival calls world pages else Task.FromResult []

            let world = Evolve.fold world arrived

            // The fight there whose end no page has read.
            let fought = if turnPage then Deeds.unread pages else []
            let world = Evolve.fold world fought

            // An earlier act's great moment that the heroes have left, or one with nothing left to act on (docs/design/deed-turns.md).
            let without = if turnPage then Deeds.without world last.Number else []
            let world = Evolve.fold world without
            let paid = Xp.turningPointXp beforeEvents (reached @ arrived @ fought @ without)
            let world = Evolve.fold world paid

            // Never on a page that could not end the story (#569): a journey by itself, or one that leaves a fight on.
            let closed =
                if turnPage && StoryArc.mayClose shown world && not (last.Events |> List.exists _.IsRoadTaken) then
                    [ BookClosed last.Number ]
                else
                    []

            let world = Evolve.fold world closed
            let lost = StoryArc.lost world |> List.map (fun beat -> BeatGone(beat.Key, last.Number))

            let world = Evolve.fold world lost
            let ended = if turnPage then NewTurn.ended world last.Number else []
            let world = Evolve.fold world ended
            // A campaign file's big event that nobody has taken over (#515), before its act is stuck for good.
            let turnPages = pages |> List.filter _.Round.IsNone |> List.map _.Number
            let regained = if turnPage then NewTurn.takenOver world turnPages else []
            let world = Evolve.fold world regained

            let! detailed, detailProblems =
                match world.Arc |> Option.bind StoryArc.current with
                | Some act when not act.Detailed && drafted.IsEmpty ->
                    task {
                        // The act's own land (#365), made before its events are written, and the road there if this page told of it.
                        let opened = NextLand.opened calls.Writer.KnownLands pages world act
                        let world = Evolve.fold world opened
                        let told = NextLand.wayTold world act last.Narration
                        let world = Evolve.fold world told
                        let! result = detailAct calls.Writer world pages act.Number last.Number ct

                        return
                            match result with
                            | Ok(event, problems) ->
                                let peopled = NextLand.peopled (Evolve.fold world [ event ]) last.Number act
                                opened @ told @ [ event ] @ peopled, problems
                            | Error error -> opened @ told, [ error ]
                    }
                | _ -> Task.FromResult([], [])

            let world = Evolve.fold world detailed
            let turned = NewTurn.after world
            let world = Evolve.fold world turned

            let! weighed = if turnPage then weigh calls.Writer world last.Number ct else Task.FromResult []
            let world = Evolve.fold world weighed

            // A way that waited for one of these events (#567).
            let unshut = ShutWays.opened world
            let world = Evolve.fold world unshut

            // The side quests that code settles or ends, then whose page this was (#272). Nothing without a side quest.
            let settled = SideQuests.after world last.Number
            let world = Evolve.fold world settled

            let! taken =
                if turnPage then
                    let read = pages |> List.rev |> List.tryItem 1 |> Option.map _.Narration |> Option.defaultValue ""

                    let waits = JobOffer.mayBeTaken (List.truncate (pages.Length - 1) pages) last.Input

                    taking
                        waits
                        calls.Ask
                        (fun words question -> calls.Writer.Which words question ct)
                        shown
                        world
                        read
                        last
                else
                    Task.FromResult []

            let world = Evolve.fold world taken

            let! seeded =
                if JobDeal.isWanted world last.Number then deal calls.Ask world last.Number else Task.FromResult []

            let events =
                drafted
                @ bound
                @ judged
                @ reached
                @ parts
                @ arrived
                @ fought
                @ without
                @ paid
                @ closed
                @ lost
                @ ended
                @ regained
                @ detailed
                @ turned
                @ weighed
                @ unshut
                @ settled
                @ taken
                @ seeded

            let served =
                if turnPage && not world.Sides.IsEmpty then
                    let known =
                        List.truncate (pages.Length - 1) pages
                        @ [ { last with
                                Arced = Some((last.Arced |> Option.defaultValue []) @ events) } ]

                    let before = (Evolve.ofPages known).Serving

                    let story =
                        match StoryArc.serves known with
                        | StoryArc.Serves story -> story
                        // The question that chooses comes with slice 4 (#272): until then the story of the page before,
                        // else the first side quest here.
                        | StoryArc.Unsure several when List.contains before several -> before
                        | StoryArc.Unsure several -> List.head several

                    if story = before then [] else [ QuestServed(story, last.Number) ]
                else
                    []

            return events @ served, draftProblems @ detailProblems
    }

/// The arc's part after the notebook moved (§7, steps 3 and 5): the aim opened when its secret was earned or the push
/// brought it to the party, then the notebook fed from the arc (the aim's secret, the front's clock, the aim's clues
/// anywhere after drift). `pages`: with this step's arc events on the last page; `notebook`: as `advance` left it.
let after (pages: Page list) (notebook: DmNotebook) : Event list * DmNotebook =
    match List.rev pages with
    | [] -> [], notebook
    | last :: earlier ->
        // The moved notebook on the last page, so a clue found on it counts as progress (drift, comesHome).
        let last = { last with Plotted = Some notebook }
        let pages = List.rev (last :: earlier)
        let world = Evolve.ofPages pages
        let turnPage = turnPage pages

        if world.Arc.IsNone || not (turnPage || last.Number = 0) then
            [], notebook
        else
            let drift = StoryArc.drift pages
            // The push, outside safe places only (§7, Ryan 17 Dec), and never while `waits`. At least, not
            // exactly: a side quest can take the page that made the count. A beat is pushed once (`pushedHome`).
            let outside = not (StoryArc.waits world)
            let home = turnPage && outside && drift >= 2 * StoryArc.driftAfter

            let opened =
                StoryArc.toOpen world (home && not (StoryArc.aim world |> Option.exists (StoryArc.waitsAtPlace world)))
                |> Option.map (fun beat -> BeatOpened(beat.Key, last.Number))
                |> Option.toList

            // The push brings the aim to the party (§7), opened before or now: its line no longer waits for its cast. Also
            // an opened beat that has waited `openWait` pages for its cast (StoryArc.comesHome).
            // An event that waits at a place is never pushed at the party (#469).
            // Nor is one that has been told and waits for a deed.
            let pushable (beat: Beat) =
                StoryArc.waiting beat && beat.Pushed.IsNone && not (StoryArc.waitsAtPlace world beat)

            let pushedHome =
                match home, StoryArc.aim world with
                | true, Some beat when pushable beat -> [ BeatPushed(beat.Key, last.Number) ]
                | _ ->
                    StoryArc.comesHome pages
                    |> Option.filter pushable
                    |> Option.map (fun beat -> BeatPushed(beat.Key, last.Number))
                    |> Option.toList

            let opened = opened @ pushedHome
            let world = Evolve.fold world opened
            // The aim's clue routes sited at once (Ryan, 17 Dec), before the notebook is fed, so its secret can enter.
            let sited = siteRoutes world last.Number
            let opened = opened @ sited
            let world = Evolve.fold world sited
            let fed = StoryArc.feed world (outside && drift >= StoryArc.driftAfter) notebook

            let pushed =
                match home, StoryArc.aim world with
                | true, Some beat when not pushedHome.IsEmpty ->
                    { fed with
                        Pending = fed.Pending @ [ Complication(Some beat.What) ] }
                | _ -> fed

            // An event at its place that has happened on this page (#469): the party has the way to the next one, whether or
            // not the page showed it. An act's great moment gives it as the act ends: it leads into the next one.
            let led =
                Evolve.pageEvents last
                |> List.tryPick (fun event ->
                    match world.Arc, event with
                    | Some arc, BeatReached(key, _) when world.Moment.IsNone ->
                        StoryArc.tryBeat key arc |> Option.filter (StoryArc.placeOf arc >> Option.isSome)
                    | Some arc, ActEnded(number, _) ->
                        StoryArc.turnOf number arc |> Option.filter (StoryArc.placeOf arc >> Option.isSome)
                    | _ -> None)
                |> Option.bind (StoryArc.nextFrom world)
                |> Option.map (fun next -> Notebook.earn last.Number next.Lead pushed)
                |> Option.defaultValue pushed

            opened, led

/// The words a reviser may use for this world and trigger (§8).
let reviseIds (world: World) (cause: Revision) : Schema.ReviseIds option =
    world.Arc
    |> Option.map (fun arc ->
        let currentNumber = StoryArc.current arc |> Option.map _.Number |> Option.defaultValue arc.Acts.Length

        let future = arc.Beats |> List.filter (fun beat -> StoryArc.waiting beat && beat.Act >= currentNumber)
        // A campaign file's lost beat may be given to somebody else (#515).
        let regained =
            match cause with
            | BeatLost key when StoryArc.fromFile arc -> StoryArc.tryBeat key arc |> Option.toList
            | _ -> []

        let cast = arc.Cast |> List.map _.Key
        let castEntities = arc.Cast |> List.choose StoryArc.entityOf |> Set.ofList

        let worldIds =
            [ yield!
                  world.Characters.Values
                  |> Seq.filter (fun character ->
                      character.Kind = NonPlayer
                      && character.Life <> Dead
                      && not (World.isAway world character)
                      && not (castEntities.Contains(Character character.Id)))
                  |> Seq.map (fun character -> Id.character character.Id)
              yield!
                  world.Locations.Values
                  |> Seq.filter (fun place -> not (castEntities.Contains(Location place.Id)))
                  |> Seq.map (fun place -> Id.location place.Id)
              yield!
                  world.Items.Values
                  |> Seq.filter (fun item ->
                      not (item.Tags.Contains "destroyed")
                      && not (castEntities.Contains(Item item.Id))
                      && item.Holder = InLocation world.PartyLocation)
                  |> Seq.map (fun item -> Id.item item.Id) ]

        { Beats = future @ regained |> List.map (_.Key >> StoryArc.beatKey)
          Open = (if StoryArc.fromFile arc then regained else future) |> List.map (_.Key >> StoryArc.beatKey)
          Nodes = future |> List.filter (fun beat -> not beat.Turn) |> List.map (_.Key >> StoryArc.beatKey)
          Cast = cast |> List.map StoryArc.castKey
          Unbound = arc.Cast |> List.filter _.Bound.IsNone |> List.map (_.Key >> StoryArc.castKey)
          World = worldIds
          Acts = arc.Acts |> List.map _.Number |> List.filter (fun number -> number >= currentNumber)
          ActBreak = cause.IsActBreak })

/// The revision code calls for after the last of `pages` (§8; an act break when this step ended an act), made by the
/// reviser and kept by Core. Returns the kept edits as events, and a problem for the log when the call failed.
let revise (calls: ArcWriter) (pages: Page list) (actEnded: int option) (ct: CancellationToken) =
    task {
        let world = Evolve.ofPages pages

        let cause =
            match actEnded with
            // Never for a campaign file: its acts to come stand as they are written (#576).
            | Some number when not (world.Arc |> Option.exists StoryArc.fromFile) -> Some(ActBreak number)
            | _ -> StoryArc.missedBreak pages |> Option.orElseWith (fun () -> StoryArc.trigger pages)

        match List.tryLast pages, cause with
        | Some last, Some cause ->
            match world.Arc, reviseIds world cause with
            | Some arc, Some ids ->
                let calls =
                    StoryArc.current arc
                    |> Option.map (fun act -> unnamed calls world act.Number)
                    |> Option.defaultValue calls

                let! drafted = calls.Revise ids (ArcPrompts.reviseUser world pages arc cause) ct

                // Asked is answered (`StoryArc.answered`), whatever is kept: a draft Core refuses is not asked for again
                // on the next page.
                let asked = ArcRevised(cause, last.Number)

                match drafted with
                | Error error -> return [ asked ], Some $"the reviser ({error})"
                | Ok revision ->
                    let edits =
                        StoryArc.editsOf world last.Number revision |> NextLand.withoutStrays calls.KnownLands world

                    let kept, _ = StoryArc.kept world cause edits
                    return asked :: (kept |> List.map (fun edit -> ArcEdited(edit, cause))), None
            | _ -> return [], None
        | _ -> return [], None
    }
