/// The story arc (#211, docs/design/story-arc.md): drafts into the arc, code's checks, binding, the aim, the act's
/// end, the notebook fed from the arc, safe places, drift, and Core's refusals of edits, on the fixture story (Mira and
/// Bram at Cliff Foot, Old Tam and a wolf with them, Ledge Cave above).
module RPGGen.Core.Tests.ArcTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private here = LocationId "cliff-foot"
let private tam = CharacterId "old-tam"

let blank: Page =
    { Number = 0
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private cast name kind role : ArcDraft.Cast =
    { Name = name
      Pronouns = None
      Kind = kind
      Role = role
      Wants = ""
      Safety = ArcDraft.Dangerous
      Hub = ArcDraft.NotHub }

let private act question front owner what needs : ArcDraft.Act =
    { Question = question
      Front =
        { Name = front
          Owner = owner
          Wants = "to get away with it"
          Steps = [ "step one"; "step two"; "the outcome" ]
          Pace = ClockPace.Steady }
      TurningPoint =
        { What = what
          Lead = $"the way to: {what}"
          Needs = needs } }

let spine: ArcDraft.Spine =
    { Throughline = "A fence ships the drowned bell out of Cliff Foot."
      Ending = "Will the bell ring again?"
      Cast =
        [ { cast "Oriel" ArcDraft.Person "a fence who moves stolen goods" with
              Wants = "to sell the bell" }
          cast "Tallow Foundry" ArcDraft.Place "where the bell is broken up"
          { cast "The Gull Inn" ArcDraft.Place "a quiet inn on the quay" with
              Safety = ArcDraft.Safe
              Hub = ArcDraft.NotHub }
          cast "Old Tam" ArcDraft.Person "the ferryman who saw the bell go" ]
      Opening =
        { Situation = "The bell is gone from the cliff shrine at dawn."
          Present = [ "Old Tam" ] }
      Acts =
        [ act
              "Who took the bell?"
              "Oriel's shipment"
              "Oriel"
              "The bell lies broken in the foundry."
              [ "Tallow Foundry" ]
          act "What is the metal for?" "The guild's gate" "nobody" "The party learns of the sea-gate." [ "Oriel" ]
          act "Will the gate rise?" "The flood" "nobody" "The gate is stopped or rises." [ "The Gull Inn" ] ] }

let private node what needs : ArcDraft.NodeBeat =
    { What = what
      Lead = $"lead to {what}"
      Needs = needs }

let private detail: ArcDraft.Detail =
    { Cast = [ cast "Customs Ledger" ArcDraft.Thing "a ledger with a false entry" ]
      Beats =
        [ node "Old Tam admits he saw a barge at night." [ "Old Tam" ]
          node "The ledger shows a false entry." [ "Customs Ledger" ]
          node "A lookout names Oriel." [ "Oriel" ] ] }

let private route text via : ArcDraft.Route = { Text = text; Via = via }

let private routesFor (beats: Beat list) : ArcDraft.Routes =
    { Beats =
        beats
        |> List.map (fun beat ->
            { Beat = StoryArc.beatKey beat.Key
              Routes =
                [ route "a rumour on the quay" "anywhere"
                  route "Tam mutters about it" "Old Tam"
                  route "a mark on the ledger" "Customs Ledger" ] }) }

/// The arc as drafted before the opening: spine, act 1 detailed and routed.
let private drafted () =
    let arc = Expect.wantOk (StoryArc.ofSpine world here 0 spine) "the spine passes"
    let beats, added = Expect.wantOk (StoryArc.ofDetail world 0 1 arc detail) "the detail passes"
    let cast = arc.Cast @ added
    let turn = (StoryArc.turnOf 1 arc).Value

    let routed =
        Expect.wantOk (StoryArc.withRoutes cast (beats @ [ turn ]) (routesFor (beats @ [ turn ]))) "routes pass"

    arc, ActDetailed(1, routed, added)

let arcWorld () =
    let arc, detailed = drafted ()
    Evolve.fold world [ ArcDrafted arc; detailed ]

let private arcOf (world: World) = world.Arc.Value

let private keyOf name (world: World) = (arcOf world).Cast |> List.find (fun entry -> entry.Name = name) |> _.Key

let private beat key (world: World) = (StoryArc.tryBeat (BeatKey key) (arcOf world)).Value

let private spineTests =
    testList
        "drafts"
        [ test "the spine: the start place is the first cast entry, bound; act 1 begins; keys are code's" {
              let arc = Expect.wantOk (StoryArc.ofSpine world here 0 spine) "passes"
              let start = arc.Cast.Head
              Expect.equal start.Key (CastKey "k1") "first key"
              Expect.equal start.Bound (Some(Location here, 0)) "bound at once"
              Expect.equal arc.Opening.Place (CastKey "k1") "the opening's place"
              Expect.equal (arc.Acts |> List.map _.Began) [ Some 0; None; None ] "act 1 begins"
              Expect.equal (arc.Beats |> List.map (_.Key >> StoryArc.beatKey)) [ "a1"; "b1"; "c1" ] "turning points"
              Expect.isTrue (arc.Beats |> List.forall _.Turn) "all turns"
              let oriel = arc.Cast |> List.find (fun entry -> entry.Name = "Oriel")
              Expect.equal arc.Acts.Head.Front.Owner (Some oriel.Key) "the front's owner"
              Expect.equal oriel.Wants (Some "to sell the bell") "wants"
              let tamEntry = arc.Cast |> List.find (fun entry -> entry.Name = "Old Tam")
              Expect.equal tamEntry.Bound (Some(Character tam, 0)) "already in the world: bound at once"
              Expect.equal arc.Opening.Present [ tamEntry.Key ] "present"
              let inn = arc.Cast |> List.find (fun entry -> entry.Name = "The Gull Inn")
              Expect.isTrue inn.Safe "the writer's safe place"
          }

          test "names not in the cast are dropped: an unknown need, an unknown person present, an unknown owner" {
              let unknown =
                  { spine with
                      Opening =
                          { spine.Opening with
                              Present = [ "Nobody Cast" ] }
                      Acts =
                          { spine.Acts.Head with
                              Front =
                                  { spine.Acts.Head.Front with
                                      Owner = "Nobody Cast" }
                              TurningPoint =
                                  { spine.Acts.Head.TurningPoint with
                                      Needs = [ "Tallow Foundry"; "Black Cave" ] } }
                          :: List.tail spine.Acts }

              let arc = Expect.wantOk (StoryArc.ofSpine world here 0 unknown) "passes"
              Expect.isEmpty arc.Opening.Present "nobody present"
              Expect.isNone arc.Acts.Head.Front.Owner "nobody's"
              Expect.equal arc.Beats.Head.Needs.Length 1 "only the foundry"
          }

          test "a place among the opening's people is dropped; a thing owning a front makes it nobody's" {
              let lenient =
                  { spine with
                      Opening =
                          { spine.Opening with
                              Present = [ "Old Tam"; "Tallow Foundry" ] }
                      Acts =
                          spine.Acts.Head
                          :: { spine.Acts[1] with
                                 Front =
                                     { spine.Acts[1].Front with
                                         Owner = "Tallow Foundry" } }
                          :: List.skip 2 spine.Acts }

              let arc = Expect.wantOk (StoryArc.ofSpine world here 0 lenient) "passes"
              Expect.equal arc.Opening.Present.Length 1 "only Tam"
              Expect.isNone arc.Acts[1].Front.Owner "nobody's"
          }

          test "a creature is at the opening, wants something, owns a front and is bound, as a person is (#258)" {
              let withCreature =
                  { spine with
                      Cast =
                          spine.Cast
                          @ [ { cast "Rustwarden" ArcDraft.Creature "an empty armour that walks" with
                                  Wants = "to keep the stair" } ]
                      Opening =
                          { spine.Opening with
                              Present = [ "Old Tam"; "Rustwarden" ] }
                      Acts =
                          { spine.Acts.Head with
                              Front =
                                  { spine.Acts.Head.Front with
                                      Owner = "Rustwarden" } }
                          :: spine.Acts.Tail }

              let arc = Expect.wantOk (StoryArc.ofSpine world here 0 withCreature) "passes"
              let entry = arc.Cast |> List.find (fun entry -> entry.Name = "Rustwarden")
              Expect.equal (entry.Kind, entry.Wants) (CastCreature, Some "to keep the stair") "kept"
              Expect.contains arc.Opening.Present entry.Key "there"
              Expect.equal arc.Acts.Head.Front.Owner (Some entry.Key) "its front"

              // A character already in the world by its name is it.
              let tamCreature =
                  { spine with
                      Cast =
                          spine.Cast
                          |> List.map (fun entry ->
                              if entry.Name = "Old Tam" then { entry with Kind = ArcDraft.Creature } else entry) }

              let arc = Expect.wantOk (StoryArc.ofSpine world here 0 tamCreature) "passes"

              Expect.equal
                  (arc.Cast |> List.find (fun entry -> entry.Name = "Old Tam")).Bound
                  (Some(Character tam, 0))
                  "bound"
          }

          test "a party member in the cast is dropped, with every need, front and presence that names them (#223)" {
              let withMira =
                  { spine with
                      Cast = spine.Cast @ [ cast "Mira" ArcDraft.Person "the rogue" ]
                      Opening =
                          { spine.Opening with
                              Present = [ "Old Tam"; "Mira" ] }
                      Acts =
                          { spine.Acts.Head with
                              Front =
                                  { spine.Acts.Head.Front with
                                      Owner = "Mira" }
                              TurningPoint =
                                  { spine.Acts.Head.TurningPoint with
                                      Needs = spine.Acts.Head.TurningPoint.Needs @ [ "Mira" ] } }
                          :: spine.Acts.Tail }

              let arc = Expect.wantOk (StoryArc.ofSpine world here 0 withMira) "passes"
              let without = Expect.wantOk (StoryArc.ofSpine world here 0 spine) "passes"
              Expect.equal arc.Cast without.Cast "the cast without her"
              Expect.equal arc.Beats without.Beats "nor needed"
              Expect.equal arc.Opening.Present.Length 1 "only Tam"
              Expect.isNone arc.Acts.Head.Front.Owner "nobody's"
          }

          test "a front that wants nothing is kept; one with no name is refused (#223)" {
              let withFront change =
                  { spine with
                      Acts =
                          { spine.Acts.Head with
                              Front = change spine.Acts.Head.Front }
                          :: spine.Acts.Tail }

              let arc =
                  Expect.wantOk
                      (StoryArc.ofSpine world here 0 (withFront (fun front -> { front with Wants = " " })))
                      "kept"

              Expect.equal arc.Acts.Head.Front.Wants "" "nothing wanted"

              let problems =
                  Expect.wantError
                      (StoryArc.ofSpine world here 0 (withFront (fun front -> { front with Name = "" })))
                      "fails"

              Expect.exists problems _.Contains("front name") "a front needs its name"
          }

          test "the spine's problems are lines for the retry" {
              let bad =
                  { spine with
                      Acts =
                          [ { spine.Acts.Head with
                                Front =
                                    { spine.Acts.Head.Front with
                                        Owner = "Nobody Known"
                                        Steps = [ "one" ] }
                                TurningPoint =
                                    { spine.Acts.Head.TurningPoint with
                                        What = String.replicate 30 "too long " } } ] }

              let problems = Expect.wantError (StoryArc.ofSpine world here 0 bad) "fails"
              let has (part: string) = problems |> List.exists (fun line -> line.Contains part)
              Expect.isTrue (has "1 acts") "three acts"
              Expect.isTrue (has "steps") "steps"
              Expect.isTrue (has "page-sized") "length"
          }

          test "the detail: three node beats keyed after the turning point; a new entry gets the next key" {
              let arc = Expect.wantOk (StoryArc.ofSpine world here 0 spine) "passes"
              let beats, added = Expect.wantOk (StoryArc.ofDetail world 0 1 arc detail) "passes"
              Expect.equal (beats |> List.map (_.Key >> StoryArc.beatKey)) [ "a2"; "a3"; "a4" ] "keys"
              Expect.equal (added |> List.map _.Name) [ "Customs Ledger" ] "new cast"
              Expect.equal added.Head.Key (CastKey $"k{arc.Cast.Length + 1}") "next key"
              Expect.isFalse (beats |> List.exists _.Turn) "nodes"
          }

          test "a part that the plan has by its name is made (#560)" {
              let entry: CastEntry =
                  { Key = CastKey "k1"
                    Kind = CastPlace
                    Name = "Ledge Cave Interior"
                    Role = "where the bell is hidden"
                    Wants = None
                    Bound = None
                    Safe = false
                    Hub = None
                    Pronouns = None }

              let start = arcWorld ()

              let isMade (cast: CastEntry list) =
                  CastMade.made
                      1UL
                      { start with
                          Arc = Some { arcOf start with Cast = cast } }
                      [ entry ]
                  |> List.exists _.IsLocationCreated

              Expect.isTrue (isMade [ entry ]) "the plan's own place"
              Expect.isFalse (isMade []) "with no such place in the plan it is the cave"
          }

          test "a page that makes the planned gang itself gives it the same block, unless it chose a fighter's" {
              let gang: CastEntry =
                  { Key = CastKey "k1"
                    Kind = CastPerson
                    Name = "The Toll-Takers"
                    Role = "A gang of robbers"
                    Wants = None
                    Bound = None
                    Safe = false
                    Hub = None
                    Pronouns = None }

              let start = arcWorld ()

              let planned =
                  { start with
                      Arc = Some { arcOf start with Cast = [ gang ] } }

              let made key =
                  let after, _ = apply planned [ npc "The Toll-Takers" key ]
                  after.Characters[CharacterId "the-toll-takers"].StatBlock

              Expect.equal (made None) (Some "bandit") "none asked for"
              Expect.equal (made (Some "commoner")) (Some "bandit") "a commoner asked for"
              Expect.equal (made (Some "guard")) (Some "guard") "the page's own choice"
          }

          test "an act that names a companion again keeps the entry they have (#224)" {
              let arc = Expect.wantOk (StoryArc.ofSpine world here 0 spine) "passes"

              let joined, _ = apply { world with Arc = Some arc } [ JoinParty(tam, "ranger") ]

              let again =
                  { detail with
                      Cast = detail.Cast @ [ cast "Old Tam" ArcDraft.Person "the ferryman" ] }

              let _, added = Expect.wantOk (StoryArc.ofDetail joined 3 1 arc again) "passes"
              Expect.equal (added |> List.map _.Name) [ "Customs Ledger" ] "he is cast already"
          }

          test "the detail fails with two beats or an unknown need" {
              let arc = Expect.wantOk (StoryArc.ofSpine world here 0 spine) "passes"

              let problems =
                  Expect.wantError
                      (StoryArc.ofDetail
                          world
                          0
                          1
                          arc
                          { detail with
                              Beats = [ node "x" [ "Nobody" ]; node "y" [] ] })
                      "fails"

              Expect.isTrue (problems |> List.exists (fun line -> line.Contains "2 node beats")) "count"
          }

          test "routes: three a beat, sited on a cast name or anywhere" {
              let arc, detailed = drafted ()

              match detailed with
              | ActDetailed(_, beats, _) ->
                  Expect.isTrue (beats |> List.forall (fun beat -> beat.Routes.Length = 3)) "three each"
                  Expect.equal beats.Head.Routes.Head.Via None "anywhere"
                  Expect.isEmpty (StoryArc.problems (Evolve.fold world [ ArcDrafted arc; detailed ] |> arcOf)) "clean"
              | _ -> failtest "not detailed"
          }

          test "routes fail when a beat has fewer than three, or a site is unknown" {
              let arc = Expect.wantOk (StoryArc.ofSpine world here 0 spine) "passes"
              let turn = (StoryArc.turnOf 1 arc).Value

              let drafts: ArcDraft.Routes =
                  { Beats =
                      [ { Beat = "a1"
                          Routes = [ route "a" "anywhere"; route "b" "Nowhere Man" ] } ] }

              let problems = Expect.wantError (StoryArc.withRoutes arc.Cast [ turn ] drafts) "fails"
              Expect.isTrue (problems |> List.exists (fun line -> line.Contains "Nowhere Man")) "site"
              Expect.isTrue (problems |> List.exists (fun line -> line.Contains "1 usable routes")) "count"
          }

          test "an unused cast entry is a problem" {
              let arc = Expect.wantOk (StoryArc.ofSpine world here 0 spine) "passes"

              let extra =
                  { arc.Cast.Head with
                      Key = CastKey "k99"
                      Name = "Idle Man"
                      Bound = None }

              let problems = StoryArc.problems { arc with Cast = arc.Cast @ [ extra ] }
              Expect.isTrue (problems |> List.exists (fun line -> line.Contains "Idle Man")) "flagged"
          } ]

let private playTests =
    testList
        "play"
        [ test "bind: a page that makes a person with a cast entry's name binds them; an arc place carries its safety" {
              let start = arcWorld ()
              let after, events = apply start [ npc "Oriel" None ]

              let innEvents =
                  [ LocationCreated
                        { Id = LocationId "the-gull-inn"
                          Name = "The Gull Inn"
                          Description = ""
                          Visual = ""
                          Exits = []
                          Tags = Set.empty } ]

              let bound = StoryArc.bind after 3 (events @ innEvents)
              Expect.contains bound (CastBound(keyOf "Oriel" start, Character(CharacterId "oriel"), 3)) "Oriel"
              Expect.contains bound (PlaceJudged(LocationId "the-gull-inn", true)) "the inn is safe"

              let told =
                  innEvents
                  |> List.map (function
                      | LocationCreated inn -> LocationCreated { inn with Name = "Gull Inn" }
                      | other -> other)

              Expect.contains (StoryArc.bind after 3 told) (PlaceJudged(LocationId "the-gull-inn", true)) "but for the"

              Expect.isEmpty
                  (StoryArc.bind
                      after
                      3
                      [ ItemCreated
                            { (Seq.head after.Items.Values) with
                                Name = "Oriel" } ])
                  "kind"
          }

          test "bind: the, a and an do not count in a person's or creature's name; numbers and other words do (#537)" {
              let start = arcWorld ()
              let oriel = keyOf "Oriel" start

              /// The world with the plan's Oriel called `planned`, and a page that makes `made`.
              let ties (kind: CastKind) (planned: string) (made: string) =
                  let arc = arcOf start

                  let named =
                      arc.Cast
                      |> List.map (fun entry ->
                          if entry.Key = oriel then
                              { entry with
                                  Name = planned
                                  Kind = kind }
                          else
                              entry)

                  let world =
                      { start with
                          Arc = Some { arc with Cast = named } }

                  let after, events = apply world [ npc made None ]
                  let entry = named |> List.find (fun entry -> entry.Key = oriel)

                  let isTied =
                      StoryArc.bind after 3 events
                      |> List.exists (function
                          | CastBound(key, Character _, 3) -> key = oriel
                          | _ -> false)

                  // Made by a page, or in the world already: one rule.
                  Expect.equal (StoryArc.namesake after entry).IsSome isTied $"{made} already there"
                  isTied

              for kind in [ CastPerson; CastCreature ] do
                  Expect.isTrue (ties kind "The Iron Sentry" "Iron Sentry") "the plan's the"
                  Expect.isTrue (ties kind "Iron Sentry" "The Iron Sentry") "the page's the"
                  Expect.isTrue (ties kind "An Old Sailor" "The Old Sailor") "an, the"
                  Expect.isFalse (ties kind "Smuggler 1" "Smuggler 2") "numbers count"
                  Expect.isFalse (ties kind "The Iron Sentry" "Sentry") "the other words count"
          }

          test "bind: nor in a thing's name: the plan's The Salt Cask is the Salt Cask that is there (#510)" {
              let start = arcWorld ()
              let oriel = arcOf start |> _.Cast |> List.find (fun entry -> entry.Name = "Oriel")

              let isTied (planned: string) (made: string) =
                  let entry =
                      { oriel with
                          Name = planned
                          Kind = CastThing }

                  let spec =
                      CreateItem
                          { Name = made
                            Description = "a thing"
                            Category = ItemCategory.Gear
                            SrdKey = None
                            Worth = None
                            Destination = Destination "mira"
                            Quantity = 1 }

                  let cast =
                      arcOf start |> _.Cast |> List.map (fun held -> if held.Key = oriel.Key then entry else held)

                  let after, events =
                      apply
                          { start with
                              Arc = Some { arcOf start with Cast = cast } }
                          [ spec ]

                  let isBound =
                      StoryArc.bind after 3 events
                      |> List.exists (function
                          | CastBound(key, Item _, 3) -> key = oriel.Key
                          | _ -> false)

                  Expect.equal (StoryArc.namesake after entry).IsSome isBound $"{made} already there"
                  isBound

              Expect.isTrue (isTied "The Salt Cask" "Salt Cask") "the plan's the"
              Expect.isTrue (isTied "Salt Cask" "A Salt Cask") "the page's a"
              Expect.isFalse (isTied "Salt Cask 1" "Salt Cask 2") "numbers count"
              Expect.isFalse (isTied "The Salt Cask" "Cask") "the other words count"
          }

          test "the aim: the node beat with the most found routes, then the turning point once two nodes are reached" {
              let start = arcWorld ()
              Expect.equal (StoryArc.aim start |> Option.map _.Key) (Some(BeatKey "a2")) "first of equals"
              let fed = StoryArc.feed start false start.Notebook
              let secret = fed.Secrets.Head
              Expect.equal secret.Truth (beat "a2" start).Lead "the aim as a secret"
              // Only the anywhere route and Tam's are sited: the ledger is not bound yet. Two are enough to be earned.
              Expect.equal secret.Clues.Length 2 "bound or anywhere only"
              let twoReached = Evolve.fold start [ BeatReached(BeatKey "a2", 2); BeatReached(BeatKey "a3", 4) ]
              Expect.isTrue (StoryArc.turnInReach twoReached 1 (arcOf twoReached)) "in reach"
              Expect.equal (StoryArc.aim twoReached |> Option.map _.Key) (Some(BeatKey "a1")) "the turn"
          }

          test "a turning point begins the act's great moment; a campaign file's ends the act" {
              let start = arcWorld ()
              Expect.equal (StoryArc.reached (arcOf start) 5 (beat "a2" start)) [ BeatReached(BeatKey "a2", 5) ] "node"

              Expect.equal
                  (StoryArc.reached (arcOf start) 9 (beat "a1" start))
                  [ BeatReached(BeatKey "a1", 9) ]
                  "it waits for a deed"

              let arc = arcOf start

              let written =
                  { arc with
                      Acts = arc.Acts |> List.map (fun act -> { act with Before = Some 1 }) }

              Expect.equal
                  (StoryArc.reached written 9 (beat "a1" start))
                  [ BeatReached(BeatKey "a1", 9); ActEnded(1, 9); ActBegan(2, 9) ]
                  "the file's has waited already"
          }

          test "the next turn line: only once the beat is opened and its cast is here" {
              let start = arcWorld ()
              Expect.isNone (StoryArc.nextTurn start) "not opened"
              let opened = Evolve.fold start [ BeatOpened(BeatKey "a2", 3) ]
              // a2 needs Old Tam, who is here.
              Expect.equal (StoryArc.nextTurn opened |> Option.map _.Key) (Some(BeatKey "a2")) "here"
              let away = Evolve.fold opened [ CharacterMoved(tam, LocationId "ledge-cave") ]
              Expect.isNone (StoryArc.nextTurn away) "not here"
              let pushed = Evolve.fold away [ BeatPushed(BeatKey "a2", 6) ]

              Expect.equal
                  (StoryArc.nextTurn pushed |> Option.map _.Key)
                  (Some(BeatKey "a2"))
                  "pushed: it comes to the party"
              // a4 needs Oriel, never bound: the line comes anywhere, and Oriel is offered with it.
              let nodeOnly =
                  Evolve.fold
                      away
                      [ BeatGone(BeatKey "a2", 4); BeatReached(BeatKey "a3", 4); BeatOpened(BeatKey "a4", 5) ]

              Expect.equal (StoryArc.aim nodeOnly |> Option.map _.Key) (Some(BeatKey "a4")) "a4 is the aim"

              Expect.equal
                  (StoryArc.nextTurn nodeOnly |> Option.map _.Key)
                  (Some(BeatKey "a4"))
                  "unbound needs do not hold it"

              Expect.equal (StoryArc.due nodeOnly |> List.map _.Name) [ "Oriel" ] "Oriel is offered"
          }

          test "due: the aim's route sites before its lead is earned, its needs after" {
              let start = arcWorld ()
              Expect.equal (StoryArc.due start |> List.map _.Name) [ "Customs Ledger" ] "route sites, unbound"
              let opened = Evolve.fold start [ BeatOpened(BeatKey "a2", 3) ]
              Expect.isEmpty (StoryArc.due opened) "Tam is bound"
          }

          test "feed: the front becomes a clock owned by its owner once bound; a bound route joins the secret" {
              let start = arcWorld ()
              let fed = StoryArc.feed start false start.Notebook
              let clock = fed.Clocks.Head
              Expect.equal clock.Name "Oriel's shipment" "the front"
              Expect.isNone clock.Owner "Oriel unbound"
              let withFed = Evolve.fold start [ NotebookUpdated fed ]
              let made, events = apply withFed [ npc "Oriel" None ]
              let bound = Evolve.fold made (StoryArc.bind made 2 events)
              let refed = StoryArc.feed bound false bound.Notebook
              Expect.equal refed.Clocks.Head.Owner (Some(CharacterId "oriel")) "owned"
              Expect.equal refed.Agendas.[CharacterId "oriel"] "to get away with it" "agenda"
              let pushed = StoryArc.feed bound true bound.Notebook
              Expect.isTrue (pushed.Secrets.Head.Clues |> List.forall (fun clue -> clue.Site = Anywhere "")) "pushed"
              Expect.equal pushed.Secrets.Head.Clues.Length 3 "every route, anywhere"
          }

          test "feed adds the aim's secret only once it has enough clues on offer to be earned" {
              let start = arcWorld ()
              let arc = arcOf start

              let unbound =
                  { start with
                      Arc =
                          Some
                              { arc with
                                  Cast =
                                      arc.Cast
                                      |> List.map (fun entry ->
                                          if entry.Name = "Old Tam" then { entry with Bound = None } else entry) } }

              Expect.isEmpty (StoryArc.feed unbound false unbound.Notebook).Secrets "one clue on offer: not yet"
              Expect.equal (StoryArc.feed start false start.Notebook).Secrets.Length 1 "two: added"
          }

          test "a lead that is earned waits to be told only while its beat is ahead (#507)" {
              let start = arcWorld ()
              let fed = StoryArc.feed start false start.Notebook
              let lead = (beat "a2" start).Lead

              let earned =
                  { start with
                      Notebook =
                          { fed with
                              Secrets = fed.Secrets |> List.map (fun secret -> { secret with EarnedOn = Some 1 }) } }

              let withArc change =
                  Notebook.waiting
                      { earned with
                          Arc = earned.Arc |> Option.map change }

              let withBeat change =
                  withArc (fun arc ->
                      { arc with
                          Beats = arc.Beats |> List.map (fun beat -> if beat.Lead = lead then change beat else beat) })

              Expect.equal (Notebook.waiting earned) [ lead ] "ahead"
              Expect.isEmpty (withBeat (fun beat -> { beat with Reached = Some 3 })) "they have been there"
              Expect.isEmpty (withBeat (fun beat -> { beat with Lost = Some 3 })) "it cannot happen"
              Expect.isEmpty (withArc (fun arc -> { arc with Closed = Some 9 })) "the book is closed"

              let ended (arc: Arc) =
                  { arc with
                      Acts = arc.Acts |> List.map (fun act -> { act with Ended = Some 9 }) }

              Expect.isEmpty (withArc ended) "its act is over: the event will not happen"
          }

          test "feed waits when the notebook's slots are full" {
              let start = arcWorld ()

              let other =
                  { Truth = "x"
                    Clues = []
                    EarnedOn = None
                    ToldOn = None }

              let full =
                  { start.Notebook with
                      Secrets = [ other; { other with Truth = "y" } ] }

              Expect.equal (StoryArc.feed start false full).Secrets.Length 2 "no room"
          }

          test "the lead of an event that is over offers no clue and takes no place in the notebook" {
              let start = arcWorld ()
              let fed = Evolve.fold start [ NotebookUpdated(StoryArc.feed start false start.Notebook) ]
              let lead = (beat "a2" start).Lead
              let offers (world: World) = Notebook.cluesOnOffer world 9 |> List.length

              let opens (world: World) = Notebook.openSecrets (World.parked world) world.Notebook |> List.map _.Truth

              Expect.equal (offers fed, opens fed) (1, [ lead ]) "ahead"

              for what, events in
                  [ "they walked in on it", [ BeatReached(BeatKey "a2", 2) ]
                    "it cannot happen", [ BeatGone(BeatKey "a2", 2) ]
                    "its act is over", BeatReached(BeatKey "a1", 2) :: StoryArc.ended (arcOf fed) 2 1 ] do
                  let over = Evolve.fold fed events
                  Expect.equal (offers over, opens over) (0, []) what
                  Expect.equal over.Notebook fed.Notebook "it stays in the notebook"

              // Two such leads fill the notebook; the next event's own is fed all the same.
              let filler =
                  { fed.Notebook.Secrets.Head with
                      Truth = (beat "a4" start).Lead }

              let full =
                  Evolve.fold
                      fed
                      [ NotebookUpdated
                            { fed.Notebook with
                                Secrets = fed.Notebook.Secrets @ [ filler ] }
                        BeatReached(BeatKey "a2", 2)
                        BeatReached(BeatKey "a4", 3) ]

              let next = (StoryArc.aim full).Value.Lead
              let refed = StoryArc.feed full false full.Notebook
              Expect.contains (refed.Secrets |> List.map _.Truth) next "the next one's lead"
          }

          test "each act's danger is in the notebook, though the dangers of the acts before still stand" {
              let start = arcWorld ()

              let nextAct number (world: World) =
                  let turn = (StoryArc.turnOf number (arcOf world)).Value

                  let world =
                      Evolve.fold
                          world
                          (BeatReached(turn.Key, number * 10) :: StoryArc.ended (arcOf world) (number * 10) number)

                  Evolve.fold world [ NotebookUpdated(StoryArc.feed world false world.Notebook) ]

              let first = Evolve.fold start [ NotebookUpdated(StoryArc.feed start false start.Notebook) ]
              let third = first |> nextAct 1 |> nextAct 2

              Expect.equal
                  (Notebook.runningClocks third.Notebook |> List.map (snd >> _.Name))
                  [ "Oriel's shipment"; "The guild's gate"; "The flood" ]
                  "all three"

              // The plotter's own aims take places as before.
              let front = first.Notebook.Clocks.Head

              let own =
                  { start.Notebook with
                      Clocks = [ { front with Name = "one" }; { front with Name = "two" } ] }

              Expect.equal (StoryArc.feed start false own).Clocks.Length 2 "no room"
          }

          test "whoever takes a dead owner's plan over is after the same thing" {
              let start = arcWorld ()
              let made, events = apply start [ npc "Oriel" None ]
              let bound = Evolve.fold made (StoryArc.bind made 2 events)
              let fed = Evolve.fold bound [ NotebookUpdated(StoryArc.feed bound false bound.Notebook) ]
              let oriel = CharacterId "oriel"

              let stopped =
                  { fed.Notebook with
                      Clocks = fed.Notebook.Clocks |> List.map (fun clock -> { clock with Stopped = true }) }

              let dead = Evolve.fold fed [ LifeChanged(oriel, Dead); NotebookUpdated stopped ]
              Expect.isTrue (StoryArc.feed dead false dead.Notebook).Clocks.Head.Stopped "the dead do nothing"

              let heir = Evolve.fold dead [ ArcEdited(NewFrontOwner(1, Some(keyOf "Old Tam" dead)), FrontStopped 1) ]

              let refed = StoryArc.feed heir false heir.Notebook
              Expect.equal (Notebook.runningClocks refed |> List.map (snd >> _.Owner)) [ Some tam ] "it goes on"
              Expect.equal refed.Agendas[tam] "to get away with it" "and Tam wants it"
          }

          test "a beat whose needed person died is lost; the trigger asks for it" {
              let start = arcWorld ()
              let dead = Evolve.fold start [ LifeChanged(tam, Dead) ]
              Expect.equal (StoryArc.lost dead |> List.map _.Key) [ BeatKey "a2" ] "lost"
          } ]

let private pageAt number events =
    { blank with
        Number = number
        Events = events
        Narration = $"page {number}" }

let private safeTests =
    testList
        "safe places"
        [ test "drift counts turn pages outside safe places, and safe pages neither add nor break the run" {
              let arc, detailed = drafted ()
              let opening = pageAt 0 (setupEvents @ [ ArcDrafted arc; detailed ])
              let pages = opening :: [ for number in 1..5 -> pageAt number [] ]
              Expect.equal (StoryArc.drift pages) 5 "five"
              let judged = pages @ [ pageAt 6 [ PlaceJudged(here, true) ]; pageAt 7 [] ]
              Expect.equal (StoryArc.drift judged) 5 "safe pages skipped"
              let unsafe = judged @ [ pageAt 8 [ PlaceJudged(here, false) ] ]
              Expect.equal (StoryArc.drift unsafe) 6 "counted again"
              let progress = unsafe @ [ pageAt 9 [ CastBound(CastKey "k9", Character tam, 9) ] ]
              Expect.equal (StoryArc.drift progress) 0 "a bind is progress"
          }

          test "a trigger fires only after a turn page, and once asked it is not asked again" {
              let arc, detailed = drafted ()
              let opening = pageAt 0 (setupEvents @ [ ArcDrafted arc; detailed ])
              // An event that waits because nobody has come is as good as it was (#592).
              let long = opening :: [ for number in 1..32 -> pageAt number [] ]

              Expect.isTrue
                  ([ 1..33 ] |> List.forall (fun count -> (StoryArc.trigger (List.truncate count long)).IsNone))
                  "nothing is wrong"
              // A lost beat stays lost. The reviser was asked on page 2 and Core kept nothing: it is not asked again.
              let lost = [ opening; pageAt 1 []; pageAt 2 [ BeatGone(BeatKey "a2", 2) ] ]
              Expect.equal (StoryArc.trigger lost) (Some(BeatLost(BeatKey "a2"))) "asked for"
              let round = lost @ [ { pageAt 3 [] with Round = Some 1 } ]
              Expect.isNone (StoryArc.trigger round) "none after a fight round"

              let asked =
                  [ opening
                    pageAt 1 []
                    { pageAt 2 [ BeatGone(BeatKey "a2", 2) ] with
                        Arced = Some [ ArcRevised(BeatLost(BeatKey "a2"), 2) ] }
                    pageAt 3 [] ]

              Expect.isNone (StoryArc.trigger asked) "not again on the next page"
          }

          test "each of two lost events is asked about" {
              let arc, detailed = drafted ()

              let pages =
                  [ pageAt 0 (setupEvents @ [ ArcDrafted arc; detailed ])
                    { pageAt 1 [ BeatGone(BeatKey "a2", 1); BeatGone(BeatKey "a4", 1) ] with
                        Arced = Some [ ArcRevised(BeatLost(BeatKey "a2"), 1) ] } ]

              let later = pages @ [ for number in 2 .. StoryArc.revisionGap + 1 -> pageAt number [] ]
              Expect.isNone (StoryArc.trigger pages) "not at once"
              Expect.equal (StoryArc.trigger later) (Some(BeatLost(BeatKey "a4"))) "the other"

              // The death that cost two events also left a danger without its owner: who takes it over is asked second.
              let owner = arc.Acts.Head.Front.Owner.Value

              let died =
                  { pages.Head with
                      Events = pages.Head.Events @ [ CastBound(owner, Character tam, 0); LifeChanged(tam, Dead) ] }
                  :: later.Tail

              Expect.equal (StoryArc.trigger died) (Some(FrontStopped 1)) "the danger's new owner first"

              let gap from = [ for number in from .. from + StoryArc.revisionGap - 1 -> pageAt number [] ]

              let answered =
                  { pageAt died.Length [] with
                      Arced = Some [ ArcRevised(FrontStopped 1, died.Length) ] }

              Expect.equal
                  (StoryArc.trigger (died @ [ answered ] @ gap (died.Length + 1)))
                  (Some(BeatLost(BeatKey "a4")))
                  "then the other event"
          }

          test "an opened beat whose cast is away comes to the party after openWait pages outside safe places" {
              let arc, detailed = drafted ()
              let opening = pageAt 0 (setupEvents @ [ ArcDrafted arc; detailed ])
              // a2 needs Old Tam; he walks off, and a2 is opened on page 1.
              let opened = pageAt 1 [ CharacterMoved(tam, LocationId "ledge-cave"); BeatOpened(BeatKey "a2", 1) ]
              let waited count = opening :: opened :: [ for number in 2 .. count + 1 -> pageAt number [] ]
              Expect.isNone (StoryArc.comesHome (waited (StoryArc.openWait - 1))) "not yet"

              Expect.equal
                  (StoryArc.comesHome (waited StoryArc.openWait) |> Option.map _.Key)
                  (Some(BeatKey "a2"))
                  "home"

              let safe =
                  waited (StoryArc.openWait - 1) @ [ pageAt (StoryArc.openWait + 1) [ PlaceJudged(here, true) ] ]

              Expect.isNone (StoryArc.comesHome safe) "never on a safe page"
              let back = waited StoryArc.openWait @ [ pageAt (StoryArc.openWait + 2) [ CharacterMoved(tam, here) ] ]
              Expect.isNone (StoryArc.comesHome back) "its cast is here: its line is due, no push"
          } ]

let private editTests =
    testList
        "revisions"
        [ test "Core refuses edits to the past and edits outside their trigger" {
              let start = Evolve.fold (arcWorld ()) [ BeatReached(BeatKey "a2", 3) ]
              let oriel = keyOf "Oriel" start
              let bound = Evolve.fold start [ CastBound(oriel, Character tam, 4) ]
              let refused edit cause = StoryArc.refusal bound cause edit |> Option.isSome
              Expect.isTrue (refused (RewordBeat(BeatKey "a2", "new")) (Drift 8)) "a reached beat"
              Expect.isTrue (refused (ReplaceCast(oriel, "Someone", "a role", None)) (Drift 8)) "a bound entry"
              Expect.isTrue (refused (RewordThroughline("t", "e")) (Drift 8)) "throughline mid-act"
              Expect.isFalse (refused (RewordThroughline("t", "e")) (ActBreak 1)) "at an act break"
              Expect.isTrue (refused (AddBeat(beat "a3" bound)) (Drift 8)) "AddBeat mid-act"

              let added lead =
                  AddBeat
                      { beat "a3" bound with
                          Key = BeatKey "a9"
                          Lead = lead }

              Expect.isFalse (refused (added "a rumour") (ActBreak 1)) "a new event at an act's end"
              Expect.isTrue (refused (added " ") (ActBreak 1)) "not one that nobody could learn of"
              Expect.isFalse (refused (RewordBeat(BeatKey "a3", "The ledger burns.")) (Drift 8)) "a waiting beat"
              Expect.isFalse (refused (MoveBeat(BeatKey "a3", 2)) (Drift 8)) "to a later act"

              // A key of the request that has no name is left in the words (#592).
              for words in [ "A route to [a1]: a trail of frost."; "Smoke over [k99]."; "[A1] burns." ] do
                  Expect.isTrue (refused (RewordBeat(BeatKey "a3", words)) (Drift 8)) words
                  Expect.isTrue (refused (AddRoute(BeatKey "a3", { Text = words; Via = None })) (Drift 8)) words
                  Expect.isTrue (refused (RewordThroughline(words, "Who?")) (ActBreak 1)) words

              for words in [ "The sign says [closed]."; "Room 12 burns."; "He counts (a1) and smiles." ] do
                  Expect.isFalse (refused (RewordBeat(BeatKey "a3", words)) (Drift 8)) words

              Expect.isFalse (refused (NewFrontOwner(1, Some oriel)) (Drift 8)) "a person may take a front on"

              let joined =
                  { bound with
                      Party = bound.Party @ [ tam ] }

              Expect.isTrue
                  (StoryArc.refusal joined (Drift 8) (NewFrontOwner(1, Some oriel)) |> Option.isSome)
                  "but not a companion, whatever the arc calls them (#224)"

              let ended = Evolve.fold bound [ ActEnded(1, 9); ActBegan(2, 9) ]

              Expect.isTrue
                  (StoryArc.refusal ended (Drift 8) (MoveBeat(BeatKey "b1", 1)) |> Option.isSome)
                  "to an ended act"
          }

          test "kept: at most the trigger's cap, refused edits dropped, the others stand" {
              let start = arcWorld ()

              let edits =
                  [ RewordBeat(BeatKey "a3", "one")
                    RewordThroughline("t", "e")
                    RewordBeat(BeatKey "a4", "two")
                    RewordBeat(BeatKey "a2", "three") ]

              let kept, refused = StoryArc.kept start (Drift 8) edits
              Expect.equal kept [ RewordBeat(BeatKey "a3", "one"); RewordBeat(BeatKey "a4", "two") ] "two kept"
              Expect.equal refused.Length 2 "two refused"
          }

          test "a new cast entry is kept only with an edit that uses it" {
              let start = arcWorld ()

              let entry =
                  { (arcOf start).Cast.Head with
                      Key = CastKey "k20"
                      Name = "Wren"
                      Kind = CastPerson
                      Bound = None }

              let used, _ =
                  StoryArc.kept
                      start
                      (Drift 8)
                      [ AddCast entry
                        AddRoute(
                            BeatKey "a3",
                            { Text = "Wren knows"
                              Via = Some entry.Key }
                        ) ]

              Expect.equal used.Length 2 "used"
              let unused, _ = StoryArc.kept start (Drift 8) [ AddCast entry; RewordBeat(BeatKey "a3", "x") ]
              Expect.equal unused [ RewordBeat(BeatKey "a3", "x") ] "dropped"
          }

          test "a reviser route through a world id makes a bound entry, and both edits are kept" {
              let start = arcWorld ()

              let cave =
                  start.Locations |> Map.toList |> List.map snd |> List.find (fun place -> place.Name = "Ledge Cave")

              let (LocationId caveId) = cave.Id

              let revision: ArcDraft.Revision =
                  { Rewords = []
                    Routes =
                      [ { Beat = "a3"
                          Text = "scratches lead up to the cave"
                          Via = caveId } ]
                    Recasts = []
                    Replacements = []
                    Owners = []
                    Moves = []
                    Turns = []
                    Beats = []
                    Throughline = [] }

              let edits = StoryArc.editsOf start 7 revision
              let kept, refused = StoryArc.kept start (Drift 8) edits
              Expect.isEmpty refused "nothing refused"
              Expect.equal kept.Length 2 "the new entry and the route"

              match kept with
              | [ AddCast entry; AddRoute(_, route) ] ->
                  Expect.equal entry.Bound (Some(Location cave.Id, 7)) "bound to the cave"
                  Expect.equal route.Via (Some entry.Key) "the route goes through it"
              | other -> failtestf "unexpected %A" other

              let again = Evolve.fold start [ for edit in kept -> ArcEdited(edit, Drift 8) ]
              let twice, _ = StoryArc.kept again (Drift 8) (StoryArc.editsOf again 9 revision)
              Expect.isFalse (twice |> List.exists _.IsAddCast) "the cave is cast once"
          }

          test "new beat keys are never reused: not after a move, not twice in one draft" {
              let moved = Evolve.fold (arcWorld ()) [ ArcEdited(MoveBeat(BeatKey "a3", 2), Drift 8) ]

              let newBeat what : ArcDraft.NewBeat =
                  { Act = 1
                    What = what
                    Lead = $"lead to {what}"
                    Needs = [] }

              let revision: ArcDraft.Revision =
                  { Rewords = []
                    Routes = []
                    Recasts = []
                    Replacements = []
                    Owners = []
                    Moves = []
                    Turns = []
                    Beats = [ newBeat "one"; newBeat "two" ]
                    Throughline = [] }

              let keys =
                  StoryArc.editsOf moved 9 revision
                  |> List.choose (fun edit ->
                      match edit with
                      | AddBeat beat -> Some(StoryArc.beatKey beat.Key)
                      | _ -> None)

              Expect.equal keys [ "a5"; "a6" ] "after a1 to a4, the moved a3 included"
          }

          test "a lost turning point must be replaced: MakeTurn on a waiting node beat" {
              let start = Evolve.fold (arcWorld ()) [ BeatGone(BeatKey "a1", 5) ]

              Expect.isTrue
                  (StoryArc.problems (arcOf start) |> List.exists (fun line -> line.Contains "no turning point"))
                  "no turn"

              let kept, _ = StoryArc.kept start (BeatLost(BeatKey "a1")) [ MakeTurn(BeatKey "a3") ]
              Expect.equal kept [ MakeTurn(BeatKey "a3") ] "kept"
              let after = Evolve.fold start [ ArcEdited(MakeTurn(BeatKey "a3"), BeatLost(BeatKey "a1")) ]
              Expect.equal (StoryArc.turnOf 1 (arcOf after) |> Option.map _.Key) (Some(BeatKey "a3")) "the new turn"
          }

          test
              "code gives an act another turning point when its own is lost, and it comes once the others are over (#486)" {
              let start = arcWorld ()
              let gone = [ BeatGone(BeatKey "a1", 5) ]

              let next (world: World) =
                  NewTurn.after world
                  |> List.choose (function
                      | ArcEdited(MakeTurn(BeatKey key), BeatLost(BeatKey lost)) -> Some(key, lost)
                      | _ -> None)

              /// The world with this event's needs changed.
              let needing key needs (world: World) =
                  { world with
                      Arc =
                          world.Arc
                          |> Option.map (fun arc ->
                              { arc with
                                  Beats =
                                      arc.Beats
                                      |> List.map (fun held ->
                                          if held.Key = BeatKey key then { held with Needs = needs } else held) }) }

              let place = (arcOf start).Cast |> List.find (fun entry -> entry.Kind = CastPlace) |> _.Key

              let unplaced =
                  [ "a2"; "a3"; "a4" ] |> List.fold (fun world key -> needing key [ CastKey "k2" ] world) start

              Expect.isEmpty (next start) "its own still waits"
              Expect.isEmpty (next (Evolve.fold start [ BeatGone(BeatKey "a2", 5) ])) "a smaller one lost"
              Expect.equal (next (Evolve.fold unplaced gone)) [ "a4", "a1" ] "the last"
              let placed = needing "a3" [ place ] unplaced
              Expect.equal (next (Evolve.fold placed gone)) [ "a3", "a1" ] "the last that has a place"

              let opened = Evolve.fold placed (BeatOpened(BeatKey "a3", 3) :: gone)
              Expect.equal (next opened) [ "a4", "a1" ] "not one whose lead the party has"

              let turned = Evolve.fold placed gone
              let turned = Evolve.fold turned (NewTurn.after turned)
              Expect.isEmpty (next turned) "once"

              // Of the two others one is lost: the turning point comes though only one has happened.
              let over = Evolve.fold turned [ BeatReached(BeatKey "a2", 6); BeatGone(BeatKey "a4", 7) ]
              Expect.equal (StoryArc.aim over |> Option.map _.Key) (Some(BeatKey "a3")) "the story leans on it"

              Expect.equal (StoryArc.reached (arcOf over) 9 (beat "a3" over)) [ BeatReached(BeatKey "a3", 9) ] "told"

              let told = Evolve.fold over [ BeatReached(BeatKey "a3", 9) ]

              Expect.equal
                  (told.Moment |> Option.map _.Beat)
                  (Some(BeatKey "a3"))
                  "and it waits for a deed as the act's own would"

              let none = gone @ [ for key in [ "a2"; "a3"; "a4" ] -> BeatReached(BeatKey key, 4) ]
              Expect.isEmpty (next (Evolve.fold start none)) "nothing left to take its place"
          }

          test "code ends an act when none of its events can still happen, and the next one begins (#564)" {
              let start = arcWorld ()
              let lost keys = [ for key in keys -> BeatGone(BeatKey key, 5) ]
              let all = [ "a1"; "a2"; "a3"; "a4" ]
              let nextAct = [ ActEnded(1, 6); ActBegan(2, 6) ]
              let over events = NewTurn.ended (Evolve.fold start events) 6

              Expect.isEmpty (over []) "all wait"
              Expect.isEmpty (over (lost [ "a2"; "a3"; "a4" ])) "its turning point waits"
              Expect.isEmpty (over (lost [ "a1"; "a2"; "a3" ])) "one can take its place (#486)"
              Expect.equal (over (lost all)) nextAct "none is left"

              Expect.equal
                  (over (BeatReached(BeatKey "a2", 3) :: lost [ "a1"; "a3"; "a4" ]))
                  nextAct
                  "one had happened before"

              let world = Evolve.fold start (lost all)
              Expect.isEmpty (NewTurn.after world) "no other turning point"

              // What the party has found out is theirs still, and nothing but the plan has changed.
              let fed = StoryArc.feed world false (StoryArc.feed start false start.Notebook)

              let found =
                  { fed with
                      Secrets =
                          fed.Secrets
                          |> List.map (fun secret ->
                              { secret with
                                  Clues = secret.Clues |> List.map (fun clue -> { clue with FoundOn = Some 4 }) }) }

              let knowing = Evolve.fold world [ NotebookUpdated found ]
              let gone = Evolve.fold knowing (NewTurn.ended knowing 6)
              Expect.isNonEmpty found.Secrets "a clue was found"
              Expect.equal { gone with Arc = knowing.Arc } knowing "nothing else"

              Expect.isTrue
                  (found.Secrets
                   |> List.forall (fun secret ->
                       (StoryArc.feed gone false gone.Notebook).Secrets |> List.contains secret))
                  "the next act's notebook keeps it"

              Expect.isEmpty
                  (NewTurn.ended
                      { world with
                          Serving = Some(SideKey "s1") }
                      6)
                  "not while a side job is played"

              // Act 2 is a sketch: its events are written first.
              let second = Evolve.fold world (nextAct @ lost [ "b1" ])
              Expect.isEmpty (NewTurn.ended second 7) "a sketch"

              let last = Evolve.fold second [ ActEnded(2, 7); ActBegan(3, 7); ActDetailed(3, [], []) ]
              let last = Evolve.fold last (lost [ "c1" ])
              Expect.equal (NewTurn.ended last 8) [ ActEnded(3, 8) ] "the last act has no next"
              Expect.isTrue (StoryArc.closing (Evolve.fold last (NewTurn.ended last 8))) "the book can close"
          }

          test "an act's turning point pays every hero once, as much as a job" {
              let world = arcWorld ()
              let turn = beat "a1" world
              let hero = world.Party.Head
              let faced how = [ MomentFaced(1, 9, how); ActEnded(1, 9) ]
              let paid = Xp.turningPointXp world (faced (Faced.Deed(hero, "x", None, true)))
              Expect.isTrue turn.Turn "act 1's own"
              Expect.isNonEmpty paid "paid"
              Expect.equal paid (Xp.questXp world) "as a job"

              Expect.equal
                  (paid
                   |> List.choose (function
                       | XpGained(who, _) -> Some who
                       | _ -> None))
                  (World.heroes world |> List.map _.Id)
                  "each hero"

              Expect.equal (Xp.turningPointXp world (faced (Faced.Fought(true, [])))) paid "a fight won there"
              // It is told as they come there: nobody has done anything yet (docs/design/deed-turns.md).
              Expect.isEmpty (Xp.turningPointXp world (StoryArc.reached (arcOf world) 9 turn)) "not for coming there"
              let failed = Faced.Deed(hero, "x", None, false)

              Expect.equal
                  (Xp.turningPointXp world (faced failed))
                  paid
                  "at a price: they stood in it, and it cost them"

              Expect.isEmpty (Xp.turningPointXp world [ MomentFaced(1, 9, failed) ]) "not for a try that leaves it open"

              let lost = faced (Faced.Fought(false, []))
              let tried pages = Evolve.fold world [ for page in pages -> MomentFaced(1, page, failed) ]
              Expect.isEmpty (Xp.turningPointXp (tried [ 7 ]) lost) "nor for a fight lost to a foe who then goes"
              Expect.equal (Xp.turningPointXp (tried [ 7; 8 ]) lost) paid "but for a third failed try"
              Expect.isEmpty (Xp.turningPointXp (tried [ 8; 8 ]) lost) "two on one page are one"
              Expect.equal (Xp.turningPointXp world (faced Faced.NothingLeft)) paid "nothing left to act on"
              Expect.isEmpty (Xp.turningPointXp world (faced Faced.Left)) "not for leaving it"

              Expect.isEmpty
                  (Xp.turningPointXp world (MomentFaced(1, 9, failed) :: faced Faced.Left))
                  "nor for a try and then leaving"

              let arc = arcOf world

              let file =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Acts = arc.Acts |> List.map (fun act -> { act with Before = Some 1 }) } }

              let happened = StoryArc.reached (arcOf file) 9 turn
              Expect.contains happened (ActEnded(1, 9)) "a campaign file's act ends with its event"
              Expect.equal (Xp.turningPointXp file happened) paid "so that pays"
              Expect.isEmpty (Xp.turningPointXp (Evolve.fold file happened) happened) "once"
              Expect.isEmpty (Xp.turningPointXp world [ BeatReached(BeatKey "a2", 9) ]) "not a smaller event"
              Expect.isEmpty (Xp.turningPointXp world [ ActEnded(1, 9) ]) "nor an act that ends without it"
          }

          test "the reviser is asked once about a turning point that code replaced (#486)" {
              let arc, detailed = drafted ()
              let lost = BeatGone(BeatKey "a1", 2)
              let turn = ArcEdited(MakeTurn(BeatKey "a4"), BeatLost(BeatKey "a1"))

              let pages asked =
                  [ pageAt 0 (setupEvents @ [ ArcDrafted arc; detailed ])
                    pageAt 1 []
                    { pageAt 2 [] with
                        Arced = Some([ lost; turn ] @ asked) } ]

              Expect.equal (StoryArc.trigger (pages [])) (Some(BeatLost(BeatKey "a1"))) "asked"

              let later =
                  pages [ ArcRevised(BeatLost(BeatKey "a1"), 2) ] @ [ for number in 3..12 -> pageAt number [] ]

              let isLoss = List.truncate >> fun cut -> StoryArc.trigger (cut later) |> Option.exists _.IsBeatLost
              Expect.isFalse ([ 4..13 ] |> List.exists isLoss) "never again"
          }

          testProperty "no kept edit changes a reached beat, a lost one, or a bound entry's name"
          <| fun (picks: (int * int * int) list) ->
              let start =
                  Evolve.fold
                      (arcWorld ())
                      [ BeatReached(BeatKey "a2", 3)
                        BeatGone(BeatKey "a4", 4)
                        CastBound(CastKey "k2", Character tam, 4) ]

              let arc = arcOf start
              let beatKeys = arc.Beats |> List.map _.Key
              let castKeys = arc.Cast |> List.map _.Key
              let pick (items: 'item list) (index: int) = items[abs index % items.Length]

              let edits =
                  picks
                  |> List.truncate 8
                  |> List.map (fun (kind, first, second) ->
                      match abs kind % 6 with
                      | 0 -> RewordBeat(pick beatKeys first, "changed")
                      | 1 -> ReplaceCast(pick castKeys first, "New Name", "new role", None)
                      | 2 ->
                          AddRoute(
                              pick beatKeys first,
                              { Text = "new route"
                                Via = Some(pick castKeys second) }
                          )
                      | 3 -> MoveBeat(pick beatKeys first, 1 + abs second % 3)
                      | 4 -> RecastBeat(pick beatKeys first, pick castKeys first, pick castKeys second)
                      | _ -> NewFrontOwner(1 + abs first % 3, Some(pick castKeys second)))

              let kept, _ = StoryArc.kept start (Drift 8) edits
              let after = kept |> List.fold (fun arc edit -> Evolve.applyEdit edit arc) arc

              let unchanged key = StoryArc.tryBeat key arc = StoryArc.tryBeat key after

              unchanged (BeatKey "a2")
              && unchanged (BeatKey "a4")
              && (StoryArc.tryCast (CastKey "k2") after).Value.Name = (StoryArc.tryCast (CastKey "k2") arc).Value.Name

          testProperty "an act ends only on its turning point"
          <| fun (order: int list) ->
              let start = arcWorld ()
              let keys = [ "a2"; "a3"; "a4"; "a1" ]

              let final =
                  order
                  |> List.truncate 6
                  |> List.indexed
                  |> List.fold
                      (fun (world: World) (page, index) ->
                          let beat = beat keys[abs index % keys.Length] world

                          if StoryArc.waiting beat then
                              Evolve.fold world (StoryArc.reached (arcOf world) (page + 1) beat)
                          else
                              world)
                      start

              let act1 = (StoryArc.tryAct 1 (arcOf final)).Value
              act1.Ended.IsNone || (beat "a1" final).Reached = act1.Ended ]

