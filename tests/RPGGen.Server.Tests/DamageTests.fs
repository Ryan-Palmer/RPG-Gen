/// Damaged story files (#599), as a crash of the machine or a bad disk leaves them: a story still opens with what can be read,
/// its reader is told what is missing, play goes on, and nothing that was in a file is written over without a copy.
module RPGGen.Server.Tests.DamageTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server
open RPGGen.Tests

let private id = "harmed"

let private bare (page: Page) =
    { page with
        Asides = None
        Counter = None
        Chronicle = None
        Plotted = None }

let private canned = Fixture.story.Pages |> List.truncate 5 |> List.map bare
let private count = canned.Length

let private pathOf stories (name: string) = Path.Combine(Store.folder stories id, name)
let private opened stories = Expect.wantOk (Store.loadTold ignore stories id) "the story opens"

/// A story of five pages with a line in each side file for pages 1 to 4.
let private withStory (test: Store.StoriesRoot -> unit) =
    use folder = new Fixture.Stories()
    let stories = folder.Root
    Fixture.store stories { Fixture.story.Header with Id = id } canned

    for number in 1 .. count - 1 do
        [ Store.appendPicture
              stories
              id
              { Number = number
                Image = $"pages/{number}.png"
                ImagePrompt = "a cove"
                Timings = Map.empty }
          Store.appendVoice
              stories
              id
              { Number = number
                Audio = Store.voicePath number
                Sentences = 3
                Seconds = 9.0
                Timings = Map.empty }
          Store.appendAside
              stories
              id
              number
              { Question = "Is the tide in?"
                Answer = "Not yet."
                Requested = []
                Rejected = []
                Events = [] }
          Store.appendCounter
              stories
              id
              number
              { Trader = CharacterId "hesper"
                Line = Some "bought a rope"
                Roll = None
                TakesBack = false
                Events = [] }
          Store.appendChronicle
              stories
              id
              number
              { From = number
                ThesePages = "They went down to the cove."
                WholeStory = "They seek the compass." }
          Store.appendPlot stories id number (fst (Fixture.hiddenNotebook $"after-{number}")) []
          Store.appendCall
              stories
              id
              { Number = number
                Run = "run"
                Stage = "narrate"
                Started = DateTimeOffset.UnixEpoch
                Seconds = 1.0
                Trace = "trace"
                Span = "span"
                Question = None
                Odds = None
                Failed = None
                Spoiler = None } ]
        |> List.iter (fun recorded -> Expect.isOk recorded $"page {number}'s line")

    test stories

let private sideFiles =
    [ "pictures.jsonl"
      "voice.jsonl"
      "asides.jsonl"
      "counter.jsonl"
      "chronicle.jsonl"
      "notebook.jsonl"
      "calls.jsonl" ]

let private linesOf (path: string) = (File.ReadAllText path).TrimEnd('\n').Split '\n' |> Array.toList
let private ended (lines: string list) = lines |> List.map (fun line -> line + "\n") |> String.concat ""
let private half (line: string) = line.Substring(0, line.Length / 2)
let private nuls (line: string) = String('\000', line.Length)

/// Each kind of damage: the file's lines, and what is left of its text.
let private harms: (string * (string list -> string)) list =
    let change (index: int) (into: string -> string) (lines: string list) =
        lines |> List.mapi (fun at line -> if at = index then into line else line)

    let butLast (lines: string list) = List.take (lines.Length - 1) lines

    [ "the last line cut short", (fun lines -> ended (butLast lines) + half (List.last lines))
      "NULs for the last line", (fun lines -> ended (butLast lines) + nuls (List.last lines))
      "NULs for the last line, its newline there", (fun lines -> change (lines.Length - 1) nuls lines |> ended)
      "NULs after the last line", (fun lines -> ended lines + String('\000', 300))
      "NULs for the last newline", (fun lines -> (ended lines).TrimEnd '\n' + String('\000', 300))
      "a line in the middle cut short", change 2 half >> ended
      "NULs in the middle", change 2 nuls >> ended
      "NULs over the end of one line and the start of the next",
      (fun lines ->
          ended (List.take 1 lines)
          + half lines[1]
          + String('\000', 100)
          + lines[2].Substring(lines[2].Length / 2)
          + "\n"
          + ended (List.skip 3 lines))
      "a line missing in the middle", List.removeAt 2 >> ended
      "an empty file", (fun _ -> "") ]

let private harm (path: string) (kind: string list -> string) = File.WriteAllText(path, kind (linesOf path))

