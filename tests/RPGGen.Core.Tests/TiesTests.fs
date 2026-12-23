/// Ordinary ties (#276, docs/design/ordinary-ties.md): who may have one, when the page is told of it, and what it survives.
module RPGGen.Core.Tests.TiesTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private tam = CharacterId "old-tam"
let private gurnet = CastKey "k2"

let private entry key name role : CastEntry =
    { Key = CastKey key
      Kind = CastPerson
      Name = name
      Role = role
      Wants = None
      Bound = None
      Safe = false
      Hub = None }

let private beat needs what : Beat =
    { Key = BeatKey "a1"
      Act = 1
      What = what
      Lead = "a light on the water"
      Turn = false
      Needs = needs |> List.map CastKey
      Routes = []
      Opened = None
      Pushed = None
      Reached = None
      Lost = None }

let private act owner : Act =
    { Number = 1
      Question = "who took the bell?"
      Front =
        { Name = "the sale"
          Owner = owner |> Option.map CastKey
          Wants = "coin"
          Steps = [ "one"; "two"; "three" ]
          Pace = ClockPace.Steady
          TimeBound = false }
      Began = Some 0
      Ended = None
      Detailed = true }

let private arcOf cast beats owner : Arc =
    { Throughline = ""
      Ending = "who sank the ferry?"
      Opening =
        { Place = CastKey "k0"
          Situation = ""
          Present = [] }
      Acts = [ act owner ]
      Beats = beats
      Cast =
        { entry "k1" "Old Tam" "the ferryman" with
            Bound = Some(Character tam, 0) }
        :: cast
      Closed = None }

let private old = entry "k2" "Gurnet" "a scavenger in a driftwood hut"
let private withArc arc = Evolve.fold world [ ArcDrafted arc ]
let private plain = withArc (arcOf [ old ] [] None)

let private names (world: World) = Ties.others world world.Characters[tam] |> List.map _.Name

let private blank: Page =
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
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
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

let private tie kind = TieJudged(tam, Some { Kind = kind; To = gurnet })

/// Page 0, after which Tam is given a tie, then a page for each of `words`.
let private story (words: string list) : Page list =
    { blank with
        Events = setupEvents @ [ ArcDrafted(arcOf [ old ] [] None) ]
        Narration = "Tam mends a net. Gurnet's hut smokes."
        Arced = Some [ tie TieKind.Neighbours ] }
    :: (words
        |> List.mapi (fun index text ->
            { blank with
                Number = index + 1
                Narration = text }))

let private told pages input = Ties.toTell (Evolve.ofPages pages) pages input |> List.map _.Other

/// Gurnet comes into the world, somewhere else than the party.
let private arrived (world: World) =
    let who =
        { world.Characters[tam] with
            Id = CharacterId "gurnet"
            Name = "Gurnet"
            Location = LocationId "ledge-cave"
            Equipped = Set.empty }

    Evolve.fold world [ CharacterCreated who; CastBound(gurnet, Character who.Id, 3) ]

let private linked kind =
    let world = Evolve.fold plain [ tie kind ] |> arrived
    let events = Ties.met world
    Evolve.fold world events, events

