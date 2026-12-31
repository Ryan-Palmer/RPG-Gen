/// A great moment waits for a deed (docs/design/deed-turns.md): what ends an act, and what leaves it open.
module RPGGen.Core.Tests.DeedsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture
open RPGGen.Core.Tests.ArcTests

let private here = LocationId "cliff-foot"
let private mira, private bram = CharacterId "mira", CharacterId "bram"
let private tam, private oriel = CharacterId "old-tam", CharacterId "oriel"
let private away = LocationId "ledge-cave"
let private arcOf (world: World) = world.Arc.Value
let private turn = BeatKey "a1"

/// The first act is the only one, and so the last.
let private asLast (world: World) =
    let arc = arcOf world

    { world with
        Arc = Some { arc with Acts = [ arc.Acts.Head ] } }

/// Oriel, who owns the first act's danger, stands with the party.
let private withOriel (world: World) =
    let key = (arcOf world).Cast |> List.find (fun entry -> entry.Name = "Oriel") |> _.Key

    let person =
        { world.Characters[tam] with
            Id = oriel
            Name = "Oriel" }

    Evolve.fold world [ CharacterCreated person; CastBound(key, EntityRef.Character oriel, 1) ]

let private told (world: World) = Evolve.fold world [ BeatReached(turn, 5) ]

let private act kind =
    { Actor = mira
      Intent = "Mira holds the bell fast"
      Kind = kind }

let private roll: D20 =
    { Faces = [ 10 ]
      Kept = 10
      Modifier = 0
      Total = 10
      Advantage = Advantage.Normal }

let private check = Check("why", AbilityCheck Strength, Difficulty.Medium, Advantage.Normal, None)
let private rolled who success = Checked(who, AbilityCheck Strength, 12, roll, success)
let private deed cameOff = Faced.Deed(mira, "Mira holds the bell fast", None, cameOff)

/// The world after a page on which this came of the moment.
let private after (page: int) (met: Faced list) (world: World) =
    match Deeds.verdict world page 1 false met with
    | Some verdict -> Evolve.fold world (Deeds.events (arcOf world) page verdict)
    | None -> world

let private current (world: World) = StoryArc.current (arcOf world) |> Option.map _.Number

let private smallerOver count (world: World) =
    Evolve.fold world [ for key in List.truncate count [ "a2"; "a3"; "a4" ] -> BeatReached(BeatKey key, 3) ]