/// All that was in the damaged file is in the file still, or in a copy beside it.
let private isKept (path: string) (damaged: byte array) =
    let copies =
        Directory.GetFiles(Path.GetDirectoryName path |> string, (Path.GetFileName path |> string) + ".damaged-*")

    Array.append [| path |] copies
    |> Array.exists (fun file -> (File.ReadAllBytes file).AsSpan().StartsWith(ReadOnlySpan damaged))

let private next =
    { bare Fixture.story.Pages[5] with
        Number = count }

[<Tests>]
let tests =
    testList
        "damaged story files (#599)"
        [ for name in sideFiles do
              for kind, damage in ("the file missing", (fun _ -> "")) :: harms do
                  test $"{name}, {kind}: the story opens with every page, and goes on" {
                      withStory (fun stories ->
                          let path = pathOf stories name
                          let isMissing = kind = "the file missing"

                          if isMissing then File.Delete path else harm path damage

                          let damaged = if isMissing then [||] else File.ReadAllBytes path
                          let story, _ = opened stories

                          Expect.equal
                              (story.Pages |> List.map _.Narration)
                              (canned |> List.map _.Narration)
                              "every page"

                          Expect.isOk (Store.append stories id next) "the next page"

                          for recorded in
                              [ Store.appendPicture
                                    stories
                                    id
                                    { Number = count
                                      Image = "pages/5.png"
                                      ImagePrompt = "a cave"
                                      Timings = Map.empty }
                                Store.appendPlot stories id count (fst (Fixture.hiddenNotebook "next")) [] ] do
                              Expect.isOk recorded "its lines"

                          let after = (fst (opened stories)).Pages |> List.last
                          Expect.equal (after.Number, after.Image) (count, Some "pages/5.png") "with its picture"
                          Expect.equal after.Plotted (Some(fst (Fixture.hiddenNotebook "next"))) "and its notes"
                          Expect.isTrue (isMissing || isKept path damaged) "nothing written over without a copy")
                  }

          for kind, damage in harms |> List.filter (fun (kind, _) -> kind <> "an empty file") do
              test $"pages.jsonl, {kind}: what can be read is kept, the rest is told, and the story goes on" {
                  withStory (fun stories ->
                      let path = pathOf stories "pages.jsonl"
                      harm path damage
                      let damaged = File.ReadAllBytes path
                      let story, missing = opened stories
                      let numbers = story.Pages |> List.map _.Number
                      Expect.equal numbers [ 0 .. numbers.Length - 1 ] "each page is in its own place"
                      let lost = story.Pages |> List.filter Store.isLost |> List.map _.Number

                      for page in story.Pages |> List.filter (Store.isLost >> not) do
                          Expect.equal page.Narration canned[page.Number].Narration $"page {page.Number}"

                      let isWhole = lost.IsEmpty && story.Pages.Length = count
                      let words = String.concat " " missing

                      match kind with
                      | "NULs for the last newline" ->
                          Expect.isTrue isWhole "nothing is lost"
                          Expect.isEmpty missing "and nothing told"
                      | "NULs after the last line" ->
                          Expect.isTrue isWhole "every page"
                          Expect.stringContains words "after page 4" "told"
                      | last when last.Contains "last line" ->
                          Expect.equal (lost, story.Pages.Length) ([], count - 1) "all but the last"
                          Expect.stringContains words "after page 3" "told"
                      | both when both.Contains "the next" -> Expect.equal lost [ 1; 2 ] "the two under the NULs"
                      | _ ->
                          Expect.equal (lost, story.Pages.Length) ([ 2 ], count) "one lost, all after it here"
                          Expect.stringContains words "Page 2 was damaged" "told"

                      let written =
                          { next with
                              Number = story.Pages.Length }

                      Expect.isOk (Store.append stories id written) "the next page"
                      let after, still = opened stories
                      Expect.equal (List.last after.Pages).Narration next.Narration "is there"
                      Expect.equal after.Pages.Length (story.Pages.Length + 1) "one more"

                      Expect.equal
                          (after.Pages |> List.filter Store.isLost |> List.map _.Number)
                          lost
                          "no page of its own is lost by it"

                      Expect.equal still.Length lost.Length "a cut end is told of until the story has gone on"
                      Expect.isTrue (isKept path damaged) "nothing written over without a copy"

                      Expect.isOk (Store.tearOut stories id) "torn out again"
                      let back = fst (opened stories)

                      Expect.equal
                          (back.Pages |> List.map _.Narration)
                          (story.Pages |> List.map _.Narration)
                          "back to what it was")
              }

          test "a story whose pages are all gone does not open, and is told of in the library" {
              for name, text in [ "empty", ""; "NULs", String('\000', 400) + "\n" + String('\000', 90) + "\n" ] do
                  withStory (fun stories ->
                      File.WriteAllText(pathOf stories "pages.jsonl", text)
                      Expect.isEmpty (Store.list stories) name

                      Expect.equal (Store.unlisted stories |> List.map _.Folder) [ id ] "told of")
          }

          test
              "a fork from before a lost page has nothing lost; one from after it keeps the gap; a tear-out goes back over it" {
              withStory (fun stories ->
                  harm
                      (pathOf stories "pages.jsonl")
                      (List.mapi (fun at line -> if at = 2 then half line else line) >> ended)

                  let forked page =
                      let fork = Expect.wantOk (Store.fork stories id page 7UL DateTimeOffset.UnixEpoch) "forked"
                      Expect.wantOk (Store.loadTold ignore stories fork.Id) "opens"

                  let before, told = forked 1
                  Expect.equal (before.Pages.Length, told) (2, []) "whole"
                  let at, told = forked 2
                  Expect.equal (at.Pages.Length, told) (2, []) "a lost page is no page to go on from"
                  let after, told = forked 3
                  Expect.equal (after.Pages.Length, told.Length) (4, 1) "the gap is still told"

                  Expect.isOk (Store.tearOut stories id) "page 4"
                  Expect.isOk (Store.tearOut stories id) "page 3"
                  let story = fst (opened stories)
                  Expect.equal (story.Pages |> List.map _.Number) [ 0; 1 ] "the lost page went with the one after it"
                  Expect.isOk (Store.append stories id { next with Number = 2 }) "written again"
                  let again, missing = opened stories
                  Expect.equal (again.Pages |> List.map _.Number, missing) ([ 0; 1; 2 ], []) "nothing is missing now"
                  Expect.isNone again.Pages[2].Image "no line of the old page 2 is on it")
          }

          test
              "what only a lost page made has a stand-in: the party's place, a trader and a foe of the fight that is on" {
              withStory (fun stories ->
                  let world = Fixture.story.World
                  let mill = LocationId "old-mill"
                  let wolf = CharacterId "grey-wolf"
                  let before = Evolve.ofPages canned

                  let place: Location =
                      { Id = mill
                        Name = "Old Mill"
                        Description = "A mill."
                        Visual = "a mill"
                        Exits = []
                        Tags = Set.empty }

                  let combatant id side : Combatant =
                      { Id = id
                        Side = side
                        Initiative = 10
                        Zone = None }

                  let fight: Combat =
                      { Round = 1
                        Order = combatant wolf FoeSide :: (world.Party |> List.map (fun id -> combatant id PartySide))
                        Timers = []
                        StartedOnPage = count + 1
                        Fled = None
                        Edges = None }

                  let written number events =
                      { Blank.page number with
                          Narration = "They walk on."
                          Events = events }

                  Expect.isOk (Store.append stories id (written count [ LocationCreated place ])) "the page to lose"
                  Expect.isOk (Store.append stories id (written (count + 1) [ PartyMoved(mill, world.Party) ])) "there"
                  Expect.isOk (Store.append stories id (written (count + 2) [ FightBegan fight ])) "a fight"
                  harm (pathOf stories "pages.jsonl") (List.removeAt count >> ended)

                  let story = fst (opened stories)
                  let after = story.World
                  Expect.equal after.PartyLocation mill "the party stands there"
                  Expect.equal after.Locations[mill].Name "Old Mill" "named from its id"

                  Expect.equal
                      (after.Locations[mill].Exits |> List.map _.To)
                      [ before.PartyLocation ]
                      "with a way back"

                  Expect.equal after.Characters[wolf].StatBlock (Some "wolf") "a wolf fights as one"
                  Expect.equal after.Characters[wolf].Attitude Hostile "against them"
                  Expect.equal after.Characters[CharacterId "hesper"].Name "Hesper" "a trader who made a deal"
                  Expect.isNonEmpty (StoryView.ofStory story).Pages "the book opens"

                  Expect.isNonEmpty
                      (Slice.playersState (PlayersView.seen story.Pages "" after) story.Pages)
                      "a turn begins")
          }

          test "a story with nothing lost is as it was written" {
              use folder = new Fixture.Stories()
              Fixture.store folder.Root { Fixture.story.Header with Id = id } canned

              Expect.equal
                  ((fst (opened folder.Root)).Pages |> List.map _.Events)
                  (canned |> List.map _.Events)
                  "no stand-ins"
          }

          for name, kind in
              [ "NULs over",
                (fun (lines: string list) ->
                    lines |> List.mapi (fun at line -> if at = count - 1 then nuls line else line) |> ended)
                "no trace of", List.removeAt (count - 1) >> ended ] do
              test $"{name} the notebook line whose arc made the place the party goes to: a turn begins there" {
                  withStory (fun stories ->
                      let world = Fixture.story.World
                      let mill = LocationId "old-mill"
                      let before = Evolve.ofPages canned

                      let place: Location =
                          { Id = mill
                            Name = "The Old Mill"
                            Description = "A mill."
                            Visual = "a mill"
                            Exits = []
                            Tags = Set.empty }

                      let written number events =
                          { Blank.page number with
                              Narration = "They walk on."
                              Events = events }

                      let notebook = fst (Fixture.hiddenNotebook "the mill")
                      Expect.isOk (Store.append stories id (written count [])) "a page"

                      Expect.isOk
                          (Store.appendPlot stories id count notebook [ LocationCreated place ])
                          "the arc's land"

                      Expect.isOk (Store.append stories id (written (count + 1) [])) "a page that does not speak of it"
                      Expect.isOk (Store.appendPlot stories id (count + 1) notebook []) "nothing new"

                      Expect.isOk
                          (Store.append stories id (written (count + 2) [ PartyMoved(mill, world.Party) ]))
                          "there"
                      // The notebook has no line for the opening page.
                      harm (pathOf stories "notebook.jsonl") kind

                      let story = fst (opened stories)
                      Expect.equal story.World.PartyLocation mill "the party stands there"

                      Expect.equal
                          (story.World.Locations[mill].Exits |> List.map _.To)
                          [ before.PartyLocation ]
                          "with a way back"

                      Expect.isNonEmpty
                          (Slice.playersState (PlayersView.seen story.Pages "" story.World) story.Pages)
                          "a turn begins"

                      Expect.isNonEmpty (StoryView.ofStory story).Pages "the book opens")
              }

          test "a lost place of the arc's that only a later arc speaks of stays a secret" {
              withStory (fun stories ->
                  let mill = LocationId "old-mill"

                  let place: Location =
                      { Id = mill
                        Name = "The Old Mill"
                        Description = "A mill."
                        Visual = "a mill"
                        Exits = []
                        Tags = Set.empty }

                  let miller =
                      { Fixture.story.World.Characters[Fixture.story.World.Party.Head] with
                          Id = CharacterId "corwen"
                          Name = "Corwen"
                          Kind = NonPlayer
                          Location = mill }

                  let written number =
                      { Blank.page number with
                          Narration = "They walk on." }

                  let notebook = fst (Fixture.hiddenNotebook "the mill")
                  Expect.isOk (Store.append stories id (written count)) "a page"
                  Expect.isOk (Store.appendPlot stories id count notebook [ LocationCreated place ]) "the arc's land"
                  Expect.isOk (Store.append stories id (written (count + 1))) "another"

                  Expect.isOk
                      (Store.appendPlot stories id (count + 1) notebook [ CharacterCreated miller ])
                      "somebody is there"

                  harm
                      (pathOf stories "notebook.jsonl")
                      (List.mapi (fun at line -> if at = count - 1 then nuls line else line) >> ended)

                  let story = fst (opened stories)
                  let seen = PlayersView.seen story.Pages "" story.World
                  Expect.isTrue (story.World.Locations.ContainsKey mill) "the place has a stand-in"
                  Expect.isTrue (seen.Unknown.Contains mill) "which the players do not know"

                  Expect.isFalse
                      ((Slice.playersState seen story.Pages).Contains "Old Mill")
                      "and the Narrator is told nothing of it"

                  Expect.isFalse
                      ((Json.serialize (StoryView.ofStory story)).Contains "Old Mill")
                      "nor is the page, or its map")
          }

          test "a damaged picture or voice line is told of only while a page is without" {
              withStory (fun stories ->
                  let picture number : Store.Picture =
                      { Number = number
                        Image = $"pages/{number}.png"
                        ImagePrompt = "a cove"
                        Timings = Map.empty }

                  let voice number : Store.Voice =
                      { Number = number
                        Audio = Store.voicePath number
                        Sentences = 3
                        Seconds = 9.0
                        Timings = Map.empty }

                  Expect.isOk (Store.appendPicture stories id (picture 0)) "the opening's"
                  Expect.isOk (Store.appendVoice stories id (voice 0)) "read"

                  harm
                      (pathOf stories "pictures.jsonl")
                      (List.mapi (fun at line -> if at = 1 then nuls line else line) >> ended)

                  harm
                      (pathOf stories "voice.jsonl")
                      (List.mapi (fun at line -> if at = 1 then nuls line else line) >> ended)

                  Expect.hasLength (snd (opened stories)) 2 "told of both"
                  Expect.isOk (Store.appendPicture stories id (picture 2)) "drawn again"
                  Expect.isOk (Store.appendVoice stories id (voice 2)) "read again"
                  Expect.isEmpty (snd (opened stories)) "nothing is missing now")
          }

          test "a lost page's picture and reading are kept when a page takes its number" {
              withStory (fun stories ->
                  let files =
                      [ pathOf stories "pages/4.png"; pathOf stories "voice/4.wav"; pathOf stories "voice/4.flac" ]

                  files |> List.iter (fun path -> Store.writeWhole path [| 4uy |])
                  harm (pathOf stories "pages.jsonl") (fun lines -> ended (List.take 4 lines) + half lines[4])
                  Expect.isOk (Store.append stories id { next with Number = 4 }) "written again"

                  for path in files do
                      Expect.isFalse (File.Exists path) "the new page has none yet"
                      let folder, name = string (Path.GetDirectoryName path), string (Path.GetFileName path)
                      Expect.hasLength (Directory.GetFiles(folder, name + ".damaged-*")) 1 "the old one is beside it")
          }

          test "two copies of a file in one millisecond have two names (#627)" {
              withStory (fun stories ->
                  let now = DateTime.UtcNow
                  let path = pathOf stories "notebook.jsonl"

                  let names =
                      [ for _ in 1..3 do
                            let name = Store.damagedName now path
                            File.WriteAllText(name, "a copy")
                            name ]

                  Expect.hasLength (List.distinct names) 3 "none has the name of another"
                  Expect.isTrue (names |> List.forall _.StartsWith(path + ".damaged-")) "each is known as a copy")
          }

          test "a fight that ended on a lost page is over" {
              withStory (fun stories ->
                  let party = Fixture.story.World.Party

                  let fight: Combat =
                      { Round = 1
                        Order =
                          party
                          |> List.map (fun hero ->
                              { Id = hero
                                Side = PartySide
                                Initiative = 10
                                Zone = None })
                        Timers = []
                        StartedOnPage = count
                        Fled = None
                        Edges = None }

                  let written number events =
                      { Blank.page number with
                          Narration = "They go on."
                          Events = events }

                  Expect.isOk (Store.append stories id (written count [ FightBegan fight ])) "a fight"
                  Expect.isOk (Store.append stories id (written (count + 1) [ FightEnded FightEnd.Won ])) "won"

                  harm
                      (pathOf stories "pages.jsonl")
                      (List.mapi (fun at line -> if at = count + 1 then nuls line else line) >> ended)

                  Expect.isSome (fst (opened stories)).World.Combat "nothing after it tells yet"
                  Expect.isOk (Store.append stories id (written (count + 2) [])) "a page that is no round of a fight"
                  let story = fst (opened stories)
                  Expect.isNone story.World.Combat "so it was over before"
                  Expect.isTrue (Store.isLost story.Pages[count + 1]) "and the page is still told of as lost"
                  Expect.isOk (Store.append stories id (written (count + 3) [])) "one more"

                  harm
                      (pathOf stories "pages.jsonl")
                      (List.mapi (fun at line -> if at = count + 2 then nuls line else line) >> ended)

                  Expect.isNone (fst (opened stories)).World.Combat "nor with two lost pages in a row")
          }

          test "the records of a page that was damaged are kept in a copy when another page takes its number" {
              withStory (fun stories ->
                  let copies () = Directory.GetFiles(Store.folder stories id, "*.damaged-*")
                  Expect.isOk (Store.append stories id next) "a page"
                  Expect.isOk (Store.tearOut stories id) "torn out"
                  Expect.isEmpty (copies ()) "a whole story makes no copies"

                  let notes = pathOf stories "notebook.jsonl"
                  let before = File.ReadAllBytes notes
                  harm (pathOf stories "pages.jsonl") (fun lines -> ended (List.take 4 lines) + half lines[4])
                  Expect.isOk (Store.append stories id { next with Number = 4 }) "written again"
                  Expect.isNone (fst (opened stories)).Pages[4].Plotted "with none of the lost page's notes"
                  Expect.isTrue (isKept notes before) "which are in a copy")
          }

          for file, name, turned in
              [ "pages.jsonl", "Narration", "Narratinn"
                "pages.jsonl", "Number", "Numbmr"
                "notebook.jsonl", "Notebook", "Notejook"
                "notebook.jsonl", "Number", "Numcer"
                "counter.jsonl", "Trader", "Trafer"
                "asides.jsonl", "Question", "Questinn"
                "pictures.jsonl", "ImagePrompt", "ImagePrompv" ] do
              for at in [ 1; 3 ] do
                  test $"one bit turned in {name} on line {at + 1} of {file}: nothing is lost, and the story goes on" {
                      withStory (fun stories ->
                          let whole = fst (opened stories)
                          let path = pathOf stories file

                          let turn (line: string) =
                              let index = line.IndexOf $"\"{name}\""
                              line.Remove(index + 1, name.Length).Insert(index + 1, turned)

                          harm path (List.mapi (fun index line -> if index = at then turn line else line) >> ended)
                          let damaged = File.ReadAllBytes path
                          let story, missing = opened stories
                          Expect.equal story.Pages whole.Pages "every page as it was"
                          Expect.isEmpty missing "nothing is missing"
                          Expect.equal (File.ReadAllBytes path) damaged "opening writes nothing"
                          Expect.isOk (Store.append stories id next) "the next page"
                          Expect.equal (fst (opened stories)).Pages.Length (count + 1) "is there")
                  }

          test "the same letter other on two pages is no turned bit: they are lost, and the story opens" {
              withStory (fun stories ->
                  harm
                      (pathOf stories "pages.jsonl")
                      (List.mapi (fun at line ->
                          if at < 2 then line.Replace("\"Narration\"", "\"Narratinn\"") else line)
                       >> ended)

                  let story, missing = opened stories

                  Expect.equal
                      (story.Pages |> List.filter Store.isLost |> List.map _.Number)
                      [ 0; 1 ]
                      "pages without words"

                  Expect.isNonEmpty missing "the reader is told")
          }

          test "the notes of a torn-out page are forgotten also when a bit was turned in their number" {
              withStory (fun stories ->
                  harm
                      (pathOf stories "notebook.jsonl")
                      (List.mapi (fun at line -> if at = 3 then line.Replace("\"Number\":4", "\"Numcer\":4") else line)
                       >> ended)

                  Expect.isOk (Store.tearOut stories id) "page 4 torn out"
                  Expect.isOk (Store.append stories id { next with Number = 4 }) "written anew"
                  Expect.isNone (fst (opened stories)).Pages[4].Plotted "without the old one's notes")
          }

          for name in [ "TideTurned"; "PartyMovd"; "PartyWent" ] do
              test
                  $"an event of another build on one page ({name}) is stepped over: the story opens and goes on, and the file keeps it" {
                  withStory (fun stories ->
                      let path = pathOf stories "pages.jsonl"

                      let moved =
                          { next with
                              Events = [ PartyMoved(Fixture.story.World.PartyLocation, []) ] }

                      Expect.isOk (Store.append stories id moved) "a page"

                      Expect.isOk
                          (Store.append
                              stories
                              id
                              { next with
                                  Number = count + 1
                                  Events = [] })
                          "a good one after it"

                      File.WriteAllText(path, (File.ReadAllText path).Replace("\"PartyMoved\"", $"\"{name}\""))
                      let before = File.ReadAllBytes path
                      let files () = Directory.GetFiles(Store.folder stories id) |> Array.sort
                      let had = files ()

                      let said = Collections.Concurrent.ConcurrentQueue<string>()

                      let story = Expect.wantOk (Store.loadWith (Log.text >> said.Enqueue) stories id) "it opens"

                      Expect.isEmpty story.Pages[count].Events "without the event"
                      Expect.equal story.Pages[count].Narration next.Narration "the page has its words"
                      Expect.equal story.Pages.Length (count + 2) "and the page after it is there"

                      Expect.exists
                          said
                          (fun line ->
                              line.Contains $"pages.jsonl line {count + 1}" && line.Contains $"Events: {name}")
                          "the log says which"

                      Expect.equal (File.ReadAllBytes path) before "nothing is cut or written"
                      Expect.equal (files ()) had "and no copy made"
                      Expect.isTrue (Store.hasUnknown stories id) "so no picture is thrown away with a page"

                      let isStart (whole: byte array) =
                          Expect.equal (Array.truncate before.Length whole) before "every line as it was"

                      Expect.isOk (Store.append stories id { next with Number = count + 2 }) "a page after it"
                      isStart (File.ReadAllBytes path)
                      Expect.isOk (Store.tearOut stories id) "torn out"
                      Expect.equal (File.ReadAllBytes path) before "every line as it was, after a tear-out"

                      let fork =
                          Expect.wantOk (Store.fork stories id (count + 1) 7UL DateTimeOffset.UnixEpoch) "forked"

                      Expect.equal
                          (File.ReadAllBytes(Path.Combine(Store.folder stories fork.Id, "pages.jsonl")))
                          before
                          "and in another telling")
              }

          for file, at in [ "notebook.jsonl", "Arc"; "asides.jsonl", "Events"; "counter.jsonl", "Events" ] do
              test
                  $"an event of another build in a line of {file} is stepped over: the others stay, the next page is written" {
                  withStory (fun stories ->
                      let path = pathOf stories file
                      let known = Json.serialize [ TimeAdvanced 5 ]

                      let strange (line: string) =
                          let events = known.Replace("[", $"\"{at}\":[{{\"TideTurned\":{{\"by\":2}}}},")

                          if line.Contains $"\"{at}\":[]" then
                              line.Replace($"\"{at}\":[]", events)
                          else
                              line.TrimEnd('}')
                              + String('}', line.Length - line.TrimEnd('}').Length - 1)
                              + ","
                              + events
                              + "}"

                      harm path (List.mapi (fun index line -> if index = 1 then strange line else line) >> ended)
                      let before = File.ReadAllText path
                      Expect.stringContains before "TideTurned" "an event of another build"

                      let eventsOf (page: Page) =
                          match file with
                          | "notebook.jsonl" -> page.Arced |> Option.defaultValue []
                          | "asides.jsonl" -> page.Asides |> Option.defaultValue [] |> List.collect _.Events
                          | _ -> page.Counter |> Option.defaultValue [] |> List.collect _.Events

                      let story, missing = opened stories
                      Expect.equal (eventsOf story.Pages[2]) [ TimeAdvanced 5 ] "the event that is known"
                      Expect.isEmpty missing "nothing is damaged"
                      Expect.isTrue (Store.hasUnknown stories id) "known to hold more"
                      Expect.isOk (Store.append stories id next) "the next page"
                      Expect.equal (File.ReadAllText path) before "every line as it was")
              }

          test
              "a last line of another build with no newline is no torn line: it is kept, and the next page comes after it" {
              withStory (fun stories ->
                  let path = pathOf stories "pages.jsonl"

                  let strange =
                      (File.ReadAllLines path |> Array.last)
                          .Replace("\"Events\":[", "\"Events\":[{\"TideTurned\":{\"by\":2}},")

                  Expect.stringContains strange "TideTurned" "an event of another build"
                  let whole = File.ReadAllLines path

                  File.WriteAllText(
                      path,
                      String.concat "\n" (Array.append (Array.truncate (whole.Length - 1) whole) [| strange |])
                  )

                  Expect.isOk (Store.append stories id next) "the next page"
                  Expect.equal (File.ReadAllLines path |> Array.item (count - 1)) strange "the line as it was"
                  Expect.equal (fst (opened stories)).Pages.Length (count + 1) "and both are there")
          }

          test "a line of another build of which nothing is known costs its page alone, and stays in the file" {
              withStory (fun stories ->
                  let foreign = """{"Number":2,"Page":"of another build"}"""
                  let notebook = pathOf stories "notebook.jsonl"
                  harm notebook (List.mapi (fun at line -> if at = 1 then foreign else line) >> ended)
                  Expect.isOk (Store.append stories id next) "the next page"
                  Expect.contains (File.ReadAllLines notebook) foreign "the line is kept"

                  harm
                      (pathOf stories "pages.jsonl")
                      (List.mapi (fun at line -> if at = 2 then foreign else line) >> ended)

                  let story, _ = opened stories
                  Expect.equal (story.Pages |> List.filter Store.isLost |> List.map _.Number) [ 2 ] "page 2 is lost"
                  Expect.equal story.Pages.Length (count + 1) "the others are there")
          } ]

