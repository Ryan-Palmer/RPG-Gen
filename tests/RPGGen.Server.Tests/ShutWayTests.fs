/// A way that is shut until something has happened (#567, docs/design/shut-until.md), on a made-up campaign.
module RPGGen.Server.Tests.ShutWayTests

open System
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server
open RPGGen.Tests

let private land, private spec = Lands.openings |> Map.toList |> List.head
let private start = spec.StartName
let private nextDoor = spec.Nearby.Head.Name
let private seen = "Black water stands on the steps, up to the third one."
let private opened = "The steps are wet, and bare down to the floor."

let private moment name place (clues: string list) : Campaign.Moment =
    { What = $"Something loud happens as the lamps go out, {name}."
      Lead = $"Trouble {name} is brewing at {place}."
      Place = place
      Needs = []
      Waits = []
      Clues =
        clues
        |> List.mapi (fun index at ->
            { Text = $"Mark {index + 1} of {name}."
              At = at }) }

let private act name events big : Campaign.Act =
    { Question = $"What becomes of the town {name}?"
      Danger =
        { Name = $"The Rising {name}"
          Owner = StoryArc.nobody
          Wants = ""
          Steps = [ "It drips."; "It runs."; "It floods."; "It drowns." ] }
      Events = events
      Big = big }

let private place name : Campaign.Place =
    { Name = name
      Description = "A low room of old stone."
      Visual = "low stone room"
      Safe = false
      Hub = false }

let private way from toward shut : Campaign.Way =
    { From = from
      To = toward
      There = $"on to {toward}"
      Back = $"back to {from}"
      Shut = shut }

let private shutUntil until : Campaign.Shut option =
    Some
        { Seen = seen
          Open = opened
          Until = until }

let private gate, private cellar, private loft = "The Brine Gate", "The Deep Cellar", "The Salt Loft"

let private campaign: Campaign.Campaign =
    { Id = "made-up"
      Name = "Made Up"
      Line = "A town by the salt marsh."
      Region = None
      Start = Campaign.Land land
      Throughline = "The marsh wants its ground back."
      Truth = "An old sluice was left open."
      Ending = "Does the town stay dry?"
      Situation = "The heroes hear water under the floor."
      Acts =
        [ act
              "one"
              [ moment "alpha" loft [ start; gate; nextDoor ]; moment "beta" gate [ start; loft; nextDoor ] ]
              (moment "gamma" cellar [ start; gate; loft ])
          act "two" [ moment "delta" cellar [ start; gate; loft ] ] (moment "epsilon" gate [ start; cellar; loft ])
          act "three" [ moment "zeta" loft [ start; gate; cellar ] ] (moment "eta" cellar [ start; gate; loft ]) ]
      Places = [ place gate; place cellar; place loft ]
      Ways =
        [ way start gate None
          way gate cellar (shutUntil (Campaign.Until.Event(1, 1)))
          way start loft None ]
      People =
        [ { Name = "Wenna Pike"
            Pronouns = Pronouns.She
            Role = "She keeps the loft and hears the water."
            Wants = "a dry floor"
            Home = loft
            Look = "a broad woman in a salt-white apron"
            Attitude = Indifferent
            StatBlock = None
            Creature = false } ]
      Things =
        [ { Name = "Tin Key"
            Role = "It fits the sluice."
            Look = "a small bent key"
            At = loft } ] }

let private read (campaign: Campaign.Campaign) = CampaignStore.read (Json.serialize campaign)

/// The same with this for what opens the way.
let private until fact =
    { campaign with
        Ways =
            campaign.Ways
            |> List.map (fun way -> if way.Shut.IsSome then { way with Shut = shutUntil fact } else way) }

let private worldOf campaign =
    let ready = Expect.wantOk (read campaign) "reads"
    Evolve.fold Evolve.empty ready.Events, ready.Events

let private world, private opening = worldOf campaign
let private idOf (world: World) name = (world.Locations.Values |> Seq.find (fun place -> place.Name = name)).Id
let private at name (world: World) = Evolve.fold world [ PartyMoved(idOf world name, world.Party) ]
let private apply (world: World) ops = Decide.applyOps (Decide.unchecked (Rng.fixedRolls [ 10 ])) world ops

let private beatNamed name (world: World) =
    world.Arc.Value.Beats |> List.find (fun beat -> beat.What.Contains $"{name}.")

let private happened name (world: World) = Evolve.fold world [ BeatReached((beatNamed name world).Key, 1) ]

let private made name from enters =
    CreateLocation
        { Name = name
          Description = "a room"
          Visual = "a room"
          ConnectTo = from |> Option.map (fun (LocationId id) -> Place id)
          WayThere = "in"
          WayBack = "out"
          PartyEntersNow = enters }

