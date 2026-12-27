/// Whose coin it is when jobs meet each other or other income (#334, docs/design/jobs-in-play.md section 4u), on the
/// fixture story: Wend and Orla each have a job for Mira and Bram, Pell keeps the inn, and the compass is the main quest.
module RPGGen.Core.Tests.JobCoinTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let internal miraId, bramId = CharacterId "mira", CharacterId "bram"
let internal wend, orla, pell = CharacterId "wend", CharacterId "orla", CharacterId "pell"
let internal first, second, main = QuestId "the-stamp", QuestId "the-key", QuestId "the-compass"

let internal someone who name look =
    { world.Characters[miraId] with
        Id = who
        Name = name
        Kind = NonPlayer
        Concept = look
        Visual = look
        Description = look
        Attitude = Indifferent }

let internal hook key who pay quest : Hook =
    { Key = HookKey key
      Title = key
      Goal = $"Do what {Id.character who} asks."
      Holder = ContactPerson who
      Pay = pay
      Taken = quest |> Option.map (fun quest -> quest, 1)
      Place =
        Some
            { At = world.PartyLocation
              Why = "They need it."
              Done = "it is done"
              Wants = []
              Really = "Nothing."
              Against = pell
              Stood = true
              Doubted = false
              Told = true
              Carried = None
              Fetch = None
              Thing = None
              Shown = ""
              InView = false } }

let internal shield: Item =
    { (world.Items.Values |> Seq.head) with
        Id = ItemId "shield"
        Name = "Shield"
        Kind = Armor "shield"
        Holder = HeldBy miraId }

let internal started quest : Event =
    QuestStarted
        { Id = quest
          Title = Id.quest quest
          Goal = "Do it."
          Notes = []
          Status = Active }

/// Page 1 of a story in which these jobs were taken there.
let internal town (hooks: Hook list) : Page =
    { ArcTests.blank with
        Number = 1
        Events =
            setupEvents
            @ [ CharacterCreated(someone wend "Wend" "a potter")
                CharacterCreated(someone orla "Orla" "a weaver with red hands")
                CharacterCreated(someone pell "Pell" "an innkeeper, broad and slow")
                CharacterCreated(someone (CharacterId "nan") "Nan" "the ladder hand, an old woman")
                ItemCreated shield
                GoldChanged(pell, 100)
                started main
                HooksSeeded(world.PartyLocation, 0, hooks |> List.map (fun hook -> { hook with Taken = None })) ]
            @ (hooks
               |> List.collect (fun hook ->
                   match hook.Taken with
                   | Some(quest, number) -> [ started quest; HookTaken(hook.Key, quest, number) ]
                   | None -> [])) }

let internal jobOf key who pay quest = hook key who pay (Some quest)
let internal both pay = town [ jobOf "h1" wend Small first; jobOf "h2" orla pay second ]
let internal sumOf pay = SideQuests.gold (Evolve.ofPages [ both pay ]) pay
let internal gold amount = ChangeGold(miraId, amount)
let internal shares sum = [ gold (sum - sum / 2); ChangeGold(bramId, sum / 2) ]
let internal ending quest = CompleteQuest(quest, "done")
let internal sold = TransferItem(shield.Id, Destination "wend")

let internal context pages said : Decide.Context =
    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      Denials =
        Some
            { Denials.ofPage (Evolve.ofPages pages) [] with
                Said = said
                Jobs = JobPayment.terms pages }
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

/// The answer as play takes it: code pays the jobs it ends, then the rules judge it. The next page, and what they refused.
let internal play pages said ops =
    let world = Evolve.ofPages pages
    let settled = JobPaid.settle world (JobPayment.terms pages) Set.empty said false ops
    let _, events, rejected = Decide.applyOps (context pages said) world settled.Ops

    { ArcTests.blank with
        Number = pages.Length + 1
        Input = said
        Beat = $"{said} Wend and Orla look on."
        Events = events },
    rejected

let internal coin (page: Page) =
    Evolve.pageEvents page
    |> List.sumBy (function
        | GoldChanged(who, gold) when who = miraId || who = bramId -> gold
        | _ -> 0)

