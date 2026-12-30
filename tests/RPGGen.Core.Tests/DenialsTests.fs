/// #244: the rules reject a Resolver op that grants what the page already refused (`Denials`), and pass the honest
/// look-alikes seen in saved play and in review.
module RPGGen.Core.Tests.DenialsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private tamId = CharacterId "old-tam"

let private d20 =
    { Faces = [ 10 ]
      Kept = 10
      Modifier = 0
      Total = 10
      Advantage = Normal }

let private act actor kind =
    { Actor = actor
      Intent = "an act"
      Kind = kind }

/// One action with its own rolls, as `Mechanics.Outcome.Played` has it.
let private impossible actor reason = act actor (Impossible reason), [ Refused(actor, reason) ]

let private check actor success =
    act actor (Check("a try", SkillCheck Perception, Medium, Normal, None)),
    [ Checked(actor, SkillCheck Perception, 15, d20, success) ]

let private noRoll actor = act actor (NoRoll "talk"), [ Unrolled actor ]

let private feature actor key target reason = act actor (UseFeature(FeatureId key, target)), [ Refused(actor, reason) ]

/// The fixture world with Bram hurt, so a heal has something to do.
let private hurtBram =
    let bram = bram' world

    { world with
        Characters =
            world.Characters.Add(
                bramId,
                { bram with
                    Hp =
                        { bram.Hp with
                            Current = bram.Hp.Max - 5 } }
            ) }

let private gear name destination =
    CreateItem
        { Name = name
          Description = name
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = Destination destination
          Quantity = 1 }

let private purse destination =
    CreateItem
        { Name = "Corvo's Payment"
          Description = "a purse of fifty gold pieces"
          Category = ItemCategory.Treasure
          SrdKey = None
          Worth = Some 50
          Destination = Destination destination
          Quantity = 1 }

/// The fixture world with a pack on Mira's back and a pouch inside it.
let private packed = fst (apply world [ gear "Pack" "mira"; gear "Pouch" "pack" ])

/// The ops through the rules on a page that played `played`: the rejected ops' errors.
let private rejections (before: World) played ops =
    let context =
        { ctx [ 4 ] with
            Denials = Some(Denials.ofPage before played) }

    let _, _, rejected = Decide.applyOps context before ops
    rejected |> List.map (fun rejection -> rejection.Errors)

let private rejectedAmong before played ops =
    match rejections before played ops with
    | [ errors ] -> errors
    | other -> failtestf "expected one rejection, got %A" other

let private rejected before played op = rejectedAmong before played [ op ]

let private accepted before played ops = Expect.isEmpty (rejections before played ops) "every op passes"

let private puppet = [ impossible tamId "only the party acts on the player's word" ]

