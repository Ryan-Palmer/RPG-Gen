/// The story arc's steps (#211, docs/design/story-arc.md §6 to §8): the arc writer's calls before the opening and
/// at act breaks, and the arc's part of the plot step after each page. Code decides when each call is made and checks
/// every draft (StoryArc); the model writes words and answers narrow questions.
module RPGGen.Engine.ArcStep

open System
open System.Threading
open System.Threading.Tasks
open FsToolkit.ErrorHandling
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
        /// The act's node beats (StoryArc.nodesOf), and the shapes one of them may be written for (#275).
        Detail: int -> Shapes.Shape list -> string -> CancellationToken -> Task<Result<ArcDraft.Detail, string>>
        /// The beat keys and the sites (cast names) the routes may use.
        Routes: string list -> string list -> string -> CancellationToken -> Task<Result<ArcDraft.Routes, string>>
        Revise: Schema.ReviseIds -> string -> CancellationToken -> Task<Result<ArcDraft.Revision, string>>
        /// Jobs for the hub the party is in, held by one of these ids. None: no place is asked whether it is a hub, and
        /// no job is written (#272: play has none until slice 4, when this is no longer an option).
        Hooks: (string list -> string -> CancellationToken -> Task<Result<SideDraft.Hooks, string>>) option
        /// A yes/no question on the draft (the agent's name, the rule, the question for an option order): the odds in
        /// each order (QuestionPrompts.yesNoOrders).
        Odds: string -> string -> (string list -> string) -> CancellationToken -> Task<Map<string, float> option list>
        /// What the draft's checks did, one word line each ("onePlace fired", "onePlace fixed", "onePlace kept"), for
        /// the spike and the trace.
        Noted: string -> unit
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

/// The arc writer's calls against the model, without the jobs' (`hookWriter`).
let writer (engine: Engine) : ArcWriter =
    { Places = fun prompt ct -> run<ArcDraft.NewPlaces> engine "places" Schema.newPlaces prompt ct
      Spine = fun prompt ct -> run<ArcDraft.Spine> engine "spine" Schema.arcSpine prompt ct
      Detail =
        fun nodes shapes prompt ct -> run<ArcDraft.Detail> engine "detail" (Schema.arcDetail nodes shapes) prompt ct
      Routes =
        fun beats sites prompt ct -> run<ArcDraft.Routes> engine "routes" (Schema.arcRoutes beats sites) prompt ct
      Revise = fun ids prompt ct -> run<ArcDraft.Revision> engine "revise" (Schema.arcRevision ids) prompt ct
      Hooks = None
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
            span.Tag("rpggen.check", line) }

/// `ArcWriter.Hooks` against the model.
let hookWriter (engine: Engine) (holders: string list) (prompt: string) (ct: CancellationToken) =
    run<SideDraft.Hooks> engine "hooks" (Schema.jobHooks holders) prompt ct