/// One at a time: the process has one scribe for a story's id.
[<Tests>]
let playedTests =
    testSequencedGroup "the scribe of a damaged story"
    <| testList
        "damaged story files, played (#599)"
        [ for file in [ "pages.jsonl"; "notebook.jsonl" ] do
              testTask $"a page torn out while the end of {file} is damaged takes no picture, portrait or voice with it" {
                  use folder = new Fixture.Stories()
                  let stories = folder.Root
                  let services = Fixture.services stories Fixture.unused
                  Fixture.store stories { Fixture.story.Header with Id = id } canned
                  Expect.isOk (Store.appendPlot stories id (count - 1) (fst (Fixture.hiddenNotebook "x")) []) "a line"
                  let whole = File.ReadAllText(pathOf stories file)
                  File.WriteAllText(pathOf stories file, whole.Substring(0, whole.Length - 20))

                  let kept =
                      [ Path.Combine("portraits", "nobody-known.png")
                        Path.Combine("pages", $"{count - 1}.png")
                        Path.Combine("pages", $"{count - 2}.png") ]
                      |> List.map (pathOf stories)

                  kept |> List.iter (fun path -> Store.writeWhole path [| 1uy |])

                  // The second one after the damage is cut off: only the copy tells of it.
                  for _ in 1..2 do
                      let! status, _ = Http.send (Program.undo services id) "POST" "{}"
                      Expect.equal status 200 "torn out"

                  Expect.all kept File.Exists "all are kept"
              }

          testTask
              "a story with an event of another build is played on: a turn is written, and a page torn out takes no portrait" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              Fixture.store stories { Fixture.story.Header with Id = id } canned
              let path = pathOf stories "pages.jsonl"

              harm
                  path
                  (List.mapi (fun at line ->
                      if at = 2 then line.Replace("\"Events\":[", "\"Events\":[{\"TideTurned\":{\"by\":2}},") else line)
                   >> ended)

              let before = File.ReadAllText path
              Expect.stringContains before "TideTurned" "an event of another build"
              let services = Fixture.services stories (FakeEngine.create "canned" Fixture.story.Pages 0.0)
              let! status, _ = Http.send (Program.getStory services id) "GET" ""
              Expect.equal status 200 "it opens"
              let! _ = Http.send (Program.takeTurn services id) "POST" """{"Input":"We wait a while"}"""
              Expect.equal (fst (opened stories)).Pages.Length (count + 1) "a page more"

              let face = Path.Combine(Store.folder stories id, "portraits", "nobody-known.png")
              Store.writeWhole face [| 1uy |]
              let! status, _ = Http.send (Program.undo services id) "POST" "{}"
              Expect.equal status 200 "torn out"
              Expect.isTrue (File.Exists face) "whose face it is may be in what is not known"
              Expect.equal (File.ReadAllText path) before "every page as it was"
          }

          testTask "the book shows a lost page as lost, says so, and a turn is written after it" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              Fixture.store stories { Fixture.story.Header with Id = id } canned
              harm (pathOf stories "pages.jsonl") (List.removeAt 2 >> ended)

              let services = Fixture.services stories (FakeEngine.create "canned" Fixture.story.Pages 0.0)

              let! status, reply = Http.send (Program.getStory services id) "GET" ""
              Expect.equal status 200 "it opens"
              Expect.stringContains reply "This page was damaged on the disk" "on the page"
              Expect.stringContains reply "Page 2 was damaged on the disk and is lost" "and at the quill"
              let! _ = Http.send (Program.takeTurn services id) "POST" """{"Input":"We wait a while"}"""
              Expect.equal (fst (opened stories)).Pages.Length (count + 1) "a page more"

              let face = Path.Combine(Store.folder stories id, "portraits", "nobody-known.png")
              Store.writeWhole face [| 1uy |]
              let! status, _ = Http.send (Program.undo services id) "POST" "{}"
              Expect.equal status 200 "torn out"
              Expect.isTrue (File.Exists face) "whose face it is may be on the lost page"
          }

          testTask "a story that lost its opening page can be read, and takes no turn" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              Fixture.store stories { Fixture.story.Header with Id = id } canned

              harm
                  (pathOf stories "pages.jsonl")
                  (List.mapi (fun at line -> if at = 0 then nuls line else line) >> ended)

              let services = Fixture.services stories Fixture.unused
              Expect.equal (Store.list stories |> List.map _.Id) [ id ] "on the shelf"
              let! status, reply = Http.send (Program.getStory services id) "GET" ""
              Expect.equal status 200 "it opens"
              Expect.stringContains reply "can be read, but not played on" "told"
              let! status, _ = Http.send (Program.takeTurn services id) "POST" """{"Input":"We wait a while"}"""
              Expect.equal status 409 "refused"
              let! status, _ = Http.send (Program.undo services id) "POST" "{}"
              Expect.equal status 409 "and no page is torn out: none could be written in its place"
              Expect.equal (fst (opened stories)).Pages.Length count "nothing written"
          } ]
