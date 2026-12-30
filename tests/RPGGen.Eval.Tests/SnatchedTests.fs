/// A sword snatched from a shop in a fight (#607), at the seam hunt's start on the road.
module RPGGen.Eval.Tests.SnatchedTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private road = Evolve.ofPages [ (SeamStarts.tryStart "road").Value.Page ]

[<Tests>]
let tests =
    testList
        "a snatched sword (#607)"
        [ test "a weapon snatched from a shop is no fist, and its shop keeps it (#607)" {
              let blowOf who intent weapon =
                  match
                      (AttackChoice.ownWeapon
                          road
                          intent
                          { Actor = CharacterId who
                            Intent = intent
                            Kind = Attack(CharacterId "cob", weapon) })
                          .Kind
                  with
                  | Attack(_, weapon) -> weapon |> Option.map (fun id -> road.Items[id].Name)
                  | other -> failtest $"no attack: {other}"

              let blow = blowOf "hilde"
              let snatch = "Hilde snatches a longsword from Osric's cart and strikes at Cob with it."
              Expect.equal (blow snatch None) (Some "Warhammer") "her own"
              Expect.equal (blow "Hilde punches Cob." None) None "a punch stays a punch"

              let slash = "Pip grabs a longsword off the trader's cart and slashes at Reed."
              Expect.equal (blowOf "pip" slash None) (Some "Shortsword") "a blade for a blade, not his bow"

              let bow = Some(ItemId "pip-longbow")
              let asPlayed = "Pip slashes at Reed with a stolen longsword."
              Expect.equal (blowOf "pip" asPlayed bow) (Some "Shortsword") "as the Interpreter wrote it in the plays"
              Expect.equal (blowOf "pip" "Pip shoots at Reed." bow) (Some "Longbow") "no shop's weapon named"

              Expect.equal
                  (blowOf "pip" "Pip shoots his longbow at Reed, who grabs a longsword." bow)
                  (Some "Longbow")
                  "his bow is named"
          }

          test "a foe who still fights keeps his weapon, unless a hero wins it (#607)" {
              let blade = road.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy(CharacterId "reed"))
              let taken = TransferItem(blade.Id, Destination "hilde")
              let laid = TransferItem(blade.Id, Destination "here")
              let kept, left = Arms.keepFoes road [] [ taken; laid ]
              Expect.equal kept [ laid ] "only the hand-over to a hero goes"
              Expect.equal (left |> List.map _.Op) [ taken ] "with its reason"

              let d20 =
                  { Faces = [ 15 ]
                    Kept = 15
                    Modifier = 0
                    Total = 15
                    Advantage = Normal }

              let won success = [ Contested(CharacterId "hilde", d20, CharacterId "reed", d20, success) ]
              Expect.equal (Arms.keepFoes road (won true) [ taken ] |> fst) [ taken ] "won"
              Expect.isEmpty (Arms.keepFoes road (won false) [ taken ] |> fst) "lost"

              let yielded =
                  { road with
                      PaidFoes = Set.singleton (CharacterId "reed") }

              Expect.equal (Arms.keepFoes yielded [] [ taken ] |> fst) [ taken ] "he gave up"
          } ]
