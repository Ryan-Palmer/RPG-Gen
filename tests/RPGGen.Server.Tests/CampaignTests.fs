/// A story from a campaign file (#515): the three marks that need no model (docs/design/campaign-file.md), and that its
/// events wait where the file has them.
module RPGGen.Server.Tests.CampaignTests

open System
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

/// Somebody of the player's own.
let private hero name : Creation.PcChoice =
    { Name = name
      Pronouns = Some Pronouns.They
      Concept = "a quiet thief who owes the wrong people"
      Looks = "a thin person with cropped black hair and a grey hooded cloak"
      Class = "rogue"
      Array = (Creation.suggested "rogue").Value
      Plus2 = Dexterity
      Plus1 = Intelligence
      Skills = [ Stealth; Perception; Acrobatics; Insight ]
      Expertise = [ Stealth; Perception ] }

let private wren = hero "Wren"

/// Our campaign, asked for with these heroes as the page asks.
let private begunWith (backend: Backend.Backend) (heroes: Creation.PcChoice list) =
    let request =
        Json.serialize
            {| Tale = (Backend.campaignTale ready).Key
               Party = heroes |}

    Program.newStoryOf (fun _ -> Error "nobody") (fun () -> None) backend.WithHeroes backend.Tales request
    |> Result.map (fun (title, beginning, _) -> title, beginning)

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