let private rulesTests =
    testList
        "the end of an act"
        [ test "told, the moment waits: nobody plans anew, nothing smaller comes, and it is not told twice" {
              let world = told (arcWorld ())
              Expect.equal (current world) (Some 1) "act 1 goes on"

              Expect.equal
                  (world.Moment |> Option.map (fun moment -> moment.Page, moment.Place))
                  (Some(5, here))
                  "where"

              Expect.isEmpty (StoryArc.atParty world) "nothing smaller"
              Expect.isNone (StoryArc.nextTurn world) "not again"
              Expect.isEmpty (NewTurn.after world) "no other turning point"
              Expect.isEmpty (NewTurn.ended world 6) "nor an end for want of one"
              Expect.isEmpty (Deeds.without world 6) "while they look round it stays"
          }

          test "a deed that comes off ends the act and begins the next" {
              let ended = told (arcWorld ()) |> after 6 [ deed true ]
              Expect.equal (current ended) (Some 2) "act 2"
              Expect.isNone ended.Moment "closed"
              Expect.equal (Deeds.told ended 1) (Some "Mira holds the bell fast (Mira). It came off.") "for later pages"
          }

          test "the third page of failed deeds ends it at a price; two deeds on one page are one try" {
              let once = told (arcWorld ()) |> after 6 [ deed false; deed false ]
              Expect.equal (Deeds.failedPages once 1) [ 6 ] "one try"
              let twice = once |> after 8 [ deed false ]
              Expect.equal (current twice) (Some 1) "still open"
              Expect.isNone (Deeds.told twice 1) "nothing to tell yet"
              let third = twice |> after 9 [ deed false ]
              Expect.equal (current third) (Some 2) "over"

              Expect.equal
                  (Deeds.told third 1)
                  (Some "Mira holds the bell fast (Mira). It failed, and that had its price.")
                  "how"
          }

          test "each act is judged by its own roll: a helper's won roll does not make a failed deed a success" {
              // Evening 5: the main hero's roll lost, the helper's won.
              Expect.equal (Deeds.cameOff (act check) [ rolled mira false; rolled bram true ]) (Some false) "theirs"
              Expect.equal (Deeds.cameOff (act check) [ rolled mira true; rolled bram false ]) (Some true) "nor undone"

              let world = arcWorld ()
              Expect.equal ((Deeds.verdict world 6 1 false [ deed false ]).Value.End) None "so it is a failed try"

              let saves saved = Checked(tam, SavingThrow Dexterity, 12, roll, saved)

              Expect.equal
                  (Deeds.cameOff (act (Cast(SpellId "x", [ tam ]))) [ saves true ])
                  (Some false)
                  "a spell saved against"

              Expect.equal (Deeds.cameOff (act (Cast(SpellId "x", [ tam ]))) [ saves false ]) (Some true) "and not"
              Expect.equal (Deeds.cameOff (act check) [ rolled mira false ]) (Some false) "their own"
              Expect.equal (Deeds.cameOff (act check) [ rolled mira true ]) (Some true) "won"
              Expect.equal (Deeds.cameOff (act (NoRoll "easy")) []) (Some true) "it needed none"
              Expect.isNone (Deeds.cameOff (act (Help bram)) [ Helped(mira, bram, true) ]) "helping is not the deed"
              Expect.isNone (Deeds.cameOff (act check) [ Refused(mira, "no") ]) "never tried"
              Expect.isNone (Deeds.cameOff (act (Impossible "no")) []) "nor this"
          }

          test "an act that only helps another hero who acts too is not the deed" {
              let world = arcWorld ()
              let says intent = { act check with Intent = intent }
              let helping = Deeds.isHelping world [ mira; bram ]
              Expect.isTrue (helping (says "help Bram ring the bell with all her strength")) "evening 5"
              Expect.isTrue (helping (says "Mira helps Bram to cut the belt")) "named after the word"
              Expect.isFalse (helping (says "Mira helps the ferryman up while Bram looks on")) "somebody else is helped"
              Expect.isFalse (helping (says "Mira cuts the belt")) "her own"
              Expect.isFalse (helping (says "Mira cuts the belt with the help of Bram")) "Bram helps her"
              Expect.isFalse (helping (says "Mira cuts the belt with help from Bram")) "and so here"
              Expect.isFalse (helping (says "Mira cuts the belt with Bram's help")) "and here"

              Expect.isFalse
                  (Deeds.isHelping world [ mira ] (says "help Bram ring the bell"))
                  "Bram does nothing himself: hers is the deed"
          }

          test "leaving ends an earlier act; the last act's moment waits, and stays the aim with its lead" {
              let gone = Evolve.fold (told (arcWorld ())) [ PartyMoved(away, world.Party) ]

              Expect.equal
                  (Deeds.without gone 6)
                  [ MomentFaced(1, 6, Faced.Left); ActEnded(1, 6); ActBegan(2, 6) ]
                  "left"

              let last = Evolve.fold (told (asLast (arcWorld ()))) [ PartyMoved(away, world.Party) ]
              Expect.isEmpty (Deeds.without last 6) "it waits"
              Expect.equal (StoryArc.aim last |> Option.map _.Key) (Some turn) "the aim"
              let lead = (StoryArc.tryBeat turn (arcOf last)).Value.Lead
              Expect.isFalse ((World.spentLeads last).Contains lead) "its lead"
              let ended = Evolve.fold gone (Deeds.without gone 6)
              Expect.isTrue ((World.spentLeads ended).Contains lead) "an earlier act's is spent as it ends"
          }

          test "who tried, failed and then went away is not said to have left it as it was" {
              let left (world: World) =
                  Evolve.fold world [ PartyMoved(away, world.Party) ]
                  |> fun world -> Evolve.fold world (Deeds.without world 8)

              Expect.equal
                  (Deeds.told (left (told (arcWorld ()))) 1)
                  (Some "The party went away and left it as it was.")
                  "left"

              let failed = told (arcWorld ()) |> after 6 [ deed false ] |> left

              Expect.equal
                  (Deeds.told failed 1)
                  (Some "Mira holds the bell fast (Mira). It failed, and then the party went away.")
                  "tried"
          }

          test "the next room is not leaving: a part of the place, the whole of it, and another part" {
              let cellar = LocationId "cellar"
              let world = arcWorld ()
              let partOf (part, whole) = PartJudged(part, whole, true)
              let go place (world: World) = Evolve.fold world [ PartyMoved(place, world.Party) ]
              let toPart = Evolve.fold (told world |> go away) [ partOf (away, here) ]
              Expect.isEmpty (Deeds.without toPart 6) "into a part"
              // Told in a part.
              let inPart = Evolve.fold (go away world) [ partOf (away, here); partOf (cellar, here) ] |> told
              Expect.isEmpty (Deeds.without (go here inPart) 6) "to the whole"
              Expect.isEmpty (Deeds.without (go cellar inPart) 6) "to another part"
              Expect.isSome (Deeds.facing (go here (asLast inPart))) "and deeds count there"
          }

          test
              "the last act's moment goes with the heroes, wherever its people are; a fight on the way has nothing to do with it" {
              let world = withOriel (arcWorld ())
              let arc = arcOf world
              let key = arc.Cast |> List.find (fun entry -> entry.Name = "Oriel") |> _.Key

              let needing =
                  asLast
                      { world with
                          Arc =
                              Some
                                  { arc with
                                      Beats =
                                          arc.Beats
                                          |> List.map (fun beat ->
                                              if beat.Turn then { beat with Needs = [ key ] } else beat) } }

              let gone = Evolve.fold (told needing) [ PartyMoved(away, world.Party) ]
              Expect.isSome (Expect.wantSome (Deeds.facing gone) "Oriel stayed there").Told "the moment did not"
              // One that needs only a place, where nothing may be left to act on.
              let bare = Evolve.fold (told (asLast (arcWorld ()))) [ PartyMoved(away, world.Party) ]
              Expect.isSome (Expect.wantSome (Deeds.facing bare) "needs nobody").Told "this one too"
              let earlier = Evolve.fold (told (arcWorld ())) [ PartyMoved(away, world.Party) ]
              Expect.isNone (Deeds.facing earlier) "an earlier act's stays where it was told"
          }

          test "a deed that ends a whole book must be surer than one that ends an earlier act" {
              let odds yes = [ Some(Map [ "YES", yes; "NO", 1.0 - yes ]); Some(Map [ "YES", 0.99; "NO", 0.01 ]) ]
              Expect.isTrue (Deeds.isDeed false (odds 0.9)) "earlier"
              Expect.isFalse (Deeds.isDeed true (odds 0.9)) "the last"
              Expect.isTrue (Deeds.isDeed true (odds 0.96)) "sure"
          }

          test "an act that a deed has ended is not opened again by its event" {
              let ended = Evolve.fold (asLast (arcWorld ())) [ ActEnded(1, 5); BeatReached(turn, 5) ]
              Expect.isNone ended.Moment "over"
          }

          test
              "an owner is known in an earlier act too, but is no way in there; one who owns a later danger is not done with" {
              let world = withOriel (arcWorld ())
              Expect.isNone (Deeds.facing world) "not without the moment"
              let facing = Expect.wantSome (Deeds.facing (told world)) "told"
              Expect.equal (facing.Owners |> List.map _.Id) [ oriel ] "whom a deed is done to"
              let how = Faced.Deed(mira, "x", Some oriel, true)
              let stopped = Evolve.fold world [ MomentFaced(1, 5, how) ]
              Expect.isTrue ((Deeds.beaten stopped).Contains oriel) "beaten"
              let earlier = Evolve.fold world [ MomentFaced(0, 5, how) ]
              Expect.isFalse ((Deeds.beaten earlier).Contains oriel) "the danger of act 1 is still theirs"
          }

          test "a moment whose people are all dead is over, but not on the page that tells it" {
              let world = withOriel (arcWorld ())
              let arc = arcOf world
              let key = arc.Cast |> List.find (fun entry -> entry.Name = "Oriel") |> _.Key

              let needing =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Beats =
                                      arc.Beats
                                      |> List.map (fun beat ->
                                          if beat.Turn then { beat with Needs = [ key ] } else beat) } }

              let dead = Evolve.fold (told needing) [ LifeChanged(oriel, Dead) ]
              Expect.isEmpty (Deeds.without dead 5) "on its own page"
              Expect.contains (Deeds.without dead 6) (MomentFaced(1, 6, Faced.NothingLeft)) "after"
          } ]

