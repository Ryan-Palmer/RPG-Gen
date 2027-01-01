/// Questions that code answers in part from what the players know: jobs, people met, slots, skills
/// (docs/design/ask-knows.md). A made-up story: Old Tam's leaking cave, for a small pay.
module RPGGen.Core.Tests.AskKnownTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private here = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"
let private tam = CharacterId "old-tam"

let private page number events : Page =
    { Number = number
      Input = ""
      Actions = []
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
      Narration = $"page {number}"
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private roof: Hook =
    { Key = HookKey "roof"
      Title = "The Leaking Roof"
      Goal = "Mend the roof of the ledge cave."
      Holder = ContactPerson tam
      Pay = Small
      Taken = None
      Place =
        Some
            { At = cave
              Why = "It leaks."
              Done = "the roof is whole"
              Wants = []
              Really = "It never leaked."
              Against = tam
              Stood = false
              Doubted = false
              Told = false
              Thing = None
              Carried = None
              Fetch = None
              Shown = "A dry floor."
              InView = false } }

let private worldOf (pages: Page list) = Evolve.ofPages pages
let private start = [ page 0 (setupEvents @ [ HooksSeeded(here, 1, [ roof ]) ]) ]
let private told = start @ [ page 1 [ JobTold roof.Key ] ]
let private taken = told @ [ page 2 (SideQuests.take (worldOf told) 2 roof) ]
let private quest = (worldOf taken).Quests.Values |> Seq.last
let private sum = SideQuests.gold (worldOf taken) Small

let private promise: Promise =
    { Id = PromiseId "old-tam-1"
      From = tam
      Amount = sum
      Item = None
      For = quest.Title
      Made = (worldOf taken).Clock
      Open = true }

let private ended = [ QuestEnded(quest.Id, Completed "success"); PromiseMade promise ]
let private owed = taken @ [ page 3 ended ]
let private paid = taken @ [ page 3 (ended @ [ PromiseKept promise.Id ]) ]

let private person id name place isHere isDead : AskKnown.Met =
    { Id = CharacterId id
      Name = name
      Place = place
      IsHere = isHere
      IsDead = isDead }

let private met =
    [ person "old-tam" "Old Tam" "Cliff Foot" true false
      person "netta-crane" "Netta Crane" "Ledge Cave" false false
      person "grey-hob" "Grey Hob" "Ledge Cave" false true ]

let private ask pages question = AskKnown.answer pages met question

/// Code answers the whole question.
let private said pages question =
    match ask pages question with
    | { Rest = None; Parts = parts } -> parts |> List.map snd |> String.concat " "
    | other -> failtestf "%s: code should answer it all, not leave %A" question other.Rest

let private isLeft pages question =
    let answered = ask pages question
    Expect.isEmpty answered.Parts $"{question}: code says nothing"
    Expect.equal answered.Rest (Some question) $"{question}: the DM's, to the letter"

[<Tests>]
let tests =
    testList
        "what code knows, asked at the table"
        [ test "a job is told with its state: nobody's, offered, open, owed, paid" {
              let question = "what jobs do we still have?"

              Expect.equal
                  (said start question)
                  "You have no job yet, and nobody has offered you one."
                  "a secret so far"

              let offered = said told question
              Expect.stringStarts offered "You have no job open." "not taken"
              Expect.stringContains offered "Old Tam offers a job that you have not taken" "offered"

              let opened = said taken question
              Expect.stringContains opened "\"The Leaking Roof\" for Old Tam is still open" "open"
              Expect.stringContains opened $"The pay is {sum} gold" "with its pay"

              Expect.stringContains (said owed question) $"is done. Old Tam still owes {sum} gold." "owed"

              Expect.equal
                  (said paid question)
                  $"You have no job open. \"The Leaking Roof\" is done. Old Tam paid {sum} gold."
                  "done and paid"
          }

          test "an asker whom the players cannot name is not named" {
              let others = met |> List.filter (fun person -> person.Id <> tam)

              for pages in [ told; taken; owed; paid ] do
                  match AskKnown.answer pages others "what jobs do we have?" with
                  | { Rest = None; Parts = [ _, answer ] } ->
                      Expect.isFalse (answer.Contains "Tam") answer
                      Expect.isTrue (answer.Contains "roof" || answer.Contains "Roof") "the job is told"
                  | other -> failtestf "code should answer it: %A" other

              let answer = AskKnown.answer paid others "what jobs do we have?"

              Expect.stringContains
                  (answer.Parts |> List.map snd |> String.concat " ")
                  $"You were paid {sum} gold"
                  "the pay"

              let byName = AskKnown.answer taken others "how much will Old Tam pay us?"
              Expect.isEmpty byName.Parts "nor does code let on that the name is right"
          }

          test "another debt of the same person is no pay of the job" {
              let boat =
                  { promise with
                      Id = PromiseId "old-tam-2"
                      Amount = 40
                      For = "the boat they broke" }

              let both = paid @ [ page 4 [ PromiseMade boat ] ]
              Expect.equal (said both "did Tam pay us?") (said paid "did Tam pay us?") "still owed for the boat"
              let kept = both @ [ page 5 [ PromiseKept boat.Id ] ]
              Expect.equal (said kept "did Tam pay us?") (said paid "did Tam pay us?") "paid for the boat"
          }

          test "a pay in two parts is counted once" {
              let part = owed @ [ page 4 [ PromisePaid(promise.Id, 1) ] ]
              Expect.stringContains (said part "did Tam pay us?") $"paid 1 gold and still owes {sum - 1} gold" "a part"
              let rest = part @ [ page 5 [ PromiseKept promise.Id ] ]
              Expect.stringContains (said rest "did Tam pay us?") $"Old Tam paid {sum} gold." "all of it"
          }

          test "a job is asked about by who gave it" {
              Expect.stringContains (said taken "how much will Old Tam pay us?") $"{sum} gold" "the pay"
              Expect.stringContains (said paid "did Tam pay us?") $"Old Tam paid {sum} gold" "paid"
          }

          test "other words about pay and work are the DM's" {
              for question in
                  [ "who pays the harbour tax?"
                    "how much would the smith pay for this sword?"
                    "is the smith's job a dangerous one?"
                    "will Old Tam pay us more if we threaten him?"
                    "what job does Old Tam have?"
                    "what do we owe Old Tam?"
                    "did we pay Old Tam?"
                    "why does Old Tam want the job done?" ] do
                  isLeft taken question
          }

          test "everyone met is told, with where they were last seen" {
              Expect.equal
                  (said taken "who have we met so far?")
                  "Here with you: Old Tam. Last seen elsewhere: Netta Crane at Ledge Cave. Dead: Grey Hob."
                  "all three"

              Expect.equal (said taken "where did we last see Netta?") "You last saw Netta Crane at Ledge Cave." "one"
              Expect.equal (AskKnown.answer taken [] "who have we met?").Rest None "nobody yet is an answer"
              isLeft taken "who is the queen we never met?"
              isLeft taken "where did we last see the wolf's cubs?"
          }

          test "good at healing: the healing spells are told beside Medicine" {


              let healer =
                  { mira' world with
                      Spells = Some(set [ "cure-wounds"; "light" ]) }

              let answer = AskKnown.healing healer
              Expect.stringContains answer "Medicine" "the skill"
              Expect.stringContains answer "Cure Wounds" "the spell"
              Expect.isFalse (answer.Contains "Light") "no other spell"

          }

          test "a hero's skills, trained or not" {
              let mira = mira' world
              let bonus = Sheet.skillBonus mira Medicine
              Expect.stringContains (said taken "is Mira good at healing?") $"Mira has Medicine +{bonus}" "healing"
              Expect.stringContains (said taken "what skills do we have?") "Bram is trained in" "everybody"
              isLeft taken "is Old Tam good at healing?"
              isLeft taken "is it a good idea to climb?"
          }

          test "a question of several parts: code answers what it knows and the DM is asked the rest" {
              let answered = ask paid "Is there an inn near here, what jobs do we still have, and who owns the boat?"
              Expect.equal (answered.Parts |> List.map fst) [ "what jobs do we still have" ] "code's part"
              Expect.equal answered.Rest (Some "Is there an inn near here? who owns the boat?") "the DM's"

              Expect.stringContains
                  (said taken "what jobs do we have, what will Old Tam pay us, and who have we met so far?")
                  "Netta Crane"
                  "all three by code"

              let two = said taken "how many hit points has Mira, and who have we met?"
              Expect.stringContains two "hit points" "the sheet"
              Expect.stringContains two "Netta Crane" "and the people"
          }

          test "a call to the DM before the question is no part of it" {
              let jobs = said taken "what jobs do we have?"

              for call in [ "DM, "; "Hey DM, "; "DM, wait, "; "Ok, quick question, " ] do
                  Expect.equal (said taken $"{call}what jobs do we have?") jobs call

              let both = ask taken "Hey DM, what jobs do we have, and is there an inn near here?"
              Expect.equal both.Rest (Some "is there an inn near here?") "the DM hears no scrap"
              isLeft taken "The roof, what jobs do we have?"
              isLeft taken "Hey DM, wait!"
          }

          test "no part is dropped when code knows another" {
              let slots = ask taken "how many hit dice has Mira left, and is there an inn near here?"
              Expect.equal slots.Parts.Length 1 "the dice"
              Expect.equal slots.Rest (Some "is there an inn near here?") "and the DM hears the rest"
          }

          test "spells at work, who holds them and the slots left, in one question (evening4)" {
              let answered =
                  ask taken "Which spells are on us now, who is holding them, and how many slots has each of us left?"

              Expect.isNone answered.Rest "all by code"
              Expect.equal answered.Parts.Length 2 "the spells once, and the slots"
              Expect.stringContains (snd answered.Parts.Head) "No spell of the party's is at work" "none"
              isLeft taken "where are the letters, and who is holding them?"
          }

          test "where the party is, alone or beside another question (#589)" {
              for question in [ "Where are we?"; "GM, where are we now?"; "where exactly are we" ] do
                  Expect.equal (said taken question) "You are at Cliff Foot." question

              Expect.isNone (ask taken "Where are we, and what jobs do we have?").Rest "both by code"
              isLeft taken "where are we going?"
          }

          test "a rest that leans on what was asked before goes whole to the DM" {
              isLeft taken "where did we last see Netta, and is she kind?"

              // Without its noun the rest says nothing.
              isLeft taken "what jobs do we have, and how many does the smith have?"
              isLeft taken "who have we met, and what about the wolf?"
          } ]
