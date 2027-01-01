/// Every way to start a story works (#594): each tale, campaign and land of the repo, with its own heroes and with the
/// player's, one to four, of every class. The player's own files: `spikes/starts-594/private.fsx`.
module RPGGen.Server.Tests.StartsTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private campaigns, unread =
    CampaignStore.all [ Path.Combine(RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__), "campaigns") ]

let private backend, _, _ = Backend.live Llm.defaults campaigns [] [] (fun () -> []) (fun _ -> false)
let private cards = backend.Tales @ backend.Lands
let private start = Starts.start campaigns [] backend

/// A new hero of each class, as the form's own suggestions make them.
let private heroes: Creation.PcChoice list =
    [ for number, data in List.indexed Srd.classes ->
          let skills = data.SkillChoices |> List.truncate data.SkillCount

          { Name = $"Quillon{data.Name}"
            Pronouns = Some Pronouns.They
            Concept = ""
            Looks = "a tall traveller in a grey coat"
            Class = data.Key
            Array = (Creation.suggested data.Key).Value
            Plus2 = data.Saves[0]
            Plus1 = data.Saves[1]
            Skills = skills
            Expertise = skills |> List.truncate (Creation.expertiseCount data.Key) } ]

let private eventsOf name result = Expect.wantOk result name
let private worldOf name result = eventsOf name result |> Evolve.fold Evolve.empty

[<Tests>]
let tests =
    testList
        "every way to start a story (#594)"
        [ test "each card with its own heroes" {
              Expect.isEmpty unread "every campaign of ours reads"
              Expect.equal cards.Length (3 + campaigns.Length + 16) "three tales, our campaigns and sixteen lands"

              for card in cards do
                  let events = eventsOf card.Key (start card None)
                  let world = Evolve.fold Evolve.empty events
                  Expect.equal (Starts.faults events) [] card.Key

                  let shown (id: CharacterId) =
                      let hero = world.Characters[id]
                      Backend.onCard hero.Name (Option.get hero.Class)

                  Expect.equal (world.Party |> List.map shown) card.Party card.Key
          }

          test "each card with one to four of the player's own, and each class" {
              for index, card in List.indexed cards do
                  for count in 1 .. Creation.maxParty do
                      let party = [ for place in 0 .. count - 1 -> heroes[(index + place * 3 + count) % heroes.Length] ]
                      let events = eventsOf card.Key (start card (Some party))
                      Expect.equal (Starts.faults events) [] $"{card.Key} with {count}"
                      Expect.equal (Evolve.fold Evolve.empty events).Party.Length count card.Key

              for hero in heroes do
                  Expect.equal (Starts.faults (eventsOf hero.Name (start cards.Head (Some [ hero ])))) [] hero.Name
          }

          test "a hero with the name of a place, or of the land, is asked for another name" {
              for card in cards do
                  match Backend.openingOf [] card.Key with
                  | Error _ -> () // the campaign: CampaignTests
                  | Ok spec ->
                      for name in spec.Bible.Title :: spec.StartName :: (spec.Nearby |> List.map _.Name) do
                          Expect.equal
                              (start card (Some [ { heroes.Head with Name = name } ]))
                              (Error [ $"another name for {name}: this tale has one too like it already" ])
                              name
          }

          test "the acts that follow: every march from each of our lands is made, walked, and leads home" {
              let plan =
                  campaigns.Head.Events
                  |> List.pick (function
                      | ArcDrafted arc -> Some arc
                      | _ -> None)

              for home in NextLand.ours do
                  let world = worldOf home.Name (NextLand.begun home.Spec)
                  let chains = Starts.chains NextLand.ours home
                  Expect.isNonEmpty chains home.Name

                  for second, third in chains do
                      Expect.equal
                          (Starts.marchFaults [] plan world (second, third))
                          []
                          $"{home.Name}, {second.Name}, {third.Name}"
          }

          test "the check of a march finds a land that is not beside the one before" {
              let home = NextLand.ours.Head
              let world = worldOf home.Name (NextLand.begun home.Spec)

              let plan =
                  campaigns.Head.Events
                  |> List.pick (function
                      | ArcDrafted arc -> Some arc
                      | _ -> None)

              let far =
                  NextLand.ours
                  |> List.find (fun land ->
                      land.Name <> home.Name && home.Beside |> List.forall (fst >> (<>) land.Name))

              Expect.isNonEmpty (Starts.marchFaults [] plan world (far, home)) "found"
          }

          test "the check finds what is broken" {
              let world =
                  worldOf
                      "a wizard"
                      (start cards.Head (Some(heroes |> List.filter (fun hero -> hero.Class = "wizard"))))

              let wizard = world.Characters[world.Party.Head]

              let finds what (spoiled: World) = Expect.isNonEmpty (Starts.worldFaults spoiled) what

              let withHero hero =
                  { world with
                      Characters = world.Characters.Add(wizard.Id, hero) }

              Expect.equal (Starts.worldFaults world) [] "sound"
              finds "a caster without spells" (withHero { wizard with Spells = None })
              finds "without slots" (withHero { wizard with Resources = Map.empty })

              finds
                  "too many hit points"
                  (withHero
                      { wizard with
                          Hp = { Current = 20; Max = 20; Temp = 0 } })

              finds
                  "no such weapon"
                  { world with
                      Items = world.Items |> Map.map (fun _ item -> { item with Kind = Weapon "moon-axe" }) }

              let planned = Evolve.fold Evolve.empty campaigns.Head.Events
              let arc = planned.Arc.Value
              Expect.equal (Starts.worldFaults planned) [] "sound"
              Expect.isTrue (StoryArc.fromFile arc) "it keeps the file's rule for the end of an act"

              finds
                  "an event of act 1 whose people are not made"
                  { planned with
                      Arc =
                          Some
                              { arc with
                                  Cast = arc.Cast |> List.map (fun entry -> { entry with Bound = None }) } }

              let place = world.Locations[world.PartyLocation]

              finds
                  "no way out"
                  { world with
                      Locations = world.Locations.Add(place.Id, { place with Exits = [] }) }

              finds
                  "a way to nowhere"
                  { world with
                      Locations =
                          world.Locations.Add(
                              place.Id,
                              { place with
                                  Exits =
                                      { place.Exits.Head with
                                          To = LocationId "nowhere" }
                                      :: place.Exits }
                          ) }
          } ]
