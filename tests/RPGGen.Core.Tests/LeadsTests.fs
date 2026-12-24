/// The two-step way to an act's place (#486, docs/design/clues-heal.md), on the arc tests' story: Mira and Bram at Cliff Foot,
/// and act 1's turning point waits at the Tallow Foundry, some hours off.
module RPGGen.Core.Tests.LeadsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private here = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"
let private tam = CharacterId "old-tam"

let private arc =
    let drafted = Expect.wantOk (StoryArc.ofSpine world here 0 ArcTests.spine) "the spine passes"
    let foundry = drafted.Cast |> List.find (fun entry -> entry.Name = "Tallow Foundry")

    { drafted with
        Beats =
            drafted.Beats
            |> List.map (fun beat ->
                { beat with
                    Goal =
                        if beat.Act = 1 then
                            Some
                                { Place = foundry.Key
                                  Far = false
                                  Barrier = ""
                                  Entered = None }
                        else
                            None }) }

let private draft: Leads.LeadDraft.Lead =
    { Reason = "We must find out who took the bell."
      Place = "Netmender's Loft"
      Who = "Maren Pike"
      Role = "a netmender who sees every cart"
      Pronouns = Some Pronouns.She
      Says = "Carts of bronze go to the Tallow Foundry by night." }

let private before = Evolve.fold world [ ArcDrafted arc ]

let private laid = Expect.wantOk (Leads.ofDraft before 0 draft) "the draft passes"

let private page number narration events : Page =
    { ArcTests.blank with
        Number = number
        Narration = narration
        Events = events }

let private opening narration = page 0 narration (setupEvents @ [ ArcDrafted arc ] @ laid)

let private quiet = opening "Rain falls on Cliff Foot."

let private sent = opening "The bell is gone. Ask Maren Pike at the Netmender's Loft."

let private start = Evolve.ofPages [ sent ]

let private lead = start.Leads[1]

let private maren =
    match lead.Pointers with
    | [ { Holder = Character id } ] -> id
    | other -> failtestf "%A" other

let private isSend due =
    match due with
    | Some(Leads.Due.Send _) -> true
    | _ -> false

let private told due =
    match due with
    | Some(Leads.Due.Tell(who, _, _, place, _)) -> Some(who, place)
    | _ -> None

/// The story after `earlier` and one more page of these words and events.
let private after earlier narration events =
    let pages = earlier @ [ page (List.length earlier) narration events ]
    pages, Evolve.ofPages pages

