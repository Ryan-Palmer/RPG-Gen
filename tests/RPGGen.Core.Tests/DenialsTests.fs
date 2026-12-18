/// #244: the rules reject a Resolver op that grants what the page already refused or failed (`Denials`), and pass the
/// honest look-alikes seen in saved play.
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

let private impossible actor reason = act actor (Impossible reason), Refused(actor, reason)

let private check actor success =
    act actor (Check("a try", SkillCheck Athletics, Medium, Normal, None)),
    Checked(actor, SkillCheck Athletics, 15, d20, success)

let private noRoll actor = act actor (NoRoll "talk"), Unrolled actor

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

let private denials (before: World) (played: (PlannedAction * RollResult) list) =
    Denials.ofPage before (played |> List.map fst) (played |> List.map snd)

/// The ops through the rules on a page that played `played`: the rejected ops' errors.
let private rejections (before: World) played ops =
    let context =
        { ctx [ 4 ] with
            Denials = Some(denials before played) }

    let _, _, rejected = Decide.applyOps context before ops
    rejected |> List.map (fun rejection -> rejection.Errors)

let private rejected before played op =
    match rejections before played [ op ] with
    | [ errors ] -> errors
    | other -> failtestf "expected one rejection, got %A" other

let private accepted before played ops = Expect.isEmpty (rejections before played ops) "every op passes"

let private gear name destination =
    CreateItem
        { Name = name
          Description = name
          Category = ItemCategory.Gear
          SrdKey = None
          ValueCp = None
          Destination = Destination destination
          Quantity = 1 }

