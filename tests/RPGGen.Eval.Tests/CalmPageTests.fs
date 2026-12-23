/// Calm pages (docs/evals.md): a page of talk or trivial acts, the Hostile people it creates, and the creature words
/// that tell a person from a beast.
module RPGGen.Eval.Tests.CalmPageTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private world = Fixtures.world "compass-beach"
let private hero = world.Party.Head

let private stranger =
    world.Characters
    |> Map.toList
    |> List.map snd
    |> List.find (fun character -> character.Kind = NonPlayer)

let private act kind : PlannedAction =
    { Actor = hero
      Intent = "x"
      Kind = kind }

let private check skill = act (Check("unsure", SkillCheck skill, Medium, Normal, None))

let private page number actions events : Page =
    { Number = number
      Input = ""
      Actions = actions
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private person (name: string) (concept: string) =
    { stranger with
        Name = name
        Concept = concept }

[<Tests>]
let tests =
    testList
        "calm pages"
        [ test "a calm page is after the opening, has actions, and every one is talk or a social check" {
              let talk = act (NoRoll "greets them")
              Expect.isTrue (ProseMetrics.calmPage (page 1 [ talk; check Persuasion ] [])) "talk and persuasion"
              Expect.isTrue (ProseMetrics.calmPage (page 2 [ check Insight ] [])) "insight"
              Expect.isFalse (ProseMetrics.calmPage (page 0 [ talk ] [])) "the opening is never calm"
              Expect.isFalse (ProseMetrics.calmPage (page 1 [] [])) "no action"

              Expect.isFalse
                  (ProseMetrics.calmPage (page 1 [ talk; check Stealth ] []))
                  "a stealth check is a risky act"

              Expect.isFalse
                  (ProseMetrics.calmPage (page 1 [ act (Check("hard", AbilityCheck Strength, Hard, Normal, None)) ] []))
                  "a raw ability check is not calm"

              Expect.isFalse (ProseMetrics.calmPage (page 1 [ act (Attack(stranger.Id, None)) ] [])) "an attack"
          }

          test "calm hostiles: the Hostile non-players a calm page creates" {
              let foe = { stranger with Attitude = Hostile }
              let friend = { stranger with Attitude = Friendly }
              let pc = { foe with Kind = PlayerCharacter }
              let events = [ CharacterCreated foe; CharacterCreated friend; CharacterCreated pc ]
              let calm = page 1 [ act (NoRoll "talks") ] events
              Expect.equal (ProseMetrics.calmHostiles calm) [ foe ] "only the Hostile non-player"
              let fight = page 1 [ act (Attack(stranger.Id, None)) ] events
              Expect.isEmpty (ProseMetrics.calmHostiles fight) "the party started this one"
          }

          test "a person has no creature word in the concept or name, as a whole word with its plural" {
              Expect.isTrue (ProseMetrics.isPerson (person "Old Tam" "a fisherman")) "a fisherman"

              Expect.isTrue
                  (ProseMetrics.isPerson (person "Bram" "a bearded pirate"))
                  "not bear in bearded, rat in pirate"

              Expect.isFalse (ProseMetrics.isPerson (person "Grey Wolf" "a lean beast")) "a wolf"

              Expect.isFalse
                  (ProseMetrics.isPerson (person "Pack" "a pack of wolves"))
                  "wolves is not wolf plus s (#208)"

              Expect.isFalse (ProseMetrics.isPerson (person "Snapper" "two giant crabs")) "a plural in the concept"
              Expect.isFalse (ProseMetrics.isPerson (person "Goblin Scout" "a sneak")) "a word in the name"
              Expect.isFalse (ProseMetrics.isPerson (person "Vex" "a hired THUG")) "any case"
          } ]
