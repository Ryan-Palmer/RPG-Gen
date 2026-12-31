module RPGGen.Core.Tests.RecruitTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private world = PropertyTests.world
let private tam = CharacterId "old-tam"
let private mira = CharacterId "mira"

let private change (update: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Add(tam, update current.Characters[tam]) }

let private ask: Recruit.Ask =
    { Who = tam
      By = mira
      Skill = Persuasion
      Food = false }

let private refusedOf (current: World) = Evolve.evolve current (Recruit.refused current current.Characters[tam])

let private asks (current: World) = (Recruit.problems current current.Characters[tam]).IsEmpty

/// The arc with one act, ended or not, whose front Tam owns.
let private withAct (ended: int option) (current: World) =
    let act: Act =
        { Number = 1
          Question = ""
          Front =
            { Name = "The bell leaves"
              Owner = Some(CastKey "k1")
              Wants = ""
              Steps = [ "gone" ] }
          Began = Some 0
          Ended = ended
          Detailed = true
          Before = None
          Land = None }

    { current with
        Arc = current.Arc |> Option.map (fun arc -> { arc with Acts = [ act ] }) }

let private odds word share =
    Recruit.words
    |> List.map (fun other -> other, (if other = word then share else (1.0 - share) / 2.0))
    |> Map.ofList
    |> Some