/// A call checked by code, tried once more on a failure or a refusal (§6), the second time with code's problems. When
/// that fails too, the first of the two drafts, the later first, that `settle` takes (an act without its obstacle, #275).
let private twiceOr
    (settle: 'draft -> Result<'made, string list>)
    (call: string -> CancellationToken -> Task<Result<'draft, string>>)
    (check: 'draft -> Result<'made, string list>)
    (prompt: string)
    (ct: CancellationToken)
    : Task<Result<'made, string>> =
    let once (prompt: string) =
        task {
            let! drafted = call prompt ct
            return drafted, drafted |> Result.mapError List.singleton |> Result.bind check
        }

    task {
        match! once prompt with
        | _, Ok made -> return Ok made
        | first, Error problems ->
            let again =
                prompt
                + "\n\nYOUR LAST DRAFT HAD THESE PROBLEMS; WRITE IT AGAIN WITHOUT THEM:\n"
                + String.concat "\n" (problems |> List.map (fun problem -> $"- {problem}"))

            match! once again with
            | _, Ok made -> return Ok made
            | second, Error problems ->
                return
                    [ second; first ]
                    |> List.tryPick (Result.toOption >> Option.bind (settle >> Result.toOption))
                    |> Result.requireSome (String.concat "; " problems)
    }

/// `twiceOr` with nothing to settle for.
let twice call (check: 'draft -> Result<'made, string list>) prompt ct = twiceOr check call check prompt ct

// ---------- The draft's checks (Ryan, 17 Dec: "Add beat checks") ----------

/// A check on a drafted part.
type Check =
    | OnePlace
    | Situation
    | UnderWay
    /// The place written for an obstacle is of the kind it needs (#275).
    | Suits of place: CastEntry * shape: Shapes.Shape

let checkName (check: Check) =
    match check with
    | OnePlace -> "onePlace"
    | Situation -> "situation"
    | UnderWay -> "underWay"
    | Suits _ -> "suits"

/// Each check's YES threshold (both orders), from the tune set of step 1's reads (docs/design/story-arc-step1.md,
/// spikes/phase7/beat_checks_20261217.txt), by the notebook's rule: 0.8 unless a NO is accepted there. One place:
/// at 0.8 one of 2 NO passes (0.84), at 0.9 none, and all 72 YES kept. Situation (10 of 11 NO caught, 67 of 72 YES
/// kept) and under way (2 of 3, 12 of 12): the NO each misses has a YES share of 1.0 and 0.998, past any threshold.
let threshold (check: Check) =
    match check with
    | OnePlace -> 0.9
    | Situation -> 0.8
    | UnderWay -> 0.8
    | Suits _ -> SetPieces.fitThreshold

/// A check's agent, rule and question.
let private question (check: Check) (text: string) =
    match check with
    | OnePlace -> "arccheck", ArcPrompts.checkRule, ArcPrompts.onePlaceQuestion text
    | Situation -> "arccheck", ArcPrompts.checkRule, ArcPrompts.situationQuestion text
    | UnderWay -> "arccheck", ArcPrompts.checkRule, ArcPrompts.underWayQuestion text
    | Suits(place, shape) -> "fitcheck", SetPiecePrompts.fitRule, SetPiecePrompts.fitQuestion place shape

let private failedWords (check: Check) =
    match check with
    | OnePlace -> ArcPrompts.onePlaceFailed
    | Situation -> ArcPrompts.situationFailed
    | UnderWay -> ArcPrompts.underWayFailed
    | Suits(place, shape) -> ArcPrompts.suitsFailed place shape

/// Whether a part passes a check: YES in both orders at the check's threshold. A failed call passes it (the draft is
/// never held back by a check that could not be asked).
let passes (calls: ArcWriter) (check: Check) (text: string) (ct: CancellationToken) =
    task {
        try
            let agent, rule, asked = question check text
            let! odds = calls.Odds agent rule asked ct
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
                    let! ok = passes calls check text ct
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
/// the redraft is kept if it passes code's checks, whether or not its parts pass now (no loop), with the checks it still
/// fails. Every check that fired is noted, and whether the redraft fixed it.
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
            return made, []
        else
            let note =
                "\n\nSOME PARTS OF YOUR LAST DRAFT FAILED A CHECK; WRITE THE WHOLE DRAFT AGAIN WITH THEM FIXED:\n"
                + String.concat "\n" (failed |> List.map (fun (name, check) -> $"- {name}: {failedWords check}"))

            match! redraft note with
            | Error _ ->
                for _, check in failed do
                    calls.Noted $"{checkName check} kept"

                return made, List.map snd failed
            | Ok remade ->
                let! still = failures calls (parts remade) ct

                let count name (list: (string * Check) list) =
                    list |> List.filter (snd >> checkName >> (=) name) |> List.length

                for name in failed |> List.map (snd >> checkName) |> List.distinct do
                    let fixedCount = max 0 (count name failed - count name still)

                    for _ in 1..fixedCount do
                        calls.Noted $"{name} fixed"

                    for _ in 1 .. (count name failed - fixedCount) do
                        calls.Noted $"{name} kept"

                return remade, List.map snd still
    }

/// An act's node beats, as written and checked.
type ActWritten =
    {
        /// One of them with the obstacle, when there is one.
        Beats: Beat list
        /// The new cast the beats need.
        Cast: CastEntry list
        /// The obstacle's guards. Not in `Cast`: no route leads to them.
        Guards: CastEntry list
        /// Why the act has no obstacle, when one was asked for.
        Dropped: string option
    }

let private withoutObstacle (why: string) (written: ActWritten) =
    { written with
        Beats = written.Beats |> List.map (fun beat -> { beat with SetPiece = None })
        Guards = []
        Dropped = Some why }

/// An act's node beats and their new cast (call 2), with an obstacle at one of them when `shapes` are offered (#275). An
/// obstacle still wrong after the retry, or at a place still of the wrong kind after the checks' redraft, is dropped: an
/// act is never lost to one.
let writeAct
    (about: string option)
    (calls: ArcWriter)
    (world: World)
    (pages: Page list)
    (page: int)
    (arc: Arc)
    (act: Act)
    (shapes: Shapes.Shape list)
    (ct: CancellationToken)
    : Task<Result<ActWritten, string>> =
    let plain (detail: ArcDraft.Detail) =
        StoryArc.ofDetail world page act.Number arc detail
        |> Result.map (fun (beats, cast) ->
            { Beats = beats
              Cast = cast
              Guards = []
              Dropped = None })

    let barred (detail: ArcDraft.Detail) (written: ActWritten) =
        match detail.Obstacle with
        | _ when shapes.IsEmpty -> Ok written
        // The schema always asks for one.
        | None -> Ok(withoutObstacle "none was written" written)
        | Some draft ->
            SetPieces.ofDraft world page (arc.Cast @ written.Cast) written.Beats shapes draft
            |> Result.map (fun (beats, guards) ->
                { written with
                    Beats = beats
                    Guards = guards })

    let check detail = plain detail |> Result.bind (barred detail)

    let settle detail =
        plain detail
        |> Result.map (fun written ->
            match barred detail written with
            | Ok written -> written
            | Error problems -> withoutObstacle (String.concat "; " problems) written)

    let write = twiceOr settle (calls.Detail (StoryArc.nodesOf world) shapes) check
    let prompt = ArcPrompts.detailUser about world pages arc act shapes

    let parts (written: ActWritten) =
        nodeParts written.Beats
        @ [ for beat in written.Beats do
                match beat.SetPiece |> Option.bind _.Shape |> Option.bind Shapes.tryShape with
                | Some shape ->
                    for place in SetPieces.barred (arc.Cast @ written.Cast) beat |> Option.toList do
                        "the obstacle's place", Suits(place, shape), beat.What
                | None -> () ]

    taskResult {
        let! first = write prompt ct
        let! written, failed = checkedDraft calls parts (fun note -> write (prompt + note) ct) first ct

        let written =
            if failed |> List.exists _.IsSuits then
                withoutObstacle "its place is of another kind" written
            else
                written

        if not shapes.IsEmpty then
            match written.Dropped with
            | Some why -> calls.Noted $"setPiece dropped: {why}"
            | None -> calls.Noted "setPiece drafted"

        return written
    }

/// An act's node beats (with the story's set piece, if it has none yet) and routes (calls 2 and 3), as one `ActDetailed`. `about`: what a sequel's opening tells the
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
        match world.Arc |> Option.bind (fun arc -> StoryArc.tryAct number arc |> Option.map (fun act -> arc, act)) with
        | None -> return Error $"there is no act {number}"
        | Some(arc, act) ->
            let hasOne = arc.Beats |> List.exists _.SetPiece.IsSome
            let shapes = if hasOne then [] else SetPieces.shapesFor world

            match! writeAct about calls world pages page arc act shapes ct with
            | Error error -> return Error $"act {number}'s beats: {error}"
            | Ok written ->
                let cast = arc.Cast @ written.Cast

                let beats =
                    written.Beats @ (StoryArc.turnOf number arc |> Option.filter StoryArc.waiting |> Option.toList)

                let keys = beats |> List.map (_.Key >> StoryArc.beatKey)
                let sites = cast |> List.map _.Name

                let shown =
                    { arc with
                        Cast = cast
                        Beats = arc.Beats @ written.Beats }

                let! routed =
                    twice
                        (calls.Routes keys sites)
                        (StoryArc.withRoutes cast beats)
                        (ArcPrompts.routesUser about world pages shown beats)
                        ct

                match routed with
                | Error error -> return Error $"act {number}'s routes: {error}"
                | Ok beats -> return Ok(ActDetailed(number, beats, written.Cast @ written.Guards))
    }

