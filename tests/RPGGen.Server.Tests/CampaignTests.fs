/// A story from a campaign file (#515): the three marks that need no model (docs/design/campaign-file.md), and that its
/// events wait where the file has them.
module RPGGen.Server.Tests.CampaignTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private folder = Path.Combine(Program.repoRoot, "campaigns")

let private ours = File.ReadAllText(Path.Combine(folder, "the-quiet-part.json"))

let private ready =
    match CampaignStore.read ours with
    | Ok ready -> ready
    | Error reasons -> failwithf "%A" reasons

let private campaign = ready.Campaign

let private world = Evolve.fold Evolve.empty ready.Events

let private arc = world.Arc.Value

let private moments (act: Campaign.Act) = act.Events @ [ act.Big ]

/// Page 0 as the pipeline makes it, with words that name nobody.
let private opening: Page =
    let page =
        { Fixture.story.Pages.Head with
            Events = ready.Events
            Arced = None
            Plotted = None
            Cast = None
            Summary = "The story began at Railfoot with Ottoline and Linnet."
            Narration = "It rained on the rails." }

    { page with
        Summary = ArcPrompts.openingRecord world page }

let private placeOf name = world.Locations.Values |> Seq.find (fun place -> place.Name = name)

let private personOf name = world.Characters.Values |> Seq.find (fun person -> person.Name = name)

let private thingOf name = world.Items.Values |> Seq.find (fun item -> item.Name = name)

/// The first act of the file with this done to it.
let private firstAct change =
    { campaign with
        Acts = change campaign.Acts.Head :: campaign.Acts.Tail }

let private firstEvent change =
    firstAct (fun act ->
        { act with
            Events = change act.Events.Head :: act.Events.Tail })

let private firstPlace change =
    { campaign with
        Places = change campaign.Places.Head :: campaign.Places.Tail }

/// Copies of our file, each spoiled in one way, and words of the reason it must be refused for.
let private spoiled: (string * string * string) list =
    [ "a name nobody has",
      firstEvent (fun event -> { event with Needs = [ "Gwenna Slea" ] }),
      "'Gwenna Slea' is no person or thing"
      "a clue with nobody",
      firstEvent (fun event ->
          { event with
              Clues =
                  { event.Clues.Head with
                      At = "The Old Bell" }
                  :: event.Clues.Tail }),
      "'The Old Bell' is no place, person or thing"
      "a fourth event",
      firstAct (fun act ->
          { act with
              Events = act.Events @ [ act.Events.Head ] }),
      "act 1 has 4 events before its big one, not 3"
      "an act too few",
      { campaign with
          Acts = campaign.Acts.Tail },
      "there are 2 acts, not 3"
      "a line too long",
      { campaign with
          Situation = String.replicate 60 "It rained." },
      "the Situation does not come through whole"
      "a place no way leads to",
      { campaign with
          Ways = campaign.Ways |> List.filter (fun way -> way.To <> "Fern Farm" && way.From <> "Fern Farm") },
      "no way leads to Fern Farm"
      "a clue too few", firstEvent (fun event -> { event with Clues = event.Clues.Tail }), "has 2 clues, not 3"
      "clues all at one place",
      firstEvent (fun event ->
          { event with
              Clues = event.Clues |> List.map (fun clue -> { clue with At = "Railfoot" }) }),
      "all its clues are at one place"
      "two of one name",
      { campaign with
          People =
              { campaign.People.Head with
                  Name = "Linnet" }
              :: campaign.People },
      "'linnet' names more than one thing"
      "a place that tells of somebody",
      firstPlace (fun place -> { place with Name = "Morwenna's Rest" }),
      "the name of Morwenna's Rest tells of Morwenna Pask"
      "somebody needed who lives elsewhere",
      firstEvent (fun event -> { event with Needs = [ "Wick" ] }),
      "Wick is not at The Splitting Sheds" ]
    |> List.map (fun (what, spoiled, reason) -> what, Json.serialize spoiled, reason)
    |> List.append
        [ "a field misspelt",
          ours.Replace("\"Situation\"", "\"Situation\": \"\", \"Sitaution\""),
          "there is no field Sitaution" ]