[<Tests>]
let tests =
    testList
        "asking someone to join (#224)"
        [ test "a tier needs both orders clear; any doubt is the middle one" {
              let read = Recruit.tier
              Expect.equal (read [ odds "READY" 0.9; odds "READY" 0.9 ]) Recruit.Eager "eager"
              Expect.equal (read [ odds "BOUND" 0.9; odds "BOUND" 0.9 ]) Recruit.Unwilling "unwilling"
              Expect.equal (read [ odds "READY" 0.9; odds "READY" 0.7 ]) Recruit.Persuadable "one order unsure"
              Expect.equal (read [ odds "READY" 0.9; None ]) Recruit.Persuadable "no odds"
              Expect.equal (read []) Recruit.Persuadable "a failed call"
          }

          test "only a friend who is eager comes without a roll, and someone hostile is always hardest" {
              let unrolled =
                  [ for attitude in [ Friendly; Indifferent; Hostile ] do
                        for tier in [ Recruit.Eager; Recruit.Persuadable; Recruit.Unwilling ] do
                            if (Recruit.roll attitude tier).IsNone then
                                attitude, tier ]

              Expect.equal unrolled [ Friendly, Recruit.Eager ] "one case"
              Expect.equal (Recruit.roll Hostile Recruit.Eager) (Some(Hard, Disadvantage)) "hostile"
              Expect.equal (Recruit.roll Friendly Recruit.Unwilling) (Some(Hard, Disadvantage)) "a friend held back"
          }

          test "the roll: the action a tier makes, and what its dice make of it" {
              let play tier faces =
                  let action = Recruit.action world ask tier
                  let outcome = Mechanics.run (Rng.fixedRolls faces) world [ action ]
                  action.Kind, Recruit.reply action (outcome.Played |> List.collect snd)

              let kind, reply = play (Some Recruit.Persuadable) [ 20; 20 ]
              Expect.isTrue kind.IsCheck "a check"
              Expect.equal reply Recruit.Joins "won"
              Expect.equal (snd (play (Some Recruit.Unwilling) [ 20; 1 ])) Recruit.Refuses "Disadvantage"
              Expect.equal (snd (play None [ 20 ])) Recruit.Refuses "never, whatever the dice"

              let friend = world |> change (fun who -> { who with Attitude = Friendly })
              let gladly = Recruit.action friend ask (Some Recruit.Eager)
              Expect.equal (Recruit.reply gladly []) Recruit.Joins "no roll"
          }

          test "an earlier check's DC does not stand for the ask" {
              let check =
                  { Actor = mira
                    Intent = "Mira greets Old Tam"
                    Kind = Check("", SkillCheck Persuasion, Easy, Normal, Some(ObstacleId "old-tam")) }

              let greeted = Mechanics.run (Rng.fixedRolls [ 2 ]) world [ check ]
              let asked = Recruit.action greeted.World ask (Some Recruit.Unwilling)

              match (Mechanics.run (Rng.fixedRolls [ 9; 9 ]) greeted.World [ asked ]).Rolls with
              | [ Checked(_, _, dc, _, _) ] -> Expect.equal dc 20 "its own"
              | rolls -> failtestf "one check expected: %A" rolls
          }

          test "a no holds until they think better of the party or an act ends; leaving is a no too" {
              Expect.isTrue (asks world) "nobody asked yet"
              let no = refusedOf world
              Expect.isFalse (asks no) "held"
              Expect.isTrue (asks (no |> change (fun who -> { who with Attitude = Friendly }))) "warmer"
              Expect.isFalse (asks (no |> change (fun who -> { who with Attitude = Hostile }))) "colder"
              let act = refusedOf (withAct None world)
              Expect.isFalse (asks act) "the act goes on"
              Expect.isTrue (asks (withAct (Some 3) act)) "it has ended"

              let left, _ = apply world [ JoinParty(tam, "fighter"); LeaveParty(tam, Indifferent) ]
              Expect.isFalse (asks left) "left"
          }

          test "the villain's reason is never among the players' reasons" {
              let villain = withAct None world
              Expect.isTrue (Companions.ownsFront villain tam) "he owns the front"
              Expect.isTrue (asks villain) "and the players see nothing of it"
          }

          test
              "leaving as an enemy is a new no: a quest does not end it, and only thinking better of the party since does" {
              let left, _ =
                  apply
                      (refusedOf world)
                      [ StartQuest("The Nets", "mend them")
                        JoinParty(tam, "fighter")
                        LeaveParty(tam, Hostile)
                        CompleteQuest(QuestId "the-nets", "mended") ]

              Expect.isTrue left.Quests[QuestId "the-nets"].Status.IsCompleted "the quest is over"
              Expect.isFalse (asks left) "he holds to it"

              let warmed, _ = apply left [ SetAttitude(tam, Indifferent) ]

              Expect.equal
                  warmed.Characters[tam].Attitude
                  world.Characters[tam].Attitude
                  "no warmer than at the first no"

              Expect.isTrue (asks warmed) "but better than when he left"
          }

          testPropertyWithConfig
              PropertyTests.config
              "a no holds: no order of ops, rests, members or skills gives a second roll"
              (fun (ops: Op list, seed: int) ->
                  let no = refusedOf world

                  let rested (current: World) =
                      match Commands.ofInput current "/rest long" with
                      | Some(Ok actions) -> (Mechanics.run (Rng.seeded (uint64 (abs seed))) current actions).World
                      | _ -> current

                  let after, events, _ = Decide.applyOps (ctx [ abs seed % 20 + 1 ]) (rested no) ops
                  let after = rested after
                  let person = after.Characters[tam]

                  // The latest no is the one that holds: one who joined and left has given another by leaving.
                  let latest =
                      events
                      |> List.rev
                      |> List.tryPick (function
                          | CompanionLeft(who, attitude, _) when who = tam -> Some attitude
                          | _ -> None)
                      |> Option.defaultValue no.Characters[tam].Attitude

                  let warmer = person.Attitude > latest || person.Joined.IsSome

                  warmer
                  || [ for by in after.Party do
                           for skill in [ "persuasion"; "deception"; "intimidation" ] ->
                               Commands.recruit after $"/recruit Old Tam with {skill} by {Id.character by}" ]
                     |> List.forall _.IsNone)

          test "in a story with no arc a completed quest is the turn that lets a friend be asked again" {
              let bare =
                  { (world |> change (fun person -> { person with Attitude = Friendly })) with
                      Arc = None
                      Quests = Map.empty }

              let no = refusedOf bare

              Expect.equal
                  (Recruit.problems no no.Characters[tam])
                  [ $"{no.Characters[tam].Name} will not join now; that may change when a quest is completed" ]
                  "only what can still happen is said"

              let quest status =
                  { Id = QuestId "nets"
                    Title = "Nets"
                    Goal = ""
                    Notes = []
                    Status = status }

              let withQuest status =
                  { no with
                      Quests = Map [ QuestId "nets", quest status ] }

              Expect.isFalse (asks (withQuest Active)) "not yet"
              Expect.isTrue (asks (withQuest (Completed "found"))) "the story has turned"
          }

          test "an asker who can no longer act has asked nobody" {
              let action = Recruit.action world ask (Some Recruit.Persuadable)

              let down =
                  { world with
                      Characters =
                          world.Characters.Add(
                              mira,
                              { world.Characters[mira] with
                                  Conditions = Map [ Unconscious, None ] }
                          ) }

              let rolls = (Mechanics.run (Rng.fixedRolls [ 1 ]) down [ action ]).Rolls
              Expect.equal (Recruit.reply action rolls) Recruit.NotAsked "no refusal"
          }

          test "the command: who, how and by whom; refused with the reason" {
              Expect.equal (Commands.recruit world "/recruit Old Tam") (Some ask) "the defaults"

              Expect.equal
                  (Commands.recruit world "/recruit tam with deception by bram")
                  (Some
                      { ask with
                          By = CharacterId "bram"
                          Skill = Deception
                          Food = false })
                  "named"

              Expect.isNone (Commands.recruit world "Mira recruits Old Tam") "not a command"
              Expect.isNone (Commands.recruit world "/say Old Tam \"come with us\"") "another command"

              let refused current (reason: string) =
                  match Commands.ofInput current "/recruit Old Tam" with
                  | Some(Error error) -> Expect.stringContains error reason reason
                  | other -> failtestf "not refused: %A" other

              refused (refusedOf world) "will not join now"

              let offered current =
                  (Commands.completions current).Actors.Head.Verbs
                  |> List.find (fun verb -> verb.Verb = "recruit")
                  |> _.Arguments.Head.Choices
                  |> List.map _.Value

              Expect.equal (offered world) [ "Old Tam"; "Wolf" ] "offered"
              Expect.equal (offered (refusedOf world)) [ "Wolf" ] "not while his no holds"
          }

          test "whether typed words ask: a NO settles it at once, a YES needs both orders, the rest is doubt" {
              let says word = Some(Map [ word, 0.95 ])
              Expect.isFalse (Recruit.again (says "NO")) "one order"
              Expect.isTrue (Recruit.again (says "YES")) "both"
              Expect.equal (Recruit.invited [ says "NO" ]) Recruit.AsksNot "no"
              Expect.equal (Recruit.invited [ says "YES"; says "YES" ]) Recruit.Asks "yes"
              Expect.equal (Recruit.invited [ says "YES"; says "NO" ]) Recruit.Doubt "split"
              Expect.equal (Recruit.invited [ says "CLAIM" ]) Recruit.Doubt "a claim"
              Expect.equal (Recruit.invited [ None ]) Recruit.Doubt "no odds"

              let shares yes no claim = Some(Map [ "YES", yes; "NO", no; "CLAIM", claim ])
              // Odds of saved lines (#559).
              Expect.equal (Recruit.invited [ shares 0.49 0.51 0.0 ]) Recruit.AsksNot "more likely no than all else"
              Expect.equal (Recruit.invited [ shares 0.35 0.65 0.0 ]) Recruit.AsksNot "likely no"
              Expect.equal (Recruit.invited [ shares 0.49 0.41 0.1 ]) Recruit.Doubt "a likely ask"
              Expect.equal (Recruit.invited [ shares 0.75 0.01 0.24 ]) Recruit.Doubt "a claim read as an ask"
              Expect.equal (Recruit.invited [ says "YES"; shares 0.45 0.55 0.0 ]) Recruit.Doubt "a split"
          }

          test "a question about what is to be had here asks nobody to join" {
              for line in
                  [ "Mira shows the bell. \"Whose is this?\" And is there a bed for two tired travellers tonight?"
                    "\"Tam, is there any trouble up here that you'd pay a strong back to put right?\""
                    "sorry about the gull, Tam. is there a tavern near here?" ] do
                  Expect.isTrue (Recruit.asksWhatIsThere line) line

              for line in
                  [ "\"There is a place for you beside us, Tam.\""
                    "\"Is there any way we can get you to join us, Tam?\""
                    "Tam, is there any reason why you will not fight for us?"
                    "\"Is there a chance that you would come with us?\""
                    "\"Two of us won't be enough. Will you be the third, Holt?\""
                    "\"Is there a price for your sword? We would sign on a fourth.\"" ] do
                  Expect.isFalse (Recruit.asksWhatIsThere line) line
          }

          test "a typed ask takes the place of the check it was read from, or of the asker's only act" {
              let asked = Recruit.action world ask (Some Recruit.Persuadable)

              let act who kind =
                  { Actor = who
                    Intent = "act"
                    Kind = kind }

              let sway = act mira (Check("", SkillCheck Intimidation, Medium, Normal, Some(ObstacleId "old-tam")))

              let bram = act (CharacterId "bram") (NoRoll "waits")
              Expect.equal (Recruit.placed asked (Some sway) [ sway; bram ]) [ asked; bram ] "the check"
              Expect.equal (Recruit.placed asked None [ act mira (NoRoll "talks"); bram ]) [ asked; bram ] "the act"

              Expect.equal
                  (Recruit.placed asked None [ act mira (Impossible "no"); bram ])
                  [ act mira (Impossible "no"); bram; asked ]
                  "else after them"

              let vague =
                  { sway with
                      Kind = Check("", SkillCheck Persuasion, Medium, Normal, None) }

              for check in [ sway; vague ] do
                  Expect.equal
                      (Recruit.swayed world "Come with us!" [ check ] |> List.map (fun (person, _) -> person.Id))
                      [ tam ]
                      "aimed at him, or he is the only one here who talks"

              Expect.equal
                  (Recruit.typedAsk world world.Characters[tam] (Some sway) [ sway ])
                  (Some { ask with Skill = Intimidation })
                  "with its skill"
          }

          test "who did not join is not taken along, nor warmed" {
              let denials =
                  { Denials.ofPage world [] with
                      Outside = Some tam }

              let context =
                  { ctx [ 4 ] with
                      Denials = Some denials }

              let away =
                  { world with
                      PartyLocation = world.Locations |> Map.keys |> Seq.find ((<>) world.PartyLocation) }

              for current, op, refused in
                  [ away, MoveCharacter(tam, Place "here"), true
                    refusedOf world, SetAttitude(tam, Friendly), true
                    // Nobody asked him, so there is no no to keep.
                    world, SetAttitude(tam, Friendly), false
                    world, SetAttitude(tam, Hostile), false ] do
                  let _, _, rejected = Decide.applyOps context current [ op ]
                  Expect.equal (not rejected.IsEmpty) refused $"{op}"
          } ]