let private keyTests =
    testList
        "keys in the words (#288)"
        [ test "a key becomes its name, and goes where the name is already there" {
              let arc, _ = drafted ()
              let tam = arc.Cast |> List.find (fun entry -> entry.Name = "Old Tam")
              let key = StoryArc.castKey tam.Key
              let place = arc.Cast.Head
              let placeKey = StoryArc.castKey place.Key
              let plain = StoryArc.unkey world arc.Cast
              Expect.equal (plain $"[{key}] is found on the quay.") "Old Tam is found on the quay." "the key"
              Expect.equal (plain $"Old Tam [{key}] is found.") "Old Tam is found." "beside its name"
              Expect.equal (plain $"[{key}] (Old Tam) is found.") "Old Tam is found." "with its name after"
              Expect.equal (plain $"[{key}]'s coat floats past.") "Old Tam's coat floats past." "owned"

              Expect.equal
                  (plain $"A fight breaks out near [{placeKey}].")
                  $"A fight breaks out near {place.Name}."
                  "a place"

              Expect.equal
                  (plain "[a1] act 1 [turning point]: The bell is found.")
                  "The bell is found."
                  "a beat's label"

              Expect.equal (plain "A light moves on [the-black-stair].") "A light moves on the black stair." "a slug"
              Expect.equal (plain "It holds the [the-salt-ledger].") "It holds the salt ledger." "one article"
              Expect.equal (plain "A man [Elias] runs.") "A man Elias runs." "a bracketed name"
              Expect.equal (plain "The seal of [k99] is here.") "The seal of [k99] is here." "an unknown key stays"
              Expect.equal (plain "Tam says 'run' and goes.") "Tam says 'run' and goes." "nothing else is touched"
          }

          test "an article before a name that has one is not doubled, and a world id is named" {
              let arc, _ = drafted ()

              let cast =
                  [ { arc.Cast.Head with
                        Key = CastKey "k3"
                        Name = "The Fish Market" } ]

              Expect.equal (StoryArc.unkey world cast "Men wait in the [k3].") "Men wait in The Fish Market." "article"

              Expect.equal
                  (StoryArc.unkey world [] $"Smoke over [{Id.location here}].")
                  $"Smoke over {world.Locations[here].Name}."
                  "a world id"
          }

          test "a reworded beat is kept with names, not keys" {
              let start = arcWorld ()
              let tam = keyOf "Old Tam" start |> StoryArc.castKey

              let revision: ArcDraft.Revision =
                  { Rewords =
                      [ { Beat = "a1"
                          What = $"[{tam}] waits by the boats." } ]
                    Routes = []
                    Recasts = []
                    Replacements = []
                    Owners = []
                    Moves = []
                    Turns = []
                    Beats = []
                    Throughline = [] }

              Expect.equal
                  (StoryArc.editsOf start 7 revision)
                  [ RewordBeat(BeatKey "a1", "Old Tam waits by the boats.") ]
                  "named"
          } ]

