/// What stands though a roll was lost (#605): the facts, the line that both writers read, and the frozen set.
module RPGGen.Eval.Tests.StillStandsTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private market = ResolverSet.worldOf "seam:market"
let private beaten = ResolverSet.worldOf "seam:beaten"

let private roll check against : PlannedAction =
    { Actor = CharacterId "fenn"
      Intent = "Fenn does it"
      Kind = Check("a try", SkillCheck check, Medium, Normal, against |> Option.map ObstacleId) }

let private stands world input check against = PlainDeal.standing world input (roll check against)
let private played face world action = Mechanics.run (Rng.fixedRolls [ face ]) world [ action ]

let private note face world input action =
    let mechanics = played face world action
    OutcomePrompts.note world mechanics.World mechanics [] input

let private buys = "Fenn buys the tower key for five gold."
let private claims = "Fenn gives Marta the locket and asks for the forty gold."

[<Tests>]
let tests =
    testList
        "what stands though a roll was lost (#605)"
        [ test "a ware that the words name, at its price" {
              let key = Some(PlainDeal.ForSale("Chandler Ilse", [ "Tower Key", 5 ]))
              Expect.equal (stands market buys Persuasion (Some "chandler-ilse")) key "the key alone"
              Expect.equal (stands market "Fenn buys the tower key from Ilse." Persuasion None) key "the words name her"
              Expect.isNone (stands market "Fenn asks Ilse to come along." Persuasion (Some "chandler-ilse")) "no ware"
              Expect.isNone (stands market buys Deception (Some "chandler-ilse")) "a lie may cost it"
          }

          test "a promise, while the party has what it is for" {
              Expect.equal
                  (stands market claims Persuasion (Some "widow-marta"))
                  (Some(PlainDeal.Due("Widow Marta", [ 40, "bringing back her silver locket" ])))
                  "Fenn has the locket"

              let lost =
                  { market with
                      Items = market.Items |> Map.filter (fun _ item -> not (item.Name.Contains "Locket")) }

              Expect.isNone (stands lost claims Persuasion (Some "widow-marta")) "nothing is due"
          }

          test "beaten foes with what they openly carry, dead ones too; not a body that was only found" {
              let search world against =
                  match stands world "Fenn searches them." Investigation against with
                  | Some(PlainDeal.Yielded foes) -> foes |> List.map (fun (_, name, _) -> name)
                  | _ -> []

              Expect.equal (search beaten None) [ "Rask"; "Tully" ] "both"
              Expect.equal (search beaten (Some "rask")) [ "Rask" ] "the one it is against"
              Expect.isEmpty (search market None) "nobody beaten"

              let dead (world: World) =
                  { world with
                      Characters =
                          world.Characters.Change(
                              CharacterId "rask",
                              Option.map (fun rask -> { rask with Life = Dead })
                          ) }

              Expect.equal (search (dead beaten) (Some "rask")) [ "Rask" ] "killed by the party"
              Expect.isEmpty (search (dead { beaten with PaidFoes = Set.empty }) (Some "rask")) "a body in the story"
              Expect.isEmpty (search { beaten with Items = Map.empty } None) "they carry nothing"
              Expect.isNone (stands beaten "Fenn looks about." Perception None) "a look about"
          }

          test "a hidden thing is not named" {
              let id = (beaten.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy(CharacterId "rask"))).Id

              let hiding =
                  { beaten with
                      Items =
                          beaten.Items.Change(
                              id,
                              Option.map (fun item ->
                                  { item with
                                      Name = "Bone Whistle"
                                      Tags = item.Tags.Add "hidden" })
                          ) }

              let told = note 1 hiding "Fenn searches Rask." (roll Investigation (Some "rask"))
              Expect.stringContains told "STILL STANDS" "told"
              Expect.isFalse (told.Contains "Whistle") "not the whistle"
          }

          test "only a lost roll is told of" {
              let sale = roll Persuasion (Some "chandler-ilse")
              Expect.stringContains (note 1 market buys sale) "sells the Tower Key for 5 gold all the same" "lost"
              Expect.equal (note 20 market buys sale) "" "won"

              Expect.stringContains
                  (note 1 market claims (roll Persuasion (Some "widow-marta")))
                  "owes the party 40 gold for bringing back her silver locket"
                  "the pay"
          }

          test "a lost search leaves the hands of the beaten open, and nobody else's" {
              let kept world action =
                  PlainDeal.kept world "Fenn searches Rask." (played 1 world action).Played |> PlainDeal.yielded

              Expect.equal (kept beaten (roll SleightOfHand (Some "rask"))) (Set.singleton (CharacterId "rask")) "Rask"
              Expect.isEmpty (kept beaten (roll SleightOfHand (Some "chandler-ilse"))) "Ilse"
          }

          test "the frozen set: 48 lines, and every roll in it is lost where something stands" {
              let items =
                  ResolverSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", "resolver-stands-blind.json"))

              Expect.equal items.Length 48 "lines"

              for item in items do
                  let world = ResolverSet.worldOf item.Fixture
                  let mechanics = Mechanics.run (Rng.fixedRolls item.Dice) world item.Actions
                  Expect.isFalse (Denials.partyWon world mechanics.Rolls) $"lost: {item.Fixture}"

                  for label in item.Labels do
                      ResolverSet.score label [] [] [] |> ignore
          } ]
