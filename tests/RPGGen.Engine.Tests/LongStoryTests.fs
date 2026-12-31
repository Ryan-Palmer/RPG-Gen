/// A story far longer than any played so far: every request that holds its state fits the model's window (#594).
module RPGGen.Engine.Tests.LongStoryTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private words count word = String.replicate count $"{word} " |> _.Trim()
let private here = world.PartyLocation
let private placeId number = LocationId $"far-place-{number}"

let private farPlaces =
    [ for number in 1..100 ->
          { world.Locations[here] with
              Id = placeId number
              Name = $"Far Place {number}"
              Exits = []
              Description = $"look-of-{number}. " + words 30 "stone" } ]

let private people =
    [ for number in 1..100 ->
          { world.Characters[tam] with
              Id = CharacterId $"far-person-{number}"
              Name = $"Far Person {number}"
              Location = placeId number } ]

/// Page 0 makes the places; the party is at the first two on pages 1 and 2; each page after sets a fact and a line of lore.
let private events number =
    match number with
    | 0 ->
        let toFifty: Exit =
            { To = placeId 50
              Label = "a lane"
              Tags = Set.empty }

        setupEvents
        @ List.map LocationCreated farPlaces
        @ [ ExitAdded(here, toFifty) ]
        @ List.map CharacterCreated people
    | 1 -> [ PartyMoved(placeId 1, world.Party) ]
    | 2 -> [ PartyMoved(placeId 2, world.Party) ]
    | 3 -> [ PartyMoved(here, world.Party) ]
    | _ -> [ FactSet($"fact-{1000 - number}", words 10 "so"); LoreAdded($"lore-{number}. " + words 15 "old") ]

let private told =
    [ for number in 0..399 ->
          { blank number with
              Events = events number
              Chronicle =
                  if number = 395 then
                      Some
                          { From = 0
                            ThesePages = "these"
                            WholeStory = String.concat " " [ for page in 0..395 -> $"On page {page} it rained." ] }
                  else
                      None } ]

let private late =
    let world = Evolve.ofPages told

    { world with
        Characters =
            world.Characters
            |> Map.map (fun id who ->
                if List.contains id world.Party then
                    { who with
                        Visual = words 50 "tall"
                        Description = words 50 "tired" }
                else
                    who) }

let private arc: Arc =
    { Throughline = words 20 "line"
      Ending = "Will it end?"
      Opening =
        { Place = CastKey "place"
          Situation = ""
          Present = [] }
      Cast = []
      Acts = []
      Beats =
        [ for number in 1..30 ->
              { Key = BeatKey $"beat-{number}"
                Act = 1
                What = words 60 "deed"
                Lead = words 20 "lead"
                Turn = false
                Needs = []
                Routes = []
                Opened = None
                Pushed = None
                Reached = None
                Lost = None
                Waits = None } ]
      Closed = None
      Truth = None }

