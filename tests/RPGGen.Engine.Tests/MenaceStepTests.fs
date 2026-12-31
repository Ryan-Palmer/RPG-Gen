/// The questions about the plan's dangers (docs/design/real-dangers.md): what the answers make of somebody.
module RPGGen.Engine.Tests.MenaceStepTests

open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private entry name role : CastEntry =
    { Key = CastKey "k1"
      Kind = CastPerson
      Name = name
      Role = role
      Wants = None
      Bound = None
      Safe = false
      Hub = None
      Pronouns = None }

/// Answers each question with the letter of the line that has these words, or with no odds.
let private answering (answers: (string * string) list) : MenaceStep.Ask =
    fun agent _ question letters ->
        let words = answers |> List.tryFind (fst >> (=) agent) |> Option.map snd

        let letter =
            words
            |> Option.bind (fun words ->
                question.Split '\n'
                |> Array.tryFind (fun line -> line.Contains(words: string))
                |> Option.map (fun line -> string line[0]))

        letter
        |> Option.map (fun letter -> Map [ for each in letters -> each, (if each = letter then 1.0 else 0.0) ])
        |> Task.FromResult

let private judged answers person =
    task {
        let! found = MenaceStep.judge (answering answers) person

        return
            match found with
            | Some(MenaceJudged(_, blocks, attacks)) -> Some(List.tryHead blocks, attacks)
            | _ -> None
    }

[<Tests>]
let tests =
    testList
        "what the plan's danger is"
        [ testTask "a fighter, a creature, a clerk, and one the model said nothing of" {
              let hard = entry "Voss" "a hard captain"
              let attacks = "menaceaim", "attack them"

              let! fighter = judged [ "menacekind", "uses weapons"; attacks ] hard
              Expect.equal fighter (Some(Some "bandit-captain", true)) "a fighter"

              let! creature =
                  judged
                      [ "menacekind", "a creature"; "kindcheck", "an animal"; "creaturecheck", "a wolf"; attacks ]
                      hard

              Expect.isTrue
                  (creature |> Option.exists (fun (block: string option, attacks) -> block.IsSome && attacks))
                  "a creature"

              let! clerk = judged [ "menacekind", "does not fight"; attacks ] hard
              Expect.equal clerk (Some(None, false)) "a clerk has no block, and is not asked about"

              let! silent = judged [] hard
              Expect.isNone silent "no answer: asked again"

              let! noAim = judged [ "menacekind", "uses weapons" ] hard
              Expect.isNone noAim "nor half of one"
          }

          testTask
              "after the page that tells its last event: made if nobody made it, fitted, and turned, but not one just won over" {
              let start = NotebookPromptTests.world

              let arc =
                  StoryArc.ofSpine start start.PartyLocation 0 ArcStepTests.spine
                  |> Result.defaultWith (failwithf "%A")

              let owner = arc.Cast |> List.find (fun entry -> entry.Name = "Oriel Vane")
              let hero = start.Party.Head

              let opening made =
                  let drafted =
                      [ ArcDrafted
                            { arc with
                                Beats =
                                    arc.Beats
                                    |> List.map (fun beat ->
                                        if beat.Act = 1 then
                                            { beat with Needs = [ owner.Key ] }
                                        else
                                            { beat with
                                                Needs = beat.Needs |> List.except [ owner.Key ] }) }
                        ActDetailed(1, [], []) ]

                  let world = Evolve.fold start drafted
                  let people = if made then CastMade.made 3UL world [ owner ] else []
                  let bound = StoryArc.bind (Evolve.fold world people) 0 people

                  { NotebookPromptTests.blank 0 with
                      Events = NotebookPromptTests.setupEvents @ drafted @ people @ bound }

              let turn = (StoryArc.turnOf 1 arc).Value

              let told rolls actions =
                  { NotebookPromptTests.blank 1 with
                      Actions = actions
                      Rolls = rolls
                      Events = [ BeatReached(turn.Key, 1) ] }

              let answers = [ "menacekind", "uses weapons"; "menaceaim", "attack them" ]

              let play pages =
                  task {
                      let! events = MenaceStep.step (answering answers) pages
                      return events, Evolve.fold (Evolve.ofPages pages) events
                  }

              let who (world: World) =
                  world.Characters.Values |> Seq.filter (fun one -> one.Name = "Oriel Vane") |> List.ofSeq

              for made in [ true; false ] do
                  let pages = [ opening made; told [] [] ]
                  let! (events: Event list), (after: World) = play pages
                  let one = Expect.wantSome (List.tryExactlyOne (who after)) $"made before: {made}: one of them"
                  Expect.equal (one.Attitude, one.StatBlock) (Hostile, Some "tough") "a foe the party can bear"
                  Expect.isTrue (events |> List.exists _.IsMenaceRisen) "turned"

                  let stored = [ pages[0]; { pages[1] with Arced = Some events } ]

                  let! (again: Event list), _ = play (stored @ [ NotebookPromptTests.blank 2 ])

                  Expect.isFalse
                      (again |> List.exists (fun event -> event.IsMenaceRisen || event.IsCharacterCreated))
                      "once"

              let id = (who (Evolve.ofPages [ opening true ])).Head.Id

              let roll total =
                  { Faces = [ total ]
                    Kept = total
                    Modifier = 0
                    Total = total
                    Advantage = Normal }

              let words =
                  { Actor = hero
                    Intent = "talks them down"
                    Kind = Contest(SkillCheck Persuasion, id, SkillCheck Insight) }

              for won, attitude in [ true, Indifferent; false, Hostile ] do
                  let pages = [ opening true; told [ Contested(hero, roll 15, id, roll 9, won) ] [ words ] ]
                  let! (_: Event list), (after: World) = play pages
                  Expect.equal (who after).Head.Attitude attitude $"won: {won}"

                  let! (events: Event list), _ = play pages

                  let! (later: Event list), _ =
                      play [ pages[0]; { pages[1] with Arced = Some events }; NotebookPromptTests.blank 2 ]

                  Expect.isFalse (later |> List.exists _.IsAttitudeChanged) "nor on the next page"
          }

          testTask "a band keeps the block of its words" {
              let! band = judged [ "menaceaim", "attack them" ] (entry "The Toll-Takers" "a gang of robbers")
              Expect.equal band (Some(None, true)) "only its aim is asked"
          }

          test "two orders that do not agree give nobody a block, and make nobody an attacker" {
              let odds answer =
                  Some(Map [ "A", (if answer = "A" then 1.0 else 0.0); "E", (if answer = "E" then 1.0 else 0.0) ])

              Expect.equal
                  (MenaceStep.kindOf [ MenacePrompts.kinds, odds "E"; List.rev MenacePrompts.kinds, odds "A" ])
                  (Some MenacePrompts.Kind.Bodiless)
                  "agreed"

              Expect.equal
                  (MenaceStep.kindOf [ MenacePrompts.kinds, odds "A"; List.rev MenacePrompts.kinds, odds "A" ])
                  (Some MenacePrompts.Kind.Plain)
                  "first a creature, then nothing with a body"

              Expect.isNone
                  (MenaceStep.kindOf [ MenacePrompts.kinds, None; List.rev MenacePrompts.kinds, None ])
                  "no odds"
          } ]
