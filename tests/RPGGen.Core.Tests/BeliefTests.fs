/// What the party believes of an act (#337, docs/design/belief.md): the roll, the draft's checks, the lead, the belief
/// turned, and that no belief is a dead end whatever the reviser does.
module RPGGen.Core.Tests.BeliefTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture
open RPGGen.Core.Tests.ArcTests

// The places: the foundry holds act 1's turning point, the inn is safe, and the kiln and the ferry are only there.
let private foundry = CastKey "k3"
let private kiln = CastKey "k8"
let private ferry = CastKey "k9"

let private place key name : CastEntry =
    { Key = key
      Kind = CastPlace
      Name = name
      Role = "a place"
      Wants = None
      Bound = None
      Safe = false
      Hub = None
      Pronouns = None }

let private standing (world: World) (page: int) (entry: CastEntry) =
    let id = LocationId $"at-{StoryArc.castKey entry.Key}"

    if world.Locations.ContainsKey id then
        []
    else
        [ LocationCreated
              { Id = id
                Name = entry.Name
                Description = ""
                Visual = ""
                Exits = []
                Tags = Set.empty }
          CastBound(entry.Key, Location id, page) ]

/// The opening page: act 1 drafted, with the kiln and the ferry in the cast.
let private opening =
    let arc, detailed = drafted ()

    let arc =
        { arc with
            Cast = arc.Cast @ [ place kiln "Bell Kiln"; place ferry "Ferry House" ] }

    // Each beat has a place, so that any of them can become a turning point with a place.
    let sited (beat: Beat) =
        match beat.Key with
        | BeatKey "a2" -> { beat with Needs = kiln :: beat.Needs }
        | BeatKey "a3" ->
            { beat with
                Needs = ferry :: beat.Needs }
        | BeatKey "a4" ->
            { beat with
                Needs = foundry :: beat.Needs }
        | _ -> beat

    let detailed =
        match detailed with
        | ActDetailed(act, beats, added) -> ActDetailed(act, beats |> List.map sited, added)
        | other -> other

    pageAt 0 (setupEvents @ [ ArcDrafted arc; detailed ])

let private start = Evolve.ofPages [ opening ]
let private arc = start.Arc.Value

let private draft: ArcDraft.Belief =
    { Truth = "stop the bell from being broken up"
      Place = "Ferry House"
      Lead = "A cut bell rope lies by a carter's bill for the Tallow Foundry."
      Goal = "take the bell back from the ferrymen"
      ToldBy = "Old Tam"
      Cast = [] }

let private ofDraft soundness draft = Beliefs.ofDraft start [ opening ] 0 1 arc soundness draft

let private formed soundness =
    let plan, first, added = Expect.wantOk (ofDraft soundness draft) "usable"
    BeliefFormed(plan, first, added)

/// The story's next page, on which these events happen; then the arc's part of its step, as the engine runs it: places
/// made, the belief turned, and then the turning point or a lead told.
let private step (events: Event list) (pages: Page list) : Page list =
    let number = pages.Length
    let page = pageAt number events
    let written = pages @ [ page ]
    let world = Evolve.ofPages written
    let turned = Beliefs.turned world number
    let world = Evolve.fold world turned

    let sited =
        StoryArc.unsited world @ Beliefs.unsited world
        |> List.distinctBy _.Key
        |> List.filter _.Kind.IsCastPlace
        |> List.collect (standing world number)

    let world = Evolve.fold world sited

    let told =
        match StoryArc.arrival written world with
        | Some beat -> [ BeatOpened(beat.Key, number) ]
        | None -> Beliefs.leadDue written world |> Option.map (Beliefs.tell number) |> Option.defaultValue []

    pages
    @ [ { page with
            Arced = Some(turned @ sited @ told) } ]