/// Act 1 with the party at Cliff Foot: the foundry is bound there and the inn elsewhere. The first two smaller beats
/// wait at the foundry and at the inn; the turning point needs the foundry.
let placed () =
    let world = arcWorld ()
    let foundry, inn = keyOf "Tallow Foundry" world, keyOf "The Gull Inn" world

    let world =
        Evolve.fold
            world
            [ CastBound(foundry, EntityRef.Location here, 0)
              CastBound(inn, EntityRef.Location(LocationId "gull-inn"), 0) ]

    let needing (key: BeatKey) (beat: Beat) =
        if key = BeatKey "a2" then { beat with Needs = [ foundry ] }
        elif key = BeatKey "a3" then { beat with Needs = [ inn ] }
        else beat

    let arc = arcOf world

    { world with
        Arc =
            Some
                { arc with
                    Beats = arc.Beats |> List.map (fun beat -> needing beat.Key beat) } }

let private arrivalTests =
    testList
        "an event told at its place"
        [ test "the waiting beat where the party stands, and none where nothing waits" {
              let world = placed ()

              Expect.equal
                  (StoryArc.atParty world |> List.tryHead |> Option.map _.Key)
                  (Some(BeatKey "a2"))
                  "at the foundry"

              let reached = Evolve.fold world [ BeatReached(BeatKey "a2", 2) ]
              Expect.isEmpty (StoryArc.atParty reached) "told: nothing left here while the turning point waits"
          }

          test "a place made out of the event's place may be a part of it, and so may one made out of a part (#560)" {
              let world = placed ()
              let home = world.PartyLocation
              let way = world.Locations[home].Exits.Head

              let made (id: string) (name: string) (joint: LocationId) =
                  { world.Locations[home] with
                      Id = LocationId id
                      Name = name
                      Exits = [ { way with To = joint } ] }

              let into number place =
                  { blank with
                      Number = number
                      Events = [ LocationCreated place; PartyMoved(place.Id, world.Party) ] }

              let first = into 1 (made "nook" "The Nook" home)
              let second = into 2 (made "crack" "The Crack" (LocationId "nook"))
              let after (pages: Page list) = Evolve.fold world (pages |> List.collect _.Events)
              let wholes world pages = StoryArc.mayHoldParty world pages |> Option.map fst

              Expect.isNone (wholes world [ first ]) "not at the place itself"
              Expect.equal (wholes (after [ first ]) [ first ]) (Some [ home ]) "made out of it"
              Expect.isEmpty (StoryArc.atParty (after [ first ])) "nothing comes before the answer"
              Expect.isNone (wholes (after [ first; second ]) [ first; second ]) "out of a place not known as a part"

              let judged = Evolve.fold (after [ first; second ]) [ PartJudged(LocationId "nook", home, true) ]
              Expect.equal (wholes judged [ first; second ]) (Some [ home ]) "out of a part"
              Expect.isEmpty (StoryArc.atParty judged) "a part's own places are asked about too"

              let known = Evolve.fold judged [ PartJudged(LocationId "crack", home, true) ]
              Expect.isNonEmpty (StoryArc.atParty known) "it can come here"
              Expect.isNone (wholes (after [ first ]) []) "a place that no page made is not asked about"
          }

          test "the turning point comes only when two smaller events have happened" {
              let one = Evolve.fold (placed ()) [ BeatReached(BeatKey "a2", 2) ]
              let two = Evolve.fold one [ BeatReached(BeatKey "a3", 3) ]
              Expect.isTrue (StoryArc.atParty two |> List.tryHead |> Option.exists _.Turn) "the turning point"
          }

          test "it points to another waiting beat's place" {
              let world = placed ()
              let first = (StoryArc.atParty world).Head
              let next = (StoryArc.nextFrom world first).Value

              Expect.equal
                  (StoryArc.withPlace world next.Lead)
                  $"{next.Lead} It points to The Gull Inn."
                  "its lead names its place"

              Expect.equal (StoryArc.withPlace world "Another truth.") "Another truth." "other truths stay"
          }

          test "an earned lead waits as a truth, whether or not a clue was found" {
              let notebook = (placed ()).Notebook |> Notebook.earn 3 "the lead"
              let again = notebook |> Notebook.earn 5 "the lead"

              Expect.equal
                  (again.Secrets |> List.map (fun secret -> secret.Truth, secret.EarnedOn, secret.ToldOn))
                  [ "the lead", Some 3, None ]
                  "once"
          }

          test "found due after a page, it may be told on the next one only" {
              let world = Evolve.fold (placed ()) [ BeatDue(BeatKey "a2", 3) ]
              Expect.isSome (StoryArc.dueOn world 3) "the next page"
              Expect.isNone (StoryArc.dueOn world 4) "a page later it is asked again"
              Expect.isNone (StoryArc.dueOn (Evolve.fold world [ BeatGiven(BeatKey "a2", 4) ]) 3) "given"
          }

          test "a lost smaller event counts as over for the turning point" {
              let one = Evolve.fold (placed ()) [ BeatReached(BeatKey "a2", 2) ]
              let two = Evolve.fold one [ BeatGone(BeatKey "a3", 3) ]
              Expect.isTrue (StoryArc.atParty two |> List.tryHead |> Option.exists _.Turn) "the turning point"
          }

          test "nothing bigger is going on: the event follows talk and the party's own acts" {
              let world = placed ()

              let look =
                  { Actor = tam
                    Intent = "look"
                    Kind = NoRoll "looking" }

              let nothing: Arrival.Moment =
                  { Answered = false
                    Joining = false
                    InTheWay = false
                    SpokenTo = [ tam ]
                    Offered = []
                    Asked = false }

              let waits (world: World) events actions moment = Arrival.waits [] world events actions 4 moment
              Expect.isFalse (waits world [] [ look ] nothing) "talk and looking"

              let rest = { look with Kind = TakeRest ShortRest }
              let attack = { look with Kind = Attack(tam, None) }
              let fled = { look with Kind = Flee here }
              Expect.isTrue (waits world [] [ rest ] nothing) "a rest"
              Expect.isTrue (waits world [] [ attack ] nothing) "an attack"
              Expect.isTrue (waits world [] [ fled ] nothing) "flight"
              Expect.isTrue (waits world [ PartyMoved(here, []) ] [ look ] nothing) "leaving"
              Expect.isTrue (waits world [] [ look ] { nothing with Answered = true }) "an answer of its own"
              Expect.isTrue (waits world [] [ look ] { nothing with Joining = true }) "an ask to join"
              Expect.isTrue (waits world [] [ look ] { nothing with Asked = true }) "a truth asked for"
              Expect.isTrue (waits world [] [ look ] { nothing with InTheWay = true }) "somebody in the way"

              let complicated =
                  { world with
                      Notebook =
                          { world.Notebook with
                              Pending = [ Complication None ] } }

              Expect.isTrue (waits complicated [] [ look ] nothing) "a complication due"
          } ]

