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

let private arcWorld () =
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

              Expect.isEmpty
                  (StoryArc.bind
                      after
                      3
                      [ ItemCreated
                            { (Seq.head after.Items.Values) with
                                Name = "Oriel" } ])
                  "kind"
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

          test "the turning point ends the act and begins the next; a node beat does not" {
              let start = arcWorld ()
              Expect.equal (StoryArc.reached (arcOf start) 5 (beat "a2" start)) [ BeatReached(BeatKey "a2", 5) ] "node"

              Expect.equal
                  (StoryArc.reached (arcOf start) 9 (beat "a1" start))
                  [ BeatReached(BeatKey "a1", 9); ActEnded(1, 9); ActBegan(2, 9) ]
                  "turn"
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

          test "feed waits when the notebook's slots are full" {
              let start = arcWorld ()

              let other =
                  { Truth = "x"
                    Clues = []
                    EarnedOn = None }

              let full =
                  { start.Notebook with
                      Secrets = [ other; { other with Truth = "y" } ] }

              Expect.equal (StoryArc.feed start false full).Secrets.Length 2 "no room"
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
              // No drift revision on a safe page, even when the count of the pages before it calls for one.
              let eight = opening :: [ for number in 1..8 -> pageAt number [] ]
              Expect.equal (StoryArc.trigger eight) (Some(Drift 8)) "drift outside"
              let safeNinth = eight @ [ pageAt 9 [ PlaceJudged(here, true) ] ]
              Expect.equal (StoryArc.drift safeNinth) 8 "still eight"
              Expect.isNone (StoryArc.trigger safeNinth) "none in a safe place"
              let progress = unsafe @ [ pageAt 9 [ CastBound(CastKey "k9", Character tam, 9) ] ]
              Expect.equal (StoryArc.drift progress) 0 "a bind is progress"
          }

          test "a trigger fires only after a turn page, and once asked it is not asked again" {
              let arc, detailed = drafted ()
              let opening = pageAt 0 (setupEvents @ [ ArcDrafted arc; detailed ])
              let eight = opening :: [ for number in 1..8 -> pageAt number [] ]
              Expect.equal (StoryArc.trigger eight) (Some(Drift 8)) "drift on a turn page"
              let round = eight @ [ { pageAt 9 [] with Round = Some 1 } ]
              Expect.isNone (StoryArc.trigger round) "none after a fight round"
              // A lost beat stays lost. The reviser was asked on page 2 and Core kept nothing: it is not asked again.
              let lost = [ opening; pageAt 1 []; pageAt 2 [ BeatGone(BeatKey "a2", 2) ] ]
              Expect.equal (StoryArc.trigger lost) (Some(BeatLost(BeatKey "a2"))) "asked for"

              let asked =
                  [ opening
                    pageAt 1 []
                    { pageAt 2 [ BeatGone(BeatKey "a2", 2) ] with
                        Arced = Some [ ArcRevised(BeatLost(BeatKey "a2"), 2) ] }
                    pageAt 3 [] ]

              Expect.isNone (StoryArc.trigger asked) "not again on the next page"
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
          }

          test "in a safe place no notebook clock ticks, a long rest included" {
              let clock: ProgressClock =
                  { Name = "c"
                    Owner = None
                    Steps = [ "a"; "b" ]
                    Filled = 0
                    Every = 1
                    Waited = 0
                    Stopped = false }

              let notebook =
                  { DmNotebook.Empty with
                      Clocks = [ clock ] }

              let opening =
                  { pageAt 0 setupEvents with
                      Plotted = Some notebook }

              let unsafe = Notebook.advance [ opening; pageAt 1 [] ] Notebook.noAnswers
              Expect.equal unsafe.Clocks.Head.Filled 1 "ticks"
              let safe = Notebook.advance [ opening; pageAt 1 [ PlaceJudged(here, true) ] ] Notebook.noAnswers
              Expect.equal safe.Clocks.Head.Filled 0 "still"
              Expect.isEmpty safe.Pending "no note"
          }

          test "the stuck run skips safe pages" {
              let loop = "Grey fog clings to the wet stones and the sea mutters beyond the dunes."

              let stuck number events =
                  { pageAt number events with
                      Narration = loop }

              let pages = [ pageAt 0 setupEvents; stuck 1 []; stuck 2 [] ]
              Expect.equal (Pacing.stuckRun pages) 1 "the first loop page is new prose"
              let safe = pages @ [ stuck 3 [ PlaceJudged(here, true) ] ]
              Expect.equal (Pacing.stuckRun safe) 1 "a safe page neither adds nor breaks"
              let after = safe @ [ stuck 4 [ PlaceJudged(here, false) ] ]
              Expect.equal (Pacing.stuckRun after) 2 "counted again"
              Expect.equal (Pacing.stuckRun []) 0 "no pages"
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
              Expect.isFalse (refused (RewordBeat(BeatKey "a3", "The ledger burns.")) (Drift 8)) "a waiting beat"
              Expect.isFalse (refused (MoveBeat(BeatKey "a3", 2)) (Drift 8)) "to a later act"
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

// ---------- A turning point's place (#469) ----------

let private plainArc = Expect.wantOk (StoryArc.ofSpine world here 0 spine) "passes"

/// The second call's answer for an act's turning point: the same event, at `place`.
let private moveTo (place: string) (turn: Beat) : ArcDraft.PlaceDraft =
    { Place = place
      What = turn.What
      Lead = turn.Lead
      Barrier = "" }

/// `plainArc` with its first turning point moved to the foundry.
let private journeyArc =
    let turn, added =
        Expect.wantOk
            (StoryArc.ofMove world 0 plainArc plainArc.Beats.Head (moveTo "Tallow Foundry" plainArc.Beats.Head))
            "moved"

    { plainArc with
        Beats = turn :: plainArc.Beats.Tail
        Cast = plainArc.Cast @ added }

/// The drafted arc with its act 1 open, before the foundry is made.
let private journeyStart () = Evolve.fold world [ ArcDrafted journeyArc ]

/// The foundry made with a way from Cliff Foot, and bound.
let private journeyMade (tags: string list) =
    let foundry = LocationId "tallow-foundry"
    let entry = journeyArc.Cast |> List.find (fun entry -> entry.Name = "Tallow Foundry")

    Evolve.fold
        (journeyStart ())
        [ LocationCreated
              { Id = foundry
                Name = entry.Name
                Description = entry.Name
                Visual = entry.Name
                Exits = []
                Tags = Set.empty }
          ExitAdded(
              here,
              { To = foundry
                Label = "the way to the foundry"
                Tags = Set.ofList tags }
          )
          CastBound(entry.Key, Location foundry, 0) ]

let private journeyTests =
    testList
        "a turning point's place"
        [ test "the writer's move gives the turning point its place, and the way in" {
              let foundry = journeyArc.Cast |> List.find (fun entry -> entry.Name = "Tallow Foundry")

              Expect.equal
                  journeyArc.Beats.Head.Goal
                  (Some
                      { Place = foundry.Key
                        Far = false
                        Barrier = ""
                        Entered = None })
                  "goal"

              Expect.isFalse ((StoryArc.unused journeyArc).Contains foundry.Key) "kept in the cast"
          }

          test "a new name joins the cast as a place" {
              let turn = plainArc.Beats.Head

              let moved, added =
                  Expect.wantOk
                      (StoryArc.ofMove world 0 plainArc turn (moveTo "The Salt Stair [the-salt-stair]" turn))
                      "moved"

              let entry = Expect.wantSome (List.tryExactlyOne added) "one"
              Expect.equal (entry.Name, entry.Kind) ("The Salt Stair", CastPlace) "a place"
              Expect.equal (moved.Goal |> Option.map _.Place) (Some entry.Key) "the goal"
          }

          test "a place that is no good is refused" {
              let turn = plainArc.Beats.Head

              let refused (arc: Arc) (name: string) =
                  Expect.isError (StoryArc.ofMove world 0 arc turn (moveTo name turn)) name

              refused plainArc "Cliff Foot"
              refused plainArc "Cliff Foot [cliff-foot]"
              refused plainArc "the cliff foot"
              refused plainArc "Old Tam"

              refused
                  { plainArc with
                      Opening =
                          { plainArc.Opening with
                              Situation = "Smoke rises from the tallow foundry." } }
                  "Tallow Foundry"

              let second = plainArc.Beats |> List.filter _.Turn |> List.item 1

              let taken =
                  { journeyArc with
                      Beats = journeyArc.Beats }

              Expect.isError
                  (StoryArc.ofMove world 0 taken second (moveTo "Tallow Foundry" second))
                  "another act's place"
          }

          test "only open country puts a place days off" {
              let turn = plainArc.Beats |> List.filter _.Turn |> List.item 2

              let far (surrounds: Surrounds) =
                  let moved, _ =
                      Expect.wantOk
                          (StoryArc.ofMove
                              world
                              0
                              { plainArc with
                                  Surrounds = Some surrounds }
                              turn
                              (moveTo "Tallow Foundry" turn))
                          "moved"

                  moved.Goal.Value.Far

              Expect.isFalse (far Surrounds.Rooms) "rooms"
              Expect.isFalse (far Surrounds.Town) "town"
              Expect.equal (far Surrounds.Country) (StoryArc.far world turn.Act) "country"
          }

          test "the surroundings come from the odds, country when there are none" {
              let order = Some(Map [ "ONE", 0.8; "CITY", 0.1; "OPEN", 0.1 ])
              Expect.equal (StoryArc.surrounds [ order; order; order ]) Surrounds.Rooms "one building"
              Expect.equal (StoryArc.surrounds [ None; None; None ]) Surrounds.Country "none"
          }

          test "act 1 is never days off" { Expect.isFalse (StoryArc.far world 1) "a road" }

          test "the place is due until it is made" {
              let world = journeyStart ()
              Expect.isSome (StoryArc.goalDue world) "not made"
              Expect.isNone (StoryArc.goalDue (journeyMade [])) "made"
          }

          test "the turning point is not told away from its place, and is there" {
              let turn = journeyArc.Beats.Head
              let made = Evolve.fold (journeyMade []) [ BeatOpened(turn.Key, 0) ]
              Expect.isTrue (StoryArc.elsewhere made turn) "at Cliff Foot"
              Expect.isNone (StoryArc.nextTurn made) "not here"

              let there = Evolve.fold made [ PartyMoved(LocationId "tallow-foundry", world.Party) ]
              Expect.equal (StoryArc.nextTurn there |> Option.map _.Key) (Some turn.Key) "told at its place"
          }

          test "arriving opens it, with the act's other events not seen" {
              let beats, added = Expect.wantOk (StoryArc.ofDetail world 0 1 journeyArc detail) "detail"
              let shut = Evolve.fold world [ ArcDrafted journeyArc; ActDetailed(1, beats, added) ]
              let made = Evolve.fold (journeyMade []) [ ActDetailed(1, beats, added) ]
              Expect.isNone (StoryArc.toOpen made false) "not away from it"

              Expect.equal
                  (StoryArc.aim made |> Option.map _.Turn)
                  (Some false)
                  "away: the story leans to another event"

              Expect.isNone (StoryArc.toOpen shut false) "nor before the place is made"

              let there = Evolve.fold made [ PartyMoved(LocationId "tallow-foundry", world.Party) ]
              Expect.equal (StoryArc.toOpen there false |> Option.map _.Turn) (Some true) "here"
          }

          test
              "a barred way: another event of the act meets them outside, and the turning point is not told until they try" {
              let barred =
                  { journeyArc with
                      Beats =
                          journeyArc.Beats
                          |> List.map (fun beat ->
                              { beat with
                                  Goal =
                                      beat.Goal
                                      |> Option.map (fun goal ->
                                          { goal with
                                              Barrier = "The gate is shut." }) }) }

              let beats, added = Expect.wantOk (StoryArc.ofDetail world 0 1 barred detail) "detail"
              let turn = barred.Beats.Head

              let outside =
                  Evolve.fold
                      (journeyMade [])
                      [ ArcDrafted barred
                        ActDetailed(1, beats, added)
                        CastBound(turn.Goal.Value.Place, Location(LocationId "tallow-foundry"), 0)
                        PartyMoved(LocationId "tallow-foundry", world.Party) ]

              Expect.equal (StoryArc.atGate outside |> Option.map _.Key) (Some turn.Key) "outside"
              let door = StoryArc.toOpen outside false
              Expect.equal (door |> Option.map _.Turn) (Some false) "another event opens"

              let under = Evolve.fold outside [ BeatOpened(door.Value.Key, 1) ]
              Expect.equal (StoryArc.nextTurn under |> Option.map _.Turn) (Some false) "and is under way"

              // An event whose person is elsewhere is not brought to the door.
              let needy = door.Value.Needs

              if not needy.IsEmpty then
                  let away =
                      Evolve.fold outside [ for key in needy -> CastBound(key, Location(LocationId "cliff-foot"), 1) ]

                  Expect.notEqual (StoryArc.toOpen away false |> Option.map _.Key) (Some door.Value.Key) "not that one"

              let inside = Evolve.fold under [ GoalEntered(turn.Key, 2) ]
              Expect.isNone (StoryArc.atGate inside) "in"
              let opened = StoryArc.toOpen inside false
              Expect.equal (opened |> Option.map _.Key) (Some turn.Key) "the turning point opens"

              let told = Evolve.fold inside [ BeatOpened(turn.Key, 2) ]
              Expect.equal (StoryArc.nextTurn told |> Option.map _.Key) (Some turn.Key) "and is told"
          }

          test "a place that is there already is no act's place" {
              let there =
                  Evolve.fold
                      world
                      [ LocationCreated
                            { world.Locations[world.PartyLocation] with
                                Id = LocationId "the-tallow-foundry"
                                Name = "The Tallow Foundry"
                                Exits = [] } ]

              let turn = plainArc.Beats.Head

              Expect.isError
                  (StoryArc.ofMove there 0 plainArc turn (moveTo "Tallow Foundry" turn))
                  "not the one next door"
          }

          test "no open way there: the turning point is told as any other" {
              let made = journeyMade [ "locked" ]
              Expect.isNone (StoryArc.waitsAt made journeyArc.Beats.Head) "nobody can get there"
              Expect.isFalse (StoryArc.elsewhere made journeyArc.Beats.Head) "not held back"
          } ]

[<Tests>]
let tests = testList "story arc" [ spineTests; playTests; safeTests; editTests; keyTests; journeyTests ]
