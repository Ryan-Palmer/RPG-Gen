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

/// The rules know what code paid, as in play.
let internal paidContext (settled: JobPaid.Settled) (context: Decide.Context) : Decide.Context =
    { context with
        Denials = context.Denials |> Option.map (fun denials -> { denials with CodePaid = settled.Paid }) }

/// The answer as play takes it: code pays the jobs it ends, then the rules judge it. The next page, and what they refused.
let internal playTold told pages said ops =
    let world = Evolve.ofPages pages
    let settled = JobPaid.settle world (JobPayment.terms pages) Set.empty said told false ops
    let context = paidContext settled (context pages said)
    let _, events, rejected = Decide.applyOps context world settled.Ops

    { ArcTests.blank with
        Number = pages.Length + 1
        Input = said
        Beat = $"{said} Wend and Orla look on."
        Events = events },
    rejected

let internal play pages said ops = playTold "" pages said ops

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
        [ test "a job that ends with its asker away is settled by coin over its pay, and by nothing else" {
              let start = both Small
              let sum = sumOf Small

              let away =
                  { ArcTests.blank with
                      Number = 2
                      Events = [ CharacterMoved(wend, LocationId "ledge-cave") ] }

              let owedAfter ops =
                  let page, _ = play [ start; away ] "We did the potter's job." (ending first :: ops)
                  owed [ start; away; page ]

              Expect.equal (owedAfter [ ChangeGold(wend, -(sum + 3)); gold (sum + 3) ]) 0 "a haggled sum"
              Expect.equal (owedAfter [ gold (sum + 3) ]) sum "a gift, or coin from nobody"

              Expect.equal
                  (owedAfter [ ChangeGold(wend, -(sum + 3)); ChangeGold(pell, sum + 3); gold (sum + 3) ])
                  sum
                  "their coin went to another"

              Expect.equal (owedAfter []) sum "nothing paid"
              Expect.equal (owedAfter [ gold sum ]) sum "code takes the sum itself back, to promise it"
              Expect.equal (owedAfter [ ChangeGold(pell, -(sum + 3)); gold (sum + 3) ]) sum "another's coin"
          }

          test "a job is paid once, and in all what it promised (evening 7, pages 18 and 19)" {
              let start = town [ jobOf "h1" wend Small first ]
              let sum = sumOf Small

              let away =
                  { ArcTests.blank with
                      Number = 2
                      Events = [ CharacterMoved(wend, LocationId "ledge-cave") ] }

              let pages = [ start; away ]

              // The page tells that Wend pays, and the log has him elsewhere. The whole sum to each, from somebody who is not here.
              let report = "We go back to Wend with the news. Now, the gold?"
              let told = "Wend sighs with relief and hands over the promised gold."

              let elsewhere =
                  { away with
                      Events =
                          away.Events
                          @ [ CharacterCreated
                                  { world.Characters[miraId] with
                                      Id = CharacterId "the-breakers"
                                      Name = "The Breakers"
                                      Kind = NonPlayer
                                      Location = LocationId "ledge-cave"
                                      Purse = 0 } ] }

              let each = [ gold sum; ChangeGold(bramId, sum) ]

              for pages, ops in
                  [ pages, each
                    [ start; elsewhere ], ChangeGold(CharacterId "the-breakers", -sum) :: each
                    pages, shares sum ] do
                  let page, _ = playTold told pages report (ending first :: ops)
                  Expect.equal (coin page) sum $"one sum, shared: %A{ops}"
                  Expect.equal (owed (pages @ [ page ])) 0 "and nothing more is owed"

              let page, _ = playTold told pages report [ ending first ]
              Expect.equal (coin page, owed (pages @ [ page ])) (0, sum) "no coin written: he owes it"

              // Before the report, coin that neither the words nor the page speak of, though somebody here is named.
              let early said =
                  let page, _ =
                      playTold "Orla watches as he signs." pages said [ UpdateQuest(first, "He has signed."); gold sum ]

                  coin page

              Expect.equal (early "I dig beside Orla for the first turn, and she asks him to sign.") 0 "nobody gave it"
              Expect.equal (early "Orla pays me for the red bowl.") sum "the words say whose it is"
          }

          test "two jobs that end on one page are both paid, whatever the answer writes" {
              for pay in [ Small; Fair ] do
                  let start = both pay
                  let one, two = sumOf Small, sumOf pay

                  for written in [ []; shares one @ shares two; shares (one + two) ] do
                      let paid, rejected = play [ start ] "We did both." (ending first :: ending second :: written)
                      Expect.isEmpty rejected $"%A{written}"
                      Expect.equal (coin paid) (one + two) $"{pay}, %A{written}"
                      Expect.equal (owed [ start; paid ]) 0 "and nothing is owed"
          }

          test "coin that the party finds on the page that ends the job is theirs beside the pay (#612)" {
              let start = town [ jobOf "h1" wend Fair first ]
              let sum = sumOf Fair
              let body = "I search the dead man's pockets, then tell Wend that it is done."

              let ring =
                  CreateItem
                      { Name = "Silver Ring"
                        Description = "Thin and worn."
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some 5
                        Destination = Destination "mira"
                        Quantity = 1 }

              let total said told written =
                  let paid, _ = playTold told [ start ] said (ending first :: written)
                  Expect.equal (owed [ start; paid ]) 0 "nothing is owed"
                  coin paid

              for said in
                  [ body
                    "I looted the bandit and went back to Wend."
                    "I check his pockets and tell Wend it is done."
                    "I unlock the chest and tell Wend it is done."
                    "We take the gold from the chest and tell Wend it is done."
                    "Mira opens the chest. Then: \"It is done, Wend.\""
                    "We take the coins from the bodies and tell Wend that it is done." ] do
                  Expect.equal (total said "" [ gold 40 ]) (sum + 40) $"found, no pay written: {said}"
                  Expect.equal (total said "" (gold 40 :: shares sum)) (sum + 40) $"both written: {said}"
                  Expect.equal (total said "" [ gold sum ]) sum $"only the pay: {said}"
                  Expect.equal (total said "" [ gold 40; ring ]) (sum + 40) $"a ring as well: {said}"

                  Expect.equal
                      (total said "There are 40 gold coins, and Wend pays them." [ gold (sum + 40) ])
                      (sum + 40)
                      $"in one sum: {said}"

              Expect.equal
                  (total body $"There are {2 * sum} gold in the purse. Wend pays the {sum} gold." [ gold (2 * sum) ])
                  (3 * sum)
                  "twice the pay is found, and the pay is told beside it"

              // Another job of the same pay takes nothing from it.
              for start, quest in
                  [ [ town [ jobOf "h1" wend Fair first; jobOf "h2" wend Fair second ] ], first
                    [ town [ jobOf "h1" wend Fair first; jobOf "h2" orla Fair second ] ], first
                    (let start = town [ jobOf "h1" wend Fair first; jobOf "h2" orla Fair second ]
                     [ start; fst (play [ start ] "We did the first." [ ending first ]) ]),
                    second ] do
                  for loot in [ 5; 40 ] do
                      let paid, _ = play start body [ ending quest; gold loot ]
                      Expect.equal (coin paid) (sum + loot) $"beside another job: {loot}"

              // Nor does a job that is over, with its asker standing by.
              let over = [ start; fst (play [ start ] "It is done." [ ending first ]) ]
              Expect.equal (coin (fst (play over "I search the chest." [ gold 40 ]))) 40 "after the job"
              Expect.equal (coin (fst (play over "I search the chest." [ gold sum ]))) 0 "but the pay is not paid again"

              // Nobody looked for coin: another sum is the answer's idea of the pay.
              for said in
                  [ "It is done, Wend."
                    "I put the coin chest down in front of Wend. \"It is done.\""
                    "We tell Wend it is done and collect our gold."
                    "We hand it over and take the gold."
                    "We search for Wend and tell her that it is done."
                    "\"The search is over, Wend.\""
                    "I open the purse Wend gives me and count it."
                    "I hand Wend the loot."
                    "I take our gold from the chest Wend holds out."
                    "I tell Wend that I had to break the lock of the chest." ] do
                  Expect.equal (total said "" [ gold 40 ]) sum $"no more than the pay: {said}"
          }

          test "the pay in rounded shares is not kept beside code's when the words look for coin (#612)" {
              let start = town [ jobOf "h1" wend Fair first ]
              let sum = sumOf Fair
              let said = "I search the body, then tell Wend that it is done."
              // One less than the sum, in two like shares.
              let near = [ gold ((sum - 1) / 2); ChangeGold(bramId, (sum - 1) / 2) ]
              let paid, _ = play [ start ] said (ending first :: near)
              Expect.equal (sum % 2) 1 "the sum is odd"
              Expect.equal (coin paid) sum "the pay once"

              let both, _ = play [ start ] said (ending first :: gold 40 :: near)
              Expect.equal (coin both) (sum + 40) "and what they found"
          }

          test "a find of twice the pay, with only the pay told, leaves the pay owed (#612)" {
              let start = town [ jobOf "h1" wend Fair first ]
              let sum = sumOf Fair

              let paid, _ =
                  playTold
                      $"Wend pays the {sum} gold."
                      [ start ]
                      "I search the body, then tell Wend that it is done."
                      [ ending first; gold (2 * sum) ]

              Expect.equal (coin paid + owed [ start; paid ]) (3 * sum) "the find and the pay"
          }

          test "words that look for coin, and words that do not (#612)" {
              for said in
                  [ "I check the bodies for coin."
                    "Mira looks over the corpses for valuables."
                    "I open the old iron-bound chest."
                    "I open the dead man's chest."
                    "We open the sarcophagus."
                    "Bram forces open the heavy stone coffin."
                    "I unlock the chest." ] do
                  Expect.isTrue (JobCoin.isSearching said) said

              for said in
                  [ "I check the bodies for signs of life."
                    "I check on Wend."
                    "I open the door of the crypt."
                    "We open the tomb gate and call for Wend."
                    "I look at the sarcophagus."
                    "I break the arrow in Bram's chest."
                    "I force the splinter out of his chest."
                    "I open the letter on the chest."
                    "I put the iron-bound chest down in front of Wend."
                    "I check the door for traps." ] do
                  Expect.isFalse (JobCoin.isSearching said) said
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

          test "coin out of a shop's till near an open job is the shopkeeper's to give" {
              let start = town [ hook "a" wend Fair (Some first) ]

              let shop: Shop =
                  { Stock = Map.empty
                    Goods = []
                    Till = 80
                    Mood = Plain
                    Haggled = None }

              let keeps =
                  { start with
                      Events = start.Events @ [ ShopSet(pell, shop) ] }

              let given =
                  { ArcTests.blank with
                      Number = 2
                      Input = "Mira talks with them."
                      Beat = "Wend looks on while the innkeeper gives Mira two gold."
                      Events = [ ShopSet(pell, { shop with Till = 78 }); GoldChanged(miraId, 2) ] }

              Expect.equal (JobPayment.terms [ keeps; given ]).Head.Given 0 "not Wend's"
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