/// Act 1's first node beat waits at the inn, its second at the foundry, with a clue at the start that names it. Only
/// the inn and the foundry are bound, the foundry away from the party.
let private wayWorld () =
    let world = arcWorld ()
    let foundry, inn = keyOf "Tallow Foundry" world, keyOf "The Gull Inn" world

    let world =
        Evolve.fold
            world
            [ CastBound(foundry, EntityRef.Location(LocationId "foundry"), 0)
              CastBound(inn, EntityRef.Location(LocationId "gull-inn"), 0) ]

    let arc = arcOf world

    let shaped (beat: Beat) =
        if beat.Key = BeatKey "a2" then
            { beat with
                Needs = [ inn ]
                Routes = [] }
        elif beat.Key = BeatKey "a3" then
            { beat with
                Needs = [ foundry ]
                Routes =
                    [ { Text = "Smoke, they say."
                        Via = Some arc.Opening.Place }
                      { Text = "A carter is heading to the Tallow Foundry."
                        Via = Some arc.Opening.Place }
                      { Text = "The Tallow Foundry smoke is black."
                        Via = Some arc.Opening.Place } ] }
        else
            { beat with Needs = [] }

    { world with
        Arc =
            Some
                { arc with
                    Beats = arc.Beats |> List.map shaped } }