[<Tests>]
let tests =
    testList
        "a very long story (#594)"
        [ test "every request fits, and keeps the party, each name and each id" {
              let seen = PlayersView.seen told "" late

              let wanted: Notebook.Needs =
                  { Secret = true
                    Clock = true
                    Scene = true }

              Expect.isGreaterThan (Slice.stateSlice late told).Length 60000 "nothing cut"

              for name, request in
                  [ "resolver", Slice.resolversState false late told
                    "narrator", Slice.narratorsState false seen told
                    "interpreter", (Interpret.view late told).Slice
                    "plot step", NotebookPrompts.plotUser late told wanted None
                    "routes", ArcPrompts.routesUser None late told arc []
                    "reviser", ArcPrompts.reviseUser late told arc (ActBreak 1) ] do
                  Expect.isLessThanOrEqual request.Length Slice.longestRequest name

                  for id in late.Party do
                      Expect.stringContains request late.Characters[id].Visual $"{name}: a hero's looks"

              let resolver = Slice.resolversState false late told

              for place in farPlaces do
                  Expect.stringContains resolver $"- {place.Name} [{Id.location place.Id}]" "a place far from here"

              for person in people do
                  Expect.stringContains resolver $"{person.Name} [{Id.character person.Id}]" "who is there"

              Expect.equal
                  (Interpret.view late told).Whole
                  (Slice.playersSlice (Interpret.view late told).Seen told)
                  "the check reads all"
          }

          test "what is oldest goes first, and no more than must" {
              let quest number status =
                  let id = QuestId $"quest-{number}"

                  id,
                  { Id = id
                    Title = $"Quest {number}"
                    Goal = "do it"
                    Notes = [ $"note-of-{number}." ]
                    Status = status }

              // Places alone are too many here: with fewer of them the story is cut and all else stays.
              let some =
                  { late with
                      Lore = List.truncate 5 late.Lore
                      Quests = Map [ quest 1 (Completed "it is done"); quest 2 Active ]
                      Facts = Map.empty
                      Locations =
                          late.Locations
                          |> Map.filter (fun id _ ->
                              not (farPlaces |> List.skip 50 |> List.exists (fun place -> place.Id = id)))
                      Characters =
                          late.Characters
                          |> Map.filter (fun id _ -> not (people |> List.exists (fun who -> who.Id = id))) }

              let whole = Slice.stateSlice some told
              Expect.isGreaterThan whole.Length Slice.longestState "too long as it stands"
              let state = Slice.resolversState false some told
              Expect.isFalse (state.Contains "note-of-1.") "the notes of a finished quest"
              Expect.stringContains state "Quest 1 [quest-1], completed (it is done)" "but not how it ended"
              Expect.stringContains state "note-of-2." "nor those of an open one"
              Expect.isFalse (state.Contains "look-of-1.") "a place left behind"
              Expect.stringContains state "On page 395 it rained." "the newest of the story"
              Expect.isFalse (state.Contains "On page 1 it rained.") "every other sentence of the old story"
              Expect.stringContains state "On page 0 it rained." "but never how it began"
              Expect.stringContains state "look-of-50" "a place where the party has not been"
              Expect.stringContains state "lore-4." "lore"
              Expect.isGreaterThan state.Length (Slice.longestState - 100) "a line at a time"

              let more =
                  { some with
                      Lore = late.Lore |> List.truncate 130 }

              let state = Slice.resolversState false more told
              Expect.isFalse (state.Contains "look-of-10.") "a place heard of longest ago"
              Expect.stringContains state "look-of-50" "the place next door"
              Expect.stringContains state "lore-4." "lore, while a place can still give"
          }

          test "an earlier book's tale never pushes out this book's own story (#608)" {
              let tale =
                  [ for number in 1..300 -> $"{Sequel.taleOf}One\": In book one, on page {number}, it snowed all day." ]

              let own =
                  told
                  |> List.map (fun page ->
                      { page with
                          Chronicle =
                              page.Chronicle
                              |> Option.map (fun chronicle ->
                                  { chronicle with
                                      WholeStory =
                                          String.concat " " [ for number in 0..150 -> $"On page {number} it rained." ] }) })

              let second =
                  { world with
                      Lore = tale @ [ "lore-of-here" ] }

              let state = Slice.resolversState false second own
              Expect.isLessThan state.Length (Slice.longestState + 1500) "it fits"
              Expect.stringContains state "On page 0 it rained." "the whole of this book"
              Expect.stringContains state "on page 300, it snowed" "the end of the last"
              Expect.isFalse (state.Contains "on page 1, it snowed") "not its beginning"
              Expect.stringContains state "lore-of-here" "nor any other lore"
          }

          test "a long account loses every other old sentence, never its beginning and never what is new" {
              let account =
                  String.concat
                      " "
                      [ for page in 0..399 ->
                            $"On page {page} it rained, and they went on along the road to the sea, which nobody had seen yet." ]

              let own =
                  [ for page in List.truncate 396 told ->
                        { page with
                            Events = if page.Number = 0 then page.Events else []
                            Chronicle =
                                page.Chronicle |> Option.map (fun chronicle -> { chronicle with WholeStory = account }) } ]

              let toldOf (request: string) =
                  [ for page in 0..399 do
                        if request.Contains $"On page {page} it rained" then
                            page ]

              for name, request in
                  [ "resolver", Slice.resolversState false world own
                    "chronicler", TablePrompts.chronicleUser "One" [ "Mira" ] own ] do
                  let kept = toldOf request
                  Expect.isLessThan kept.Length 400 $"{name}: too long to send whole"
                  Expect.equal kept.Head 0 $"{name}: how it began"
                  Expect.equal (kept |> List.filter (fun page -> page >= 385)) [ 385..399 ] $"{name}: all that is new"
                  let gaps = kept |> List.pairwise |> List.map (fun (one, next) -> next - one)
                  Expect.isLessThanOrEqual (List.max gaps) 8 $"{name}: no stretch is lost"

              // The state is cut a line at a time.
              Expect.isGreaterThan
                  (Slice.resolversState false world own).Length
                  (Slice.longestState - 200)
                  "no more than must"
          }

          test "old facts never push out the story and the lore" {
              // 390 facts of some 45 letters each: 18,000 in all.
              let many =
                  { world with
                      Facts = late.Facts
                      Lore = [ "lore-of-here" ] }

              let state = Slice.resolversState false many told
              Expect.stringContains state "On page 0 it rained." "how it began"
              Expect.stringContains state "lore-of-here" "lore"
              Expect.stringContains state "fact-601 =" "the newest fact"
              Expect.isFalse (state.Contains "fact-996 =") "the oldest"
          }

          test "a state that fits is sent as it is" {
              let few = List.truncate 5 told |> List.map (fun page -> { page with Chronicle = None })
              let state = Slice.resolversState false world few
              Expect.stringStarts state (Slice.stateSlice world few) "whole"
          }

          test "the account that code writes keeps its beginning and its newest pages, however many it tells of (#582)" {
              let pages =
                  [ for number in 0..2000 ->
                        { blank number with
                            Summary = $"On page {number} it rained" } ]

              match TablePrompts.foldedChronicle pages None with
              | Some chronicle ->
                  Expect.stringStarts chronicle.WholeStory "On page 0 it rained." "the oldest"
                  Expect.stringEnds chronicle.WholeStory "On page 2000 it rained." "the newest"

                  let next =
                      List.truncate 2000 pages
                      @ [ { List.last pages with
                              Chronicle = Some chronicle }
                          { blank 2001 with
                              Summary = "On page 2001 it snowed" } ]

                  let asked = TablePrompts.chronicleUser "One" [ "Mira" ] next
                  Expect.isLessThan chronicle.WholeStory.Length 1601 "as short as the chronicler's own"
                  Expect.stringContains asked "On page 2000 it rained." "the newest"
                  Expect.stringContains asked "On page 2001 it snowed" "and the page since"

                  match TablePrompts.foldedChronicle next None with
                  | Some again -> Expect.stringStarts again.WholeStory "On page 0 it rained." "and nothing is lost"
                  | None -> failtest "no second account"
              | None -> failtest "no account"
          } ]
