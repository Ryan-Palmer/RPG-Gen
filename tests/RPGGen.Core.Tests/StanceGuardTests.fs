/// #253 (docs/design/npc-agents.md §8): when the person the party addressed gave nothing (`Stance.unwilling`), the rules
/// reject the Resolver taking its goods or its will, and pass everything else.
module RPGGen.Core.Tests.StanceGuardTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private tamId = CharacterId "old-tam"
let private knifeId = ItemId "fishing-knife"

/// The fixture world with Old Tam holding a fishing knife.
let private armed =
    let knife =
        CreateItem
            { Name = "Fishing Knife"
              Description = "a short gutting knife"
              Category = ItemCategory.Gear
              SrdKey = None
              ValueCp = None
              Destination = Destination "old-tam"
              Quantity = 1 }

    fst (apply world [ knife ])

let private judged (unwilling: CharacterId list) (ops: Op list) =
    let denials =
        unwilling
        |> List.fold (fun denials who -> Denials.withUnwilling who denials) (Denials.ofPage armed [])

    let context =
        { ctx [ 4 ] with
            Denials = Some denials }

    let _, _, rejected = Decide.applyOps context armed ops
    rejected |> List.map (fun rejection -> rejection.Op)

[<Tests>]
let tests =
    testList
        "the addressed person's stance binds (#253)"
        [ test "the stances that give nothing" {
              let unwilling =
                  [ Stance.Agree
                    Stance.Refuse
                    Stance.Bargain
                    Stance.Deflect
                    Stance.Lie
                    Stance.Threaten
                    Stance.Flee ]
                  |> List.filter Stance.unwilling

              Expect.equal unwilling [ Stance.Refuse; Stance.Deflect; Stance.Threaten; Stance.Flee ] "four"
          }

          test "an unwilling person's item does not reach the party" {
              let toMira = TransferItem(knifeId, Destination "mira")
              let toFeet = TransferItem(knifeId, Destination "here")
              Expect.equal (judged [ tamId ] [ toMira ]) [ toMira ] "into Mira's hands"
              Expect.equal (judged [ tamId ] [ toFeet ]) [ toFeet ] "at the party's feet"
              Expect.isEmpty (judged [] [ toMira ]) "no stance: as before"
          }

          test "an unwilling person promises nothing and is not charmed or warmed" {
              let promise = PromiseReward(tamId, 500, None, "for finding the compass")
              let warm = SetAttitude(tamId, Friendly)
              let charm = AddCondition(tamId, Charmed, Some 60)
              Expect.equal (judged [ tamId ] [ promise ]) [ promise ] "promise"
              Expect.equal (judged [ tamId ] [ warm ]) [ warm ] "attitude up"
              Expect.equal (judged [ tamId ] [ charm ]) [ charm ] "charmed"
          }

          test "a party roll won on the page outweighs the stance" {
              let d20 =
                  { Faces = [ 18 ]
                    Kept = 18
                    Modifier = 2
                    Total = 20
                    Advantage = Normal }

              let persuaded =
                  { Actor = miraId
                    Intent = "Mira talks Old Tam round"
                    Kind = Check("persuade", SkillCheck Persuasion, Medium, Normal, None) },
                  [ Checked(miraId, SkillCheck Persuasion, 15, d20, true) ]

              let denials = Denials.ofPage armed [ persuaded ] |> Denials.withUnwilling tamId

              let context =
                  { ctx [ 4 ] with
                      Denials = Some denials }

              let toMira = TransferItem(knifeId, Destination "mira")
              let _, _, rejected = Decide.applyOps context armed [ toMira ]
              Expect.isEmpty rejected "the won roll decides"
          }

          test "the reason is a denial, and other ops pass" {
              let denials = Denials.ofPage armed [] |> Denials.withUnwilling tamId

              let reason =
                  Denials.contradiction denials armed (TransferItem(knifeId, Destination "mira"))
                  |> Option.defaultValue ""

              Expect.isTrue (Denials.isDenial reason) "goes to the repair as a denial"
              // Cooling, a tag, his own move and Mira's own gear pass.
              Expect.isEmpty
                  (judged
                      [ tamId ]
                      [ SetAttitude(tamId, Hostile)
                        SetTag(EntityRef.Character tamId, "wary")
                        AddLore "Old Tam keeps his own counsel" ])
                  "unrelated ops"
          } ]