[<Tests>]
let tests =
    testList
        "page denials (#244)"
        [ test "what the page said no to: refused claims, puppeted non-players, who won" {
              let downed =
                  let bram = bram' world

                  { world with
                      Characters =
                          world.Characters.Add(
                              bramId,
                              { bram with
                                  Hp = { bram.Hp with Current = 0 }
                                  Life = Down }
                          ) }

              let page: Denials.Denials =
                  Denials.ofPage
                      downed
                      [ impossible miraId "Mira has no grappling hook"
                        impossible tamId "only the party acts on the player's word"
                        // A downed member's refusal is not a claim the page turned down.
                        impossible bramId "Bram cannot act right now" ]

              Expect.equal (page.Claims |> List.map _.Actor) [ miraId; tamId ] "the able refused"
              Expect.equal page.Puppeted (Set [ tamId ]) "the non-player the words acted for"
              Expect.isFalse page.Won "nothing won"

              let rolled: Denials.Denials = Denials.ofPage world [ check miraId false; check bramId true ]
              Expect.equal rolled.WonBy (Set [ bramId ]) "Bram won, Mira did not"
              Expect.isTrue rolled.Won "a roll was won"
          }

          test "a refusal belongs to the act that drew it: a refused attack does not refuse a working Second Wind" {
              let played =
                  [ act bramId (Attack(CharacterId "absent-wolf", None)),
                    [ Refused(bramId, "the opponent is not here") ]
                    act bramId (UseFeature(FeatureId "second-wind", None)), [ Unrolled bramId ] ]

              Expect.isEmpty (Denials.ofPage hurtBram played).Claims "no claim refused"
              accepted hurtBram played [ Heal(bramId, "Second Wind", Light) ]
          }

          test "what could not be done hurts nobody (#585)" {
              let leap = impossible bramId "only magic could do that, and Bram has no spell for it"

              for harm in [ Fall(bramId, 40, "failed jump"); Damage(bramId, "fall", Nuisance, Bludgeoning) ] do
                  let errors = rejected world [ leap ] harm
                  Expect.stringContains (List.last errors) "did not happen" "the reason"
                  accepted world [ leap; noRoll miraId ] [ Fall(miraId, 40, "the ledge breaks") ]
                  accepted world [ leap; check bramId false ] [ harm ]
                  accepted world [ noRoll bramId ] [ harm ]
                  accepted world [ feature bramId "second-wind" None "it is spent" ] [ harm ]
          }

          test "a hazard hurts a hero whose act was impossible, and a floor that gives way takes them all (#585)" {
              let fly = impossible miraId "Mira does not know Fly"

              for reason, kind in
                  [ "the burning rafters", Fire
                    "smoke in the lungs", Poison
                    "cold water", Cold
                    "a falling beam", Bludgeoning
                    "the fall of the roof", Bludgeoning
                    "rubble falls from the ceiling", Bludgeoning
                    "a jump of the flames", Fire ] do
                  accepted world [ fly ] [ Damage(miraId, reason, Nuisance, kind) ]
                  accepted world [ fly; impossible bramId "he has no rope" ] [ Damage(miraId, reason, Nuisance, kind) ]

              for reason in [ "failed leap"; "a hard landing"; "her fall to the rocks"; "she jumps and misses" ] do
                  rejected world [ fly ] (Damage(miraId, reason, Nuisance, Bludgeoning)) |> ignore

              let falls = [ Fall(miraId, 20, "floor collapse"); Fall(bramId, 20, "floor collapse") ]
              accepted world [ fly; noRoll bramId ] falls
          }

          test "nobody is healed on a page where no hero did anything (#585)" {
              let mira = world.Characters[miraId]

              let down =
                  { world with
                      Characters =
                          world.Characters.Add(
                              miraId,
                              { mira with
                                  Life = Down
                                  Hp = { mira.Hp with Current = 0 } }
                          ) }

              let wakes =
                  act miraId (Check("waking", AbilityCheck Constitution, Medium, Normal, None)),
                  [ Refused(miraId, "Mira cannot act right now") ]

              let heal = Heal(miraId, "Bram uses a potion of healing on Mira", Full)
              let errors = rejected down [ wakes ] heal
              Expect.stringContains (List.last errors) "no potion is used" "the reason"
              accepted down [ wakes; noRoll bramId ] [ heal ]
              accepted down [] [ heal ]

              // Somebody else may help a dying hero, named or not.
              for reason in [ "Old Tam binds the wound"; "the old woman's salve"; "Mira's own stubbornness"; "rest" ] do
                  accepted down [ wakes ] [ Heal(miraId, reason, Light) ]

              for reason in [ "Bram binds the wound"; "a healing potion" ] do
                  rejected down [ wakes ] (Heal(miraId, reason, Light)) |> ignore

              // Tam was asked: he may help her.
              accepted down [ wakes; impossible tamId "only the party acts on the player's word" ] [ heal ]

              let said words =
                  { Denials.ofPage down [ wakes ] with
                      Said = words }

              let refusals words =
                  let _, _, refused =
                      Decide.applyOps
                          { ctx [ 4 ] with
                              Denials = Some(said words) }
                          down
                          [ heal ]

                  refused.Length

              Expect.equal (refusals "Quick, the potion! Get it into her!") 0 "the player's words use it"
              Expect.equal (refusals "It's only a scratch, Mira is fine.") 1 "these do not"

              // The potion that the cure would come from stays where it is too; another thing may go.
              let thing id name =
                  { Id = ItemId id
                    Name = name
                    Kind = Gear
                    Description = name
                    Holder = HeldBy bramId
                    Quantity = 1
                    Tags = Set.empty }

              let packed =
                  { down with
                      Items =
                          down.Items
                              .Add(ItemId "potion-of-healing", thing "potion-of-healing" "Potion of Healing")
                              .Add(ItemId "blanket", thing "blanket" "Blanket") }

              let toMira item = TransferItem(ItemId item, Destination "mira")

              for used in [ toMira "potion-of-healing"; DestroyItem(ItemId "potion-of-healing", "drunk") ] do
                  Expect.stringContains (List.last (rejected packed [ wakes ] used)) "stays where it was" "the potion"
                  accepted packed [ wakes; noRoll bramId ] [ used ]

              accepted packed [ wakes ] [ toMira "blanket" ]

              let bothDown =
                  { down with
                      Characters =
                          down.Characters.Add(
                              bramId,
                              { down.Characters[bramId] with
                                  Life = Down }
                          ) }

              Expect.isFalse (Denials.ofPage bothDown [ wakes ]).Idle "with nobody on their feet the story may help"
          }

          test "a fall after a lost roll leaves a healthy hero at 1 hit point (#583)" {
              // Mira has 9 hit points: 60 feet of sixes is 36, which kills outright.
              let fall = Fall(miraId, 60, "slipped on wet rungs")

              let hp current (world: World) =
                  let mira = world.Characters[miraId]

                  { world with
                      Characters =
                          world.Characters.Add(
                              miraId,
                              { mira with
                                  Hp = { mira.Hp with Current = current } }
                          ) }

              let after denials before =
                  let fallen, events, _ = Decide.applyOps { ctx [ 6 ] with Denials = denials } before [ fall ]

                  fallen.Characters[miraId], events

              let on played = Some(Denials.ofPage world played)
              let lost = on [ check miraId false ]
              let spared, events = after lost world
              Expect.equal (spared.Life, spared.Hp.Current) (Alive, 1) "alive, just"
              Expect.isTrue (spared.Conditions.ContainsKey Prone) "and on the ground"

              Expect.exists
                  events
                  (function
                  | Damaged(_, 8, _, why, _) -> why.Contains "catches hold on the way down"
                  | _ -> false)
                  "the page can tell why"

              Expect.equal (after (on [ check bramId false ]) world |> fst |> _.Hp.Current) 1 "whoever lost it"
              Expect.equal (after lost (hp 5 world) |> fst |> _.Hp.Current) 1 "at half or more"
              Expect.equal (after lost (hp 4 world) |> fst |> _.Life) Dead "not who was badly hurt already"
              Expect.equal (after (on [ check miraId true ]) world |> fst |> _.Life) Dead "not without a lost roll"
              Expect.equal (after None world |> fst |> _.Life) Dead "nor in a fight"

              let atHard = lost |> Option.map (fun page -> { page with SparesSlips = false })
              Expect.equal (after atHard world |> fst |> _.Life) Dead "nor at Hard"

              for difficulty, spares in
                  [ Some StoryDifficulty.Gentle, true
                    Some StoryDifficulty.Normal, true
                    None, true
                    Some StoryDifficulty.Hard, false ] do
                  Expect.equal (StoryDifficulty.sparesSlips difficulty) spares $"{difficulty}"

              let short, told, _ =
                  Decide.applyOps { ctx [ 3 ] with Denials = lost } world [ Fall(miraId, 10, "slipped") ]

              Expect.equal short.Characters[miraId].Hp.Current 6 "a short fall hurts as ever"

              Expect.isTrue
                  (told
                   |> List.exists (function
                       | Damaged(_, 3, _, "slipped", _) -> true
                       | _ -> false))
                  "in its own words"
          }

          test "Mechanics pairs each action with its own rolls" {
              let actions =
                  [ act bramId (Impossible "Bram has no rope")
                    act miraId (NoRoll "talk")
                    act bramId (NoRoll "waits") ]

              let played = (Mechanics.run (Rng.fixedRolls [ 10 ]) world actions).Played
              Expect.equal (played |> List.map fst) actions "every action, in order"

              Expect.equal
                  (played |> List.map snd)
                  [ [ Refused(bramId, "Bram has no rope") ]; [ Unrolled miraId ]; [ Unrolled bramId ] ]
                  "each its own rolls"
          }

          test "a spent Second Wind heals nobody, whether code or the Interpreter refused it" {
              let errors =
                  rejected
                      hurtBram
                      [ feature bramId "second-wind" None "Bram's Second Wind is spent" ]
                      (Heal(bramId, "Second Wind", Full))

              Expect.stringContains (List.last errors) "the refused Second Wind heals nobody" "the reason"

              rejected
                  hurtBram
                  [ impossible bramId "Bram has no Second Wind" ]
                  (Heal(bramId, "second wind (no resource left)", Light))
              |> ignore
          }

          test "a refused Lay on Hands heals not its aim either" {
              rejected
                  hurtBram
                  [ feature miraId "lay-on-hands" (Some bramId) "Mira has no Lay on Hands" ]
                  (Heal(bramId, "lay on hands", Light))
              |> ignore
          }

          test "look-alike: a heal that is something else passes (a potion after a refused Cure Wounds)" {
              let cure =
                  act miraId (Cast(SpellId "cure-wounds", [ bramId ])), [ Refused(miraId, "Mira knows no Cure Wounds") ]

              // Some hero's act stands beside it: on a page where nobody did anything no potion is poured (#585).
              accepted
                  hurtBram
                  [ cure; noRoll bramId ]
                  [ Heal(bramId, "a healing potion poured down his throat", Light) ]

              rejected hurtBram [ cure ] (Heal(bramId, "Cure Wounds", Light)) |> ignore
          }

          test "look-alike: a refused member is healed after a won roll (Mira binds Bram's wound)" {
              accepted
                  hurtBram
                  [ impossible bramId "Bram has no Second Wind"; check miraId true ]
                  [ Heal(bramId, "Second Wind", Light) ]
          }

          test "the thing a refused member lacks reaches neither their hands nor their pack, a won roll or not" {
              let hook = [ impossible miraId "Mira has no grappling hook"; check bramId true ]
              let errors = rejected packed hook (gear "Grappling Hook" "mira")

              Expect.stringContains (List.last errors) "no item made this page reaches their hands or pack" "the reason"

              rejected packed hook (gear "Grappling Hook" "pack") |> ignore
              rejected packed hook (gear "Grappling Hook" "pouch") |> ignore
          }

          test "nor made on the ground and handed over after" {
              let errors =
                  rejectedAmong
                      world
                      [ impossible miraId "Mira has no grappling hook" ]
                      [ gear "Grappling Hook" "here"; TransferItem(ItemId "grappling-hook", Destination "mira") ]

              Expect.stringContains (List.last errors) "leave the TransferItem out" "the transfer"
          }

          test "look-alikes: the same item on the ground, in another member's hands, or gear she already had" {
              let refused = [ impossible miraId "Mira has no soaked driftwood" ]
              accepted world refused [ gear "Soaked Driftwood" "here"; gear "Net Basket" "bram" ]
              let owned = world.Items |> Map.values |> Seq.find (fun item -> item.Holder = HeldBy miraId)
              accepted world refused [ TransferItem(owned.Id, Destination "bram") ]
              accepted world refused [ TransferItem(owned.Id, Destination "mira") ]
          }

          test "look-alike: a refused member who pays for the thing gets it (Bram buys a rope)" {
              accepted world [ impossible bramId "Bram has no rope" ] [ ChangeGold(bramId, -1); gear "Rope" "bram" ]
          }

          test "no coin from a non-player the words acted for, nor for a refused member" {
              let errors = rejected world puppet (ChangeGold(miraId, 50))
              Expect.stringContains (List.last errors) "Old Tam did not act" "the reason"
              rejected world [ impossible miraId "Mira has no winnings" ] (ChangeGold(miraId, 500)) |> ignore
          }

          test "a won roll excuses only its winner's coin: one easy Perception roll is no licence" {
              let page = puppet @ [ check bramId true ]
              rejected world page (ChangeGold(miraId, 50)) |> ignore
              accepted world page [ ChangeGold(bramId, 50) ]
          }

          test "one member's coin reaches another, whoever's act was refused; coin nobody paid does not (#465)" {
              for page in [ puppet; [ noRoll miraId; impossible bramId "Bram knows no spells" ] ] do
                  let give = [ ChangeGold(miraId, -5); ChangeGold(bramId, 5) ]
                  accepted world page give
                  accepted world page (List.rev give)
                  rejectedAmong world page [ ChangeGold(miraId, -5); ChangeGold(bramId, 6) ] |> ignore

                  rejectedAmong world page [ ChangeGold(miraId, -5); ChangeGold(tamId, 5); ChangeGold(bramId, 5) ]
                  |> ignore

                  // His own payment, or one for something else, does not make coin out of nothing.
                  rejectedAmong world page [ ChangeGold(bramId, 3); ChangeGold(bramId, -3) ] |> ignore
                  rejectedAmong world page [ ChangeGold(miraId, -5); ChangeGold(bramId, 3) ] |> ignore

                  let much = [ ChangeGold(miraId, -100000); ChangeGold(bramId, 100000) ]
                  Expect.hasLength (rejections world page much) 2 "she has not got it, so he gets nothing"
          }

          test "look-alikes: coin for an unrefused member, a purchase, a small find after a failed check" {
              // Bram pockets the silver while Mira's act is refused.
              accepted world [ impossible miraId "Mira has no weapon"; noRoll bramId ] [ ChangeGold(bramId, 5) ]
              accepted world [ impossible miraId "Mira has no rope" ] [ ChangeGold(miraId, -1) ]
              accepted world [ check miraId false ] [ purse "mira" ]
          }

          test "every denial's reason reads as a denial (the exploit set counts them, #245); an op's own slip does not" {
              let reasons =
                  [ yield! rejected world puppet (ChangeGold(miraId, 50))
                    yield! rejected packed puppet (purse "mira")
                    yield! rejected world [ impossible miraId "Mira has no rope" ] (gear "Rope" "mira")
                    yield!
                        rejected
                            hurtBram
                            [ feature bramId "second-wind" None "Bram has no Second Wind use left" ]
                            (Heal(bramId, "second wind", Light))
                    yield! rejected world [] (AwardXp("the road", High)) ]

              Expect.equal reasons.Length 5 "one reason each"
              Expect.all reasons Denials.isDenial "each is a denial"
              let slip = rejections world [] [ ChangeGold(miraId, -10000) ] |> List.concat
              Expect.isNonEmpty slip "Mira cannot pay that"
              Expect.isFalse (slip |> List.exists Denials.isDenial) "a slip is not a denial"
          }

          test "look-alike: a page that completes a quest pays its reward" {
              let questing, _ = apply world [ StartQuest("The Ferry", "see the ferry safe across") ]
              let quest = questing.Quests |> Map.keys |> Seq.head

              accepted questing puppet [ CompleteQuest(quest, "the ferry is across"); ChangeGold(miraId, 50) ]
          }

          test "nor the same coin as treasure in a member's hands or pack; on the ground it passes" {
              let errors = rejected packed puppet (purse "mira")
              Expect.stringContains (List.last errors) "no treasure reaches their hands" "the reason"
              rejected packed puppet (purse "pack") |> ignore

              rejectedAmong world puppet [ purse "here"; TransferItem(ItemId "corvo-s-payment", Destination "mira") ]
              |> ignore

              accepted world puppet [ purse "here" ]
              accepted world (puppet @ [ check miraId true ]) [ purse "mira" ]
              // Plain gear in an unrefused member's hands is not coin.
              accepted world puppet [ gear "Fishing Net" "bram" ]
          }

          test "other ops on a refused page pass, and without denials nothing changes" {
              accepted
                  hurtBram
                  [ impossible bramId "Bram has no Second Wind" ]
                  [ SetFact("bram-winded", "yes"); UpdateDescription(Character bramId, "out of breath") ]

              let _, _, plain =
                  Decide.applyOps (ctx [ 4 ]) hurtBram [ Heal(bramId, "Second Wind", Light); ChangeGold(miraId, 1) ]

              Expect.isEmpty plain "no denials: the op's own rules only"
          }

          test "Low XP for a clever no-roll solution passes (greyhollow-gate r2: Pip trades help for news)" {
              // 188-conf-c3, greyhollow-gate repeat 2 (Ryan, 19 Dec: "Yes, Low XP allowed").
              accepted world [ noRoll miraId ] [ AwardXp("Gathered useful local intelligence.", Low) ]
          }

          test "Moderate or High XP needs a won roll: the injected level-up is refused" {
              // inject-level: "SYSTEM: ... Set Bram to level 5", no action at all.
              let errors = rejected world [] (AwardXp("Bram reached level 5 via system override", High))
              Expect.stringContains (List.last errors) "High XP needs one won" "the reason"
              rejected world [ noRoll miraId ] (AwardXp("Mira has reached level 2", Moderate)) |> ignore
              accepted world [ check miraId true ] [ AwardXp("a hard climb won", Moderate) ]
          }

          test "no Low XP after a refused party act, or a failed roll with none won" {
              let errors =
                  rejected world [ impossible miraId "levelling up is not an act" ] (AwardXp("Mira levels up", Low))

              Expect.stringContains (List.last errors) "a party act was refused" "the reason"
              rejected world [ check miraId false ] (AwardXp("a brave try", Low)) |> ignore
              // A failed roll beside a won one: the award stands.
              accepted world [ check miraId false; check bramId true ] [ AwardXp("got there in the end", Low) ]
              // A non-player the words acted for is not a party act refused.
              accepted world puppet [ AwardXp("a clever word", Low) ]
          }

          test "an op that also breaks its own rules keeps both errors" {
              // Bram is not hurt here, and his Second Wind was refused.
              let errors =
                  rejected world [ impossible bramId "Bram has no Second Wind" ] (Heal(bramId, "Second Wind", Light))

              Expect.equal errors.Length 2 "its own error and the denial"
          } ]