let private goTo (key: CastKey) (pages: Page list) : Page list =
    let world = Evolve.ofPages pages

    match StoryArc.tryCast key world.Arc.Value |> Option.bind StoryArc.entityOf with
    | Some(Location place) -> step [ PartyMoved(place, world.Party) ] pages
    | _ -> failtest $"{key} does not stand in the world"

let private believes (pages: Page list) = (Beliefs.current (Evolve.ofPages pages)).Value

let private turnTold (pages: Page list) = (StoryArc.turnOf 1 (Evolve.ofPages pages).Arc.Value).Value.Opened.IsSome

let private from soundness =
    [ { opening with
          Events = opening.Events @ [ formed soundness ] } ]
    |> step []

/// Walk where the belief points until the turning point is told: how many arrivals it took, at most `limit`.
[<TailCall>]
let rec private walk (arrivals: int) (limit: int) (pages: Page list) =
    if turnTold pages then
        Some arrivals
    elif arrivals = limit then
        None
    else
        // One page to arrive, one that tells what waits there.
        walk (arrivals + 1) limit (pages |> goTo (believes pages).Place.Value |> step [])

let private rollTests =
    testList
        "the roll"
        [ testProperty "act 1 is never mistaken, nor two acts running, nor one with no place"
          <| fun (seed: uint64) ->
              let first = Beliefs.roll seed 1 None true
              let second = Beliefs.roll seed 2 (Some first) true
              let third = Beliefs.roll seed 3 (Some second) true

              first <> Mistaken
              && not (second = Mistaken && third = Mistaken)
              && Beliefs.roll seed 2 None false <> Mistaken

          test "the shares are about 50, 35 and 15" {
              let share soundness =
                  [ 1UL .. 4000UL ]
                  |> List.filter (fun seed -> Beliefs.roll seed 2 None true = soundness)
                  |> List.length
                  |> fun count -> float count / 4000.0

              Expect.floatClose { absolute = 0.03; relative = 0.0 } (share Sound) 0.5 "sound"
              Expect.floatClose { absolute = 0.03; relative = 0.0 } (share HalfRight) 0.35 "half right"
              Expect.floatClose { absolute = 0.03; relative = 0.0 } (share Mistaken) 0.15 "mistaken"
          } ]

let private draftTests =
    testList
        "the draft"
        [ test "each roll takes from the draft what it asks for" {
              let _, sound, _ = Expect.wantOk (ofDraft Sound draft) "sound"
              Expect.equal (sound.Goal, sound.Place) (draft.Truth, Some foundry) "the truth"
              Expect.equal sound.From (SaidBy(CastKey "k5")) "Old Tam is there as the book opens"
              let _, half, _ = Expect.wantOk (ofDraft HalfRight draft) "half right"
              Expect.equal (half.Goal, half.Place) (draft.Goal, Some foundry) "the place is right"
              let plan, mistaken, _ = Expect.wantOk (ofDraft Mistaken draft) "mistaken"
              Expect.equal (mistaken.Goal, mistaken.Place) (draft.Goal, Some ferry) "both wrong"
              Expect.equal plan.Lead (Some draft.Lead) "the lead"
          }

          test "somebody the party has not met told them nothing" {
              let _, belief, _ = Expect.wantOk (ofDraft Sound { draft with ToldBy = "Oriel" }) "usable"
              Expect.equal belief.From OwnReckoning "nobody"
          }

          test "the goal follows 'We think we must'" {
              let _, belief, _ =
                  Expect.wantOk
                      (ofDraft
                          Sound
                          { draft with
                              Truth = "We must find the bell." })
                      "usable"

              Expect.equal belief.Goal "find the bell" "its own words"
          }

          test "a mistaken place may be new" {
              let fresh =
                  { draft with
                      Place = "Eel Market"
                      Cast = [ cast "Eel Market" ArcDraft.Place "stalls" ] }

              let _, belief, added = Expect.wantOk (ofDraft Mistaken fresh) "usable"
              Expect.equal (added |> List.map _.Name) [ "Eel Market" ] "cast"
              Expect.equal belief.Place (Some added.Head.Key) "there"
          }

          test "refused" {
              let refused soundness draft why = Expect.isError (ofDraft soundness draft) why
              refused HalfRight { draft with Goal = draft.Truth } "the goal is the true one"
              refused HalfRight { draft with Goal = "catch Oriel" } "names someone they do not know"
              refused HalfRight { draft with Goal = "" } "no goal"

              refused
                  Mistaken
                  { draft with
                      Goal = "find the Tallow Foundry" }
                  "names the true place"

              refused Mistaken { draft with Truth = "stop Oriel" } "what the lead teaches names a stranger"
              refused Mistaken { draft with Place = "Tallow Foundry" } "the true place"
              refused Mistaken { draft with Place = "Oriel" } "not a place"
              refused Mistaken { draft with Place = "Nowhere" } "not in the cast"

              refused
                  Mistaken
                  { draft with
                      Place = start.Locations[start.PartyLocation].Name }
                  "the party is there"

              refused Mistaken { draft with Lead = "A cut bell rope." } "does not say where"

              refused
                  Mistaken
                  { draft with
                      Lead = "Old Tam points to the Tallow Foundry." }
                  "needs somebody"
          }

          test "a place where an event waits is refused" {
              let happening: Happening =
                  { Key = HappeningKey "h1-1"
                    Of = OfAct 1
                    When = OnArrival ferry
                    What = "A crate splits."
                    Needs = []
                    Told = None }

              let world = Evolve.fold start [ HappeningsDrafted([ happening ], []) ]
              Expect.isError (Beliefs.ofDraft world [ opening ] 0 1 arc Mistaken draft) "taken"
          } ]