let private withThing name at =
    { campaign with
        Things =
            { campaign.Things.Head with
                Name = name
                At = at }
            :: campaign.Things }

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
      "a ninth event",
      firstAct (fun act ->
          { act with
              Events =
                  act.Events
                  @ [ for number in 4..9 do
                          { act.Events.Head with
                              What = $"Event {number}."
                              Lead = $"Event {number}, at the Splitting Sheds."
                              Clues =
                                  act.Events.Head.Clues
                                  |> List.map (fun clue ->
                                      { clue with
                                          Text = $"{clue.Text} {number}" }) } ] }),
      "act 1 has 9 events before its big one, not 1 to 8"
      "a condition that one clue tells of",
      { campaign with
          Acts =
              campaign.Acts
              |> List.map (fun act ->
                  { act with
                      Big =
                          { act.Big with
                              Clues =
                                  act.Big.Clues
                                  |> List.mapi (fun index clue ->
                                      if index = 0 then
                                          clue
                                      else
                                          { clue with
                                              Text = clue.Text.Replace("Listening Stone", "stone") }) } }) },
      "it waits for Listening Stone, and its clues name them at fewer than two places"
      "a Lead that does not tell what the event waits for",
      { campaign with
          Acts =
              campaign.Acts
              |> List.map (fun act ->
                  { act with
                      Big =
                          { act.Big with
                              Lead = act.Big.Lead.Replace("Listening Stone", "stone") } }) },
      "it waits for Listening Stone, and its Lead does not name them"
      "a look too long",
      { campaign with
          People =
              { campaign.People.Head with
                  Look = String.replicate 20 "Tall, grey" }
              :: campaign.People.Tail },
      "'s Look is longer than 160 characters"
      "too many things",
      { campaign with
          Things =
              campaign.Things
              @ [ for number in 1..8 ->
                      { campaign.Things.Head with
                          Name = $"Peg {number}" } ] },
      "Things, more than 8"
      "no word of what is really so", { campaign with Truth = "" }, "the Truth is empty"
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
      "its clues lie at fewer than two other places"
      "two of one name",
      { campaign with
          People =
              { campaign.People.Head with
                  Name = "Linnet" }
              :: campaign.People },
      "'Linnet' names more than one thing"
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

                  let owner = if act.Danger.Owner = StoryArc.nobody then None else Some act.Danger.Owner

                  Expect.equal
                      (arc.Acts[number].Front.Owner |> Option.map (fun key -> names[Some key]))
                      owner
                      "whose danger it is"

              Expect.equal
                  (arc.Opening.Present |> List.map (fun key -> names[Some key]))
                  [ "Harl Dunnock"; "Pim Mossop" ]
                  "who is there as the book opens"

              Expect.isEmpty (Campaign.missing campaign arc) "nothing is lost"
              Expect.isEmpty (Invariants.check Evolve.empty world) "the rules hold"
          }

          test "L1: every place, way, person and thing is in the world, where the file has it, and tied to the plan" {
              for place in campaign.Places do
                  let made = placeOf place.Name
                  Expect.equal (made.Description, made.Visual) (place.Description, place.Visual) place.Name

                  Expect.equal
                      (world.Judged.TryFind made.Id, world.Hubs.TryFind made.Id)
                      (Some place.Safe, Some place.Hub)
                      place.Name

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

                  Expect.equal
                      (made.Attitude, made.Pronouns, made.StatBlock)
                      (person.Attitude, Some person.Pronouns, Some(person.StatBlock |> Option.defaultValue "commoner"))
                      person.Name

              Expect.equal (thingOf "Part Book").Holder (InLocation (placeOf "The Company House").Id) "lies there"
              Expect.equal (thingOf "Listening Stone").Holder (HeldBy (personOf "Morwenna Pask").Id) "is hers"

              for entry in arc.Cast do
                  let name =
                      match entry.Bound with
                      | Some(EntityRef.Location id, _) -> world.Locations[id].Name
                      | Some(EntityRef.Character id, _) -> world.Characters[id].Name
                      | Some(EntityRef.Item id, _) -> world.Items[id].Name
                      | _ -> "nothing"

                  Expect.equal name entry.Name "nobody is left to be made a second time"
          }

          test "L2: each spoiled copy is refused for its own reason" {
              Expect.equal spoiled.Length 17 "the twelve of the mark, and five"

              for what, text, reason in spoiled do
                  match CampaignStore.read text with
                  | Ok _ -> failtest $"{what} is let through"
                  | Error reasons ->
                      Expect.exists
                          reasons
                          (fun line -> line.Contains reason)
                          $"""{what}: {String.concat "; " reasons}"""
          }

          test "what the notebook would mix up, and a field written twice, are refused too" {
              let secondLead =
                  firstEvent (fun event ->
                      { event with
                          Lead = campaign.Acts.Head.Events[1].Lead + " The Splitting Sheds." })

              let sameLead =
                  { secondLead with
                      Acts =
                          { secondLead.Acts.Head with
                              Events =
                                  secondLead.Acts.Head.Events
                                  |> List.map (fun event ->
                                      { event with
                                          Lead = secondLead.Acts.Head.Events.Head.Lead }) }
                          :: secondLead.Acts.Tail }

              let sameDanger =
                  { campaign with
                      Acts =
                          campaign.Acts
                          |> List.map (fun act ->
                              { act with
                                  Danger = campaign.Acts.Head.Danger }) }

              let secondWay =
                  { campaign with
                      Ways =
                          { campaign.Ways.Head with
                              From = "Railfoot"
                              To = "Bess's Incline" }
                          :: campaign.Ways }

              for text, reason in
                  [ Json.serialize sameLead, "is the Lead of more than one event"
                    Json.serialize sameDanger, "is the danger of more than one act"
                    Json.serialize secondWay, "more than one way joins"
                    ours.Replace("\"Ending\"", "\"Ending\": \"Why?\", \"Ending\""), "Ending" ] do
                  match CampaignStore.read text with
                  | Ok _ -> failtest $"let through: {reason}"
                  | Error reasons ->
                      Expect.exists reasons (fun line -> line.Contains reason) (String.concat "; " reasons)
          }

          test "a thing with the name of a guard's weapon is the file's own, not the guard's" {
              match CampaignStore.read (Json.serialize (withThing "Mace" "Railfoot")) with
              | Error reasons -> failtestf "%A" reasons
              | Ok ready ->
                  let world = Evolve.fold Evolve.empty ready.Events
                  let mace = world.Arc.Value.Cast |> List.find (fun entry -> entry.Name = "Mace")

                  match StoryArc.entityOf mace with
                  | Some(EntityRef.Item id) ->
                      Expect.equal world.Items[id].Holder (InLocation (placeOf "Railfoot").Id) "where the file has it"
                  | other -> failtestf "%A" other
          }

          test "nobody is met before the party has been with them on a page that names them" {
              let sheds = (placeOf "The Splitting Sheds").Id

              let turn words =
                  { opening with
                      Number = 1
                      Narration = words
                      Summary = words
                      Events = [ PartyMoved(sheds, world.Party) ] }

              let met pages =
                  (PlayersView.arcAsMet pages (Evolve.ofPages pages) arc).Cast
                  |> List.filter (fun entry -> entry.Bound.IsSome)
                  |> List.map _.Name

              // This page 0 names nobody, so only the start's own places are known.
              let first = met [ opening ]

              Expect.equal
                  first
                  [ "Railfoot"; "Bess's Incline"; "Four Hundred Hall"; "The Splitting Sheds" ]
                  "at the start"

              let named = met [ opening; turn "Gwenna Slee looks up. She speaks of Morwenna Pask." ]
              Expect.equal (List.except first named) [ "Gwenna Slee" ] "her, and not whom she speaks of"
              let act = arc.Acts.Head
              let asMet = PlayersView.arcAsMet [ opening ] world arc
              let coming = Night.people world asMet act |> List.map _.Name
              Expect.isFalse (List.contains "Morwenna Pask" coming) "nor does she come in the night"

              let afters = Night.afters [ opening ] world asMet act |> List.map fst
              Expect.isFalse (afters |> List.exists _.Contains("Tobias Nock")) "nor is an event to wait for him"
          }

          test "the DM Screen tells of nothing far off without its spoiler toggle" {
              let shown spoilers = (DmScreen.ofPage spoilers Evolve.empty opening []).Events |> String.concat "\n"

              for name in
                  (campaign.Places |> List.map _.Name)
                  @ (campaign.People |> List.map _.Name)
                  @ (campaign.Things |> List.map _.Name) do
                  Expect.isFalse ((shown false).Contains name) name

              Expect.stringContains (shown true) "The Great Chamber" "with it, all"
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
                    campaign.Truth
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

          test "somebody at home is there when the heroes come, with no event to bring them" {
              let sheds = (placeOf "The Splitting Sheds").Id
              let visit = Evolve.fold world [ PartyMoved(sheds, world.Party) ]
              let told words = Slice.narratorsState false (PlayersView.seen [ opening ] words visit) [ opening ]
              let resolver = Slice.resolversState false visit [ opening ]
              Expect.stringContains resolver (personOf "Gwenna Slee").Concept "the DM's side knows her, and her secret"
              Expect.isFalse ((told "").Contains "Gwenna") "a page that does not name her does not show her"
              let named = told "Gwenna Slee looks up from her chisel."
              Expect.stringContains named (personOf "Gwenna Slee").Visual "one that names her shows her look"
              Expect.isFalse (named.Contains (personOf "Gwenna Slee").Concept) "and never her secret"
          }

          test "an event waits at its place, and the big one until the heroes bring what it needs" {
              for number, name in [ 2, "Part Book"; 3, "Listening Stone" ] do
                  let act = campaign.Acts[number - 1]
                  let thing = thingOf name

                  // The act in play, with as many of its smaller events told as the big one asks for.
                  let ready =
                      { world with
                          Arc =
                              Some
                                  { arc with
                                      Acts =
                                          arc.Acts
                                          |> List.map (fun act ->
                                              if act.Number < number then { act with Ended = Some 9 }
                                              elif act.Number = number then { act with Began = Some 9 }
                                              else act)
                                      Beats =
                                          arc.Beats
                                          |> List.map (fun beat ->
                                              if beat.Act = number && not beat.Turn then
                                                  { beat with Reached = Some 10 }
                                              else
                                                  beat) } }

                  let at place (world: World) = Evolve.fold world [ PartyMoved((placeOf place).Id, world.Party) ]

                  let carrying (world: World) = Evolve.fold world [ ItemTransferred(thing.Id, HeldBy world.Party.Head) ]

                  let due (world: World) = StoryArc.atParty world |> List.map _.What
                  let there = ready |> at act.Big.Place
                  Expect.isEmpty (due (ready |> at "Railfoot" |> carrying)) "it has its place"
                  Expect.isEmpty (due there) "not without what it waits for"
                  Expect.isEmpty (due (there |> at "Railfoot" |> at act.Big.Place)) "nor when they come back without it"
                  Expect.equal (due (carrying there)) [ act.Big.What ] "with it, at the place"
          }

          test "acts of another length: the big event is in reach after half of the others, rounded up" {
              let more count (act: Campaign.Act) =
                  { act with
                      Events =
                          [ for number in 1..count do
                                { act.Events.Head with
                                    What = $"Event {number} of {act.Danger.Name} happens."
                                    Lead = $"Event {number} of {act.Danger.Name} is at {act.Events.Head.Place}."
                                    Clues =
                                        act.Events.Head.Clues
                                        |> List.map (fun clue ->
                                            { clue with
                                                Text = $"{clue.Text} {number}" }) } ] }

              let uneven =
                  { campaign with
                      Acts = List.map2 more [ 1; 8; 2 ] campaign.Acts }

              let ready = Expect.wantOk (CampaignStore.read (Json.serialize uneven)) "acts of 1, 8 and 2"
              let world = Evolve.fold Evolve.empty ready.Events

              let reached number told =
                  let arc = world.Arc.Value

                  let smaller =
                      StoryArc.beatsOf number arc |> List.filter (_.Turn >> not) |> List.truncate told |> List.map _.Key

                  StoryArc.turnInReach
                      world
                      number
                      { arc with
                          Beats =
                              arc.Beats
                              |> List.map (fun beat ->
                                  if List.contains beat.Key smaller then { beat with Reached = Some 3 } else beat) }

              for number, half in [ 1, 1; 2, 4; 3, 1 ] do
                  Expect.isFalse (reached number (half - 1)) $"act {number}: not after {half - 1}"
                  Expect.isTrue (reached number half) $"act {number}: after {half}"

              Expect.equal (arc.Acts |> List.map _.Before) [ Some 2; Some 2; Some 2 ] "ours: 2 of 3, as in every story"
          }

          testTask
              "what an event waits for is lost for good: the reviser gives the event to somebody else, and it can happen" {
              let act = campaign.Acts[1]
              let key name = (StoryArc.keyOfName arc.Cast name).Value
              let big = arc.Beats |> List.find (fun beat -> beat.Lead = act.Big.Lead)
              let smaller = StoryArc.beatsOf 2 arc |> List.filter (_.Turn >> not) |> List.map _.Key

              let edit = RecastBeat(big.Key, key act.Big.Waits.Head, key (List.last campaign.Things).Name)

              Expect.isEmpty (StoryArc.kept world (ActBreak 1) [ edit ] |> fst) "while it exists it is the file's word"

              // Act 2 in play with all its smaller events told, and then the thing is burnt.
              let told =
                  { opening with
                      Number = 1
                      Input = "We throw it on the fire."
                      Events =
                          [ ActEnded(1, 1)
                            ActBegan(2, 1)
                            yield! smaller |> List.map (fun key -> BeatReached(key, 1))
                            ItemDestroyed((thingOf act.Big.Waits.Head).Id, "burnt") ] }

              let lost = StoryArc.lost (Evolve.ofPages [ opening; told ]) |> List.map _.Key
              Expect.equal lost [ big.Key ] "the big event cannot happen as written"

              let told =
                  { told with
                      Arced = Some(lost |> List.map (fun key -> BeatGone(key, 1))) }

              Expect.isNone (StoryArc.nextTurn (Evolve.ofPages [ opening; told ])) "and nothing is left to go on with"

              let revision: ArcDraft.Revision =
                  { Rewords =
                      [ { Beat = StoryArc.beatKey big.Key
                          What = "Somebody at Fern Farm tells of the last winter." } ]
                    Routes = []
                    Recasts =
                      [ { Beat = StoryArc.beatKey big.Key
                          From = StoryArc.castKey (key act.Big.Waits.Head)
                          Toward = StoryArc.castKey (key (List.last campaign.Things).Name) } ]
                    Replacements = []
                    Owners = []
                    Moves = []
                    Turns = []
                    Beats = []
                    Throughline = [] }

              let writer =
                  { ArcStep.writer (Shared.create (new System.Net.Http.HttpClient()) Llm.defaults) with
                      Revise =
                          fun ids _ _ ->
                              Expect.equal
                                  ids.Open
                                  [ StoryArc.beatKey big.Key ]
                                  "the reviser may change the lost event alone"

                              Threading.Tasks.Task.FromResult(Ok revision) }

              let! (events: Event list, problem: string option) =
                  ArcStep.revise writer [ opening; told ] None Threading.CancellationToken.None

              Expect.isNone problem "no problem"

              let after = Evolve.fold (Evolve.ofPages [ opening; told ]) events
              let beat = after.Arc.Value.Beats |> List.find (fun beat -> beat.Key = big.Key)
              Expect.equal (beat.Lost, beat.Waits) (None, Some []) "it can happen, and waits for nothing more"
              Expect.equal beat.What revision.Rewords.Head.What "in new words"
              Expect.isEmpty (StoryArc.lost after) "it is not lost again"
              let there = Evolve.fold after [ PartyMoved((placeOf act.Big.Place).Id, after.Party) ]
              Expect.equal (StoryArc.atParty there |> List.map _.Key) [ big.Key ] "the heroes find it at its place"
          }

          testTask "a stall adds clues and changes no word of the file; an act that ends asks nothing (#576)" {
              let beat = StoryArc.beatsOf 2 arc |> List.find (_.Turn >> not)
              let key name = (StoryArc.keyOfName arc.Cast name).Value
              let other = key (List.last campaign.People).Name
              let clue = { Text = "A bell rings."; Via = None }

              let changes =
                  [ RewordBeat(beat.Key, "The rain stops.")
                    RecastBeat(beat.Key, beat.Needs.Head, other)
                    MoveBeat(beat.Key, 3)
                    AddBeat { beat with Key = BeatKey "b9" }
                    RewordThroughline("Rain.", "Will it stop?")
                    NewFrontOwner(2, Some other)
                    MakeTurn beat.Key ]

              for cause in [ Drift 8; ActBreak 1; FrontStopped 1; BeatLost beat.Key ] do
                  for change in changes do
                      Expect.isSome (StoryArc.refusal world cause change) $"{cause}: {change}"

                  Expect.isNone (StoryArc.refusal world cause (AddRoute(beat.Key, clue))) $"{cause}: a clue"

              // A plan of the game's own is changed as before.
              let ordinary =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Acts = arc.Acts |> List.map (fun act -> { act with Before = None }) } }

              Expect.isNone (StoryArc.refusal ordinary (Drift 8) changes.Head) "an ordinary story's event is reworded"

              // Its danger goes to somebody else only when its owner is dead.
              let owner = arc.Acts[1].Front.Owner |> Option.bind (fun key -> StoryArc.tryCast key arc)

              let dead =
                  match owner |> Option.bind StoryArc.entityOf with
                  | Some(Character id) ->
                      { world with
                          Characters =
                              world.Characters |> Map.change id (Option.map (fun person -> { person with Life = Dead })) }
                  | _ -> failtest "act 2's danger has an owner"

              Expect.isNone (StoryArc.refusal dead (FrontStopped 2) (NewFrontOwner(2, Some other))) "the owner is dead"

              let ids = (ArcStep.reviseIds world (Drift 8)).Value
              Expect.isEmpty (ids.Open @ ids.Unbound) "a stall is offered nothing to change"
              Expect.equal ids.Beats.Length arc.Beats.Length "and every event for a clue"

              // Act 1 ends: the writer is not asked.
              let writer =
                  { ArcStep.writer (Shared.create (new System.Net.Http.HttpClient()) Llm.defaults) with
                      Revise = fun _ _ _ -> failtest "asked" }

              let ended =
                  { opening with
                      Number = 1
                      Input = "We wait."
                      Events = [ ActEnded(1, 1); ActBegan(2, 1) ] }

              let! (events: Event list, problem: string option) =
                  ArcStep.revise writer [ opening; ended ] (Some 1) Threading.CancellationToken.None

              Expect.equal (events, problem) ([], None) "nothing is asked"
          }

          test "the rules that place an ordinary plan's events find nothing to do" {
              Expect.isTrue (arc.Acts |> List.forall _.Detailed) "no act is written later (#551)"

              for beat in arc.Beats do
                  let placed = StoryArc.placedByWords world 1 arc.Cast beat
                  Expect.equal placed (beat, []) "each event keeps the place that the file gives it"

              for act in 1 .. arc.Acts.Length do
                  let inAct =
                      Evolve.fold
                          world
                          [ for number in 1 .. act - 1 do
                                ActEnded(number, 1)
                                ActBegan(number + 1, 1) ]

                  Expect.isEmpty (StoryArc.unmadePlaces inAct) $"act {act}: its places are on the map from page 0"
          }

          testTask "the big event of the last act ends the book on the next page, which is sent nothing unearned (#569)" {
              let big = (StoryArc.turnOf 3 arc).Value

              let settled =
                  { opening with
                      Number = 1
                      Input = "We stand still."
                      Summary = "The day was over."
                      Events =
                          [ ActEnded(1, 1)
                            ActBegan(2, 1)
                            ActEnded(2, 1)
                            ActBegan(3, 1)
                            yield! StoryArc.reached arc 1 big ] }

              let pages = [ opening; settled ]
              let before = Evolve.ofPages pages
              Expect.isTrue (StoryArc.mayClose before before) "the last act is over"

              // The whole of what the Resolver is sent of the plan on that page.
              let sent =
                  ArcPrompts.lastPageNote before pages
                  + NotebookPrompts.notebookNote before pages false false false
                  + ArcPrompts.truthNote before

              Expect.stringContains sent campaign.Ending "the question that the file ends on"
              Expect.stringContains sent settled.Summary "and what its pages say of it"

              let secrets =
                  [ campaign.Truth
                    campaign.Throughline
                    for act in campaign.Acts do
                        for event in moments act do
                            event.What
                            event.Lead
                            yield! event.Clues |> List.map _.Text
                    yield! campaign.People |> List.collect (fun person -> [ person.Role; person.Wants ])
                    yield! campaign.Things |> List.map _.Role ]

              for secret in secrets do
                  Expect.isFalse (sent.Contains secret) "nothing else of the file"

              Expect.isNonEmpty (ArcPrompts.truthNote world) "every other page has the cause"

              let calls: ArcStep.Calls =
                  { Ask = fun _ _ _ -> Threading.Tasks.Task.FromResult false
                    Sure = fun _ _ _ -> Threading.Tasks.Task.FromResult false
                    Writer = ArcStep.writer (Shared.create (new System.Net.Http.HttpClient()) Llm.defaults) }

              let last =
                  { opening with
                      Number = 2
                      Input = "We go home."
                      Events = [] }

              let! (events: Event list, _: string list) =
                  ArcStep.before calls (pages @ [ last ]) Threading.CancellationToken.None

              Expect.contains events (BookClosed 2) "the book is closed"
          }

          test "a lost big event that nobody takes over is given to its place by code, after the reviser's turns" {
              let turn = (StoryArc.turnOf 1 arc).Value

              let dead =
                  turn.Needs
                  |> List.choose (fun key ->
                      match StoryArc.tryCast key arc |> Option.bind StoryArc.entityOf with
                      | Some(EntityRef.Character id) -> Some(LifeChanged(id, Dead))
                      | _ -> None)

              Expect.isNonEmpty dead "it needs somebody"

              let lost = Evolve.fold world (dead @ [ BeatGone(turn.Key, 3) ])

              Expect.isEmpty
                  (NewTurn.takenOver lost [ 1; 2; 3; 4; 5 ])
                  "the reviser has its pages first, and a fight's rounds are none of them"

              let after = Evolve.fold lost (NewTurn.takenOver lost [ 1 .. 3 + NewTurn.patience ])
              let now = (StoryArc.turnOf 1 after.Arc.Value).Value
              Expect.equal now.Key turn.Key "the file's own event, not another"
              Expect.isNone now.Lost "it can happen"

              Expect.isFalse
                  (StoryArc.lost after |> List.exists (fun beat -> beat.Key = turn.Key))
                  "and it leans on nobody who is gone"

              Expect.equal now.What turn.What "in its own words"

              let page =
                  { opening with
                      Number = 6
                      Input = "We wait."
                      Events = []
                      Arced = Some(NewTurn.takenOver lost [ 1 .. 3 + NewTurn.patience ]) }

              Expect.isNonEmpty page.Arced.Value "something was given on"
              Expect.isFalse (StoryArc.revisedLately [ page ]) "code's own hand-over holds back no revision"
              Expect.isFalse (StoryArc.answered [ page ] (BeatLost turn.Key)) "and answers none"
          }

          test "an act whose smaller events are lost goes on to its big one" {
              let smaller = StoryArc.beatsOf 1 arc |> List.filter (_.Turn >> not) |> List.map _.Key
              let without lost = Evolve.fold world (lost |> List.map (fun key -> BeatGone(key, 3)))
              let reach (world: World) = StoryArc.turnInReach world 1 world.Arc.Value
              Expect.isFalse (reach (without smaller[..0])) "one of three lost"
              Expect.isTrue (reach (without smaller[..1])) "two of three lost"
              Expect.isTrue (reach (without smaller)) "all lost"

              Expect.equal
                  (StoryArc.aim (without smaller) |> Option.map _.Turn)
                  (Some true)
                  "the story leans on the big one"

              // An ordinary plan's lost event is the reviser's matter, as ever.
              let ordinary =
                  { arc with
                      Acts = arc.Acts |> List.map (fun act -> { act with Before = None }) }

              let lose (keys: BeatKey list) =
                  Evolve.fold { world with Arc = Some ordinary } (keys |> List.map (fun key -> BeatGone(key, 3)))

              Expect.isFalse (reach (lose smaller[..1])) "not in another story, while one still waits"

              // The big one lost: code makes another of a smaller one (#486), but not of the file's own.
              let big = StoryArc.turnOf 1 arc |> Option.map _.Key |> Option.toList
              Expect.isEmpty (NewTurn.after (without big)) "the reviser gives the file's own to somebody else"
              Expect.equal (NewTurn.after (lose big)).Length 1 "another story gets a new one"

              // Every event lost: code ends the act (#564), but not the file's, whose reviser is asked for the big one.
              let everything = big @ smaller
              Expect.isEmpty (NewTurn.ended (without everything) 3) "the file's act goes on"
              Expect.isNonEmpty (NewTurn.ended (lose everything) 3) "another story's ends"

              let page =
                  { opening with
                      Number = 1
                      Input = "We look round."
                      Events = []
                      Arced = Some(everything |> List.map (fun key -> BeatGone(key, 1))) }

              let asked = StoryArc.trigger [ opening; page ]
              Expect.equal asked (Some(BeatLost big.Head)) "the big one first"

              let refused =
                  { page with
                      Number = 2
                      Arced = Some [ ArcRevised(BeatLost big.Head, 2) ] }

              Expect.equal (StoryArc.trigger [ opening; page; refused ]) asked "and again, until somebody has it"
              Expect.equal (PlayersView.arcAsMet [ opening ] world ordinary) ordinary "whose arc is read as it is"
          }

          test "a file that its readers have no room for is refused" {
              // Words of this length that no other number has, so that no name tells of another.
              let words (seed: int) (length: int) =
                  Seq.initInfinite (fun index ->
                      let letters =
                          $"{seed * 7919 + index * 104729:D7}" |> String.map (fun digit -> char (int digit + 49))

                      $"Q{letters}x")
                  |> Seq.truncate (length / 10 + 2)
                  |> String.concat " "
                  |> fun text -> (text.Substring(0, length - 1).TrimEnd() + "z").PadRight(length, 'z')

              let named group number = words (group * 100 + number) 40
              let places = List.init 12 (named 1)
              let people = List.init 14 (named 2)
              let things = List.init 8 (named 3)

              let moment (act: int) (number: int) (place: string) : Campaign.Moment =
                  let seed = 1000 * act + 10 * number

                  { What = words (seed + 1) 200
                    Lead = place + " " + words (seed + 2) 199
                    Place = place
                    Needs = []
                    Waits = []
                    Clues =
                      [ for index, at in List.indexed (places |> List.except [ place ] |> List.truncate 3) ->
                            { Text = words (seed + 3 + index) 240
                              At = at } ] }

              let largest =
                  { campaign with
                      Throughline = words 9001 240
                      Ending = words 9002 240
                      Situation = words 9003 240
                      Places =
                          places
                          |> List.mapi (fun index name ->
                              { campaign.Places.Head with
                                  Name = name
                                  Description = words (9100 + index) 240
                                  Visual = words (9200 + index) 160 })
                      Ways =
                          [ for index in 0..15 ->
                                let one = if index < 12 then "Railfoot" else places[index - 12]
                                let other = if index < 12 then places[index] else places[index - 11]

                                { From = one
                                  To = other
                                  There = words (9300 + index) 80
                                  Back = words (9400 + index) 80
                                  Shut = None } ]
                      People =
                          people
                          |> List.mapi (fun index name ->
                              { campaign.People.Head with
                                  Name = name
                                  Role = words (9500 + index) 240
                                  Wants = words (9600 + index) 240
                                  Look = words (9700 + index) 160
                                  Home = places[index % 12] })
                      Things =
                          things
                          |> List.mapi (fun index name ->
                              { campaign.Things.Head with
                                  Name = name
                                  Role = words (9800 + index) 240
                                  Look = words (9900 + index) 160
                                  At = people[index] })
                      Acts =
                          campaign.Acts
                          |> List.mapi (fun index act ->
                              { Question = words (8000 + index) 240
                                Danger =
                                  { Name = words (8100 + index) 60
                                    Owner = people[index]
                                    Wants = words (8200 + index) 240
                                    Steps = List.init 5 (fun step -> words (8300 + 10 * index + step) 240) }
                                Events = List.init 8 (fun number -> moment (index + 1) number places[number])
                                Big = moment (index + 1) 9 places[9] }) }

              // As the store measures it: before any page, so everybody counts as met.
              let sizes events page =
                  let world = Evolve.fold Evolve.empty events

                  (Slice.resolversState false world page).Length,
                  (ArcPrompts.reviseUser world [] world.Arc.Value (ActBreak 1)).Length

              // Every list and line at its limit: no line is at fault, but the plan as a whole is too long.
              let events = Expect.wantOk (Campaign.opening ready.Spec largest) "each limit is kept"
              let resolver, reviser = sizes events [ { opening with Events = events } ]
              Expect.isLessThan resolver 12000 "the Resolver's state: ordinary stories have had 12,561 letters"
              Expect.isGreaterThan reviser 20000 "too much for the reviser"
              let reasons = Expect.wantError (CampaignStore.read (Json.serialize largest)) "refused"
              Expect.stringContains (List.exactlyOne reasons) "the plan is too long" "and why"
              Expect.isLessThanOrEqual (sizes ready.Events [ opening ] |> snd) 20000 "ours fits"
          }

          test "a start of the file's own with an hour or a purse that cannot be is refused" {
              let spec = ready.Spec

              let refused change (reason: string) =
                  match
                      CampaignStore.read (
                          Json.serialize
                              { campaign with
                                  Start = Campaign.Own(change spec) }
                      )
                  with
                  | Ok _ -> failtest $"let through: {reason}"
                  | Error reasons ->
                      Expect.exists reasons (fun line -> line.Contains reason) (String.concat "; " reasons)

              let hero change =
                  { spec with
                      Party = change spec.Party.Head :: spec.Party.Tail }

              refused (fun spec -> { spec with StartMinutes = -100 }) "the start's hour is -100"
              refused (fun spec -> { spec with StartMinutes = 1440 }) "the start's hour is 1440"
              refused (fun _ -> hero (fun hero -> { hero with GoldGp = -5 })) "has -5 gold"

              refused
                  (fun _ ->
                      hero (fun hero ->
                          { hero with
                              Gear = { hero.Gear.Head with Count = 0 } :: hero.Gear.Tail }))
                  "has 0 of"

              let own =
                  { campaign with
                      Start = Campaign.Own spec }

              Expect.isOk (CampaignStore.read (Json.serialize own)) "as it is, it opens"
          }

          test "no place name of ours gives away somebody unmet, so every way can be told" {
              for place in campaign.Places do
                  Expect.isTrue
                      (PlayersView.mayName [ opening ] world (Some (placeOf place.Name).Id) place.Name)
                      place.Name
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
              Expect.equal unread.Head.Reasons [ "another campaign has the Id the-quiet-part" ] "why"
              Expect.stringContains unread[1].Reasons.Head "it is not a campaign" "why"
              Expect.isEmpty (CampaignStore.all [ folder ] |> snd) "every file of ours reads"
          }

          testTask "a story is begun from its card: the campaign's name, and its own page 0" {
              let backend = FakeEngine.createWith [ ready ] [] "canned" Fixture.story.Pages 0.0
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
          }

          testTask "the player's own heroes take the place of the file's, and nothing else of page 0 changes (#577)" {
              let backend = FakeEngine.createWith [ ready ] [] "canned" Fixture.story.Pages 0.0
              let title, beginning = Expect.wantOk (begunWith backend [ wren; hero "Tobiah" ]) "it begins"
              Expect.equal title campaign.Name "the story's name"

              let! page =
                  backend.Opening
                      beginning
                      Sequel.noneTold
                      Fixture.story.Header
                      ignore
                      System.Threading.CancellationToken.None

              let events = (Expect.wantOk page "page 0").Events
              let begun = Evolve.fold Evolve.empty events

              Expect.equal
                  (begun.Party |> List.map (fun id -> begun.Characters[id].Name))
                  [ "Wren"; "Tobiah" ]
                  "the player's own"

              /// Page 0 without its heroes and what they carry.
              let others (world: World) (events: Event list) =
                  let ofParty holder =
                      match holder with
                      | HeldBy id -> List.contains id world.Party
                      | _ -> false

                  events
                  |> List.filter (fun event ->
                      match event with
                      | CharacterCreated character -> not (List.contains character.Id world.Party)
                      | ItemCreated item -> not (ofParty item.Holder)
                      | Equipped(id, _)
                      | ArmorClassSet(id, _) -> not (List.contains id world.Party)
                      | _ -> true)

              Expect.equal (others begun events) (others world ready.Events) "the rest of the file, as it was"
          }

          test
              "heroes are refused by the rules of every party, and a name too like one of the file's tells no more (#577)" {
              let backend = FakeEngine.createWith [ ready ] [] "canned" Fixture.story.Pages 0.0

              let refused heroes = Expect.wantError (begunWith backend heroes) "refused"

              Expect.equal (refused []) [ "the party is 1 to 4 characters" ] "nobody"

              Expect.equal
                  (refused [ for number in 1..5 -> hero $"Hero{number}" ])
                  [ "the party is 1 to 4 characters" ]
                  "five"

              Expect.equal (refused [ wren; wren ]) [ "two characters share a name" ] "twice"

              for name in
                  [ yield! campaign.People |> List.map _.Name
                    yield! campaign.Places |> List.map _.Name
                    yield! campaign.Things |> List.map _.Name
                    ready.Spec.StartName ] do
                  if name.Length <= Creation.maxName then
                      Expect.equal
                          (refused [ hero name ])
                          [ $"another name for {name}: this tale has one too like it already" ]
                          name

              // A page that says only the first or the last name could mean either.
              let person =
                  campaign.People
                  |> List.map _.Name
                  |> List.find (fun name -> name.Split(' ').Length = 2 && not (name.StartsWith "Old"))

              for name in [ $"{person.Split(' ')[0]} Quillfeather"; $"Zebedee {person.Split(' ')[1]}" ] do
                  Expect.isNonEmpty (refused [ hero name ]) name
          }

          test
              "a plain word refuses no hero's name: a title, a nickname, a number, a trade or where somebody is from (#577)" {
              let own (name: string) = PlayersView.ownNames name |> Set.toList

              for name, words in
                  [ "Harl Dunnock", [ "dunnock"; "harl" ]
                    "Captain Mirelle Voss", [ "mirelle"; "voss" ]
                    "Young Tam the Red", [ "tam" ]
                    "Osk the Miller", [ "osk" ]
                    "Brother Oswin of the Vale", [ "oswin" ]
                    "Two Coats Meg", [ "coats"; "meg" ]
                    "Old Red Peg", [ "peg" ]
                    "The Red Widow", []
                    "Harbour Watchman", [ "harbour" ] ] do
                  Expect.equal (own name) words name

              let backend = FakeEngine.createWith [ ready ] [] "canned" Fixture.story.Pages 0.0

              for word in [ "Sir"; "Lady"; "Old"; "Young"; "Captain"; "Mother"; "Red"; "Little"; "Two" ] do
                  Expect.isOk (begunWith backend [ hero $"{word} Quillfeather of the Vale" ]) word
          }

          test "a file whose words name one of its heroes is refused: the player may bring others (#577)" {
              let named = ready.Spec.Party.Head.Name

              let spoiled =
                  { campaign with
                      Start = Campaign.Own ready.Spec
                      Situation = $"{named} waits in the rain." }

              Expect.equal
                  (CampaignStore.read (Json.serialize spoiled)
                   |> Result.mapError (List.filter (fun reason -> reason.StartsWith "Situation")))
                  (Error [ $"Situation names {named}, and the player may bring other heroes" ])
                  "refused"
          }

          test "every tale and land takes the player's own heroes, and none names its own outside its party (#577)" {
              let backend, _, _ = Backend.live Llm.defaults [ ready ] [] [] (fun () -> []) (fun _ -> false)

              for tale in backend.Tales @ backend.Lands do
                  Expect.isOk (backend.WithHeroes tale.Key [ Expect.wantOk (Creation.pc wren) "sound" ]) tale.Title

              for tale in backend.Tales @ backend.Lands do
                  match Backend.openingOf [] tale.Key with
                  | Error _ -> () // the campaign: its reader looks
                  | Ok spec ->
                      let words = Json.serialize { spec with Party = [] }

                      for one in spec.Party do
                          Expect.isFalse
                              (PlayersView.mayTell (EntityRef.Character(CharacterId ""), one.Name) words)
                              $"{tale.Title}: {one.Name}"
          } ]