[<Tests>]
let tests =
    testList
        "a story from a campaign file (#515)"
        [ test "L1: every event and clue of our file is in the plan, word for word, all three acts" {
              let names = arc.Cast |> List.map (fun entry -> Some entry.Key, entry.Name) |> Map.ofList

              for number, act in List.indexed campaign.Acts do
                  let beats = StoryArc.beatsOf (number + 1) arc
                  Expect.isTrue arc.Acts[number].Detailed "written whole"

                  Expect.equal
                      (beats |> List.map (fun beat -> beat.What, beat.Lead, beat.Turn) |> Set.ofList)
                      (moments act |> List.map (fun event -> event.What, event.Lead, event = act.Big) |> Set.ofList)
                      "events"

                  Expect.equal
                      (beats
                       |> List.collect _.Routes
                       |> List.map (fun route -> route.Text, names[route.Via])
                       |> Set.ofList)
                      (moments act |> List.collect _.Clues |> List.map (fun clue -> clue.Text, clue.At) |> Set.ofList)
                      "clues"

              Expect.isEmpty (Campaign.missing campaign arc) "nothing is lost"
              Expect.isEmpty (Invariants.check Evolve.empty world) "the rules hold"
          }

          test "L1: every place, way, person and thing is in the world, where the file has it, and tied to the plan" {
              for place in campaign.Places do
                  Expect.equal (placeOf place.Name).Description place.Description place.Name

              for way in campaign.Ways do
                  let leads from toward label =
                      Expect.exists
                          (placeOf from).Exits
                          (fun exit -> exit.To = (placeOf toward).Id && exit.Label = label)
                          label

                  leads way.From way.To way.There
                  leads way.To way.From way.Back

              for person in campaign.People do
                  let made = personOf person.Name
                  Expect.equal made.Location (placeOf person.Home).Id person.Name
                  Expect.equal (made.Visual, made.Concept) (person.Look, person.Role) person.Name

              Expect.equal (thingOf "Part Book").Holder (InLocation (placeOf "The Company House").Id) "lies there"
              Expect.equal (thingOf "Listening Stone").Holder (HeldBy (personOf "Morwenna Pask").Id) "is hers"
              Expect.isTrue (arc.Cast |> List.forall _.Bound.IsSome) "nobody is left to be made a second time"
          }

          test "L2: each spoiled copy is refused for its own reason" {
              Expect.equal spoiled.Length 12 "twelve"

              for what, text, reason in spoiled do
                  match CampaignStore.read text with
                  | Ok _ -> failtest $"{what} is let through"
                  | Error reasons ->
                      Expect.exists
                          reasons
                          (fun line -> line.Contains reason)
                          $"""{what}: {String.concat "; " reasons}"""
          }

          test "L3: the browser and the storyteller are sent nothing of the plot, nor of who is farther off" {
              let story: Store.Story =
                  { Header = Fixture.story.Header
                    Pages = [ opening ] }

              let present =
                  arc.Opening.Present |> List.choose (fun key -> StoryArc.tryCast key arc) |> List.map _.Name

              let seen = PlayersView.seen [ opening ] (String.concat "\n" present) world

              let told = Prompts.openingUser (Slice.narratorsState false seen []) + ArcPrompts.openingBrief world

              let sent = Json.serialize (StoryView.ofStory story)

              let secrets =
                  [ for person in campaign.People do
                        person.Role
                        person.Wants

                        if person.Home <> "Railfoot" then
                            person.Name
                    for place in campaign.Places do
                        place.Name
                        place.Description
                    for thing in campaign.Things do
                        thing.Name
                        thing.Role
                    campaign.Throughline
                    campaign.Ending
                    for act in campaign.Acts do
                        act.Question
                        act.Danger.Name

                        for event in moments act do
                            event.What
                            event.Lead
                            yield! event.Clues |> List.map _.Text ]

              for secret in secrets do
                  // Quotes and the like are escaped in what the browser is sent.
                  let escaped = (Json.serialize secret).Trim '"'
                  Expect.isFalse (sent.Contains escaped) $"sent to the browser: {secret}"
                  Expect.isFalse (told.Contains secret) $"told to the storyteller: {secret}"

              Expect.stringContains told campaign.Situation "what goes on as the book opens"
              Expect.stringContains told "Harl Dunnock" "who is there"
          }

          test "an event waits at its place, and the big one until the heroes bring what it needs" {
              let started, others = arc.Acts |> List.partition (fun act -> act.Number = 2)

              let lead = campaign.Acts[1].Big.Lead
              let big = arc.Beats |> List.find (fun beat -> beat.Lead = lead)

              // Act 2 in play, its big event opened by its clues.
              let inAct2 =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Acts =
                                      (others
                                       |> List.map (fun act ->
                                           if act.Number = 1 then { act with Ended = Some 9 } else act))
                                      @ (started |> List.map (fun act -> { act with Began = Some 9 }))
                                      |> List.sortBy _.Number
                                  Beats =
                                      arc.Beats
                                      |> List.map (fun beat ->
                                          if beat.Key = big.Key then { beat with Opened = Some 12 } else beat) } }

              let due (world: World) = StoryArc.nextTurn world |> Option.map _.What

              let atFarm =
                  { inAct2 with
                      PartyLocation = (placeOf "Fern Farm").Id }

              let atFarm =
                  atFarm.Party
                  |> List.fold
                      (fun world hero -> Evolve.fold world [ CharacterMoved(hero, atFarm.PartyLocation) ])
                      atFarm

              let book = thingOf "Part Book"

              let withBook =
                  { atFarm with
                      Items =
                          atFarm.Items.Add(
                              book.Id,
                              { book with
                                  Holder = HeldBy atFarm.Party.Head }
                          ) }

              Expect.isNone (due inAct2) "not in the town"
              Expect.isNone (due atFarm) "not without the book"
              Expect.equal (due withBook) (Some campaign.Acts[1].Big.What) "with the book, at the farm"
          }

          test "the folders: ours first, and a file that is none, or has an Id twice, is left out with its reasons" {
              use stories = new Fixture.Stories()
              let (Store.StoriesRoot own) = stories.Root
              Directory.CreateDirectory own |> ignore
              File.WriteAllText(Path.Combine(own, "again.json"), ours)
              File.WriteAllText(Path.Combine(own, "broken.json"), "{ \"Id\": ")

              let found, unread = CampaignStore.all [ folder; own; Path.Combine(own, "nowhere") ]
              Expect.equal (found |> List.map _.Campaign.Id) [ "the-quiet-part" ] "one"
              Expect.equal (unread |> List.map _.File) [ "again.json"; "broken.json" ] "two are none"
              Expect.isEmpty (CampaignStore.all [ folder ] |> snd) "every file of ours reads"
          }

          testTask "a story is begun from its card: the campaign's name, and its own page 0" {
              let backend = FakeEngine.createWith [ ready ] "canned" Fixture.story.Pages 0.0
              let card = List.last backend.Tales
              Expect.equal (card.Title, card.Genre) (campaign.Name, campaign.Line) "name and line"

              match Program.beginningOf backend.Tales $"{{\"Tale\":\"{card.Key}\"}}" with
              | Ok(title, beginning) ->
                  Expect.equal title campaign.Name "the story's name"

                  let! page =
                      backend.Opening
                          beginning
                          Sequel.noneTold
                          Fixture.story.Header
                          ignore
                          System.Threading.CancellationToken.None

                  Expect.equal (page |> Result.map _.Events) (Ok ready.Events) "its page 0"
              | Error reasons -> failtestf "%A" reasons
          } ]