[<Tests>]
let tests =
    testList
        "ordinary ties (#276)"
        [ test "somebody the plot keeps apart from them may be known" {
              Expect.equal (names plain) [ "Gurnet" ] "nothing joins the two"
              Expect.isEmpty (names world) "no arc, nobody"
          }

          test "nobody the plot joins them with, on any side" {
              let none why arc = Expect.isEmpty (names (withArc arc)) why
              none "one beat needs both" (arcOf [ old ] [ beat [ "k1"; "k2" ] "a fight" ] None)
              none "a beat's words name one and it needs the other" (arcOf [ old ] [ beat [ "k2" ] "Tam runs." ] None)
              none "the other leads a front" (arcOf [ old ] [] (Some "k2"))
              none "they lead a front" (arcOf [ old ] [] (Some "k1"))
              none "a role names the other" (arcOf [ entry "k2" "Gurnet" "Tam's debtor" ] [] None)
              none "a role names a hero" (arcOf [ entry "k2" "Gurnet" "Bram's missing brother" ] [] None)

              none
                  "met already"
                  (arcOf
                      [ { old with
                            Bound = Some(Character(CharacterId "wolf"), 0) } ]
                      []
                      None)

              none "no person" (arcOf [ { old with Kind = CastCreature } ] [] None)

              Expect.equal
                  (names (withArc (arcOf [ old ] [ beat [ "k2" ] "a hut burns" ] None)))
                  [ "Gurnet" ]
                  "a beat about one of them alone is no matter"
          }

          test "asked about once, and nobody hostile or in a fight" {
              let asks (world: World) = Ties.unasked world |> List.map _.Id
              Expect.equal (asks plain) [ tam ] "the ferryman; the wolf cannot talk"
              Expect.isEmpty (asks (Evolve.fold plain [ TieJudged(tam, None) ])) "asked already"
              Expect.isEmpty (asks (Evolve.fold plain [ AttitudeChanged(tam, Hostile) ])) "hostile"
          }

          test "a kind counts when no order doubts it" {
              let odds pairs = Some(Map pairs)
              let sure = odds [ "FAMILY", 0.1; "FRIENDS", 0.2; "NEIGHBOURS", 0.65; "NONE", 0.05 ]
              let other = odds [ "FAMILY", 0.0; "FRIENDS", 0.5; "NEIGHBOURS", 0.4; "NONE", 0.1 ]
              let doubtful = odds [ "NEIGHBOURS", 0.7; "GROUP", 0.15; "NONE", 0.15 ]
              Expect.equal (Ties.kindOf [ sure; other ]) (Some TieKind.Neighbours) "the likeliest over both"
              Expect.isNone (Ties.kindOf [ sure; doubtful ]) "one order doubts"
              Expect.isNone (Ties.kindOf [ sure; None ]) "no odds in one"
              Expect.isNone (Ties.kindOf []) "a failed call"
          }

          test "told on a few pages, until a page says it, and again when the player asks" {
              Expect.equal (told (story []) "We wait.") [ "Gurnet" ] "the page that made it does not count"
              Expect.equal (told (story [ "Rain."; "Wind." ]) "We wait.") [ "Gurnet" ] "still fresh"
              Expect.isEmpty (told (story [ "Rain."; "Wind."; "Sleet."; "Hail." ]) "We wait.") "long enough"
              let said = story [ "\"Gurnet was my neighbour,\" says Tam." ]
              Expect.isEmpty (told said "We wait.") "said"
              Expect.equal (told said "Mira asks about Gurnet.") [ "Gurnet" ] "the answer stays the same"

              let away =
                  { blank with
                      Number = 1
                      Events = [ CharacterMoved(tam, LocationId "ledge-cave") ] }

              Expect.isEmpty (told (story [] @ [ away ]) "We ask about Gurnet.") "the one who knows is not here"
          }

          test "once the other is in the world the tie is a link both know, made once" {
              for kind, links in [ TieKind.Family, 1; TieKind.Neighbours, 1; TieKind.Friends, 2 ] do
                  let after, _ = linked kind
                  Expect.hasLength after.Links links $"{kind}"
                  Expect.isEmpty (Ties.met after) $"{kind}: not made again"
                  Expect.isEmpty (Links.broken after) $"{kind}: whole"

                  let ties = Ties.toTell after [] "Mira asks after Gurnet."

                  Expect.equal
                      (ties |> List.map (fun tie -> tie.Kind, tie.Here))
                      [ kind, false ]
                      $"{kind}: told as before"
          }

          test "it survives a companion who joins and leaves, and the party is told nothing by it" {
              let after, _ = linked TieKind.Family
              let joined, _ = apply after [ JoinParty(tam, "fighter") ]
              Expect.equal joined.Links after.Links "joined"
              Expect.isTrue (Links.broken joined).IsEmpty "whole"
              let left, _ = apply joined [ LeaveParty(tam, Friendly) ]
              Expect.equal (Ties.toTell left [] "Where is Gurnet?" |> List.length) 1 "left"
              Expect.isEmpty (Graph.believedBy [ CharacterId "mira" ] after) "Mira was not told"

              // A friendship is not made for a member; he keeps the tie, and nothing breaks.
              let member', _ = apply (Evolve.fold plain [ tie TieKind.Friends ]) [ JoinParty(tam, "fighter") ]
              Expect.isEmpty (Ties.met (arrived member')) "feelings of a member are the player's"
          }

          test "it survives into a sequel once both have been met; before that it ends with the book" {
              let sequelOf made =
                  let arced = tie TieKind.Family :: made @ [ BookClosed 1 ]

                  let pages =
                      [ { blank with
                            Events = setupEvents @ [ ArcDrafted(arcOf [ old ] [] None) ] }
                        { blank with
                            Number = 1
                            Narration = "Tam and Gurnet wave."
                            Arced = Some arced } ]

                  (Expect.wantOk (Sequel.ofBook "Mill Ford" pages) "a sequel").World

              let after, events = linked TieKind.Family
              let who = after.Characters[CharacterId "gurnet"]
              let carried = sequelOf (CharacterCreated who :: CastBound(gurnet, Character who.Id, 1) :: events)
              Expect.equal carried.Links after.Links "carried"
              Expect.isNonEmpty (Ties.toTell carried [] "We ask after Gurnet.") "and told"
              let ended = sequelOf []
              Expect.isTrue (ended.Links.IsEmpty && ended.Ties.IsEmpty) "nobody to know"
          }

          test "a cast entry somebody knows is not given to another person" {
              let known = Evolve.fold plain [ tie TieKind.Family ]
              let edit = ReplaceCast(gurnet, "Sela", "a smith", None)
              let cause = Drift 1
              Expect.isNonEmpty (StoryArc.kept known cause [ edit ] |> snd) "refused"
              Expect.isEmpty (StoryArc.kept plain cause [ edit ] |> snd) "allowed for a stranger"
          } ]
