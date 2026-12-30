/// A thing that goes from one person to another, neither of them a hero (#618), at the seam hunt's start on the road, when the fight is over.
module RPGGen.Eval.Tests.OthersThingsTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private road =
    { Evolve.ofPages [ (SeamStarts.tryStart "road").Value.Page ] with
        Combat = None }

let private held who kind =
    (road.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy(CharacterId who) && kind item.Kind)).Id

let private blade = held "reed" _.IsWeapon
let private gives thing toward = TransferItem(thing, Destination toward)
let private judge input beat op = OthersThings.dropUntold road input [ beat ] [ op ]

let private kept input beat op =
    let kept, _, _ = judge input beat op
    kept = [ op ]

[<Tests>]
let tests =
    testList
        "a thing between two who are no heroes (#618)"
        [ test "put back a sword that no hero has: Reed keeps his, and the page is told" {
              let op = gives blade "osric"

              let left, refused, told =
                  judge
                      "Hilde puts Osric's longsword back on the cart and thanks him."
                      "Hilde returns the longsword, her eyes never leaving the weapons of the other man."
                      op

              Expect.isEmpty left "nothing moves"
              Expect.equal (refused |> List.map _.Op) [ op ] "refused, with a reason"
              Expect.stringContains told "no hero has the" "told"
          }

          test "what the words or the plan tell of still goes" {
              let name = road.Items[blade].Name
              let op = gives blade "osric"
              Expect.isTrue (kept $"Hilde has Reed hand his {name} to Osric." "He does." op) "the player's words"
              Expect.isTrue (kept "We wait." $"Reed gives Osric the {name}." op) "the plan"
              Expect.isTrue (kept "Reed must give up his weapons." "Osric takes them." op) "loosely, with his name"
              Expect.isFalse (kept "We wait." "The wind blows." op) "nobody said so"
          }

          test "nothing else is looked at" {
              for op in [ gives blade "hilde"; gives blade "here"; gives (held "hilde" _.IsWeapon) "osric" ] do
                  Expect.isTrue (kept "We wait." "The wind blows." op) $"{op}"
          }

          test "no line for the page when the words name no ware" {
              let _, refused, told = judge "We wait." "The wind blows." (gives blade "osric")
              Expect.equal (refused.Length, told) (1, "") "only refused"
          } ]