let private moor = LocationId "moor"

let private place (id: LocationId) (tags: Set<string>) =
    LocationCreated
        { Id = id
          Name = Id.location id
          Description = ""
          Visual = ""
          Exits = []
          Tags = tags }

/// The way world with the party at a place where no event waits.
let private onMoor () =
    { Evolve.fold (wayWorld ()) [ place moor Set.empty; place (LocationId "gull-inn") Set.empty ] with
        PartyLocation = moor }

let private looked (success: bool) =
    let roll =
        { Faces = [ 12 ]
          Kept = 12
          Modifier = 0
          Total = 12
          Advantage = Normal }

    [ Checked((arcWorld ()).Party.Head, SkillCheck Perception, 10, roll, success) ]

let private wayTests =
    testList
        "the way to an event"
        [ test "a won look tells the way to an event elsewhere, once, in code's words (#469)" {
              let world = onMoor ()

              let events, words = Expect.wantSome (WayClue.tell world [ blank ] (looked true) None) "told"

              Expect.stringContains words "the Gull Inn" "the aim's event, by its place"
              let after = Evolve.fold world events
              Expect.equal (WayClue.told events) (Some words) "in the log"

              Expect.isTrue
                  (after.Locations[moor].Exits |> List.exists (fun exit -> exit.To = LocationId "gull-inn"))
                  "a way from where it was found"

              Expect.equal
                  (StoryArc.wayToTell (fun _ -> true) after |> Option.map (fun (beat, _) -> beat.Key))
                  (Some(BeatKey "a3"))
                  "then another event's"
          }

          test "nothing on a failed roll, at the event's own place or on the road (#469)" {
              let world = onMoor ()
              Expect.isNone (WayClue.tell world [ blank ] (looked false) None) "a failed roll"

              let there =
                  { world with
                      PartyLocation = LocationId "gull-inn" }

              Expect.equal
                  (StoryArc.wayToTell (fun _ -> true) there |> Option.map (fun (beat, _) -> beat.Key))
                  (Some(BeatKey "a3"))
                  "not the one here"

              let road =
                  { Evolve.fold world [ place (LocationId "verge") (Set [ World.roadside ]) ] with
                      PartyLocation = LocationId "verge" }

              Expect.isNone (WayClue.tell road [ blank ] (looked true) None) "on the road"
          }

          test "an event whose lead is earned and has no way yet comes before the aim (#469)" {
              let world = Evolve.fold (onMoor ()) [ BeatOpened(BeatKey "a3", 2) ]

              Expect.equal (StoryArc.aim world |> Option.map _.Key) (Some(BeatKey "a2")) "the story leans elsewhere"

              Expect.equal
                  (StoryArc.wayToTell (fun _ -> true) world |> Option.map (fun (beat, _) -> beat.Key))
                  (Some(BeatKey "a3"))
                  "the earned one first"

              // A place that may not be named is passed over for the next event's.
              Expect.equal
                  (StoryArc.wayToTell (fun own -> own.Name <> "Tallow Foundry") world
                   |> Option.map (fun (beat, _) -> beat.Key))
                  (Some(BeatKey "a2"))
                  "the next"
          }

          test "every act: the way to each of the act's events is told, the turning point's when the others are over" {
              let start = onMoor ()
              let arc = arcOf start

              let inn = arc.Cast |> List.find (fun entry -> entry.Name = "The Gull Inn")

              let entry =
                  { inn with
                      Key = CastKey "far-tower"
                      Name = "Far Tower"
                      Bound = None }

              for number in [ 1; 2; 3 ] do
                  let template = beat "a2" start

                  let event (key: string) (turn: bool) (order: int) : Beat =
                      { template with
                          Key = BeatKey key
                          Act = number
                          Turn = turn
                          Needs = [ entry.Key ]
                          Opened = None
                          Reached = None
                          Routes = []
                          What = key }

                  let world (beats: Beat list) =
                      { start with
                          Arc =
                              Some
                                  { arc with
                                      Cast = arc.Cast @ [ entry ]
                                      Beats = beats
                                      Acts =
                                          arc.Acts
                                          |> List.map (fun act ->
                                              { act with
                                                  Began = if act.Number <= number then Some 0 else None
                                                  Ended = if act.Number < number then Some 0 else None }) } }

                  let told (world: World) =
                      StoryArc.wayToTell (fun _ -> true) world |> Option.map (fun (beat, _) -> beat.Key)

                  let smaller = event "n" false 1
                  let turning = event "t" true 2

                  Expect.equal (told (world [ smaller; turning ])) (Some(BeatKey "n")) $"act {number}: smaller first"

                  Expect.equal
                      (told (world [ { smaller with Reached = Some 3 }; turning ]))
                      (Some(BeatKey "t"))
                      $"act {number}: then the turning point"
          }

          test "a place told for an event that is over is told once more, for the next one there (#288)" {
              let start = onMoor ()
              let arc = arcOf start
              let inn = arc.Cast |> List.find (fun entry -> entry.Name = "The Gull Inn")
              let template = beat "a2" start

              let event (key: string) (turn: bool) : Beat =
                  { template with
                      Key = BeatKey key
                      Turn = turn
                      Needs = [ inn.Key ]
                      Opened = None
                      Reached = None
                      Routes = []
                      What = key }

              let world (beats: Beat list) (told: string list) =
                  { start with
                      Arc = Some { arc with Beats = beats }
                      WaysFound = told |> List.map BeatKey |> Set.ofList }

              let told (world: World) =
                  StoryArc.wayToTell (fun _ -> true) world |> Option.map (fun (beat, _) -> beat.Key)

              let first = event "n" false
              let over = { first with Reached = Some 3 }
              let turning = event "t" true

              Expect.equal (told (world [ first; turning ] [ "n" ])) None "told, and its event still waits"
              Expect.equal (told (world [ over; turning ] [ "n" ])) (Some(BeatKey "t")) "once more for the next"
              Expect.equal (told (world [ over; turning ] [ "n"; "t" ])) None "and then not again"

              let there =
                  { world [ over; turning ] [ "n" ] with
                      PartyLocation = LocationId "gull-inn" }

              Expect.equal (told there) None "nor to the place the party stands at"
          }

          test "a place whose name gives away somebody unmet is not told by it" {
              let world = onMoor ()

              let secret =
                  { (arcOf world).Cast.Head with
                      Key = CastKey "hidden-one"
                      Name = "Oriel"
                      Kind = CastPerson
                      Bound = None }

              let world =
                  { world with
                      Arc =
                          Some
                              { arcOf world with
                                  Cast = secret :: (arcOf world).Cast } }

              Expect.isFalse (PlayersView.mayName [] world None "Oriel's Cellar") "it would name them"
              Expect.isTrue (PlayersView.mayName [] world None "Salt Cellar") "an ordinary name"
          }

          test "a sound only where somebody is there or the event brings somebody (#383)" {
              // Every sentence that code may tell at this place: the number of pages picks one.
              let sentences (world: World) =
                  [ for count in 1..12 ->
                        WayClue.tell world (List.replicate count blank) (looked true) None
                        |> Option.map snd
                        |> Option.defaultValue "" ]

              let isSound (words: string) = words.Contains "sounds"
              let nobody = onMoor ()
              Expect.isFalse (sentences nobody |> List.exists isSound) "nobody is at the inn"
              Expect.hasLength (sentences nobody |> List.distinct) 3 "the other sentences stay"

              let keeper life =
                  { (arcWorld().Characters[tam]) with
                      Id = CharacterId "keeper"
                      Name = "Keeper"
                      Kind = NonPlayer
                      Life = life
                      Location = LocationId "gull-inn" }

              let withKeeper life = Evolve.fold nobody [ CharacterCreated(keeper life) ]
              Expect.isTrue (sentences (withKeeper Alive) |> List.exists isSound) "somebody is there"
              Expect.isFalse (sentences (withKeeper Dead) |> List.exists isSound) "the dead make no sound"

              let needing =
                  { nobody with
                      Arc =
                          Some
                              { arcOf nobody with
                                  Beats =
                                      (arcOf nobody).Beats
                                      |> List.map (fun beat ->
                                          { beat with
                                              Needs = beat.Needs @ [ keyOf "Oriel" nobody ] }) } }

              Expect.isTrue (sentences needing |> List.exists isSound) "the event needs a person"

              Expect.hasLength
                  (List.distinct [ for pick in 0..5 -> WayClue.sentence true false None "Inn" pick ])
                  2
                  "back"
          }

          test "a name with The takes a small letter after the quoted words" {
              let words = WayClue.sentence false true (Some "The Gutter-Rat") "Fish Market" 0
              Expect.stringContains words "\" the Gutter-Rat said." "small"
          }

          test "a person asked says it; a place the party has been to is named as back there, with no new way (#469)" {
              let friend =
                  { (arcWorld().Characters[tam]) with
                      Id = CharacterId "oriel"
                      Name = "Oriel"
                      Kind = NonPlayer
                      Attitude = Friendly
                      // People in play have a stat block too.
                      StatBlock = Some "commoner"
                      Location = moor }

              let world = Evolve.fold (onMoor ()) [ CharacterCreated friend ]

              let been =
                  { blank with
                      Events = [ PartyMoved(LocationId "gull-inn", [ (arcWorld ()).Party.Head ]) ] }

              let events, words = Expect.wantSome (WayClue.tell world [ been ] (looked true) (Some friend)) "told"

              Expect.stringContains words "Oriel" "said by the one asked"
              Expect.stringContains words "back" "a place behind them"
              Expect.isFalse (events |> List.exists _.IsExitAdded) "the map offers it already"

              let dead = { friend with Life = Dead }

              let _, words = Expect.wantSome (WayClue.tell world [ been ] (looked true) (Some dead)) "told"

              Expect.isFalse (words.Contains "Oriel") "the dead say nothing"
          }

          test "an opened event that waits at a place is no longer what the story leans on" {
              let world = wayWorld ()
              Expect.equal (StoryArc.aim world |> Option.map _.Key) (Some(BeatKey "a2")) "the first"
              let opened = Evolve.fold world [ BeatOpened(BeatKey "a2", 1) ]
              Expect.equal (StoryArc.aim opened |> Option.map _.Key) (Some(BeatKey "a3")) "the next"
          }

          test "a smaller number of smaller events brings the turning point of a short story" {
              let world = placed ()

              let one =
                  Evolve.fold
                      { world with
                          Scale = Some StoryScale.Short }
                      [ BeatReached(BeatKey "a2", 2) ]

              Expect.isTrue (StoryArc.atParty one |> List.tryHead |> Option.exists _.Turn) "one is enough"
          }

          test "after a turning point the way is to the new act's events, not the old one's" {
              let world = placed ()
              let turn = (StoryArc.turnOf 1 (arcOf world)).Value
              let after = Evolve.fold world (BeatReached(turn.Key, 3) :: StoryArc.ended (arcOf world) 3 1)

              Expect.isNone (StoryArc.nextFrom after turn) "the second act has no placed event yet"
          }

          test "a person a page has named and who is elsewhere is waited for; the dead and the unmet are not" {
              let world = placed ()
              let arc = arcOf world
              let oriel = arc.Cast |> List.find (fun entry -> entry.Name = "Oriel")

              let person =
                  { (world.Characters[tam]) with
                      Id = CharacterId "oriel"
                      Name = "Oriel"
                      Location = LocationId "gull-inn" }

              let beat =
                  { (beat "a2" world) with
                      Needs = [ oriel.Key ] }

              let world = Evolve.fold world [ CharacterCreated person; CastBound(oriel.Key, Character person.Id, 0) ]

              let named =
                  [ { blank with
                        Narration = "Oriel watches." } ]

              Expect.isEmpty (StoryArc.awaited world [] beat) "nobody has heard of them"
              Expect.equal (StoryArc.awaited world named beat |> List.map _.Name) [ "Oriel" ] "waited for"
              let dead = Evolve.fold world [ LifeChanged(person.Id, Dead) ]
              Expect.isEmpty (StoryArc.awaited dead named beat) "not the dead"
          }

          test "who is asked about: a person the page names whom the log has elsewhere (#573)" {
              let start = placed ()

              let person =
                  { (start.Characters[tam]) with
                      Id = CharacterId "oriel"
                      Name = "Oriel"
                      Attitude = Indifferent
                      Location = LocationId "gull-inn" }

              let names (person: Character) (change: Page -> Page) =
                  let earlier =
                      { blank with
                          Number = 1
                          Events =
                              [ for who in start.Characters.Values -> CharacterCreated who ]
                              @ [ CharacterCreated person ] }

                  let last =
                      change
                          { blank with
                              Number = 2
                              Narration = "Oriel watches from the door." }

                  Beside.asked [ earlier; last ] |> List.map _.Name

              Expect.equal (names person id) [ "Oriel" ] "asked about"

              for why, person, change in
                  [ "dead", { person with Life = Dead }, id
                    "a foe", { person with Attitude = Hostile }, id
                    "held",
                    { person with
                        Conditions = person.Conditions.Add(Restrained, None) },
                    id
                    "with the party already",
                    { person with
                        Location = Evolve.empty.PartyLocation },
                    id
                    "only in speech",
                    person,
                    (fun (page: Page) ->
                        { page with
                            Narration = "\"Where is Oriel?\" asks Bram." })
                    "a round", person, (fun page -> { page with Round = Some 1 })
                    "moved by this page",
                    person,
                    (fun page ->
                        { page with
                            Events = [ CharacterMoved(person.Id, LocationId "far-off") ] }) ] do
                  Expect.isEmpty (names person change) why

              let another name (page: Page) =
                  { page with
                      Events =
                          [ CharacterCreated
                                { person with
                                    Id = CharacterId "other"
                                    Name = name } ] }

              Expect.isEmpty (names person (another "Oriel")) "two of one name: which of them?"
              Expect.isEmpty (names person (another "Oriel's Creditor")) "the page may name the other"
              Expect.equal (names person (another "Netta")) [ "Oriel" ] "somebody else does not matter"
          }

          test "who is asked about: called by a part of their name (#493)" {
              let start = placed ()

              let someone id name place =
                  CharacterCreated
                      { (start.Characters[tam]) with
                          Id = CharacterId id
                          Name = name
                          Attitude = Indifferent
                          Location = place }

              let far = LocationId "gull-inn"
              let silas = someone "silas" "Silas the Sullen" far
              let voss = someone "voss" "Captain Mirelle Voss" far
              let warden = someone "warden" "The Iron Warden" far
              let captain = someone "captain" "The Captain" far
              let sister = someone "sister" "Silent Sister" far
              let ferryman = someone "ferryman" "The Old Ferryman" far

              let dead name =
                  CharacterCreated
                      { (start.Characters[tam]) with
                          Id = CharacterId "dead"
                          Name = name
                          Life = Dead
                          Location = start.PartyLocation }

              let asked people beat narration =
                  let earlier =
                      { blank with
                          Number = 1
                          Events = [ for who in start.Characters.Values -> CharacterCreated who ] @ people }

                  Beside.asked
                      [ earlier
                        { blank with
                            Number = 2
                            Beat = beat
                            Narration = narration } ]
                  |> List.map _.Name

              for people, narration, name in
                  [ [ silas ], "Silas recoils from the tide.", "Silas the Sullen"
                    [ silas ], "They shout at the hut until Silas opens.", "Silas the Sullen"
                    [ voss ], "Mirelle keeps pace with them.", "Captain Mirelle Voss"
                    [ voss ], "Beside them, Voss lowers the lamp.", "Captain Mirelle Voss"
                    [ ferryman ], "The Ferryman comes after them over the stones.", "The Old Ferryman"
                    [ silas; voss ], "Voss says nothing.", "Captain Mirelle Voss"
                    [ warden ], "The Warden bars the door.", "The Iron Warden"
                    [ warden ], "Bram bows to the Warden. Mira does not.", "The Iron Warden"
                    [ captain ], "The Captain raises her glass.", "The Captain"
                    [ sister ], "Silent Sister kneels beside them.", "Silent Sister" ] do
                  Expect.equal (asked people "They go on." narration) [ name ] narration

              for people, narration, why in
                  [ [ silas ], "The sullen sky hangs low.", "a plain word"
                    [ silas ], "\"Where is Silas?\" asks Bram.", "only in speech"
                    [ voss ], "A captain shouts at the crew.", "a title"
                    [ silas; someone "other" "Silas Marr" start.PartyLocation ], "Silas nods.", "two of that name"
                    [ silas; someone "other" "Captain Silas" start.PartyLocation ],
                    "Silas nods.",
                    "the other's last name"
                    [ silas; dead "Silas Marr" ], "They carry Silas to the grave.", "a dead one of that name"
                    [ ferryman ], "They pass a ferryman at work.", "it may be any ferryman"
                    [ ferryman ], "The old jetty groans.", "a word that describes"
                    [ warden ], "Warden Brannoch nods.", "a title before another's name"
                    [ warden ], "The Iron Warden Brannoch nods.", "the whole of it before another's name"
                    [ captain ], "They follow Captain Hale aboard.", "another captain"
                    [ sister ], "Sister Odile lights the lamp.", "another sister"
                    [ captain; someone "other" "Captain Hale" start.PartyLocation ],
                    "The Captain raises her glass.",
                    "the captain beside them" ] do
                  Expect.isEmpty (asked people "They go on." narration) why

              let page = "They hurry through the alleys, a firm grip on the trembling man."

              Expect.isEmpty
                  (asked [ silas ] "They lead Silas to the inn." page)
                  "the plan alone names him: the page may keep him unknown"
          }

          test "only a sure 'with the heroes' in both orders moves somebody (#573)" {
              let answers first second =
                  List.zip
                      Beside.orders
                      [ Some(Map [ "A", first; "B", 1.0 - first ]); Some(Map [ "C", second; "B", 1.0 - second ]) ]

              Expect.isTrue (Beside.isWith (answers 0.97 0.96)) "sure twice"
              Expect.isFalse (Beside.isWith (answers 0.97 0.94)) "sure once"
              Expect.isFalse (Beside.isWith [ Beside.orders.Head, None ]) "no odds"
              Expect.isFalse (Beside.isWith []) "not asked"
          }

          test "an event's own words put it at a place, not where something goes, comes from or belongs (#551)" {
              let places = [ "Fish Market"; "Fish Market Stall"; "The Customs House"; "Pine Woods" ]

              for words, place in
                  [ "A boy hides in the Fish Market.", Some "Fish Market"
                    "A guard sleeps behind the Fish Market Stall.", Some "Fish Market Stall"
                    "Coins glint at the edge of the Pine Woods.", Some "Pine Woods"
                    "The Customs House burns.", Some "The Customs House"
                    "A thief runs, chased through the fish market.", Some "Fish Market"
                    "A trail of slime leads toward the Pine Woods.", None
                    "A trail leads toward the edge of the Pine Woods.", None
                    "A crate bears the crest of the Customs House.", None
                    "A bell rings, stolen from a stall in the Fish Market.", Some "Fish Market"
                    "A messenger collapses, gasping about a meeting in the Fish Market.", None
                    "The Fish Market's oldest trader weeps.", None ] do
                  Expect.equal (StoryArc.placeByWords places words) place words
          }

          test "an event with no place waits where its words put it, in the plan or only in the world (#551)" {
              let world = arcWorld ()
              let cast = (arcOf world).Cast

              let told what =
                  { beat "a3" world with
                      What = what
                      Needs = [] }

              let placeOf cast beat = StoryArc.placeNeed cast beat |> Option.map _.Name

              let inPlan, more = StoryArc.placedByWords world 4 cast (told "Oriel waits near the Tallow Foundry.")
              Expect.isEmpty more "the plan has it"
              Expect.equal (placeOf cast inPlan) (Some "Tallow Foundry") "the plan's place"

              let name = world.Locations[here].Name
              let inWorld, more = StoryArc.placedByWords world 4 cast (told $"A gull falls dead at {name}.")
              Expect.equal (placeOf (cast @ more) inWorld) (Some name) "the world's place"

              for entry in more do
                  Expect.equal entry.Bound (Some(Location here, 4)) "bound at once"
                  Expect.isFalse (cast |> List.exists (fun held -> held.Key = entry.Key)) "a key of its own"

              // The next event there takes the same entry.
              let again, none = StoryArc.placedByWords world 4 (cast @ more) (told $"A bell rings at {name}.")
              Expect.isEmpty none "not cast twice"
              Expect.equal again.Needs inWorld.Needs "the same place"

              let silent = told "A bell rings."
              Expect.equal (StoryArc.placedByWords world 4 cast silent) (silent, []) "no place, no change"

              let planned = beat "a1" world

              Expect.equal
                  (StoryArc.placedByWords
                      world
                      4
                      cast
                      { planned with
                          What = $"It breaks at {name}." }
                   |> fst
                   |> _.Needs)
                  planned.Needs
                  "the plan's own place stays"
          }

          test "the places of the act that is on are made, whichever act it is (#551)" {
              let world = arcWorld ()
              let arc = arcOf world
              let names world = StoryArc.unmadePlaces world |> List.map _.Name
              Expect.equal (names world) [ "Tallow Foundry" ] "act 1's"

              let third =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Acts =
                                      arc.Acts
                                      |> List.map (fun act ->
                                          { act with
                                              Began = Some 0
                                              Ended = if act.Number < 3 then Some 0 else None }) } }

              Expect.equal (names third) [ "The Gull Inn" ] "act 3's"
          }

          test "a thing and a place of one name are both cast, and a route there is at the place" {
              let drafted: ArcDraft.Cast list =
                  [ cast "Bell Vault" ArcDraft.Thing "a locked chest so named"
                    cast "Bell Vault" ArcDraft.Place "where the bell lies" ]

              let entries, problems = StoryArc.castOf "k" world 0 [] drafted
              Expect.isEmpty problems "no problem"
              Expect.equal entries.Length 2 "both"

              Expect.equal (StoryArc.keyOfName entries "Bell Vault") (Some entries[1].Key) "the place"
          } ]