let internal owed pages =
    JobPayment.after pages
    |> List.sumBy (function
        | PromiseMade promise -> promise.Amount
        | _ -> 0)

[<Tests>]
let tests =
    testList
        "whose coin it is (#334)"
        [ test "two jobs that end on one page are both paid, whatever the answer writes" {
              for pay in [ Small; Fair ] do
                  let start = both pay
                  let one, two = sumOf Small, sumOf pay

                  for written in [ []; shares one @ shares two; shares (one + two) ] do
                      let paid, rejected = play [ start ] "We did both." (ending first :: ending second :: written)
                      Expect.isEmpty rejected $"%A{written}"
                      Expect.equal (coin paid) (one + two) $"{pay}, %A{written}"
                      Expect.equal (owed [ start; paid ]) 0 "and nothing is owed"
          }

          test "the pay that the answer writes is never beside code's, whatever else is on the page that ends the job" {
              let start = town [ jobOf "h1" wend Fair first ]
              let sum = sumOf Fair

              for said, ops in
                  [ "Mira nods to the innkeeper. It is done.", shares sum
                    "Mira tells Pell that it is done.", [ gold sum; ChangeGold(bramId, sum) ]
                    "It is all done.", ending main :: shares sum
                    "It is done, and will you buy this shield?", sold :: shares sum ] do
                  let paid, rejected = play [ start ] said (ending first :: ops)
                  Expect.isEmpty rejected said
                  Expect.equal (coin paid) sum said
                  Expect.equal (owed [ start; paid ]) 0 said

              // Wend is away, and still owes it all.
              let away =
                  { start with
                      Events = start.Events @ [ CharacterMoved(wend, LocationId "ledge-cave") ] }

              for said in [ "It is done."; "Mira tells the innkeeper that it is done." ] do
                  let ended, _ = play [ away ] said (ending first :: shares sum)
                  Expect.equal (coin ended + owed [ away; ended ]) sum $"away: {said}"

              // One asker here and one away: she is paid, and he still owes his.
              let two =
                  let page = both Fair

                  { page with
                      Events = page.Events @ [ CharacterMoved(wend, LocationId "ledge-cave") ] }

              let small = sumOf Small

              let ended, _ = play [ two ] "We did both." (ending first :: ending second :: shares small @ shares sum)

              Expect.equal (coin ended) sum "Orla's pay alone"
              Expect.equal (owed [ two; ended ]) small "and Wend's promise"

              let gift, _ = play [ start ] "It is done. Mira asks Pell for a coin." (ending first :: shares 3)
              Expect.equal (coin gift) (sum + 3) "a small gift of somebody named stands"
          }

          test "nor does it matter which asker the player names, or that their purses are written" {
              let start = both Fair
              let one, two = sumOf Small, sumOf Fair

              let start =
                  { start with
                      Events = start.Events @ [ GoldChanged(wend, 100); GoldChanged(orla, 100) ] }

              let written = ChangeGold(wend, -one) :: ChangeGold(orla, -two) :: shares one @ shares two

              for said in [ "Orla, it is all done."; "Wend, it is all done."; "It is all done." ] do
                  let paid, rejected = play [ start ] said (ending first :: ending second :: written)
                  Expect.isEmpty rejected said
                  Expect.equal (coin paid) (one + two) said
          }

          test "a job's pay is no early pay of another of the same sum" {
              let start = both Small
              let sum = sumOf Small
              let paid, rejected = play [ start ] "Wend, it is done." (ending first :: shares sum)
              Expect.isEmpty rejected "the shares stand"
              Expect.equal (coin paid) sum "paid once"
              Expect.equal (owed [ start; paid ]) 0 "and settled"

              match JobPayment.terms [ start; paid ] with
              | [ open' ] -> Expect.equal (open'.Asker, open'.Given) (orla, 0) "Orla has given nothing yet"
              | other -> failtest $"%A{other}"

              let last, _ = play [ start; paid ] "Orla, that is done too." (ending second :: shares sum)
              Expect.equal (coin last) sum "so she pays it all"
          }

          test "a sale on the page that ends the job keeps its price" {
              let start = town [ jobOf "h1" wend Small first ]
              let sum = sumOf Small

              for written in [ []; shares sum ] do
                  let ops = sold :: gold 9 :: ending first :: written
                  let paid, rejected = play [ start ] "Wend, it is done. Will you buy this shield?" ops
                  Expect.isEmpty rejected $"%A{written}"
                  Expect.equal (coin paid) (sum + 9) $"the pay and the price, %A{written}"
                  Expect.equal (owed [ start; paid ]) 0 "nothing owed"

              // Before the job is done, her price is no part of its pay.
              let early, _ = play [ start ] "Wend, will you buy this shield?" [ sold; gold 9 ]
              Expect.equal (coin early) 9 "a sale"
              Expect.equal (JobPayment.terms [ start; early ]).Head.Given 0 "not the job's"
          }

          test "a part of the pay counts once, where the page says whose it is" {
              let start = both Small

              let given beat =
                  let part =
                      { ArcTests.blank with
                          Number = 2
                          Beat = beat
                          Events = [ GoldChanged(miraId, 2) ] }

                  JobPayment.terms [ start; part ] |> List.map _.Given

              Expect.equal (given "Wend counts out a part.") [ 2; 0 ] "Wend's"
              Expect.equal (given "Wend counts out a part, and Orla looks on.") [ 0; 0 ] "nobody can tell"
          }

          test "a main quest's reward stands beside a job, ended or open" {
              let start = town [ jobOf "h1" wend Small first ]
              let sum = sumOf Small

              let paid, rejected = play [ start ] "It is all done." (ending first :: ending main :: shares 40)
              Expect.isEmpty rejected "both end"
              Expect.equal (coin paid) (sum + 40) "both pay"

              let reward, rejected = play [ start ] "The compass is found." (ending main :: shares sum)
              Expect.isEmpty rejected "of the very sum of the open job"
              Expect.equal (coin reward) sum "the reward"
              Expect.equal (JobPayment.terms [ start; reward ]).Head.Given 0 "Wend has paid nothing of theirs"
          }

          test "coin from somebody else near an open job is theirs to give" {
              let start = town [ jobOf "h1" wend Small first ]
              let sum = sumOf Small

              for said, ops in
                  [ "Mira asks the innkeeper for a loan.", shares sum
                    "Mira asks for a loan.", ChangeGold(pell, -sum) :: shares sum ] do
                  let given, rejected = play [ start ] said ops
                  Expect.isEmpty rejected said
                  Expect.equal (coin given) sum said
                  Expect.equal (JobPayment.terms [ start; given ]).Head.Given 0 $"{said}: not Wend's"

              let early, _ = play [ start ] "Mira asks Wend for the pay." (shares sum)
              Expect.equal (coin early) 0 "Wend still pays nothing before it is done"

              let offered =
                  town
                      [ { hook "h1" wend Small None with
                            Place =
                                (hook "h1" wend Small None).Place
                                |> Option.map (fun place -> { place with Told = false }) } ]

              let given, _ = play [ offered ] "Mira sings for the whole room." (shares sum)
              Expect.equal (coin given) sum "a job that nobody has told of holds nothing back"
          }

          test "after a paid job, somebody named by their trade may give something" {
              let start = town [ jobOf "h1" wend Small first ]
              let sum = sumOf Small
              let paid, _ = play [ start ] "Wend, it is done." [ ending first ]
              let pages = [ start; paid ]

              for said in [ "Mira asks the innkeeper whether it was worth something."; "Mira turns to Pell." ] do
                  let gift, rejected = play pages said (shares 3)
                  Expect.isEmpty rejected said
                  Expect.equal (coin gift) 3 said

              for said in
                  [ "Mira asks for the pay."
                    "Mira asks the potter for the pay."
                    "That trade of an innkeeper is a hard one. Mira asks for the pay."
                    "Mira holds out the other hand and asks for the pay."
                    "Mira asks Wend for the pay, and nods to the innkeeper." ] do
                  let again, _ = play pages said (shares sum)
                  Expect.equal (coin again) 0 said
          } ]