let private refused (world: World) op (words: string) =
    let after, _, rejected = apply world [ op ]
    Expect.equal after.PartyLocation world.PartyLocation "they stay"
    Expect.exists (rejected |> List.collect _.Errors) (fun line -> line.Contains words) $"%A{op}: %A{rejected}"

let private pagesTo (names: string list) : Page list =
    let first = { Blank.page 0 with Events = opening }

    first
    :: (names
        |> List.mapi (fun index name ->
            { Blank.page (index + 1) with
                Events = [ PartyMoved(idOf world name, world.Party) ] }))

[<Tests>]
let tests =
    testList
        "a way that is shut until something has happened (#567)"
        [ test "both exits are shut on page 0, and what opens it is an event of the plan" {
              let shut = List.exactlyOne world.Shut
              Expect.equal shut.Until (Opener.Happened (beatNamed "alpha" world).Key) "the first event"

              for from, toward in [ gate, cellar; cellar, gate ] do
                  let exit =
                      world.Locations[idOf world from].Exits |> List.find (fun exit -> exit.To = idOf world toward)

                  Expect.isTrue (exit.Tags.Contains "locked") $"from {from}"
          }

          test "W1: no order of the Resolver goes through, or round it" {
              let there = at gate world
              let id = idOf world
              refused there (MoveParty(id cellar)) seen
              refused there (made cellar None true) "is shut"
              refused there (made cellar (Some(id gate)) true) "is shut"
              refused there (made "Drain" (Some(id cellar)) true) "is shut"
              refused there (AddExit(id gate, id cellar, "a hole")) "is shut"
              refused there (AddExit(id loft, id cellar, "a shaft")) "is shut"
              refused there (AddExit(id cellar, id start, "a shaft")) "is shut"
              // From elsewhere the refusal does not tell what they cannot see.
              let _, _, rejected = apply world [ MoveParty(id cellar) ]
              let errors = (List.exactlyOne rejected).Errors |> String.concat " "
              Expect.isFalse (errors.Contains seen) "not from afar"
              Expect.stringContains errors $"as far as {gate} [the-brine-gate]" "but how far they get"

              // Nor does anybody else come or go by it.
              let wenna = world.Characters.Values |> Seq.find (fun person -> person.Name = "Wenna Pike")
              let _, _, rejected = apply world [ MoveCharacter(wenna.Id, Place(Id.location (id cellar))) ]
              Expect.isNonEmpty rejected "Wenna"
          }

          test "a side room and every open way are as they were" {
              let there = at gate world
              let _, _, rejected = apply there [ made "Guard Room" (Some(idOf world gate)) true ]
              Expect.isEmpty rejected "a new room on this side"
              let _, _, rejected = apply there [ MoveParty(idOf world loft) ]
              Expect.isEmpty rejected "and the way back"
          }

          test "W1: the map's button gives the reason" {
              let there = at gate world
              let visited = Set.ofList [ idOf world start; idOf world gate ]
              let shown = PlayersView.seen (pagesTo [ gate ]) "" there

              match Travel.maySetOut shown visited (idOf world cellar) with
              | Error(Travel.Shut way) -> Expect.equal way.Seen seen "what is seen there"
              | other -> failtest $"%A{other}"
          }

          test "W1: nobody flees a fight by it" {
              let there = at gate world
              let wenna = there.Characters.Values |> Seq.find (fun person -> person.Name = "Wenna Pike")

              let there =
                  Evolve.fold
                      there
                      [ CharacterMoved(wenna.Id, there.PartyLocation); AttitudeChanged(wenna.Id, Hostile) ]

              let events, _ = Combat.ambush 7UL 3 there [ StartFight([ wenna.Id ], false, "she sets on them") ]

              let fighting = Evolve.fold there events
              let fight = Expect.wantSome fighting.Combat "a fight"

              let flee toward =
                  CombatOrders.fleeing
                      fighting
                      fight
                      [ for hero in fighting.Party do
                            { Actor = hero
                              Intent = "runs"
                              Kind = Flee(idOf world toward) } ]

              Expect.equal (flee cellar) (Error "that way is shut") "the shut way"
              Expect.equal (flee start) (Ok(idOf world start)) "the other"
          }

          test "W1: the next book finds every way open" {
              let pages =
                  pagesTo [ gate ]
                  |> List.map (fun page ->
                      if page.Number = 1 then
                          { page with
                              Events = page.Events @ [ BookClosed 1 ] }
                      else
                          page)

              let sequel = Expect.wantOk (Sequel.ofBook "Made Up" pages) "a sequel"
              Expect.isEmpty sequel.World.Shut "nothing is shut"

              for place in sequel.World.Locations.Values do
                  Expect.isFalse (place.Exits |> List.exists _.Tags.Contains("locked")) place.Name
          }

          test "it opens when the event has happened and the heroes stand at an end, and not from afar" {
              Expect.isEmpty (ShutWays.opened (at gate world)) "nothing has happened"
              let done' = happened "alpha" world
              Expect.isEmpty (ShutWays.opened done') "they are not there"
              let there = at gate done'
              let events = ShutWays.opened there
              Expect.equal events [ WayOpened(idOf world gate, idOf world cellar, opened) ] "now"
              let after = Evolve.fold there events
              Expect.isEmpty after.Shut "for good"
              let after, _, rejected = apply after [ MoveParty(idOf world cellar) ]
              Expect.isEmpty rejected "through"
              Expect.equal after.PartyLocation (idOf world cellar) "in"
              let back, _, rejected = apply after [ MoveParty(idOf world start) ]
              Expect.isEmpty rejected "and out"
              Expect.equal back.PartyLocation (idOf world start) "home"
          }

          test "it opens too when its event can happen no more, or its thing is held or destroyed" {
              let there = at gate world
              let gone = Evolve.fold there [ BeatGone((beatNamed "alpha" world).Key, 1) ]
              let anyway = [ WayOpened(idOf world gate, idOf world cellar, ShutWays.openAnyway) ]
              Expect.equal (ShutWays.opened gone) anyway "lost: nothing says that it happened"
              let over = Evolve.fold there [ ActEnded(1, 1) ]
              Expect.equal (ShutWays.opened over) anyway "its act is over"
              let keyed, _ = worldOf (until (Campaign.Until.Held "Tin Key"))
              let there = at gate keyed
              let key = (keyed.Items.Values |> Seq.find (fun item -> item.Name = "Tin Key")).Id
              Expect.isEmpty (ShutWays.opened there) "it lies in the loft"
              let held = Evolve.fold there [ ItemTransferred(key, HeldBy there.Party.Head) ]
              Expect.equal (ShutWays.opened held) [ WayOpened(idOf keyed gate, idOf keyed cellar, opened) ] "held"
              let broken = Evolve.fold there [ ItemDestroyed(key, "burnt") ]
              Expect.equal (ShutWays.opened broken) anyway "destroyed"
              let big, _ = worldOf (until (Campaign.Until.Event(1, 2)))
              Expect.isNonEmpty (ShutWays.opened (at gate (happened "beta" big))) "another event"
          }

          test "what is seen is told as they come, once, and what opens it when it opens" {
              let there = at gate world
              let came = [ PartyMoved(idOf world gate, world.Party) ]
              Expect.equal (ShutWays.told (pagesTo []) came there) [ seen ] "as they come"

              let told = pagesTo [ gate ] |> List.map (fun page -> { page with Summary = seen })
              Expect.isEmpty (ShutWays.told told [] there) "not again"
              Expect.equal (ShutWays.told (pagesTo [ gate ]) [] there) [ seen ] "unless the page left it out"

              let events = [ WayOpened(idOf world gate, idOf world cellar, opened) ]
              Expect.equal (ShutWays.told told events (Evolve.fold there events)) [ opened ] "open"
              Expect.equal (ShutWays.leftOut "Rain fell." [ seen ]) [ seen ] "code adds it"
              Expect.isEmpty (ShutWays.leftOut $"They look. {seen}" [ seen ]) "but not twice"

              let _, _, rejected = apply there [ MoveParty(idOf world cellar) ]

              Expect.equal
                  (ShutWays.notThrough there rejected)
                  [ "They do not get through: the way is shut." ]
                  "with no name"

              Expect.equal
                  (ShutWays.notThrough world rejected)
                  [ "They do not get there on this page." ]
                  "and from afar not that it is shut"
          }

          test "W2: random orders never bring the heroes behind it" {
              let random = Random 567

              for _ in 1..400 do
                  let step (world: World) _ =
                      let ids = world.Locations.Keys |> Seq.toArray
                      let any () = ids[random.Next ids.Length]
                      let names = [| gate; cellar; loft; start; "Drain"; "Shaft"; "Pit" |]

                      let op =
                          match random.Next 6 with
                          | 4 -> RemoveTag(EntityRef.Location(any ()), "locked")
                          | 5 -> SetTag(EntityRef.Location(any ()), "locked")
                          | 0 -> MoveParty(any ())
                          | 1 -> AddExit(any (), any (), "a path")
                          | _ ->
                              made
                                  names[random.Next names.Length]
                                  (if random.Next 4 = 0 then None else Some(any ()))
                                  (random.Next 2 = 0)

                      let after, _, _ = apply world [ op ]

                      if (World.shutBetween after after.PartyLocation (idOf after cellar)).IsNone then
                          failtest $"%A{op} leads behind it"

                      after

                  [ 1..25 ] |> List.fold step world |> ignore
          }

          test "a log with a shut way reads back" {
              let events =
                  [ yield! opening
                    yield! (fst (worldOf (until (Campaign.Until.Held "Tin Key")))).Shut |> List.map WayShut
                    WayOpened(idOf world gate, idOf world cellar, opened) ]

              let read = Expect.wantOk (Json.deserialize<Event list>(Json.serialize events)) "reads"
              Expect.equal read events "the same"
          }

          test "the big event of act 1 opens the ground of act 2" {
              let cellarOnlyLater =
                  { until (Campaign.Until.Big 1) with
                      Acts =
                          { campaign.Acts.Head with
                              Big = moment "gamma" loft [ start; gate; nextDoor ] }
                          :: campaign.Acts.Tail }

              let later, _ = worldOf cellarOnlyLater

              Expect.equal
                  (List.exactlyOne later.Shut).Until
                  (Opener.Happened (beatNamed "gamma" later).Key)
                  "the big one"

              Expect.isEmpty (ShutWays.opened (at gate (happened "alpha" later))) "not a smaller one"
              Expect.isNonEmpty (ShutWays.opened (at gate (happened "gamma" later))) "but the big one"
          }

          testTask "the plot step opens it after the event, where the heroes are" {
              let engine = Shared.create (new Net.Http.HttpClient()) Llm.defaults

              let calls: ArcStep.Calls =
                  { Ask = fun _ _ _ -> System.Threading.Tasks.Task.FromResult false
                    Sure = fun _ _ _ -> System.Threading.Tasks.Task.FromResult false
                    Writer = ArcStep.writer engine }

              let pages name =
                  pagesTo [ gate ]
                  |> List.map (fun page ->
                      if page.Number = 1 then
                          { page with
                              Events = page.Events @ [ BeatReached((beatNamed name world).Key, 1) ] }
                      else
                          page)

              let! events, _ = ArcStep.before calls (pages "alpha") System.Threading.CancellationToken.None
              Expect.contains events (WayOpened(idOf world gate, idOf world cellar, opened)) "opened"
              let! events, _ = ArcStep.before calls (pages "beta") System.Threading.CancellationToken.None

              Expect.isFalse
                  ((events: Event list) |> List.exists (fun (event: Event) -> event.IsWayOpened))
                  "another event opens nothing"
          }

          test "W3: a file whose way cannot do its work is refused, and says why" {
              let withWay change =
                  { campaign with
                      Ways = campaign.Ways |> List.map (fun way -> if way.Shut.IsSome then change way else way) }

              let saying change =
                  withWay (fun way ->
                      { way with
                          Shut = way.Shut |> Option.map change })

              for spoiled, reason in
                  [ until (Campaign.Until.Event(1, 3)), "waits for act 1, event 3, and there is none"
                    until (Campaign.Until.Event(4, 1)), "waits for act 4"
                    until (Campaign.Until.Big 9), "waits for act 9"
                    until (Campaign.Until.Held "Gold Key"), "'Gold Key' is no thing"
                    // Its own act's big event lies behind it; so does the event it waits for.
                    until (Campaign.Until.Big 1), "act 1, the big event cannot happen"
                    until (Campaign.Until.Event(2, 1)), "act 2, event 1 cannot happen in its act"
                    until (Campaign.Until.Big 3), "opens too late"
                    saying (fun shut -> { shut with Seen = "" }), "its Seen is empty"
                    saying (fun shut -> { shut with Open = String('a', 200) }), "its Open is longer"
                    saying (fun shut ->
                        { shut with
                            Seen = "Wenna Pike has barred it." }),
                    "its Seen tells of Wenna Pike"
                    { campaign with
                        Ways = way start gate (shutUntil (Campaign.Until.Event(1, 1))) :: campaign.Ways.Tail },
                    "is at the start" ] do
                  match read spoiled with
                  | Ok _ -> failtest $"let through: {reason}"
                  | Error reasons ->
                      Expect.exists reasons (fun line -> line.Contains reason) (String.concat "; " reasons)

              // The key behind its own door.
              let behind =
                  { until (Campaign.Until.Held "Tin Key") with
                      Things = campaign.Things |> List.map (fun thing -> { thing with At = cellar }) }

              Expect.isError (read behind) "the key lies behind the way"
          }

          test "W4: what opens it is sent to nobody" {
              let keyed, events = worldOf (until (Campaign.Until.Held "Tin Key"))

              let pages =
                  [ { Blank.page 0 with Events = events }
                    { Blank.page 1 with
                        Events = [ PartyMoved(idOf keyed gate, keyed.Party) ]
                        Narration = "They stand at the Brine Gate." } ]

              let there = Evolve.ofPages pages
              let shown = PlayersView.seen pages "" there
              let narrator = Slice.narratorsState false shown pages
              let resolver = Slice.resolversState false there pages
              Expect.stringContains narrator seen "the storyteller has what is seen"
              Expect.stringContains resolver seen "and the Resolver"
              Expect.isFalse (narrator.Contains "Tin Key") "not the key"
              Expect.isFalse (narrator.Contains cellar) "nor the name of a place that no page has told"

              let note = ShutPrompts.resolverNote there
              Expect.stringContains note seen "the Resolver's note says that it is still shut"
              Expect.isFalse (note.Contains "Tin Key" || note.Contains opened) "and not what opens it"

              Expect.equal (ShutPrompts.resolverNote (Evolve.ofPages [ pages.Head ])) "" "no note anywhere else"

              let holding =
                  there.Items.Values
                  |> Seq.find (fun item -> item.Name = "Tin Key")
                  |> fun key -> Evolve.fold there [ ItemTransferred(key.Id, HeldBy there.Party.Head) ]

              Expect.equal (ShutPrompts.resolverNote holding) "" "nor on the page that opens it"

              let exit = resolver.Split '\n' |> Array.find _.Contains(seen)
              Expect.isFalse (exit.Contains "Tin Key") "nor on the Resolver's line"

              let story: Store.Story = { Fixture.story with Pages = pages }

              let sent = Json.serialize (StoryView.ofStory story)
              Expect.stringContains sent seen "the browser has what is seen"
              Expect.isFalse (sent.Contains "Tin Key") "and not what opens it"
              Expect.isFalse (sent.Contains opened) "nor what will be seen"

              let atStart = Json.serialize (StoryView.ofStory { story with Pages = [ pages.Head ] })
              Expect.isFalse (atStart.Contains seen) "nothing before they have been there"
              Expect.isFalse (atStart.Contains "\"Shut\":true") "nor on a road"

              for spoilers in [ true; false ] do
                  let screen = (DmScreen.ofPage spoilers Evolve.empty pages.Head []).Events |> String.concat "\n"
                  Expect.isFalse (screen.Contains seen) "nor the DM screen"
          }

          test "nobody is told the way to an event behind it, until it opens" {
              let first = campaign.Acts.Head

              let deep, _ =
                  worldOf
                      { campaign with
                          Acts =
                              { first with
                                  Events = [ first.Events.Head; moment "beta" cellar [ start; loft; gate ] ] }
                              :: campaign.Acts.Tail }

              let told (world: World) =
                  StoryArc.wayToTell (fun _ -> true) world |> Option.map (fun (beat, _) -> beat.Key)

              let alpha = (beatNamed "alpha" deep).Key
              let aim (world: World) = StoryArc.aim world |> Option.map (fun (beat: Beat) -> beat.Key)
              Expect.equal (aim deep) (Some alpha) "it leans to the one on this side"

              // The one behind it has a lead already, and is still not the aim; nor is it what an event points on to.
              let known = Evolve.fold deep [ BeatOpened((beatNamed "beta" deep).Key, 1) ]
              Expect.equal (aim known) (Some alpha) "even with the lead of the other"
              Expect.isNone (StoryArc.nextFrom deep (beatNamed "alpha" deep)) "nothing to point on to"
              let clear = Evolve.fold deep [ WayOpened(idOf deep gate, idOf deep cellar, opened) ]
              Expect.isSome (StoryArc.nextFrom clear (beatNamed "alpha" deep)) "open: there is"
              Expect.equal (told deep) (Some alpha) "the one on this side"
              let knows = Evolve.fold deep [ WayFound(alpha, "a clue", 1) ]
              Expect.isNone (told knows) "and then none"
              let there = knows |> happened "alpha" |> at gate
              let beyond = told (Evolve.fold there (ShutWays.opened there))

              Expect.equal
                  (beyond
                   |> Option.bind (fun (key: BeatKey) -> StoryArc.tryBeat key deep.Arc.Value)
                   |> Option.bind (StoryArc.placeOf deep.Arc.Value))
                  (Some(idOf deep cellar))
                  "open: one behind it"
          } ]