let private ownerTests =
    testList
        "whoever owns a danger, in the last act"
        [ test "met early they do not close the book: all but one of the smaller events must be over" {
              let last = asLast (arcWorld ()) |> withOriel
              Expect.isNone (Deeds.facing last) "too early"

              let opened = Evolve.fold last [ BeatOpened(turn, 3) ]
              Expect.isNone (Deeds.facing opened) "nor because the last lead is earned"
              Expect.isNone (Deeds.facing (smallerOver 1 last)) "two still wait"

              let facing = Expect.wantSome (Deeds.facing (smallerOver 2 last)) "one waits"
              Expect.equal (facing.Owners |> List.map _.Id) [ oriel ] "Oriel"
              Expect.isNone facing.Told "wherever they are"
          }

          test "only in the last act, and not one who is with the party, tied up, dead or dealt with" {
              Expect.isNone (Deeds.facing (arcWorld () |> withOriel |> smallerOver 2)) "an earlier act"
              let world = asLast (arcWorld ()) |> withOriel |> smallerOver 2
              Expect.isNone (Deeds.facing (Evolve.fold world [ CharacterMoved(oriel, away) ])) "elsewhere"
              Expect.isNone (Deeds.facing (Evolve.fold world [ LifeChanged(oriel, Dead) ])) "dead"

              Expect.isNone
                  (Deeds.facing
                      { world with
                          Party = oriel :: world.Party })
                  "a companion"

              Expect.isNone
                  (Deeds.facing
                      { world with
                          Bound = Map [ oriel, world.Clock ] })
                  "tied up"

              let dealt = Evolve.fold world [ MomentFaced(1, 2, Faced.Deed(mira, "x", Some oriel, true)) ]

              Expect.isNone (Deeds.facing dealt) "dealt with"
          }

          test "a deed done to them ends the last act, and the planned event is never told" {
              let world = asLast (arcWorld ()) |> withOriel |> smallerOver 2
              let how = Faced.Deed(mira, "Mira stops Oriel", Some oriel, true)
              let ended = world |> after 7 [ how ]
              Expect.isTrue (StoryArc.closing ended) "the book may close"
              Expect.isEmpty (StoryArc.atParty ended) "nothing more comes"

              Expect.equal
                  (Deeds.doneTo
                      [ world.Characters[oriel] ]
                      { act check with
                          Intent = "Mira stops Oriel" })
                  (Some oriel)
                  "by the words"
          }

          test "a campaign file's story keeps its own rule" {
              let world = asLast (arcWorld ()) |> withOriel |> smallerOver 2
              let arc = arcOf world

              let file =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Acts = arc.Acts |> List.map (fun act -> { act with Before = Some 1 }) } }

              Expect.isNone (Deeds.facing file) "none"
          } ]

