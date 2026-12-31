/// The Narrator sees the page as the players will (#239): a person, thing or way the world hides, a place found only
/// through a hidden way, and what is there, never reach its slice or its facts; the Resolver's slice keeps them all. The
/// arc's part (roles, unnamed arc-made things, the opening) is in ArcStepTests.
module RPGGen.Engine.Tests.NarratorViewTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private here = world.PartyLocation
let private oldTam = world.Characters[tam]

let private lurker =
    { oldTam with
        Id = CharacterId "grey-lurker"
        Name = "Grey Lurker"
        Concept = "lurker-concept"
        Tags = Set [ "hidden" ] }

let private cellar =
    { world.Locations[here] with
        Id = LocationId "smugglers-cellar"
        Name = "Smugglers Cellar"
        Exits = [] }

let private guard =
    { oldTam with
        Id = CharacterId "cellar-guard"
        Name = "Cellar Guard"
        Location = cellar.Id }

let private crack =
    { To = cellar.Id
      Label = "a crack behind the nets"
      Tags = Set [ "hidden" ] }

let private events =
    [ CharacterCreated lurker; LocationCreated cellar; ExitAdded(here, crack); CharacterCreated guard ]

let private hidden = Evolve.fold world events
let private pages = [ { blank 0 with Events = setupEvents } ]

let private secret =
    [ "Grey Lurker"; "lurker-concept"; "a crack behind the nets"; "Smugglers Cellar"; "Cellar Guard" ]