let detailAct (calls: ArcWriter) = detailWith None calls

/// The arc's events for a story that starts (or, with no arc yet, stands) at `start` (§6): the spine as
/// `ArcDrafted`, then act 1 in detail. A failed spine is an error (the story goes on without an arc, and it is asked
/// for after the next turn page); a failed detail keeps the spine (the detail is asked for after the next page).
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
            let spinePrompt = ArcPrompts.spineUser about world pages place
            let spineCheck = StoryArc.ofSpine world start page
            let! first = twice calls.Spine spineCheck spinePrompt ct

            let! spine =
                match first with
                | Error error -> Task.FromResult(Error error)
                | Ok made ->
                    task {
                        let! kept =
                            checkedDraft
                                calls
                                spineParts
                                (fun note -> twice calls.Spine spineCheck (spinePrompt + note) ct)
                                made
                                ct

                        return Ok(fst kept)
                    }

            match spine with
            | Error error -> return Error $"the spine: {error}"
            | Ok arc ->
                let drafted = Evolve.fold world [ ArcDrafted arc ]
                let! detail = detailWith about calls drafted pages 1 page ct

                match detail with
                | Ok(ActDetailed(number, beats, added)) ->
                    // Extras the writer named that nothing uses are dropped (StoryArc.unused).
                    let unused = StoryArc.unused (Evolve.fold drafted [ ActDetailed(number, beats, added) ]).Arc.Value
                    let keep (entry: CastEntry) = not (unused.Contains entry.Key) || StoryArc.askedFor world entry

                    return
                        Ok(
                            [ ArcDrafted
                                  { arc with
                                      Cast = arc.Cast |> List.filter keep }
                              ActDetailed(number, beats, added |> List.filter keep) ],
                            None
                        )
                | Ok detailed -> return Ok([ ArcDrafted arc; detailed ], None)
                | Error error -> return Ok([ ArcDrafted arc ], Some error)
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