let private fightTests =
    let page number events =
        { blank with
            Number = number
            Events = events }

    let fight: Combat =
        { Round = 1
          Order =
            [ { Id = oriel
                Side = FoeSide
                Initiative = 12
                Zone = None } ]
          Timers = []
          StartedOnPage = 6
          Fled = None
          Edges = None }

    let start () =
        let arc = arcWorld () |> withOriel
        // Rebuilt from events, as pages hold them.
        [ page 0 (setupEvents @ [ ArcDrafted(arcOf arc); CharacterCreated arc.Characters[oriel] ])
          page 5 [ BeatReached(turn, 5) ]
          page 6 [ FightBegan fight ] ]

    let ending how =
        start ()
        @ [ { page 7 [ FightEnded how ] with
                Round = Some 1 } ]

    let verdict pages = Deeds.afterFight (Evolve.ofPages pages) pages

    testList
        "a fight at the moment"
        [ test "won, it ends the act on the next ordinary page" {
              let verdict = Expect.wantSome (verdict (ending FightEnd.Won)) "read"
              Expect.equal verdict.End (Some Deeds.CameOff) "over"
              Expect.isNone (Deeds.afterFight (Evolve.ofPages (start ())) (start ())) "not while it goes on"
          }

          test "lost, it is a failed try while a foe still stands there, and the end once they have gone" {
              let lost = ending FightEnd.Surrendered
              Expect.isNone (Expect.wantSome (verdict lost) "read").End "a try"

              let gone =
                  start ()
                  @ [ { page 7 [ FightEnded FightEnd.Surrendered; CharacterMoved(oriel, away) ] with
                          Round = Some 1 } ]

              Expect.equal (Expect.wantSome (verdict gone) "read").End (Some Deeds.AtAPrice) "at a price"
          }

          test "an owner who fell in an earlier round was in the fight, without the told moment" {
              let world = asLast (arcWorld ()) |> withOriel

              let setup =
                  [ ArcDrafted(arcOf (asLast (arcWorld () |> withOriel))); CharacterCreated world.Characters[oriel] ]

              let over = [ for key in [ "a2"; "a3" ] -> BeatReached(BeatKey key, 3) ]

              let pages =
                  [ page 0 (setupEvents @ setup)
                    page 1 over
                    page 2 [ FightBegan { fight with StartedOnPage = 2 } ]
                    { page 3 [ LifeChanged(oriel, Dead) ] with
                        Round = Some 1 }
                    { page 4 [ FightEnded FightEnd.Won ] with
                        Round = Some 2 } ]

              Expect.equal (Expect.wantSome (verdict pages) "read").End (Some Deeds.CameOff) "over"
          }

          test "a journey after the fight: the plot step reads it, once" {
              let pages = ending FightEnd.Won @ [ page 8 [] ]
              Expect.contains (Deeds.unread pages) (MomentFaced(1, 8, Faced.Fought(true, [ oriel ]))) "read"

              Expect.isNonEmpty
                  (Xp.turningPointXp (Evolve.ofPages pages) (Deeds.unread pages))
                  "and paid, whichever page reads it"

              let written = ending FightEnd.Won @ [ page 8 (Deeds.unread pages) ]
              Expect.isEmpty (Deeds.unread written) "once"
          }

          test "robbers paid off are not the story's danger, unless they are" {
              let other =
                  { fight with
                      Order = [ { fight.Order.Head with Id = tam } ] }

              let paid (fight: Combat) =
                  List.truncate 2 (start ())
                  @ [ page 6 [ FightBegan fight ]
                      { page 7 [ FightEnded FightEnd.BoughtOff ] with
                          Round = Some 1 } ]

              Expect.isNone (verdict (paid other)) "somebody else"
              Expect.isSome (verdict (paid fight)) "Oriel"
          }

          test "begun and won on one page, it counts like any other" {
              let pages =
                  List.truncate 2 (start ())
                  @ [ { page 6 [ FightBegan fight; FightEnded FightEnd.Won ] with
                          Round = Some 1 } ]

              Expect.equal (Expect.wantSome (verdict pages) "read").End (Some Deeds.CameOff) "over"
          }

          test "two fights before any ordinary page: each is read, at the place where it began" {
              let other =
                  { fight with
                      Order = [ { fight.Order.Head with Id = tam } ] }

              let another events =
                  { page 8 (events @ [ FightBegan other; FightEnded FightEnd.Won ]) with
                      Round = Some 1 }

              Expect.equal
                  (Expect.wantSome (verdict (ending FightEnd.Won @ [ another [] ])) "read").Met
                  [ Faced.Fought(true, [ oriel ]); Faced.Fought(true, [ tam ]) ]
                  "both"

              // They fled, and won against somebody else somewhere else.
              let fled = ending FightEnd.Fled @ [ another [ PartyMoved(away, [ mira; bram ]) ] ]
              let read = Expect.wantSome (verdict fled) "read"
              Expect.equal read.Met [ Faced.Fought(false, [ oriel ]) ] "only the one at the moment"
              Expect.isNone read.End "a try"
          }

          test
              "the last moment, told on the open road, goes with the party: a fight elsewhere ends it only when it is about it" {
              let story =
                  asLast (arcWorld () |> withOriel)
                  |> fun world ->
                      let arc = arcOf world
                      let key = arc.Cast |> List.find (fun entry -> entry.Name = "Oriel") |> _.Key

                      { arc with
                          Beats =
                              arc.Beats
                              |> List.map (fun beat -> if beat.Key = turn then { beat with Needs = [ key ] } else beat) }

              let before foe =
                  [ page
                        0
                        (setupEvents
                         @ [ TagSet(Location here, World.roadside)
                             ArcDrafted story
                             CharacterCreated (arcWorld () |> withOriel).Characters[oriel] ])
                    page 5 [ BeatReached(turn, 5) ]
                    page 6 [ PartyMoved(away, [ mira; bram ]); CharacterMoved(foe, away) ] ]

              let fought foe =
                  before foe
                  @ [ { page
                            7
                            [ FightBegan
                                  { fight with
                                      Order = [ { fight.Order.Head with Id = foe } ] }
                              FightEnded FightEnd.Won ] with
                          Round = Some 1 } ]

              Expect.isSome (Deeds.facing (Evolve.ofPages (before tam))) "it goes with them"
              Expect.isNone (verdict (fought tam)) "strangers on the road"

              // Where it was told too: whoever only serves the danger does not end a book by falling. The heroes can go on.
              let there =
                  List.truncate 2 (before tam)
                  @ [ { page
                            6
                            [ FightBegan
                                  { fight with
                                      Order = [ { fight.Order.Head with Id = tam } ] }
                              FightEnded FightEnd.Won ] with
                          Round = Some 1 } ]

              Expect.isNone (verdict there) "somebody whom the event is not about"
              Expect.isSome (Deeds.facing (Evolve.ofPages there)) "and it still stands before them"
              Expect.isSome (verdict (fought oriel)) "Oriel"
          }

          test
              "while the owner of the last act's danger is at large, one who only serves them does not end the book, though the event names them" {
              let arc = asLast (arcWorld () |> withOriel) |> arcOf
              let helper = CastKey "k99"

              let story =
                  { arc with
                      Cast =
                          { arc.Cast.Head with
                              Key = helper
                              Name = "Tam"
                              Bound = Some(Character tam, 1) }
                          :: arc.Cast
                      Beats =
                          arc.Beats
                          |> List.map (fun beat -> if beat.Key = turn then { beat with Needs = [ helper ] } else beat) }

              let relic = ItemId "relic"
              let thing = CastKey "k98"

              let withThing =
                  { story with
                      Cast =
                          { story.Cast.Head with
                              Key = thing
                              Name = "The Relic"
                              Bound = Some(Item relic, 1) }
                          :: story.Cast
                      Beats =
                          story.Beats
                          |> List.map (fun beat ->
                              if beat.Key = turn then { beat with Needs = [ helper; thing ] } else beat) }

              let foughtIn story before =
                  [ page
                        0
                        (setupEvents
                         @ [ ArcDrafted story; CharacterCreated (arcWorld () |> withOriel).Characters[oriel] ])
                    page 5 (BeatReached(turn, 5) :: before)
                    { page
                          6
                          [ FightBegan
                                { fight with
                                    Order = [ { fight.Order.Head with Id = tam } ] }
                            FightEnded FightEnd.Won ] with
                        Round = Some 1 } ]

              let fought = foughtIn story
              let fallen = [ CharacterMoved(oriel, away); LifeChanged(oriel, Dead) ]

              let some = (arcWorld ()).Items.Values |> Seq.head

              let made =
                  ItemCreated
                      { some with
                          Id = relic
                          Name = "The Relic"
                          Tags = Set.empty
                          Holder = InLocation here }

              Expect.isNone (verdict (fought [])) "Oriel is at large"

              // The page after it does not end the book either.
              let fallen' = fought [] @ [ page 7 [ LifeChanged(tam, Dead) ] ]
              Expect.isEmpty (Deeds.without (Evolve.ofPages fallen') 8) "nor for want of anything left"
              Expect.isSome (Deeds.facing (Evolve.ofPages fallen')) "it still stands before them"

              Expect.isNone (verdict (foughtIn withThing (made :: fallen))) "the relic is as it was"

              Expect.isSome
                  (verdict (foughtIn withThing (made :: TagSet(Item relic, "destroyed") :: fallen)))
                  "nothing else is left"

              Expect.isSome (verdict (fought [ CharacterMoved(oriel, away); LifeChanged(oriel, Dead) ])) "Oriel is dead"
          }

          test "read once: the page after an ordinary page says nothing of it" {
              Expect.isNone (verdict (ending FightEnd.Won @ [ page 8 [] ])) "once"
          } ]

[<Tests>]
let tests = testList "deeds" [ rulesTests; ownerTests; fightTests ]