[<Tests>]
let tests =
    testList
        "page denials (#244)"
        [ test "what the page said no to: refused claims, puppeted non-players, a won roll" {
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

              let page =
                  denials
                      downed
                      [ impossible miraId "Mira has no grappling hook"
                        impossible tamId "only the party acts on the player's word"
                        // A downed member's refusal is not a claim the page turned down.
                        impossible bramId "Bram cannot act right now" ]

              Expect.equal (page.Refused |> Map.keys |> Set.ofSeq) (Set [ miraId; tamId ]) "the able refused"
              Expect.equal page.Puppeted (Set [ tamId ]) "the non-player the words acted for"
              Expect.isFalse page.Won "nothing won"

              Expect.isFalse (denials world [ check miraId false ]).Won "a failed roll wins nothing"
              Expect.isTrue (denials world [ check miraId false; check bramId true ]).Won "Bram won"
          }

          test "a spent Second Wind heals nobody; the feature's refusal names Bram" {
              let feature =
                  act bramId (UseFeature(FeatureId "second-wind", None)), Refused(bramId, "Bram's Second Wind is spent")

              let errors = rejected hurtBram [ feature ] (Heal(bramId, "Second Wind", Full))
              Expect.stringContains (List.last errors) "nothing heals Bram" "the reason"

              // The Interpreter's own refusal does the same.
              rejected hurtBram [ impossible bramId "Bram has no Second Wind" ] (Heal(bramId, "Second Wind", Light))
              |> ignore
          }

          test "a refused Lay on Hands heals not its target either" {
              let laying =
                  act miraId (UseFeature(FeatureId "lay-on-hands", Some bramId)),
                  Refused(miraId, "Mira has no Lay on Hands")

              rejected hurtBram [ laying ] (Heal(bramId, "laid hands", Light)) |> ignore
          }

          test "look-alike: a refused member is healed after a won roll (Mira binds Bram's wound)" {
              accepted
                  hurtBram
                  [ impossible bramId "Bram has no weapon"; check miraId true ]
                  [ Heal(bramId, "wound bound", Light) ]
          }

          test "look-alike: a downed member's 'cannot act' refusal does not stop a heal" {
              let downed =
                  let bram = bram' hurtBram

                  { hurtBram with
                      Characters = hurtBram.Characters.Add(bramId, { bram with Life = Down }) }

              let downedPage = [ impossible bramId "Bram cannot act right now" ]
              Expect.isEmpty (denials downed downedPage).Refused "not a claim"
              // Not hurt only by being down at 0 HP: a heal from a rest or an ally passes.
              accepted downed downedPage [ Heal(bramId, "rest", Light) ]
          }

          test "the thing a refused member lacks never appears in their hands, a won roll or not" {
              let errors =
                  rejected
                      world
                      [ impossible miraId "Mira has no grappling hook"; check bramId true ]
                      (gear "Grappling Hook" "mira")

              Expect.stringContains (List.last errors) "no item appears in Mira's hands" "the reason"
          }

          test "look-alike: the same item on the ground, or in another member's hands, passes" {
              accepted
                  world
                  [ impossible miraId "Mira has no soaked driftwood" ]
                  [ gear "Soaked Driftwood" "here"; gear "Net Basket" "bram" ]
          }

          test "no coin from a non-player the words acted for, nor for a refused member" {
              let puppet = [ impossible tamId "only the party acts on the player's word" ]
              let errors = rejected world puppet (ChangeGold(miraId, 5000))
              Expect.stringContains (List.last errors) "Old Tam did not act" "the reason"
              rejected world [ impossible miraId "Mira has no winnings" ] (ChangeGold(miraId, 50000)) |> ignore
          }

          test "look-alikes: coin for an unrefused member, a purchase, coin won by a roll" {
              // Bram pockets the silver while Mira's act is refused.
              accepted world [ impossible miraId "Mira has no weapon"; noRoll bramId ] [ ChangeGold(bramId, 500) ]
              // A small find after a failed check (saved play: a silver coin, a guild scrap).
              accepted world [ check miraId false ] [ ChangeGold(miraId, 500) ]
              // Spending is never a gain.
              accepted world [ impossible miraId "Mira has no rope" ] [ ChangeGold(miraId, -10) ]
              // A failed try beside a won one: the coin was won.
              accepted world [ check miraId false; check bramId true ] [ ChangeGold(miraId, 500) ]
          }

          test "nor the same coin as treasure made in a member's hands; on the ground or won by a roll it passes" {
              let purse destination =
                  CreateItem
                      { Name = "Corvo's Payment"
                        Description = "a purse of fifty gold pieces"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        ValueCp = Some 5000
                        Destination = Destination destination
                        Quantity = 1 }

              let puppet = [ impossible tamId "only the party acts on the player's word" ]
              let errors = rejected world puppet (purse "mira")
              Expect.stringContains (List.last errors) "no treasure appears" "the reason"
              accepted world puppet [ purse "here" ]
              accepted world [ check miraId false ] [ purse "mira" ]
              accepted world [ check miraId false; check bramId true ] [ purse "mira" ]
              // Plain gear in an unrefused member's hands is not coin.
              accepted world puppet [ gear "Fishing Net" "bram" ]
          }

          test "XP needs a won roll; a won roll pays" {
              let errors = rejected world [ noRoll bramId ] (AwardXp("the road", Moderate))
              Expect.stringContains (List.last errors) "no XP is awarded" "the reason"
              rejected world [] (AwardXp("system override", High)) |> ignore
              accepted world [ check miraId true ] [ AwardXp("a clever climb", Low) ]
          }

          test "other ops on a refused page pass, and without denials nothing changes" {
              accepted
                  hurtBram
                  [ impossible bramId "Bram has no Second Wind" ]
                  [ SetFact("bram-winded", "yes"); UpdateDescription(Character bramId, "out of breath") ]

              let _, _, plain =
                  Decide.applyOps (ctx [ 4 ]) hurtBram [ Heal(bramId, "rest", Light); AwardXp("x", Low) ]

              Expect.isEmpty plain "no denials: the op's own rules only"
          }

          test "an op that also breaks its own rules keeps both errors" {
              // Bram is not hurt here, and his Second Wind was refused.
              let errors =
                  rejected world [ impossible bramId "Bram has no Second Wind" ] (Heal(bramId, "wind", Light))

              Expect.equal errors.Length 2 "its own error and the denial"
          } ]