/// `calls` with every draft held to a sequel's picks (Sequel.heldSpine, heldDetail).
let holding (picks: Sequel.Picks) (sequel: Sequel.Sequel) (calls: ArcWriter) : ArcWriter =
    let held hold (drafted: Task<Result<'draft, string>>) =
        task {
            let! draft = drafted
            return Result.map hold draft
        }

    { calls with
        Spine = fun prompt ct -> calls.Spine prompt ct |> held (Sequel.heldSpine picks sequel)
        Detail =
            fun nodes shapes prompt ct -> calls.Detail nodes shapes prompt ct |> held (Sequel.heldDetail picks sequel) }

/// The op that makes a cast entry (#238). The arc writer wrote its role in secret, so the role stays on the DM's side:
/// in the cast entry and a person's Concept, which only the DM's prompts read. What the players see, its description
/// and its look, is built from what is safe to show: its name, and for a person a plain look (PlayersView.publicLook),
/// until the plot step writes its look (#243, LookStep). A creature's look is its name and is not asked for (#258): the
/// writer, never told the role, gave a fog and a haunted armour the looks of party members.
let private creation (entry: CastEntry) : Op =
    let character look =
        CreateCharacter
            { Name = entry.Name
              Pronouns = entry.Pronouns
              Concept = entry.Role
              Visual = look
              Description = look
              StatBlock = None
              Attitude = Indifferent
              Place = Place "here"
              Carrying = [] }

    match entry.Kind with
    | CastPerson -> character PlayersView.publicLook
    | CastCreature -> character entry.Name
    | CastPlace ->
        CreateLocation
            { Name = entry.Name
              Description = entry.Name
              Visual = entry.Name
              ConnectTo = Some(Place "here")
              WayThere = $"the way to {entry.Name}"
              WayBack = "the way back"
              PartyEntersNow = false }
    | CastThing ->
        CreateItem
            { Name = entry.Name
              Description = entry.Name
              Category = ItemCategory.Gear
              SrdKey = None
              ValueCp = None
              Destination = Destination "here"
              Quantity = 1 }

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
              | Some who when who.Life = Alive ->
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
        let ops =
            arc.Opening.Present
            |> List.choose (fun key -> StoryArc.tryCast key arc)
            |> List.filter (fun entry -> entry.Bound.IsNone && StoryArc.canAct entry.Kind)
            |> List.map creation

        if ops.IsEmpty then
            openingArrivals world arc
        else
            let context: Decide.Context =
                { Rng = Rng.seeded 11UL
                  AttackedThisPage = Set.empty
                  Denials = None
                  MayStopFighting = Set.empty
                  RoundPage = false
                  Budget = Decide.Budget.Unchecked }

            let after, events, _ = Decide.applyOps context world ops
            events @ StoryArc.bind after 0 events @ openingArrivals world arc

/// The aim's unsited route entries made or picked now (Ryan, 17 Dec: "Site clues at once"), with their binds: an
/// entry whose namesake is in the world is bound to it; a person or thing is made where the party is, a place with an
/// exit from it. Decided like the setup's ops. Page `page`.
let siteRoutes (world: World) (page: int) : Event list =
    let entries = StoryArc.unsited world

    let picked =
        entries
        |> List.choose (fun entry -> StoryArc.namesake world entry |> Option.map (fun entity -> entry, entity))

    let made =
        entries
        |> List.filter (fun entry -> not (picked |> List.exists (fun (held, _) -> held.Key = entry.Key)))

    let ops = made |> List.map creation

    let created =
        if ops.IsEmpty then
            []
        else
            let context: Decide.Context =
                { Rng = Rng.seeded (uint64 (13 + page))
                  AttackedThisPage = Set.empty
                  Denials = None
                  MayStopFighting = Set.empty
                  RoundPage = false
                  Budget = Decide.Budget.Unchecked }

            let _, events, _ = Decide.applyOps context world ops
            events

    let pickedBinds =
        picked
        |> List.collect (fun (entry, entity) ->
            CastBound(entry.Key, entity, page)
            :: (match entity with
                | Location place -> StoryArc.choices world entry place
                | _ -> []))

    let afterMade = Evolve.fold world created
    pickedBinds @ created @ StoryArc.bind afterMade page created

/// The guards of a set piece whose place is in the world, made there with their binds (#275): calm, with the draft's stat
/// block. Only while the way is shut, and each once. Page `page`.
let postGuards (world: World) (page: int) : Event list =
    match world.Arc with
    | None -> []
    | Some arc ->
        let ops =
            [ for beat in arc.Beats do
                  match beat.SetPiece, StoryArc.obstaclePlace arc beat |> Option.bind StoryArc.entityOf with
                  | Some piece, Some(Location place) when StoryArc.waiting beat && piece.Won.IsNone ->
                      for entry in piece.Guards |> List.choose (fun key -> StoryArc.tryCast key arc) do
                          if entry.Bound.IsNone then
                              match creation entry with
                              | CreateCharacter guard ->
                                  CreateCharacter
                                      { guard with
                                          StatBlock = Some piece.GuardBlock
                                          Place = Place(Id.location place) }
                              | _ -> ()
                  | _ -> () ]

        if ops.IsEmpty then
            []
        else
            let context: Decide.Context =
                { Rng = Rng.seeded (uint64 (17 + page))
                  AttackedThisPage = Set.empty
                  Denials = None
                  MayStopFighting = Set.empty
                  RoundPage = false
                  Budget = Decide.Budget.Unchecked }

            let after, events, _ = Decide.applyOps context world ops
            events @ StoryArc.bind after page events

/// What the arc's part of the plot step asks the model: the side questions (an agent name, a rule and the question
/// for an option order, answered YES or not by the notebook's rule) and the arc writer.
type Calls =
    { Ask: string -> string -> (string list -> string) -> Task<bool>
      Writer: ArcWriter }

/// Jobs for the hub the party is in, those code can use; one retry, as for the arc's drafts.
let seed hooks (world: World) (pages: Page list) (ct: CancellationToken) : Task<Result<Hook list, string>> =
    let holders =
        SideQuests.holders world
        |> List.map (fun holder ->
            match holder with
            | ContactPlace id -> Id.location id
            | ContactPerson id -> Id.character id)

    let check draft =
        match SideQuests.ofHooks world draft with
        | [] -> Error [ "no job has a title, a goal and a holder" ]
        | made -> Ok made

    twice (hooks holders) check (ArcPrompts.hooksUser world pages) ct

/// The job the party took on `page`, asked of each that was in its note (`shown`: the world before the page), in order:
/// the first YES takes it. `world`: after the page.
let taking (ask: string -> string -> (string list -> string) -> Task<bool>) (shown: World) (world: World) (page: Page) =
    task {
        let! agreed =
            SideQuests.offered shown page.Number
            |> TaskSeq.ofList
            |> TaskSeq.tryFindAsync (fun hook ->
                let holder =
                    match hook.Holder with
                    | ContactPerson id -> shown.Characters[id].Name
                    | ContactPlace id -> shown.Locations[id].Name

                let question = ArcPrompts.takenQuestion hook.Title hook.Goal holder page.Input page.Beat
                ask "takencheck" ArcPrompts.takenRule question)

        return agreed |> Option.map (SideQuests.take world page) |> Option.defaultValue []
    }

let private turnPage (pages: Page list) = (List.last pages).Number > 0 && not (Aftermath.outsidePlot pages)

/// The arc's events after the last of `pages`, before the notebook moves (§7, steps 1 to 3): the arc drafted if
/// there is none yet (after a turn page), cast bound, places judged, the beat question, the act's end, the book closed,
/// lost beats, and the current act detailed if it is not. The problems of failed calls are returned for the log.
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
                match calls.Writer.Hooks with
                | None -> Task.FromResult []
                | Some _ ->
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

            // A set piece solved on this page: the Resolver was given its beat as a fact, so nothing is asked (#275).
            let solved =
                last.Events
                |> List.tryPick (fun event ->
                    match event with
                    | SetPieceWon(key, Puzzle.Solved, _) -> world.Arc |> Option.bind (StoryArc.tryBeat key)
                    | _ -> None)
                |> Option.filter StoryArc.waiting

            let! reached =
                match shown.Arc, StoryArc.nextTurn shown with
                | Some arc, _ when solved.IsSome -> Task.FromResult(StoryArc.reached arc last.Number solved.Value)
                | Some arc, Some beat when turnPage ->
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

            let closed = if turnPage && StoryArc.closing shown then [ BookClosed last.Number ] else []

            let world = Evolve.fold world closed
            let lost = StoryArc.lost world |> List.map (fun beat -> BeatGone(beat.Key, last.Number))
            let world = Evolve.fold world lost

            let! detailed, detailProblems =
                match world.Arc |> Option.bind StoryArc.current with
                | Some act when not act.Detailed && drafted.IsEmpty ->
                    task {
                        let! result = detailAct calls.Writer world pages act.Number last.Number ct

                        return
                            match result with
                            | Ok event -> [ event ], []
                            | Error error -> [], [ error ]
                    }
                | _ -> Task.FromResult([], [])

            // The side quests that code settles or ends, then whose page this was (#272). Nothing without a side quest.
            let world = Evolve.fold world detailed
            let settled = SideQuests.after world last.Number
            let world = Evolve.fold world settled
            let! taken = if turnPage then taking calls.Ask shown world last else Task.FromResult []
            let world = Evolve.fold world taken

            let! seeded, seedProblems =
                match calls.Writer.Hooks with
                | Some hooks when SideQuests.toSeed world last.Number ->
                    task {
                        // A failed call leaves the hub unseeded: it is asked for again after the next page.
                        match! seed hooks world pages ct with
                        | Ok made -> return [ HooksSeeded(world.PartyLocation, last.Number, made) ], []
                        | Error error -> return [], [ $"the jobs: {error}" ]
                    }
                | _ -> Task.FromResult([], [])

            let events = drafted @ bound @ judged @ reached @ closed @ lost @ detailed @ settled @ taken @ seeded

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

            return events @ served, draftProblems @ detailProblems @ seedProblems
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
            let outside = not (StoryArc.waits world) && (StoryArc.facing world).IsNone
            let home = turnPage && outside && drift >= 2 * StoryArc.driftAfter

            let opened =
                StoryArc.toOpen world home
                |> Option.map (fun beat -> BeatOpened(beat.Key, last.Number))
                |> Option.toList

            // The push brings the aim to the party (§7), opened before or now: its line no longer waits for its cast. Also
            // an opened beat that has waited `openWait` pages for its cast (StoryArc.comesHome).
            let pushedHome =
                match home, StoryArc.aim world with
                | true, Some beat when beat.Pushed.IsNone -> [ BeatPushed(beat.Key, last.Number) ]
                | _ ->
                    StoryArc.comesHome pages
                    |> Option.map (fun beat -> BeatPushed(beat.Key, last.Number))
                    |> Option.toList

            let opened = opened @ pushedHome
            let world = Evolve.fold world opened
            // The aim's clue routes sited at once (Ryan, 17 Dec), before the notebook is fed, so its secret can enter.
            let sited = siteRoutes world last.Number
            let opened = opened @ sited
            let world = Evolve.fold world sited

            let passed =
                StoryArc.leftBehind pages
                |> Option.map (fun beat -> SetPieceWon(beat.Key, Puzzle.LeftBehind, last.Number))
                |> Option.toList

            let world = Evolve.fold world passed
            let guards = postGuards world last.Number
            let opened = opened @ passed @ guards
            let world = Evolve.fold world guards
            let fed = StoryArc.feed world (outside && drift >= StoryArc.driftAfter) notebook

            let pushed =
                match home, StoryArc.aim world with
                // A shut way does not come to the party: the note leads them to it (StoryArc.leadTo).
                | true, Some beat when not pushedHome.IsEmpty && not (StoryArc.shut beat) ->
                    { fed with
                        Pending = fed.Pending @ [ Complication(Some beat.What) ] }
                | _ -> fed

            opened, SetPieces.hinted pages pushed

/// The words a reviser may use for this world and trigger (§8).
let reviseIds (world: World) (cause: Revision) : Schema.ReviseIds option =
    world.Arc
    |> Option.map (fun arc ->
        let currentNumber = StoryArc.current arc |> Option.map _.Number |> Option.defaultValue arc.Acts.Length

        let future = arc.Beats |> List.filter (fun beat -> StoryArc.waiting beat && beat.Act >= currentNumber)
        let cast = arc.Cast |> List.map _.Key
        let castEntities = arc.Cast |> List.choose StoryArc.entityOf |> Set.ofList

        let worldIds =
            [ yield!
                  world.Characters.Values
                  |> Seq.filter (fun character ->
                      character.Kind = NonPlayer
                      && character.Life <> Dead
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

        { Beats = future |> List.map (_.Key >> StoryArc.beatKey)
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
        let cause =
            match actEnded with
            | Some number -> Some(ActBreak number)
            | None -> StoryArc.trigger pages

        match List.tryLast pages, cause with
        | Some last, Some cause ->
            let world = Evolve.ofPages pages

            match world.Arc, reviseIds world cause with
            | Some arc, Some ids ->
                let! drafted = calls.Revise ids (ArcPrompts.reviseUser world pages arc cause) ct

                // Asked is answered (`StoryArc.answered`), whatever is kept: a draft Core refuses is not asked for again
                // on the next page.
                let asked = ArcRevised(cause, last.Number)

                match drafted with
                | Error error -> return [ asked ], Some $"the reviser ({error})"
                | Ok revision ->
                    let edits = StoryArc.editsOf world last.Number revision
                    let kept, _ = StoryArc.kept world cause edits
                    return asked :: (kept |> List.map (fun edit -> ArcEdited(edit, cause))), None
            | _ -> return [], None
        | _ -> return [], None
    }