[<Tests>]
let tests =
    testList
        "the way to an act's place (#486)"
        [ test "a lead is a new person at a new place a short walk off, and the players know of neither" {
              let world = Evolve.ofPages [ quiet ]
              let lead = world.Leads[1]
              Expect.equal world.Characters[maren].Location lead.At "she is there"
              Expect.notEqual lead.At world.PartyLocation "not with the party"
              Expect.equal lead.Reason "find out who took the bell" "it follows \"We think we must\""

              Expect.isTrue
                  (world.Ways |> List.exists (fun way -> way.Joins world.PartyLocation lead.At && way.Miles = 1))
                  "measured"

              let seen = PlayersView.seen [ quiet ] "" world
              Expect.isTrue (seen.Unknown.Contains lead.At) "the place is unknown"
              Expect.isFalse (PlayersView.showsCharacter seen maren) "and she is"
              Expect.isNone (Leads.belief [ quiet ] world) "so the journal has nothing"
          }

          test "a draft that names the act's place too soon, or never, or takes a name in use, is refused" {
              let refused draft = Expect.wantError (Leads.ofDraft before 0 draft) "refused"

              refused
                  { draft with
                      Reason = "reach the Tallow Foundry" }
              |> ignore

              refused
                  { draft with
                      Says = "Ask the ferryman." }
              |> ignore

              refused { draft with Who = "Old Tam" } |> ignore
              refused { draft with Place = "Ledge Cave" } |> ignore
              refused { draft with Reason = " " } |> ignore
          }

          test "the first step is due until a page names where to go; the second once the party is there" {
              Expect.isTrue (isSend (Leads.due [] (Evolve.ofPages [ quiet ]) "")) "for the opening"
              Expect.isTrue (isSend (Leads.due [ quiet ] (Evolve.ofPages [ quiet ]) "I wait.")) "still due"
              Expect.isNone (Leads.due [ sent ] start "I wait.") "sent: theirs to follow or leave"

              let pages, world = after [ sent ] "They climb to the loft." [ PartyMoved(lead.At, world.Party) ]
              Expect.equal (told (Leads.due pages world "Hello.")) (Some("Maren Pike", "Tallow Foundry")) "with her"

              let pages, world = after pages "She says: the carts go to the Tallow Foundry." []

              Expect.isNone (Leads.due pages world "Hello.") "a page has named it"
          }

          test "in one building or vessel the lead is close by, with no miles" {
              let aboard =
                  { before with
                      Arc =
                          Some
                              { before.Arc.Value with
                                  Surrounds = Some Surrounds.Rooms } }

              let made = Expect.wantOk (Leads.ofDraft aboard 0 draft) "the draft passes"
              Expect.isFalse (made |> List.exists _.IsWayMeasured) "no way measured"
              Expect.isTrue (made |> List.exists _.IsLeadLaid) "the lead is laid"
              Expect.isTrue (laid |> List.exists _.IsWayMeasured) "elsewhere it is a mile"
          }

          test "a place that only the picture's prompt names is not known to the party" {
              let drawn =
                  { page 1 "They look out over the marsh." [ PartyMoved(lead.At, start.Party) ] with
                      Shot =
                          Some
                              { Shot = "The Tallow Foundry smokes far off"
                                Mood = "grey" } }

              let pages = [ sent; drawn ]
              let world = Evolve.ofPages pages
              let words = Leads.belief pages world |> Option.map _.Words

              Expect.equal
                  words
                  (Leads.belief [ sent ] start |> Option.map _.Words)
                  "the journal says no more than before"

              Expect.isTrue
                  (Option.isSome (Leads.due pages world "Hello."))
                  "and whoever they are with still tells the way"
          }

          for miles, words, slip in
              [ 14, "a few hours on foot", Some "a few hours on foot"; 1, "a short walk away", None ] do
              test $"{miles} miles: the page and the map's slip say the same" {
                  let foundry = LocationId "tallow-foundry"

                  let made =
                      [ LocationCreated
                            { Id = foundry
                              Name = "Tallow Foundry"
                              Description = ""
                              Visual = ""
                              Exits = []
                              Tags = Set.empty }
                        ExitAdded(
                            here,
                            { To = foundry
                              Label = "the marsh road"
                              Tags = Set.empty }
                        )
                        CastBound(arc.Beats.Head.Goal.Value.Place, Location foundry, 0)
                        WayMeasured
                            { One = here
                              Other = foundry
                              Miles = miles
                              Terrain = Terrain.Open } ]

                  let opening =
                      { sent with
                          Events = sent.Events @ made }

                  let pages, world = after [ opening ] "They climb to the loft." [ PartyMoved(lead.At, world.Party) ]

                  let said =
                      match Leads.due pages world "Hello." with
                      | Some(Leads.Due.Tell(_, _, _, _, distance)) -> distance
                      | other -> failtestf "%A" other

                  let pages, world = after pages "She says: the carts go to the Tallow Foundry." []
                  let chart = Chart.ofPages pages world
                  let place = chart.Places |> List.find (fun place -> place.Id = foundry)
                  Expect.equal place.FarOff slip "the slip, silent for a short walk"
                  Expect.equal said words "from where the party stands"
              }

          test "the player's words that name the lead are enough, once a page has sent them" {
              Expect.equal
                  (told (Leads.due [ sent ] start "We go and see Maren."))
                  (Some("Maren Pike", "Tallow Foundry"))
                  "Core's place comes a page late"

              Expect.isTrue
                  (isSend (Leads.due [ quiet ] (Evolve.ofPages [ quiet ]) "We go and see Maren."))
                  "not before"
          }

          test "a line of the notes that names the place gives it away until a page has" {
              Expect.isTrue (Leads.givesAway [ sent ] start "It waits at the Tallow Foundry.") "kept back"
              Expect.isFalse (Leads.givesAway [ sent ] start "Oriel wants the bell.") "others are not"

              let pages, world = after [ sent ] "Smoke stands over the Tallow Foundry." []
              Expect.isFalse (Leads.givesAway pages world "It waits at the Tallow Foundry.") "and free once named"
          }

          test "a lead lost before a page told of it is laid anew; one lost after is mended where they were sent" {
              let dies = [ LifeChanged(maren, Dead) ]
              let pages, world = after [ quiet ] "Rain." dies
              Expect.equal (Leads.wanted pages world) (Some Leads.Want.New) "nobody has heard of her"

              let pages, world = after [ sent ] "Rain." dies

              match Leads.wanted pages world with
              | Some(Leads.Want.More(carriers, true)) ->
                  Expect.equal (List.map fst carriers) [ Location lead.At ] "only what they find there"

                  let mended =
                      Expect.wantOk
                          (Leads.withPointer
                              world
                              carriers
                              true
                              { Holder = Id.location lead.At
                                Says = "A bill of lading for the Tallow Foundry lies on her table." })
                          "mended"

                  let there = Evolve.fold world (mended @ [ PartyMoved(lead.At, world.Party) ])
                  Expect.equal there.Leads[1].Pointers.Length 1 "the lost one is gone"

                  Expect.equal
                      (told (Leads.due pages there ""))
                      (Some("Netmender's Loft", "Tallow Foundry"))
                      "the place tells it"
              | other -> failtestf "%A" other
          }

          test "more who can tell are picked from known people and places elsewhere, up to three" {
              match Leads.wanted [ sent ] start with
              | Some(Leads.Want.More(carriers, false)) ->
                  let carriers = List.map fst carriers
                  Expect.contains carriers (Location cave) "a place elsewhere"
                  Expect.isFalse (List.contains (Character tam) carriers) "not one who is here"
                  Expect.isFalse (List.contains (Location lead.At) carriers) "not where the lead is"
              | other -> failtestf "%A" other

              let pointer = { Holder = Location cave; Says = "x" }

              let full =
                  Evolve.fold
                      start
                      [ LeadLaid(
                            1,
                            { lead with
                                Pointers = lead.Pointers @ [ pointer; pointer ] }
                        ) ]

              Expect.isNone (Leads.wanted [ sent ] full) "three are enough"
          }

          test "the journal follows the pages: who may know more, then where and who told" {
              let first = Expect.wantSome (Leads.belief [ sent ] start) "sent"
              Expect.equal first.Words "We think we must find out who took the bell." "the reason"
              Expect.equal first.Source "Maren Pike at Netmender's Loft may know more." "whom to ask"
              Expect.equal first.Place (Some lead.At) "ringed"

              let pages, _ = after [ sent ] "They climb to the loft." [ PartyMoved(lead.At, world.Party) ]
              let pages, world = after pages "\"Try the Tallow Foundry,\" says Maren." []
              let second = Expect.wantSome (Leads.belief pages world) "told"

              Expect.equal
                  second.Words
                  "We think we must find out who took the bell, at Tallow Foundry."
                  "and the place"

              Expect.equal second.Source "Maren Pike told us." "who told"
          } ]
