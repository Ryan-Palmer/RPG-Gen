/// A page's answer brings in one of the arc's own people and copies their secret role (#489): the role stays on the DM's
/// side, as for the people the arc makes itself. The fixture story, with Oriel waiting in the cast.
module RPGGen.Core.Tests.BroughtInTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private role = "a fence who moves stolen goods"
let private oriel = CharacterId "oriel"

let private arcDrafted =
    ArcDrafted(Expect.wantOk (StoryArc.ofSpine world (LocationId "cliff-foot") 0 ArcTests.spine) "the spine passes")

let private withArc = Evolve.evolve world arcDrafted

let private copied: NewCharacter =
    { Name = "Oriel"
      Pronouns = None
      Concept = role
      Visual = "a thin man with ringed fingers"
      Description = "A fence who moves stolen goods."
      StatBlock = None
      Attitude = Indifferent
      Place = Place "here"
      Carrying = [] }

let private opening =
    { ArcTests.blank with
        Events = setupEvents
        Arced = Some [ arcDrafted ] }

let private brought spec = apply withArc [ CreateCharacter spec ]

/// The page that brings them in, before its plot step (`arced` None) or after.
let private page events arced =
    { ArcTests.blank with
        Number = 1
        Events = events
        Arced = arced }

let private isRoleKept (pages: Page list) (events: Event list) (world: World) =
    (PlayersView.seenOn pages events "" world).ArcMade.Contains(EntityRef.Character oriel)

let private tellsRole (world: World) = StoryArc.repeats role world.Characters[oriel].Concept