let private turnTests =
    testList
        "what turns it"
        [ test "a lead is told on arrival, and the belief turns after the page that tells it" {
              let arrived = from Mistaken |> goTo ferry
              let world = Evolve.ofPages arrived
              Expect.equal (world.Happenings |> List.map _.What) [ draft.Lead ] "the lead"
              Expect.equal (believes arrived).Goal draft.Goal "not before the page"
              let after = step [] arrived
              let belief = believes after
              Expect.equal (belief.Goal, belief.Place) (draft.Truth, Some foundry) "the truth"
              Expect.equal belief.From (SeenAt ferry) "seen there"
              Expect.equal (Evolve.ofPages after).Beliefs.Length 2 "the old one is kept"
              Expect.equal (Evolve.ofPages (step [] after)).Happenings.Length 1 "one lead"
          }

          test "half right turns when the turning point is told" {
              let arrived = from HalfRight |> goTo foundry
              Expect.isTrue (turnTold arrived) "the turning point"
              Expect.equal (believes arrived).Goal draft.Goal "not before the page"
              Expect.equal (believes (step [] arrived)).Goal draft.Truth "after it"
          }

          test "sound never turns" {
              let after = from Sound |> goTo foundry |> step []
              Expect.equal (Evolve.ofPages after).Beliefs.Length 1 "one belief"
          }

          test "who finds the true place first needs no lead" {
              let after = from Mistaken |> goTo foundry |> step []
              Expect.equal (believes after).Place (Some foundry) "they know"
              let there = after |> goTo ferry
              Expect.isEmpty (Evolve.ofPages there).Happenings "nothing to learn"
          }

          test "nothing happens to a story with no belief" {
              let pages = [ opening ] |> step []
              let world = Evolve.ofPages pages
              Expect.isNone (Beliefs.current world) "none"
              Expect.isNone (Beliefs.leadDue pages world) "no lead"
              Expect.isEmpty (Beliefs.turned world 9) "nothing to turn"
          }

          test "the players know the believed place's name and not the true one's" {
              let pages = from Mistaken
              let world = Evolve.ofPages pages
              let hidden = PlayersView.unrevealed pages "" world

              Expect.isTrue (hidden.Contains(Location(LocationId "at-k3"))) "the foundry"
              Expect.isFalse (hidden.Contains(Location(LocationId "at-k9"))) "the ferry"
          } ]

