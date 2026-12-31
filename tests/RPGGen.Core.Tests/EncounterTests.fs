/// The encounter budget for new Hostile creatures (#134): SRD High budget per character, summed over the party; one
/// foe over it a chapter.
module RPGGen.Core.Tests.EncounterTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private budgetCtx budget : Decide.Context = { ctx [ 4 ] with Budget = budget }

let private hostile name statBlock : Op =
    CreateCharacter
        { Name = name
          Pronouns = None
          Concept = name
          Visual = name
          Description = name
          StatBlock = statBlock
          Attitude = Hostile
          Place = Place "here"
          Carrying = [] }

/// How an arrival broke the budget: the budget, the foes' XP already there, its own XP.
let private overBy budget spent xp : Encounter.Over =
    { Budget = budget
      Spent = spent
      Xp = xp }

let private errorsOf (budget: Decide.Budget) (current: World) (op: Op) =
    match Decide.decide (budgetCtx budget) current op with
    | Ok _ -> []
    | Error errors -> errors

let private page number requested events : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = requested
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

/// What the rules make of a Hostile arrival: the stat block it comes with, or None when it is refused.
let private comesAs (budget: Decide.Budget) (current: World) (statBlock: string) =
    match Decide.decide (budgetCtx budget) current (hostile "The Thing" (Some statBlock)) with
    | Ok events ->
        events
        |> List.tryPick (function
            | CharacterCreated made -> made.StatBlock
            | _ -> None)
    | Error _ -> None

/// A page on which `ops` are decided (all accepted) against the story so far.
let private played (pages: Page list) (ops: Op list) =
    let before = pages |> List.fold (fun current page -> Evolve.fold current page.Events) Evolve.empty
    let _, events, rejected = Decide.applyOps (budgetCtx Decide.Budget.Unchecked) before ops
    Expect.isEmpty rejected "the page's ops are accepted"
    pages @ [ page pages.Length ops events ]