[<Tests>]
let tests =
    testList "story arc" [ spineTests; playTests; safeTests; editTests; keyTests; arrivalTests; wayTests ]

[<Tests>]
let typedGoingTests =
    testList
        "a typed going to a place a way was told to (#288)"
        [ test "the going comes first, and what may lose a roll or go wrong stays a normal turn" {
              let before = arcWorld ()
              let arc = arcOf before
              let beat = arc.Beats.Head
              let millKey = beat.Needs.Head

              let made, _ =
                  apply
                      before
                      [ CreateLocation
                            { Name = "Old Mill"
                              Description = "a mill"
                              Visual = "a mill"
                              ConnectTo = Some(Place "here")
                              WayThere = "down the lane"
                              WayBack = "back up the lane"
                              PartyEntersNow = false } ]

              let cast =
                  arc.Cast
                  |> List.map (fun entry ->
                      if entry.Key = millKey then
                          { entry with
                              Bound = Some(EntityRef.Location(LocationId "old-mill"), 0) }
                      else
                          entry)

              let world =
                  { made with
                      Arc = Some { arc with Cast = cast } }

              let pages =
                  [ { blank with
                        Events = [ WayFound(beat.Key, "a clue", 1) ] } ]

              let going words = PartyMove.goingFor pages world words

              for words in
                  [ "We go to the Old Mill."
                    "We head back to the Old Mill to ask about the bell."
                    "We decide to walk toward the old mill. Once there we search it." ] do
                  Expect.equal (going words) (Some(LocationId "old-mill")) words

              for words in
                  [ "We creep toward the Old Mill."
                    "We go to the Old Mill on tiptoe."
                    "We go covertly to the Old Mill."
                    "We walk softly to the Old Mill."
                    "We climb to the Old Mill."
                    "Should we go to the Old Mill?"
                    "We go to the Old Mill tomorrow."
                    "We ask the way to the Old Mill."
                    "We follow the man who ran to the Old Mill."
                    "We go to the stall and ask after the Old Mill."
                    "We search the stall and go to the Old Mill." ] do
                  Expect.isNone (going words) words

              Expect.isNone (PartyMove.goingFor [] world "We go to the Old Mill.") "no way was told"

              // To begin the page there (#574) no way need be told, and how they walk is rolled for there.
              let walking words = PartyMove.walkFor [] world words
              let names = World.heroes world |> List.map (fun hero -> hero.Name.Split(' ')[0])
              let all = String.concat " and " names

              for words in
                  [ "We go to the Old Mill and look around."
                    "We creep quietly toward the Old Mill to listen at the door."
                    $"{all} walk to the Old Mill, and {names.Head} asks the miller about the bell."
                    $"We go back to the Old Mill, and {names.Head} shoots at the miller before he can run."
                    "Off to the Old Mill! We hide behind the wheel."
                    "We go down the back stairs and out to the Old Mill to find him."
                    "We walk along the old shore path toward the Old Mill and listen."
                    "We follow the trail of scuffs and drag marks back toward the Old Mill."
                    "We quickly go back down the stairs to the Old Mill and look around."
                    "Let's get over to the Old Mill and see if anybody is there."
                    "Tired or not, we go to the Old Mill and look around."
                    "With the lantern lit, we walk to the Old Mill and listen."
                    "We go back up the Old Mill and look around."
                    "We walk down the Old Mill, looking for tracks."
                    "We go back up the Old Mill to the broken cart."
                    // Two lines of saved stories, in other words (#589, docs/design/log-behind-2.md section 5).
                    "We go to the Old Mill and wait politely until the miller puts his sack down."
                    "We go to the Old Mill, and we quietly wait for the miller."
                    "We go out through the gates to the Old Mill and look for where the marks lead."
                    "Let's head back to the old mill together."
                    // The lost goings of an evening's play (#589).
                    "We light the new lantern and go to the Old Mill. We read every name by its light."
                    "We gather our things and head to the Old Mill."
                    "We go back to the Old Mill. \"Now, the five gold?\" we say. \"We will not wait here.\"" ] do
                  Expect.equal (walking words) (Some(LocationId "old-mill")) words

              for words in
                  [ $"{names.Head} goes to the Old Mill."
                    $"{names.Head} goes to the Old Mill while the others wait."
                    "We look toward the Old Mill."
                    "We ask about the Old Mill."
                    "Tomorrow we go to the Old Mill."
                    "We go to the Old Mill tomorrow."
                    "We plan to go to the Old Mill."
                    "We want to go to the Old Mill."
                    "Can we go to the Old Mill?"
                    "We go to the Old Mill Pond."
                    "We go to the old mill's owner."
                    $"Go to the Old Mill, {names.Head}."
                    $"We go to the Old Mill, but {names.Head} stays here."
                    "We get the key to the Old Mill."
                    "Climb up to the Old Mill and listen."
                    "We climb the cliff to the Old Mill and look around."
                    "We scramble down to the Old Mill."
                    "We descend to the Old Mill and knock."
                    "We go up the cliff to the Old Mill."
                    $"We go to the Old Mill while {names.Head} keeps watch here."
                    $"We go to the Old Mill and {names.Head} keeps watch over the camp."
                    $"We go to the Old Mill, {names.Head} guards the camp here."
                    "Take the key to the Old Mill."
                    "We run back and bar the road to the Old Mill."
                    "We go over and listen at the door to the Old Mill."
                    "We run back and bar the door to the Old Mill."
                    $"We go to the Old Mill and {names.Head} waits."
                    "We go to the Old Mill and wait here for the rain to stop."
                    "We go to the Old Mill and knock, and the boy waits outside."
                    "We run back and bar the gate to the Old Mill."
                    "We go past the gates to the Old Mill."
                    "We go past the path to the Old Mill."
                    "We go up and block the road to the Old Mill."
                    "We follow the man on the road to the Old Mill."
                    "We move the cart on the road to the Old Mill."
                    "We go to the Old Mill at dawn."
                    "We go to the Old Mill in the morning."
                    "We go to the Old Mill once the rain stops."
                    "We go to the Old Mill, after searching the cellar."
                    "\"Run to the Old Mill and fetch the miller,\" we tell the boy."
                    "We leave a note to the Old Mill."
                    "We follow the smoke with our eyes to the Old Mill."
                    "We tell the miller that we go to the Old Mill."
                    "At dusk, we go to the Old Mill and look around."
                    "When it is dark, we go to the Old Mill and look around."
                    "Later that day, we go to the Old Mill and look around."
                    "If it is safe, we go to the Old Mill and look around."
                    "Taking the key, we go to the Old Mill and look around."
                    $"{names.Head} grabs the key, we go to the Old Mill and look around."
                    "We bar the door, we go to the Old Mill and look around."
                    "We go up the Old Mill Pond."
                    $"We go back up the Old Mill to {World.placeName world world.PartyLocation}."
                    "We look up the Old Mill."
                    "\"We go to the Old Mill,\" we lie to the guard."
                    "We light the signal fire and go to the Old Mill."
                    "We light the lantern and look over to the Old Mill."
                    "We pack the crates and go to the Old Mill."
                    "We don't go to the Old Mill." ] do
                  Expect.isNone (walking words) words

              // After something else, the walk ends the page there.
              let ending words = PartyMove.endsAt [] world words

              for words in
                  [ $"{names.Head} picks up the rope. We go out through the gates to the Old Mill and look for tracks."
                    "We thank the smith. Then we go to the Old Mill and wait quietly for the miller."
                    $"{names.Head} asks at the Old Mill for two beds, and we go there for the night." ] do
                  Expect.equal (ending words) (Some(LocationId "old-mill")) words

              for words in
                  [ "We thank the smith. We bar the gate to the Old Mill."
                    "We ask about the Old Mill, and the boy goes there."
                    "We ask about the Old Mill, and we go there tomorrow."
                    "We ask about the Old Mill. Do we go there?"
                    // Nobody here is led by the party.
                    "We lift the boy to his feet and lead him with us back to the Old Mill." ] do
                  Expect.isNone (ending words) words

              // Two legs in one breath end at the second.
              let pond =
                  { world.Locations[LocationId "old-mill"] with
                      Id = LocationId "far-pond"
                      Name = "Far Pond"
                      Exits = [] }

              let further =
                  Evolve.fold
                      world
                      [ LocationCreated pond
                        ExitAdded(
                            LocationId "old-mill",
                            { To = pond.Id
                              Label = "the way on"
                              Tags = Set.empty }
                        ) ]

              for words, ends in
                  [ "We go down to the Old Mill and out to the Far Pond, to look once more.", "far-pond"
                    "We go to the Old Mill and look out to the Far Pond.", "old-mill"
                    "We go to the Old Mill and ask the way to the Far Pond.", "old-mill" ] do
                  Expect.equal (PartyMove.walkFor [] further words) (Some(LocationId ends)) words

              // A prisoner of theirs is led along, and comes by code; a letter for somebody takes nobody along.
              let tam = CharacterId "tam-here"

              let withTam events =
                  Evolve.fold
                      world
                      (CharacterCreated
                          { world.Characters[world.Party.Head] with
                              Id = tam
                              Name = "Corvin"
                              Kind = NonPlayer
                              Attitude = Indifferent
                              Location = world.PartyLocation }
                       :: events)

              let bound = withTam [ BoundSet(tam, true); ConditionAdded(tam, Restrained, None) ]

              let leading =
                  "We lift the prisoner to his feet, leave his hands tied, and lead him with us back to the Old Mill. \"Come,\" we say."

              Expect.equal (PartyMove.endsAt [] bound leading) (Some(LocationId "old-mill")) "led along"

              for words in
                  [ "We ask the guard to lead him back to the Old Mill."
                    "Will we lead him back to the Old Mill?"
                    "We watch the guard, who will take him to the Old Mill." ] do
                  Expect.isNone (PartyMove.endsAt [] bound words) words

              for words, walks in
                  [ "We go to the Old Mill. We look for every letter for Corvin with a hooked wire.", true
                    "We go to the Old Mill and look for Corvin's letters.", true
                    "We go to the Old Mill with Corvin.", false
                    "We go to the Old Mill. Corvin comes along.", false ] do
                  Expect.equal (PartyMove.walkFor [] (withTam []) words).IsSome walks words

              // The meal's own hour has come: else a night or a day lies before the going.
              for hour, meal, goes in
                  [ 7, "breakfast", true
                    23, "breakfast", false
                    2, "breakfast", false
                    7, "supper", false
                    19, "supper", true
                    8, "lunch", false
                    13, "lunch", true
                    12, "dinner", true
                    23, "a quick meal", true ] do
                  let at =
                      { world with
                          Clock = GameTime(hour * 60) }

                  let words = $"After {meal} we go to the Old Mill and look around."
                  Expect.equal (PartyMove.walkFor [] at words).IsSome goes $"{hour}:00 {words}"

              Expect.isNone (walking $"{names.Head} needs some sleep, so we go to the Old Mill.") "they sleep first"

              // Said at the hour of its meal.
              let atMeal (words: string) (world: World) =
                  { world with
                      Clock = GameTime((if words.Contains "supper" then 19 else 8) * 60) }

              // A meal that is over, or how things stand, before the going (#587: the pay was asked for where the log had nobody).
              for words in
                  [ "After breakfast we go to the Old Mill. \"The job is done,\" we say."
                    "After supper, the party walks to the Old Mill and knocks."
                    "After a quick breakfast, we head to the Old Mill and knock."
                    "After our meal we walk to the Old Mill and look around."
                    "After we have eaten, we go to the Old Mill and look around."
                    "Once we have eaten we go to the Old Mill and look around."
                    $"{names.Head} wants to pray for better luck, so we visit the Old Mill and see who tends it."
                    $"{names.Head} needs a rope, so the party heads to the Old Mill and asks for one."
                    "It is getting late, so we head to the Old Mill and knock."
                    "The rain has stopped, so we walk to the Old Mill and look around."
                    "There is nothing more to find here, so they go to the Old Mill and look around."
                    "We are out of bread, so we go to the Old Mill and buy a loaf."
                    // Beginnings that the rule was not made from.
                    "Good morning! We go to the Old Mill and look around."
                    "Good morning, everybody. We go to the Old Mill and look around."
                    "What a fine day! We walk to the Old Mill and look around."
                    "The rain has stopped. We walk to the Old Mill and look around."
                    "Thank you kindly. We walk to the Old Mill and look around." ] do
                  Expect.equal (PartyMove.walkFor [] (atMeal words world) words) (Some(LocationId "old-mill")) words

              for words in
                  [ "After breakfast tomorrow we go to the Old Mill."
                    "After tomorrow's breakfast we go to the Old Mill."
                    "After the next meal we go to the Old Mill."
                    "After breakfast we go to the Old Mill tomorrow."
                    "After breakfast we plan to go to the Old Mill."
                    "After breakfast we want to go to the Old Mill."
                    "After breakfast we ask the way to the Old Mill."
                    $"After breakfast {names.Head} goes to the Old Mill."
                    $"After breakfast we go to the Old Mill, but {names.Head} stays here."
                    "After breakfast, do we go to the Old Mill?"
                    "After a good night's sleep we go to the Old Mill."
                    "After searching the cellar we go to the Old Mill."
                    "After the fight we go to the Old Mill."
                    "After breakfast and a look at the cellar we go to the Old Mill."
                    $"{names.Head} bars the door, so we go to the Old Mill and look around."
                    $"{names.Head} is picking the lock, so we go to the Old Mill and look around."
                    $"{names.Head} is tired, and we bar the door, so we go to the Old Mill and look around."
                    $"{names.Head} wants the key and takes it, so we go to the Old Mill and look around."
                    $"{names.Head} is tired, so {names.Head} goes to the Old Mill."
                    $"{names.Head} wants to search the cellar first, so we go to the Old Mill."
                    "We want to leave tomorrow, so we go to the Old Mill."
                    "We need a bed for tonight, so we plan to go to the Old Mill."
                    "It is late, so tomorrow we go to the Old Mill."
                    "The miller wants to go home, so they go to the Old Mill."
                    "The guards are tired, so they go to the Old Mill."
                    "Is it late, so we go to the Old Mill?"
                    // Found by a reader: a hero who stays, an act still to do, a later time, speech, other people.
                    $"{names.Head} is too tired to come, so we go to the Old Mill."
                    $"{names.Head} wants to rest here, so we go to the Old Mill."
                    $"{names.Head} is asleep, so we go to the Old Mill."
                    $"{names.Head} is to guard the camp, so we go to the Old Mill."
                    $"{names.Head} wants to keep watch over the cart, so we go to the Old Mill."
                    $"{names.Head} is still picking the lock, so we go to the Old Mill."
                    $"{names.Head} is busy searching the cellar, so we go to the Old Mill."
                    $"{names.Head} needs to bandage her arm, so we go to the Old Mill."
                    "We want to search this room, so we go to the Old Mill."
                    "We need to hide the chest, so we go to the Old Mill."
                    "We want to leave at dawn, so we go to the Old Mill."
                    "After the evening meal we go to the Old Mill."
                    $"\"After breakfast we go to the Old Mill,\" {names.Head} says."
                    "It is late for the children, so they go to the Old Mill."
                    "There is nothing here for the guards, so they go to the Old Mill."
                    "Once they have eaten, we go to the Old Mill." ] do
                  Expect.isNone (PartyMove.walkFor [] (atMeal words world) words) words

              // Whoever is here and named may be to come along: the page tells that.
              let corin =
                  { world.Characters[world.Party.Head] with
                      Id = CharacterId "corin"
                      Name = "Corin"
                      Kind = NonPlayer }

              let withCorin =
                  { world with
                      Characters = world.Characters.Add(corin.Id, corin) }

              Expect.isNone
                  (PartyMove.walkFor [] withCorin "We walk with Corin to the Old Mill and knock.")
                  "with Corin"

              Expect.isNone (PartyMove.walkFor [] withCorin "Corin, we go to the Old Mill and knock.") "said to Corin"

              Expect.isSome (PartyMove.walkFor [] withCorin "We walk to the Old Mill and knock.") "without"

              // Somebody else's reason, or one that names them: they may be to come along.
              for words in
                  [ "Corin wants to see his mother, so we go to the Old Mill and knock."
                    "Corin is tired, so they go to the Old Mill and knock."
                    $"{names.Head} wants to help Corin, so we go to the Old Mill and knock."
                    "After breakfast with Corin we go to the Old Mill and knock."
                    "Thank you, Corin. We go to the Old Mill and knock." ] do
                  Expect.isNone (PartyMove.walkFor [] (atMeal words withCorin) words) words

              // Page 12 of the evening of 31 December: "Veshey has signed" tells of them, and takes nobody along.
              for words in
                  [ "We go to the Old Mill and ask for our pay: Corin has signed."
                    "We go to the Old Mill to say that Corin has sworn." ] do
                  Expect.isSome (PartyMove.walkFor [] withCorin words) words

              for words in
                  [ "We go to the Old Mill: Corin has agreed to come."
                    "We go to the Old Mill: Corin has signed and we carry them."
                    "We go to the Old Mill: Corin has agreed to guide us."
                    "We go to the Old Mill: Corin has signed to be our guide."
                    "We go to the Old Mill and Corin has signed up to walk with us." ] do
                  Expect.isNone (PartyMove.walkFor [] withCorin words) words

              // Only the going: the map's button. Anything more is planned where they come to.
              let isOnly words = walking words |> Option.map (PartyMove.isOnlyGoing world words)

              for words in
                  [ "We go to the Old Mill."
                    "Off to the Old Mill!"
                    "We quickly go back down the stairs to the Old Mill together"
                    "OK, we go to the Old Mill"
                    "Okay then, let's go to the Old Mill."
                    "We go to the Old Mill right away."
                    "We go straight to the Old Mill, immediately!"
                    $"{all} walk to the Old Mill." ] do
                  Expect.equal (isOnly words) (Some true) words

              // A night there is more than the way, and these are no going of theirs.
              Expect.equal (isOnly "We go to the Old Mill for the night.") (Some false) "a rest"

              for words in [ "Right, the miller goes to the Old Mill."; "OK, Tam, go to the Old Mill." ] do
                  Expect.isNone (walking words) words

              for words in
                  [ "We go to the Old Mill and look around."
                    "We go to the Old Mill. We hide behind the wheel."
                    "We creep to the Old Mill."
                    "We follow the trail of scuffs and drag marks back toward the Old Mill."
                    "We go quietly to the Old Mill."
                    "We walk softly to the Old Mill."
                    "We go noiselessly to the Old Mill."
                    "We go secretly to the Old Mill."
                    "We go soundlessly to the Old Mill."
                    "We walk furtively to the Old Mill."
                    "We go covertly to the Old Mill."
                    "We go to the Old Mill on tiptoe."
                    "We go to the Old Mill to see who burned the Old Mill." ] do
                  Expect.equal (isOnly words) (Some false) words

              // Neither a companion alone nor the hero alone is everybody; "I" is the player, who takes the companion along.
              let withCompanion =
                  { withCorin with
                      Party = [ world.Party.Head; corin.Id ]
                      Characters = withCorin.Characters.Add(corin.Id, { corin with Joined = Some world.Clock }) }

              Expect.isNone
                  (PartyMove.walkFor [] withCompanion "Corin runs to the Old Mill to fetch help.")
                  "Corin alone"

              Expect.isNone
                  (PartyMove.walkFor [] withCompanion $"{names.Head} runs to the Old Mill to fetch help.")
                  "the hero alone"

              // Somebody told to wait here first, and then the walk (the second seam hunt). Any other act first keeps them here.
              for words, isSeen in
                  [ "Corin waits here. We go to the Old Mill and knock.", true
                    "Corin, wait here for us. We walk to the Old Mill and knock.", true
                    "Corin waits here. We search the stall. We go to the Old Mill.", false
                    "Corin waits here while we search the stall. We go to the Old Mill.", false
                    "Corin waits here. We walk with Corin to the Old Mill and knock.", false
                    "We search the stall. We go to the Old Mill.", false ] do
                  Expect.equal (PartyMove.walkFor [] withCorin words).IsSome isSeen words

              // A companion too: Corin stays where he waits.
              let waits = "Corin waits here. We go to the Old Mill and knock."
              let mill = PartyMove.walkFor [] withCompanion waits |> Option.get
              let told = Evolve.fold withCompanion (Escorted.waiting [] withCompanion waits [])
              let there = Evolve.fold told (fst (PartyMove.walk [] told waits mill))
              Expect.equal there.PartyLocation mill "at the mill"
              Expect.equal there.Characters[corin.Id].Location world.PartyLocation "he waits"

              for words in [ "I go"; $"{names.Head} and Corin go"; "We go" ] do
                  Expect.isSome (PartyMove.walkFor [] withCompanion $"{words} to the Old Mill to fetch help.") words
          } ]