[<Tests>]
let tests =
    testList
        "narrator's view (#239)"
        [ test "both storytellers read what a pack from a kit holds" {
              let pack =
                  { Id = ItemId "scholars-pack"
                    Name = "Scholar's Pack"
                    Kind = Gear
                    Description = ""
                    Holder = HeldBy world.Party.Head
                    Quantity = 1
                    Tags = Set.empty }

              let after = Evolve.fold world [ ItemCreated pack ]

              let line =
                  "Scholar's Pack [scholars-pack]; contains book, ink, ink pen, lamp, oil (10 flasks), parchment (10 sheets), tinderbox"

              Expect.stringContains (Slice.stateSlice after []) line "the outcome's request"
              let seen = PlayersView.seen [] "" after
              Expect.stringContains (Slice.playersSlice seen []) line "the page's request"
          }

          test "a hero who is they is (they/them) on every slice, and a world before #311 says nothing (#311)" {
              let miraAs pronouns (world: World) =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.map (fun id who ->
                              { who with
                                  Pronouns = (if id = CharacterId "mira" then pronouns else None) }) }

              let slices world =
                  [ Slice.stateSlice world pages; Slice.playersSlice (PlayersView.seen pages "" world) pages ]

              for slice in slices (miraAs (Some Pronouns.They) hidden) do
                  Expect.stringContains slice "- Mira [mira] (they/them): " "after the name"

              for slice in slices (miraAs None hidden) do
                  Expect.stringContains slice "- Mira [mira]: " "nothing after the name"
          }

          test
              "who waits where they were told to is a line of every slice, and nobody the players may not know of (#604)" {
              let away = LocationId "far-barn"

              let waiting place who =
                  Evolve.fold
                      hidden
                      [ LocationCreated
                            { world.Locations[here] with
                                Id = away
                                Name = "Far Barn"
                                Exits = [] }
                        CharacterMoved(who, place)
                        WaitSet(who, Some place) ]

              let slices world =
                  Slice.stateSlice world pages, Slice.playersSlice (PlayersView.seen pages "" world) pages

              let line = "- Old Tam [old-tam] waits at "
              let resolver, narrator = slices (waiting here tam)
              Expect.stringContains resolver $"{line}{world.Locations[here].Name} and stays here" "here"
              Expect.stringContains narrator line "the Narrator too"
              let resolver, _ = slices (waiting away tam)
              Expect.stringContains resolver $"{line}Far Barn and stays there" "left behind"
              let resolver, narrator = slices (waiting here lurker.Id)
              Expect.stringContains resolver "Grey Lurker [grey-lurker] waits at" "the Resolver knows"
              Expect.isFalse (narrator.Contains "Grey Lurker") "the players do not"
              Expect.isFalse ((fst (slices hidden)).Contains "WAITING") "and no line when nobody waits"
              let member' = hidden.Party |> List.last
              Expect.isFalse ((fst (slices (waiting here member'))).Contains "WAITING") "a member goes with the party"
          }

          test "the steps that write prose are told the pronouns in a line of its own, with no brackets or ids (#311)" {
              let withPronouns (choose: Character -> Pronouns option) =
                  { hidden with
                      Characters = hidden.Characters |> Map.map (fun _ who -> { who with Pronouns = choose who }) }

              let they = withPronouns (fun _ -> Some Pronouns.They)
              let seen = PlayersView.seen pages "" they

              for state, slice in
                  [ Slice.resolversState false they pages, Slice.stateSlice they pages
                    Slice.narratorsState false seen pages, Slice.playersSlice seen pages ] do
                  Expect.stringStarts state slice "the slice, unchanged"
                  let line = state.Substring slice.Length
                  Expect.stringStarts line "\nPRONOUNS, always: Mira" "on a line of its own, the party first"
                  Expect.stringEnds line ".\n" "and ended by a line break"
                  Expect.stringContains line "Mira: they, them, their, one person." "a hero is one person"
                  Expect.isFalse (line.IndexOfAny [| '['; ']'; '('; ')' |] >= 0) "nothing in brackets"

              let requests =
                  [ Prompts.resolveUser (Slice.resolversState false they pages) "Mira waits." [] "" [ "Mira waited" ]
                    Prompts.resolveRoundUser (Slice.resolversState false they pages) "Mira waits." "TURNS" []
                    Prompts.narrateUser
                        (Slice.narratorsState false seen pages)
                        "Mira waits."
                        "Mira waits."
                        [ "Mira waited" ]
                        []
                    Prompts.openingUser (Slice.narratorsState false seen []) ]

              for request in requests do
                  Expect.stringContains request "\nPRONOUNS, always: Mira" "the request holds the line, on its own"
                  Expect.isFalse (request.Contains @"\n") "no backslash and n where a line break belongs"

              // Nobody the players may not see is named to the Narrator.
              for who in they.Characters.Values do
                  if not (PlayersView.showsCharacter seen who.Id) then
                      Expect.isFalse
                          ((Slice.narratorsState false seen pages).Contains $"{who.Name}: they")
                          "hidden from the Narrator"

              for prompt in [ Prompts.narrator; Prompts.resolver ] do
                  Expect.isFalse (prompt.Contains "after a name") "the standing instructions say nothing of brackets"

              let older = withPronouns (fun _ -> None)

              Expect.equal
                  (Slice.resolversState false older pages)
                  (Slice.stateSlice older pages)
                  "an older log: the slice alone"
          }

          test "both writers read the last page's words, the Narrator only if they name nothing hidden (#393)" {
              let told narration =
                  pages
                  @ [ { blank 1 with
                          Narration = "An older page." }
                      { blank 2 with Narration = narration } ]

              let states narration =
                  let pages = told narration

                  Slice.resolversState false hidden pages,
                  Slice.narratorsState false (PlayersView.seen pages "" hidden) pages

              let line = "What happened on page 2, just before this one: The shield fell.\n\nMira ran.\n"
              let resolver, narrator = states "The shield fell.\n\nMira ran.\n"

              for state in [ resolver; narrator ] do
                  Expect.stringContains state line "the whole last page"
                  Expect.isFalse (state.Contains "An older page.") "and no page before it"

              let resolver, narrator = states "By the nets, the Grey Lurker yawned."
              Expect.stringContains resolver "the Grey Lurker yawned" "the Resolver sees everything"
              Expect.isFalse (narrator.Contains "yawned") "a page that names someone hidden is left out"
              Expect.isFalse (narrator.Contains "just before this one") "with its heading"
              Expect.isFalse ((fst (states "")).Contains "just before this one") "no words, no line"

              // A round page's state is the one without the last page: nothing else is lost or added.
              let resolver, narrator = states "The shield fell."
              let pages = told "The shield fell."
              let line = "What happened on page 2, just before this one: The shield fell.\n"
              Expect.equal (Slice.resolversState true hidden pages) (resolver.Replace(line, "")) "the Resolver's round"

              Expect.equal
                  (Slice.narratorsState true (PlayersView.seen pages "" hidden) pages)
                  (narrator.Replace(line, ""))
                  "the Narrator's round"

              // Code's recall of the last book is no page of this one (#223), and names nothing of it.
              let recall = "The Grey Lurker sank.\n\n"

              let sequel =
                  { blank 0 with
                      Events = setupEvents @ [ SequelBegan("a sickness", [], recall) ]
                      Narration = recall + "The tide turned." }

              Expect.stringContains
                  (Slice.narratorsState false (PlayersView.seen [ sequel ] "" hidden) [ sequel ])
                  "just before this one: The tide turned.\n"
                  "a sequel's first page, without the recall"
          }

          test "what the world hides, and a place found only by a hidden way, never reach the Narrator's slice" {
              let full = Slice.stateSlice hidden pages

              for words in secret do
                  Expect.stringContains full words $"the Resolver's slice keeps '{words}'"

              let narrator = Slice.playersSlice (PlayersView.seen pages "" hidden) pages

              for words in secret do
                  Expect.isFalse (narrator.Contains words) $"the Narrator's slice holds no '{words}'"

              Expect.stringContains narrator "Old Tam" "a person in plain sight is shown"
              Expect.stringContains narrator "Old Mill" "a known place is shown"
          }

          test "the Narrator is told no fact about what it may not see" {
              let told =
                  Slice.playersFacts (PlayersView.seen pages "" hidden) world hidden events |> String.concat "\n"

              let all = Slice.facts world hidden events |> String.concat "\n"
              Expect.stringContains all "Grey Lurker appears" "the full facts hold the lurker"

              for words in secret do
                  Expect.isFalse (told.Contains words) $"no fact names '{words}'"

              let mender =
                  { oldTam with
                      Id = CharacterId "net-mender"
                      Name = "Net Mender" }

              let seenAfter = Evolve.fold hidden [ CharacterCreated mender ]

              Expect.contains
                  (Slice.playersFacts (PlayersView.seen pages "" seenAfter) hidden seenAfter [ CharacterCreated mender ]
                   |> List.map (fun fact -> fact.StartsWith "Net Mender appears"))
                  true
                  "a person in plain sight appears"
          }

          test "anyone in the fight is shown, and whatever the party holds" {
              let fight =
                  { hidden with
                      Combat =
                          Some
                              { Round = 1
                                Order =
                                  [ { Id = lurker.Id
                                      Side = FoeSide
                                      Initiative = 10
                                      Zone = None } ]
                                Timers = []
                                StartedOnPage = 1
                                Fled = None
                                Edges = None } }

              Expect.stringContains
                  (Slice.playersSlice (PlayersView.seen pages "" fight) pages)
                  "Grey Lurker"
                  "a combatant"

              let kept = world.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy mira)

              let tucked =
                  { world with
                      Items =
                          world.Items.Add(
                              kept.Id,
                              { kept with
                                  Tags = kept.Tags.Add "hidden" }
                          ) }

              Expect.stringContains
                  (Slice.playersSlice (PlayersView.seen pages "" tucked) pages)
                  kept.Name
                  "the party's own things"
          } ]

// ---------- Review gaps (19 Dec): lore, facts and quests; things held out of sight; ways the party has gone ----------

let private quest =
    { Id = QuestId "find-the-cellar"
      Title = "Find the Smugglers Cellar"
      Goal = "Follow the smugglers"
      Notes = []
      Status = Active }

let private told =
    [ LoreAdded "The Smugglers Cellar lies under the mill."
      LoreAdded "The river floods each spring."
      FactSet("cellar-door", "the Smugglers Cellar door is barred")
      QuestStarted quest
      QuestNoted(QuestId "tam-favour", "Tam spoke of the Smugglers Cellar.") ]

let private kept = world.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy mira)

let private thing id name holder =
    { kept with
        Id = ItemId id
        Name = name
        Holder = holder
        Tags = Set.empty }

[<Tests>]
let gaps =
    testList
        "narrator's view, review gaps (#239)"
        [ test "a line of lore, a fact or a quest that names a place the players do not know is left out" {
              let known = Evolve.fold hidden told
              let full = Slice.stateSlice known pages
              Expect.stringContains full "lies under the mill" "the Resolver's slice keeps the lore"
              Expect.stringContains full "door is barred" "and the fact"
              Expect.stringContains full "Follow the smugglers" "and the quest"

              let narrator = Slice.playersSlice (PlayersView.seen pages "" known) pages
              Expect.isFalse (narrator.Contains "Smugglers Cellar") "the Narrator's slice never names the cellar"
              Expect.stringContains narrator "The river floods each spring." "lore about what they know stays"

              let facts = Slice.playersFacts (PlayersView.seen pages "" known) hidden known told |> String.concat "\n"
              Expect.isFalse (facts.Contains "Smugglers Cellar") "no fact of the page names the cellar"
              Expect.stringContains facts "The river floods each spring." "the plain lore is told"
          }

          test "a thing held by someone hidden, or inside something they hold, is not shown" {
              let sack = thing "lurker-sack" "Lurker Sack" (HeldBy lurker.Id)
              let coin = thing "odd-coin" "Odd Coin" (InContainer sack.Id)
              let basket = thing "net-basket" "Net Basket" (InLocation here)
              let shell = thing "pearl-shell" "Pearl Shell" (InContainer basket.Id)
              let loopA = thing "loop-a" "Loop A" (InContainer(ItemId "loop-b"))
              let loopB = thing "loop-b" "Loop B" (InContainer loopA.Id)

              let made =
                  Evolve.fold hidden [ for item in [ sack; coin; basket; shell; loopA; loopB ] -> ItemCreated item ]

              let seen = PlayersView.seen pages "" made
              Expect.isFalse (PlayersView.showsItem seen sack.Id) "held by a hidden person"
              Expect.isFalse (PlayersView.showsItem seen coin.Id) "inside what a hidden person holds"
              Expect.isTrue (PlayersView.showsItem seen basket.Id) "lying here in plain sight"
              Expect.isTrue (PlayersView.showsItem seen shell.Id) "inside something in plain sight"
              Expect.isFalse (PlayersView.showsItem seen loopA.Id) "a loop of containers ends, unshown"

              let facts =
                  Slice.playersFacts seen hidden made [ ItemCreated sack; ItemCreated coin ] |> String.concat "\n"

              Expect.isFalse (facts.Contains "Odd Coin") "no fact names the hidden person's coin"
          }

          test "a hidden way the party has gone is shown, and a place entered on this page is known" {
              let party = world.Party
              let gone = [ PartyMoved(cellar.Id, party); PartyMoved(here, party) ]
              let back = Evolve.fold hidden gone
              let walked = pages @ [ { blank 1 with Events = gone } ]
              let narrator = Slice.playersSlice (PlayersView.seen walked "" back) walked
              Expect.stringContains narrator "a crack behind the nets" "the crack they went through"
              Expect.stringContains narrator "Smugglers Cellar" "and the cellar they have been to"

              let before = Slice.playersSlice (PlayersView.seen pages "" back) pages
              Expect.isFalse (before.Contains "a crack behind the nets") "never gone: still hidden"

              let thisPage = PlayersView.seenOn pages gone "" back
              Expect.isFalse (thisPage.Unknown.Contains cellar.Id) "entered on the page being written"
              Expect.isTrue (thisPage.Used.Contains(here, cellar.Id)) "the way they went on it"
          }

          test "a promise from someone hidden, or for a hidden reason, never reaches the Narrator's slice (#245)" {
              let promise from (reason: string) =
                  PromiseMade
                      { Id = PromiseId $"{Id.character from}-1"
                        From = from
                        Amount = 20
                        Item = None
                        For = reason
                        Made = hidden.Clock
                        Open = true }

              let promised =
                  Evolve.fold hidden [ promise lurker.Id "keeping quiet"; promise tam "mending the Grey Lurker's nets" ]

              let full = Slice.stateSlice promised pages
              Expect.stringContains full "keeping quiet" "the Resolver sees the lurker's promise"
              Expect.stringContains full "mending the Grey Lurker's nets" "and Tam's"
              let narrator = Slice.playersSlice (PlayersView.seen pages "" promised) pages
              Expect.isFalse (narrator.Contains "keeping quiet") "a hidden promiser"

              // The reason is filtered by the same rule as a quest's words.
              let quested =
                  Evolve.fold
                      promised
                      [ QuestStarted
                            { Id = QuestId "nets"
                              Title = "Nets"
                              Goal = "mending the Grey Lurker's nets"
                              Notes = []
                              Status = Active } ]

              let both = Slice.playersSlice (PlayersView.seen pages "" quested) pages

              Expect.equal
                  (both.Contains "for mending the Grey Lurker's nets")
                  (both.Contains "Nets [nets]")
                  "a promise's reason is shown exactly when a quest with those words is"

              let open' = Evolve.fold hidden [ promise tam "carrying his nets" ]

              let shown = Slice.playersSlice (PlayersView.seen pages "" open') pages
              Expect.stringContains shown "carrying his nets" "a promise the players know of"
          }

          test "free text naming a person the world hides is left out like other unrevealed names (#255)" {
              let person (id: string) (name: string) (tags: string list) =
                  { oldTam with
                      Id = CharacterId id
                      Name = name
                      Tags = Set tags }

              let people =
                  [ person "wenna" "Wenna Saltgrave" [ "hidden" ] // two words
                    person "old-ned" "Old Ned" [ "hidden" ] // "old" describes, it does not name
                    person "pell" "Pell" [] ] // revealed

              let known = Evolve.fold world [ for character in people -> CharacterCreated character ]
              let seen = PlayersView.seen pages "" known

              for text in [ "Saltgrave owes the harbour."; "Wenna Saltgrave waits."; "Ask Ned about the nets." ] do
                  Expect.isTrue (PlayersView.namesHidden seen text) $"names a hidden person: {text}"

              for text in [ "The old tree by the quay."; "Pell mends nets." ] do
                  Expect.isFalse (PlayersView.namesHidden seen text) $"names no hidden person: {text}"

              let told =
                  Evolve.fold
                      known
                      [ LoreAdded "Wenna Saltgrave hides in the loft."
                        LoreAdded "Pell mends nets."
                        FactSet("debt", "Saltgrave is owed.")
                        QuestStarted
                            { Id = QuestId "find-ned"
                              Title = "Find Old Ned"
                              Goal = "Ask Ned about the tide."
                              Notes = []
                              Status = Active }
                        PromiseMade
                            { Id = PromiseId "pell-1"
                              From = CharacterId "pell"
                              Amount = 1
                              Item = None
                              For = "keeping Wenna Saltgrave's secret"
                              Made = known.Clock
                              Open = true } ]

              let slice = Slice.playersSlice (PlayersView.seen pages "" told) pages

              let facts =
                  Slice.playersFacts seen known told [ LoreAdded "Wenna Saltgrave hides." ] |> String.concat "\n"

              for hiddenText in [ "Saltgrave"; "Find Old Ned"; "Ask Ned" ] do
                  Expect.isFalse (slice.Contains hiddenText) $"slice leaves out {hiddenText}"

              Expect.isFalse (facts.Contains "Saltgrave") "facts leave out the hidden name"
              Expect.stringContains slice "Pell mends nets." "a revealed person's line stays"
          } ]