[<Tests>]
let tests =
    testList
        "encounter budget"
        [ test "the High column of XP Budget per Character (SRD 5.2.1, Combat Encounter Difficulty)" {
              let high = [ 1..20 ] |> List.map (Srd.xpAward High)

              Expect.equal
                  high
                  [ 100
                    200
                    400
                    500
                    1100
                    1400
                    1700
                    2100
                    2600
                    3100
                    4100
                    4700
                    5400
                    6200
                    7800
                    9800
                    11700
                    14200
                    17200
                    22000 ]
                  "High budget per character, levels 1-20"
          }

          test "the party's budget sums each living PC's High budget at their own level" {
              Expect.equal (Encounter.budget High world) 200 "two level-1 PCs"

              let levelled = Evolve.fold world [ LevelGained(CharacterId "bram", 3, (bram' world).Hp) ]

              Expect.equal (Encounter.budget High levelled) (100 + 400) "levels 1 and 3"

              let fallen = Evolve.fold world [ LifeChanged(CharacterId "bram", Dead) ]
              Expect.equal (Encounter.budget High fallen) 100 "the dead are not counted"
          }

          test "a story's difficulty picks the tier (#154): gentle Low, normal Moderate, hard High; none is High" {
              Expect.equal (Encounter.tierFor (Some StoryDifficulty.Gentle)) Low "gentle"
              Expect.equal (Encounter.tierFor (Some StoryDifficulty.Normal)) Moderate "normal"
              Expect.equal (Encounter.tierFor (Some StoryDifficulty.Hard)) High "hard"
              Expect.equal (Encounter.tierFor None) High "a story without one: the rule before #154"
              Expect.equal Encounter.defaultTier High "the default"
          }

          test "at each tier, the chapter's one boss may take the foes up to 1.5 times that tier's budget, no further" {
              // Two level-1 PCs with a scout (100 XP) already Hostile there. Each arrival: whether it fits the
              // tier's budget, may come only as the chapter's one boss (within 1.5x), or is refused either way.
              let scouted =
                  [ hostile "Scout" (Some "scout") ]
                  |> Decide.applyOps (budgetCtx Decide.Budget.Unchecked) world
                  |> fun (after, _, rejected) ->
                      Expect.isEmpty rejected "the scout is there"
                      after

              let fits, boss, refused = "fits", "boss", "refused"

              for difficulty, budget, expected in
                  [ StoryDifficulty.Gentle, 100, [ "wolf", boss; "scout", refused; "brown-bear", refused ]
                    StoryDifficulty.Normal, 150, [ "wolf", fits; "scout", boss; "brown-bear", refused ]
                    StoryDifficulty.Hard, 200, [ "scout", fits; "brown-bear", boss; "bandit-captain", refused ] ] do
                  let tier = Encounter.tierFor (Some difficulty)
                  Expect.equal (Encounter.budget tier world) budget $"{difficulty}: two level-1 PCs"

                  for key, outcome in expected do
                      let arrival = hostile key (Some key)
                      let strict = errorsOf (Decide.Budget.Strict tier) scouted arrival
                      let oneOver = errorsOf (Decide.Budget.OneOver tier) scouted arrival

                      let came =
                          [ Decide.Budget.Strict tier; Decide.Budget.OneOver tier ]
                          |> List.map (fun budget -> comesAs budget scouted key)

                      let got =
                          match came with
                          | [ Some one; Some other ] when one = key && other = key -> fits
                          | [ _; Some other ] when other = key -> boss
                          | _ -> refused

                      Expect.equal got outcome $"{difficulty}: a {key} with the scout"

                      // One that is too strong even alone comes weaker instead, and then there is no text.
                      if outcome <> fits && not strict.IsEmpty then
                          Expect.stringContains
                              strict[0]
                              $"may total {budget} XP"
                              $"{difficulty}: names the tier's budget"

                      if outcome = refused && not oneOver.IsEmpty then
                          Expect.stringContains
                              oneOver[2]
                              $"to {Encounter.ceiling budget} XP at most"
                              $"{difficulty}: names 1.5x the tier's budget"
          }

          test "the tier is a parameter of the budget and the check" {
              Expect.equal (Encounter.budget Low world) 100 "Low: 50 a level-1 PC"
              Expect.equal (Encounter.budget Moderate world) 150 "Moderate: 75 a level-1 PC"

              // A brown bear (200 XP) fits High's 200; it is over Moderate's 150 but within its 225 ceiling, and over
              // Low's 100 and its 150 ceiling.
              let bear = hostile "Brown Bear" (Some "brown-bear")
              Expect.isEmpty (errorsOf (Decide.Budget.Strict High) world bear) "High"

              Expect.equal
                  (comesAs (Decide.Budget.Strict Moderate) world "brown-bear")
                  (Some "wolf")
                  "too strong for Moderate"

              Expect.isEmpty (errorsOf (Decide.Budget.OneOver Moderate) world bear) "within Moderate's 225 ceiling"

              Expect.equal
                  (comesAs (Decide.Budget.OneOver Low) world "brown-bear")
                  (Some "wolf")
                  "over Low's 150 ceiling"
          }

          test
              "a bandit captain (450 XP) against two level-1 PCs is over; the refusal names the budget and smaller foes" {
              let captain = Encounter.Created("Hooded Watchman", "bandit-captain")
              let errors = Encounter.refusal false captain (overBy 200 0 450)
              Expect.stringContains errors[0] "may total 200 XP" "the budget"
              Expect.stringContains errors[0] "this one is 450 XP" "its XP"
              Expect.stringContains errors[1] "fits in 200 XP" "what is left"
              Expect.stringContains errors[1] "brown-bear (200 XP)" "the strongest that fits"
              Expect.stringContains errors[1] "bandit (25 XP)" "a bandit fits"
              Expect.isFalse (errors[1].Contains "ogre") "an ogre does not"
              Expect.stringContains errors[2] "its one foe over the budget" "the chapter's allowance is used"
          }

          test "the refusal names what is left and each way out, at each tier and limit (#169)" {
              // A bandit captain (450 XP) against two level-1 PCs at each tier: under OneOver what is left runs to the
              // boss cap (1.5x), under Strict to the budget. The kin block (bandit) comes first, then the strongest.
              let captain = Encounter.Created("Hooded Figure", "bandit-captain")

              for tier, budget, oneOverOffer, strictOffer in
                  [ Low,
                    100,
                    "scout (100 XP), goblin-warrior (50 XP), priest-acolyte (50 XP)",
                    "scout (100 XP), goblin-warrior (50 XP), priest-acolyte (50 XP)"
                    Moderate,
                    150,
                    "brown-bear (200 XP), scout (100 XP), goblin-warrior (50 XP)",
                    "scout (100 XP), goblin-warrior (50 XP), priest-acolyte (50 XP)"
                    High,
                    200,
                    "brown-bear (200 XP), scout (100 XP), goblin-warrior (50 XP)",
                    "brown-bear (200 XP), scout (100 XP), goblin-warrior (50 XP)" ] do
                  let over = overBy budget 0 450

                  let ceiling = Encounter.ceiling budget

                  for oneOver, left, offer in [ true, ceiling, oneOverOffer; false, budget, strictOffer ] do
                      let lines = Encounter.refusal oneOver captain over
                      let label = $"{tier}, oneOver {oneOver}"

                      Expect.equal
                          lines[0]
                          $"over the encounter budget: the party's Hostile foes in one place may total {budget} XP, 0 XP are there already, and this one is 450 XP"
                          $"{label}: the first line is fixed"

                      Expect.equal
                          lines[1]
                          $"Hooded Figure cannot come Hostile as bandit-captain (450 XP): {left} XP are left for Hostile foes here, so the same op is refused again. Fix it one of three ways: (1) keep StatBlock bandit-captain and set Attitude to Indifferent; or (2) keep Attitude Hostile and set StatBlock to one that fits in {left} XP: bandit (25 XP), {offer}; or (3) leave Hooded Figure out, and then the beat must not show them"
                          $"{label}: what is left and the ways out"

                      Expect.equal
                          lines[2]
                          (if oneOver then
                               $"the chapter's one foe over the budget may take the foes here to {ceiling} XP at most, and with Hooded Figure they would total 450 XP"
                           else
                               $"this chapter has already had its one foe over the budget, so the foes here may total {budget} XP at most")
                          $"{label}: the limit"

                      Expect.equal
                          (comesAs
                              (if oneOver then Decide.Budget.OneOver tier else Decide.Budget.Strict tier)
                              world
                              "bandit-captain")
                          (Some "scout")
                          $"{label}: Decide has a weaker one come"
          }

          test "the refusal with nothing left offers no stat block; foes already over the budget close the place (#169)" {
              let cutpurse = Encounter.Created("Cutpurse", "bandit")

              // Strict, the budget spent: nothing fits.
              let spent = Encounter.refusal false cutpurse { Budget = 200; Spent = 200; Xp = 25 }

              Expect.equal
                  spent[1]
                  "Cutpurse cannot come Hostile as bandit (25 XP): 0 XP are left for Hostile foes here, so the same op is refused again. Fix it one of two ways: (1) keep StatBlock bandit and set Attitude to Indifferent; or (2) leave Cutpurse out, and then the beat must not show them"
                  "two ways out"

              // OneOver, but the foes there are already over the budget: the allowance cannot help.
              let crowded = Encounter.refusal true cutpurse { Budget = 200; Spent = 250; Xp = 25 }
              Expect.stringContains crowded[1] "0 XP are left" "nothing is left"

              Expect.equal
                  crowded[2]
                  "the foes here are already over the budget of 200 XP, so no Hostile foe may join them"
                  "the place is closed"

              // Partly spent under OneOver: left runs to the ceiling.
              let partly =
                  Encounter.refusal
                      true
                      (Encounter.Created("Thug", "bandit-captain"))
                      { Budget = 200; Spent = 25; Xp = 450 }

              Expect.stringContains partly[1] "275 XP are left" "300 - 25"

              Expect.stringContains
                  partly[1]
                  "fits in 275 XP: bandit (25 XP), brown-bear (200 XP)"
                  "kin, then the strongest"

              Expect.stringContains partly[2] "they would total 475 XP" "25 + 450"
          }

          test "a refused turn to Hostile names what is left and keeps them as they are (#169)" {
              let lines =
                  Encounter.refusal false (Encounter.Turned("Ogre", Indifferent)) { Budget = 200; Spent = 50; Xp = 450 }

              Expect.equal
                  lines[1]
                  "Ogre cannot turn Hostile (450 XP): 150 XP are left for Hostile foes here, so the same op is refused again. Leave Ogre Indifferent: a fight with them is the party's choice"
                  "the advice"
          }

          test "a foe too strong for the party comes with the strongest weaker block that fits, as the story tells it" {
              let strict = Decide.Budget.Strict Moderate

              let made pronouns block =
                  let op =
                      match hostile "the Drowned Thing" (Some block) with
                      | CreateCharacter spec -> CreateCharacter { spec with Pronouns = pronouns }
                      | other -> other

                  let after, _, rejected = Decide.applyOps (budgetCtx strict) world [ op ]
                  Expect.isEmpty rejected "nothing is refused"
                  after.Characters.Values |> Seq.find (fun person -> person.Name = "the Drowned Thing")

              let thing = made None "ogre"
              Expect.equal thing.StatBlock (Some "wolf") "a monster stays a monster"

              Expect.equal
                  (thing.Attitude, thing.Visual)
                  (Hostile, "the Drowned Thing")
                  "its look and its will are the story's"

              Expect.equal (made (Some Pronouns.He) "ogre").StatBlock (Some "scout") "he is a person"
              Expect.equal (made (Some Pronouns.It) "bandit-captain").StatBlock (Some "scout") "a captain always is"

              Expect.equal
                  (comesAs (Decide.Budget.OneOver Moderate) world "ogre")
                  (Some "brown-bear")
                  "as the chapter's one foe over"

              Expect.equal (comesAs Decide.Budget.Unchecked world "ogre") (Some "ogre") "setup is not checked"
          }

          test "one that comes weaker is the chapter's one foe over the budget only when its new block is over it" {
              let after budget =
                  let _, events, rejected =
                      Decide.applyOps (budgetCtx budget) world [ hostile "the Drowned Thing" (Some "ogre") ]

                  Expect.isEmpty rejected "it comes"

                  Decide.budgetFor
                      Moderate
                      [ page 0 [] setupEvents; page 1 [ hostile "the Drowned Thing" (Some "ogre") ] events ]

              Expect.isTrue
                  (after (Decide.Budget.OneOver Moderate)).IsStrict
                  "a bear, 200 XP of 150: the allowance is used"

              Expect.isTrue (after (Decide.Budget.Strict Moderate)).IsOneOver "a wolf, 50 XP: it is not"
          }

          test "one too many is refused as before, and so is one too strong where nothing weaker fits" {
              let strict = Decide.Budget.Strict High

              let beside foes =
                  let after, _, rejected =
                      foes
                      |> List.map (fun key -> hostile key (Some key))
                      |> Decide.applyOps (budgetCtx Decide.Budget.Unchecked) world

                  Expect.isEmpty rejected "they are there"
                  after

              Expect.equal (comesAs strict (beside [ "brown-bear" ]) "brown-bear") None "a second bear"
              Expect.equal (comesAs strict (beside [ "scout"; "wolf" ]) "scout") None "a scout too many"
              Expect.equal (comesAs strict (beside [ "scout" ]) "bandit-captain") (Some "scout") "what is left counts"
              Expect.equal (comesAs strict (beside [ "scout"; "wolf" ]) "bandit-captain") (Some "bandit") "and less"
              Expect.equal (comesAs strict (beside [ "brown-bear" ]) "bandit-captain") None "nothing left"
          }

          test "under budget, not Hostile, or unchecked: accepted" {
              Expect.isEmpty
                  (errorsOf (Decide.Budget.Strict High) world (hostile "Cutpurse" (Some "bandit")))
                  "a bandit"

              Expect.isEmpty
                  (errorsOf (Decide.Budget.Strict High) world (npc "Captain Vell" (Some "bandit-captain")))
                  "an Indifferent captain"

              Expect.isEmpty
                  (errorsOf Decide.Budget.Unchecked world (hostile "Captain Vell" (Some "bandit-captain")))
                  "setup is not checked"
          }

          test "foes already there count; down and dead ones do not" {
              let bears =
                  [ hostile "Brown Bear" (Some "brown-bear") ]
                  |> Decide.applyOps (budgetCtx (Decide.Budget.Strict High)) world
                  |> fun (after, _, rejected) ->
                      Expect.isEmpty rejected "a bear fits"
                      after

              let errors = errorsOf (Decide.Budget.Strict High) bears (hostile "Cutpurse" (Some "bandit"))
              Expect.stringContains errors[0] "200 XP are there already" "the bear is counted"
              Expect.stringContains errors[1] "0 XP are left" "nothing is left"
              Expect.isFalse (errors[1].Contains "set StatBlock") "no stat block is offered"

              let bearId =
                  bears.Characters.Values |> Seq.find (fun character -> character.Name = "Brown Bear") |> _.Id

              let downed = Evolve.fold bears [ LifeChanged(bearId, Down) ]

              Expect.isEmpty
                  (errorsOf (Decide.Budget.Strict High) downed (hostile "Cutpurse" (Some "bandit")))
                  "a downed bear"
          }

          test "the chapter's one foe over the budget may go up to 1.5 times it, not above (Ryan, 10 Dec)" {
              Expect.equal (Encounter.ceiling 200) 300 "1.5 times 200"

              // A captain alone (450 XP) is over the 300 ceiling: never as he is, even as the chapter's first.
              Expect.equal
                  (comesAs (Decide.Budget.OneOver High) world "bandit-captain")
                  (Some "scout")
                  "a weaker one comes"

              let errors =
                  Encounter.refusal true (Encounter.Created("Hooded Watchman", "bandit-captain")) (overBy 200 0 450)

              Expect.stringContains errors[0] "may total 200 XP" "the budget"
              Expect.stringContains errors[1] "fits in 300 XP" "what is left, up to the ceiling"
              Expect.stringContains errors[1] "brown-bear (200 XP)" "the strongest that fits"
              Expect.stringContains errors[2] "to 300 XP at most" "the ceiling is named"
          }

          test "one foe over the budget a page: the first is allowed up to the ceiling, the second refused" {
              let bears, _, _ =
                  Decide.applyOps
                      (budgetCtx (Decide.Budget.Strict High))
                      world
                      [ hostile "Brown Bear" (Some "brown-bear") ]

              let _, events, rejected =
                  Decide.applyOps
                      (budgetCtx (Decide.Budget.OneOver High))
                      bears
                      [ hostile "Scout Vell" (Some "scout"); hostile "Scout Rusk" (Some "scout") ]

              Expect.equal
                  (events
                   |> List.choose (fun event ->
                       match event with
                       | CharacterCreated character -> Some character.Name
                       | _ -> None))
                  [ "Scout Vell" ]
                  "only the first comes: 200 + 100 = 300 XP, the ceiling"

              Expect.equal rejected.Length 1 "the second is refused"
          }

          test "turning Hostile is checked too, with its own advice; an attack is not" {
              let ogreWorld, _, _ = Decide.applyOps (ctx [ 4 ]) world [ npc "Ogre" (Some "ogre") ]

              let ogreId = ogreWorld.Characters.Values |> Seq.find (fun character -> character.Name = "Ogre") |> _.Id

              let errors = errorsOf (Decide.Budget.Strict High) ogreWorld (SetAttitude(ogreId, Hostile))
              Expect.stringContains errors[1] "Leave Ogre Indifferent" "keep them as they are"

              Expect.isNonEmpty
                  (errorsOf (Decide.Budget.OneOver High) ogreWorld (SetAttitude(ogreId, Hostile)))
                  "an ogre (450 XP) is over the ceiling"

              Expect.isEmpty
                  (errorsOf (Decide.Budget.Strict High) ogreWorld (SetAttitude(ogreId, Friendly)))
                  "not Hostile"

              let scoutWorld, _, _ =
                  Decide.applyOps
                      (ctx [ 4 ])
                      world
                      [ hostile "Brown Bear" (Some "brown-bear"); npc "Scout" (Some "scout") ]

              let scoutId =
                  scoutWorld.Characters.Values |> Seq.find (fun character -> character.Name = "Scout") |> _.Id

              Expect.isEmpty
                  (errorsOf (Decide.Budget.OneOver High) scoutWorld (SetAttitude(scoutId, Hostile)))
                  "a scout beside a bear: 300 XP, the allowance"

              Expect.isNonEmpty
                  (errorsOf (Decide.Budget.Strict High) scoutWorld (SetAttitude(scoutId, Hostile)))
                  "with the allowance used"
          }

          test "the allowance is used once a chapter, and a new chapter restores it" {
              let opening = [ page 0 [] setupEvents ]
              let captain = hostile "Captain Vell" (Some "bandit-captain")
              let withCaptain = played opening [ captain ]
              Expect.isFalse (Encounter.allowanceUsed High opening) "nothing yet"
              Expect.isTrue (Encounter.allowanceUsed High withCaptain) "the captain used it"

              Expect.equal
                  (Encounter.overBudgetArrivals High world (List.last withCaptain) |> List.map (fst >> _.Name))
                  [ "Captain Vell" ]
                  "the arrival is found on its page"

              // Pages 2-3 are quiet; page 4 climbs to the cave, a place the party has never stood in: chapter II.
              let quiet = played (played withCaptain []) []
              let cave = played quiet [ MoveParty(LocationId "ledge-cave") ]
              Expect.equal (Chapters.ofPages cave |> List.map _.First) [ 0; 4 ] "chapter II begins at the cave"
              Expect.isFalse (Encounter.allowanceUsed High cave) "a new chapter"
          }

          test "a Hostile foe moved in is an arrival: eight bandits from the cave cannot join eight here (#171)" {
              // Eight bandits (25 XP each) Hostile at the cave and eight here: 200 XP at each place, the budget.
              let cave = LocationId "ledge-cave"

              let bandits (place: string) =
                  [ "Ash"; "Birch"; "Cedar"; "Elm"; "Fir"; "Hazel"; "Oak"; "Yew" ]
                  |> List.map (fun name ->
                      match hostile $"{name} of {place}" (Some "bandit") with
                      | CreateCharacter spec -> CreateCharacter { spec with Place = Place place }
                      | other -> other)

              let gathered, _, rejected =
                  Decide.applyOps (budgetCtx (Decide.Budget.Strict High)) world (bandits "ledge-cave" @ bandits "here")

              Expect.isEmpty rejected $"200 XP at each place fits: {rejected}"

              let moves =
                  gathered.Characters.Values
                  |> Seq.filter (fun character -> character.Location = cave && character.Attitude = Hostile)
                  |> Seq.map (fun character -> MoveCharacter(character.Id, Place "here"))
                  |> Seq.toList

              Expect.equal moves.Length 8 "eight at the cave"

              let moved (budget: Decide.Budget) =
                  let after, events, rejected = Decide.applyOps (budgetCtx budget) gathered moves

                  let here = Encounter.foesAt after after.PartyLocation |> List.sumBy Encounter.xp

                  events.Length, rejected, here

              let strictMoves, strictRejected, strictHere = moved (Decide.Budget.Strict High)
              Expect.equal strictMoves 0 "Strict: none comes"
              Expect.equal strictRejected.Length 8 "each move refused"
              Expect.equal strictHere 200 "the foes here stay at the budget"

              let partyPlace = gathered.Locations[gathered.PartyLocation].Name

              Expect.stringContains
                  strictRejected.Head.Errors[1]
                  $"cannot come Hostile to {partyPlace} (25 XP): 0 XP are left"
                  "the move's refusal"

              let oneOverMoves, oneOverRejected, oneOverHere = moved (Decide.Budget.OneOver High)
              Expect.equal oneOverMoves 1 "OneOver: the chapter's one foe over the budget comes"
              Expect.equal oneOverRejected.Length 7 "the rest are refused"
              Expect.equal oneOverHere 225 "200 + 25, within the 300 ceiling"

              // A page with that move counts as the chapter's arrival over the budget.
              let _, moveEvents, _ = Decide.applyOps (ctx [ 4 ]) gathered [ moves.Head ]
              let movePage = page 1 [ moves.Head ] moveEvents

              Expect.equal
                  (Encounter.overBudgetArrivals High gathered movePage).Length
                  1
                  "the move is found on its page"

              // A move that is not Hostile, or within the budget, is not checked.
              let quiet, _, _ = Decide.applyOps (ctx [ 4 ]) world [ npc "Pilgrim" (Some "bandit-captain") ]

              let pilgrim = quiet.Characters.Values |> Seq.find (fun character -> character.Name = "Pilgrim") |> _.Id

              Expect.isEmpty
                  (errorsOf (Decide.Budget.Strict High) quiet (MoveCharacter(pilgrim, Place "ledge-cave")))
                  "an Indifferent captain may walk anywhere"
          }

          test "the page that begins a new chapter has its allowance back (#171)" {
              let opening = [ page 0 [] setupEvents ]
              let withCaptain = played opening [ hostile "Captain Vell" (Some "bandit-captain") ]
              let quiet = played (played withCaptain []) []

              // Page 4 climbs to the cave, a place the party has never stood in, then a scout and a brown bear come
              // Hostile: 300 XP, within the ceiling of chapter II's one foe over the budget.
              let climb =
                  [ MoveParty(LocationId "ledge-cave")
                    hostile "Scout" (Some "scout")
                    hostile "Brown Bear" (Some "brown-bear") ]

              let budget = Decide.budgetFor High quiet
              Expect.isTrue budget.IsStrictUntilNewPlace "chapter I's allowance is used, until a new place"
              let before = quiet |> List.fold (fun current page -> Evolve.fold current page.Events) Evolve.empty
              let _, _, rejected = Decide.applyOps (budgetCtx budget) before climb
              Expect.isEmpty rejected "the new place restores the allowance"

              let _, _, strict = Decide.applyOps (budgetCtx (Decide.Budget.Strict High)) before climb
              Expect.equal strict.Length 1 "Strict alone refuses the bear"

              // Without the climb, the bear is still refused on the same page.
              let _, _, stay =
                  Decide.applyOps
                      (budgetCtx budget)
                      before
                      [ hostile "Scout" (Some "scout"); hostile "Brown Bear" (Some "brown-bear") ]

              Expect.isNonEmpty (Encounter.foesAt before before.PartyLocation |> List.map _.Name) "the captain is here"
              Expect.equal stay.Length 2 "beside the captain neither fits"

              // A chapter that follows a fight's end begins on the page itself (rule 2): the allowance is back.
              let fought = (played withCaptain []) @ [ page 3 [] [ FightEnded FightEnd.Won ] ]
              Expect.isTrue (Decide.budgetFor High fought).IsOneOver "after a fight: a new chapter"

              // Too soon for a new chapter (three pages a chapter): Strict.
              Expect.isTrue (Decide.budgetFor High withCaptain).IsStrict "page 2 is still chapter I"
              Expect.isTrue (Decide.budgetFor High opening).IsOneOver "nothing used yet"
          }

          test "the scenario's own foes on the opening page do not use the allowance" {
              let _, events, _ = Decide.applyOps (ctx [ 4 ]) world [ hostile "Captain Vell" (Some "bandit-captain") ]

              Expect.isFalse (Encounter.allowanceUsed High [ page 0 [] (setupEvents @ events) ]) "page 0"
          } ]