/// What the reviser may do to act 1's turning point: another place, other words, or lost with another beat in its place.
let private revision (kind: int) (toward: int) (world: World) : Event list =
    let arc = world.Arc.Value
    let turn = (StoryArc.turnOf 1 arc).Value
    let places = [ foundry; kiln; ferry ]
    let toward = places[abs toward % places.Length]
    let cause = Drift 8

    match abs kind % 3 with
    | 0 -> [ ArcEdited(RewordBeat(turn.Key, "The gate stands open."), cause) ]
    | 1 ->
        match StoryArc.placeOf arc turn with
        | Some place when place.Key <> toward -> [ ArcEdited(RecastBeat(turn.Key, place.Key, toward), cause) ]
        | _ -> []
    | _ ->
        match StoryArc.beatsOf 1 arc |> List.tryFind (fun beat -> not beat.Turn && StoryArc.waiting beat) with
        | Some node ->
            [ BeatGone(turn.Key, 1)
              ArcEdited(MakeTurn node.Key, BeatLost turn.Key)
              // Its place, as its routes or needs give it.
              match StoryArc.placeOf arc node with
              | Some place -> ArcEdited(RecastBeat(node.Key, place.Key, toward), cause)
              | None -> () ]
        | None -> []

/// A story from one first belief, with any walks and revisions.
let private wander (index: int) (moves: (int * int * bool) list) : Page list =
    let soundness = [ Sound; HalfRight; Mistaken ][abs index % 3]

    moves
    |> List.truncate 8
    |> List.fold
        (fun pages (kind, toward, revised) ->
            if turnTold pages then
                pages
            elif revised then
                step (revision kind toward (Evolve.ofPages pages)) pages |> step []
            else
                let known =
                    (Evolve.ofPages pages).Arc.Value.Cast
                    |> List.filter (fun entry ->
                        List.contains entry.Key [ foundry; kiln; ferry ] && entry.Bound.IsSome)

                goTo known[abs toward % known.Length].Key pages)
        (from soundness)

let private noDeadEnd =
    testList
        "no dead end"
        [ testProperty "from any first belief, going where it points tells the turning point in at most two arrivals"
          <| fun (index: int) ->
              let soundness = [ Sound; HalfRight; Mistaken ][abs index % 3]
              let arrivals = walk 0 2 (from soundness)
              arrivals = Some(if soundness = Mistaken then 2 else 1)

          testProperty "the same after any revisions, wandering and leads told before them"
          <| fun (index: int) (moves: (int * int * bool) list) -> (walk 0 2 (wander index moves)).IsSome

          testProperty "a belief turns only on the page that tells a lead or the turning point"
          <| fun (index: int) (moves: (int * int * bool) list) ->
              wander index moves
              |> List.pairwise
              |> List.forall (fun (before, page) ->
                  let has (is: Event -> bool) (page: Page) = Evolve.pageEvents page |> List.exists is

                  not (has _.IsBeliefTurned page)
                  || has (fun event -> event.IsHappeningTold || event.IsBeatOpened) before)

          test "a turning point moved by the reviser is found by a lead in code's words" {
              let pages = from Sound |> step (revision 1 1 start) |> step []
              Expect.equal (believes pages).Place (Some foundry) "nobody has told them"
              let after = pages |> goTo foundry |> step []
              let world = Evolve.ofPages after
              Expect.stringContains (List.last world.Happenings).What "Bell Kiln" "where it is"
              Expect.equal (believes after).Place (Some kiln) "they know"
              Expect.isTrue (after |> goTo kiln |> turnTold) "it is there"
          } ]

[<Tests>]
let tests = testList "beliefs" [ rollTests; draftTests; turnTests; noDeadEnd ]