[<Tests>]
let tests =
    testList
        "one of the arc's people brought in by a page (#489)"
        [ test "their role is the arc's from the page being written on, and the DM keeps it" {
              let after, events = brought copied
              Expect.isTrue (tellsRole after) "the DM's side has the role"
              Expect.isTrue (isRoleKept [ opening ] events after) "on the page being written"

              let unplotted = [ opening; page events None ]
              Expect.isTrue (isRoleKept unplotted [] after) "stored, its plot step not run"

              let inFight = unplotted @ [ page [] None; page [] None ]
              Expect.isTrue (isRoleKept inFight [] after) "made in a fight: no plot step ever binds them"

              let bound = StoryArc.bind after 1 events
              Expect.isNonEmpty bound "the plot step binds them"
              let plotted = [ opening; page events (Some bound); page [] None ]
              let later = Evolve.fold after bound
              Expect.isTrue (isRoleKept plotted [] later) "on every later page"
              Expect.isFalse (tellsRole (PlayersView.roleless plotted later)) "nor in a question's view"
          }

          test "what is bound later changes nothing: the entry to them, or to somebody else" {
              let after, events = brought copied
              let key = (StoryArc.castNamed after "Oriel").Value.Key

              for bound in [ oriel; CharacterId "old-tam" ] do
                  let late = CastBound(key, EntityRef.Character bound, 3)
                  let pages = [ opening; page events None; page [] None; page [] (Some [ late ]) ]
                  Expect.isTrue (isRoleKept pages [] (Evolve.evolve after late)) $"bound to {bound}"
          }

          test "a second one, made when the first is bound, tells no role either" {
              let first, events = brought copied
              let bound = StoryArc.bind first 1 events

              let copy =
                  { first.Characters[oriel] with
                      Id = CharacterId "oriel-2" }

              let pages = [ opening; page events (Some bound); page [ CharacterCreated copy ] None ]
              let later = Evolve.fold first (bound @ [ CharacterCreated copy ])
              let seen = PlayersView.seen pages "" later
              Expect.isTrue (seen.ArcMade.Contains(EntityRef.Character copy.Id)) "the copy"
          }

          test "a look that says the role is written without it, and the DM keeps the role (#489, #505)" {
              let oriel (world: World) = world.Characters[oriel]
              let after, _ = brought copied
              Expect.equal (oriel after).Description copied.Visual "their picture's look, when nothing else is said"
              Expect.isTrue (tellsRole after) "the DM's side has the role"

              let after, _ = brought { copied with Concept = "a thin man" }
              Expect.isTrue (tellsRole after) "also when only the look said it"

              let own = "He turns a ring on his finger, over and over."
              let after, _ = brought { copied with Description = own }
              Expect.equal (oriel after).Description own "a look of its own stays"

              let rewrite text = apply after [ UpdateDescription(EntityRef.Character(CharacterId "oriel"), text) ]

              let later, _ = rewrite $"Oriel, {role}, now afraid."
              Expect.equal (oriel later).Description "Oriel, now afraid." "what else the page says stays (#504)"

              let later, _ = rewrite $"Now {role} with a crossbow bolt in his shoulder."

              Expect.equal
                  (oriel later).Description
                  "Now with a crossbow bolt in his shoulder."
                  "also in the same clause (#505)"

              let later, _ = rewrite $"A group of {role}, now visibly nearer."
              Expect.equal (oriel later).Description "Now visibly nearer." "no scraps"

              let later, events = rewrite $"Oriel is {role}."
              Expect.isEmpty events "nothing new is said, and nothing refused"
              Expect.equal (oriel later).Description own "so the look stays"
          }

          test "a role of one or two words is no secret, and takes no news with it (#505)" {
              let plain (entry: CastEntry) =
                  if entry.Name = "Oriel" then { entry with Role = "a harbour guard" } else entry

              let arc = withArc.Arc.Value

              let drafted =
                  ArcDrafted
                      { arc with
                          Cast = arc.Cast |> List.map plain }

              let look = "A harbour guard's spear is levelled at the party."

              let after, events =
                  apply (Evolve.evolve world drafted) [ CreateCharacter { copied with Description = look } ]

              let opening =
                  { opening with
                      Arced = Some [ drafted ] }

              let players = (PlayersView.seenOn [ opening ] events "" after).World
              Expect.equal after.Characters[oriel].Description look "whole"
              Expect.equal players.Characters[oriel].Description look "to the players too"
          }

          test "a cast entry that gets another name hides that one's role too, and none is renamed once met (#505)" {
              let key = (StoryArc.castNamed withArc "Oriel").Value.Key
              let nun = "the nun who sold the drowned bell"
              let renamed = ArcEdited(ReplaceCast(key, "Sister Maud", nun, None), Drift 1)

              let after, events =
                  apply (Evolve.evolve withArc renamed) [ CreateCharacter { copied with Name = "Sister Maud" } ]

              let pages =
                  [ { opening with
                        Arced = Some [ arcDrafted; renamed ] } ]

              let maud = EntityRef.Character(CharacterId "sister-maud")
              Expect.isTrue ((PlayersView.seenOn pages events "" after).ArcMade.Contains maud) "her Concept is hidden"

              // "The Oriel" is never bound to the entry.
              let met, _ = brought { copied with Name = "The Oriel" }

              let problem world = StoryArc.refusal world (Drift 1) (ReplaceCast(key, "Sister Maud", nun, None))

              Expect.isNone (problem withArc) "not met yet"
              Expect.isSome (problem met) "met by nearly that name"
          }

          test "nobody else changes: a stranger, and one the story had before its arc" {
              let after, events = brought { copied with Name = "Petra" }
              let petra = EntityRef.Character(CharacterId "petra")
              let seen = PlayersView.seenOn [ opening ] events "" after
              Expect.isFalse (seen.ArcMade.Contains petra) "a stranger is who the page says"
              Expect.equal after.Characters[CharacterId "petra"].Description copied.Description "and looks so"

              let tam = EntityRef.Character(CharacterId "old-tam")
              Expect.isFalse (seen.ArcMade.Contains tam) "Old Tam was here first"
          }

          test "the cast's The is no other name, though it keeps them from being bound" {
              let after, events = brought { copied with Name = "The Oriel" }
              let seen = PlayersView.seenOn [ opening ] events "" after
              Expect.isTrue (seen.ArcMade.Contains(EntityRef.Character(CharacterId "the-oriel"))) "Oriel all the same"
          }

          test "someone met before the arc was written keeps their Concept" {
              let after, events = apply world [ CreateCharacter copied ]
              let plotted = arcDrafted :: StoryArc.bind (Evolve.evolve after arcDrafted) 1 events
              let drafted = [ { opening with Arced = None }; page events (Some plotted) ]
              let later = Evolve.fold after plotted
              Expect.isFalse (isRoleKept (drafted @ [ page [] None ]) [] later) "their Concept came first"
          }

          test "a role is repeated only whole and in its order" {
              Expect.isTrue (StoryArc.repeats role "He is a FENCE who moves stolen goods, and tired.") "whole"
              Expect.isFalse (StoryArc.repeats role "a fence of stolen goods") "in part"
              Expect.isFalse (StoryArc.repeats "" "anything") "no role"
          } ]
