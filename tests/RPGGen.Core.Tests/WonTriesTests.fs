/// What a hero can have from a won act that did nothing to a foe (#400): only what the state allows.
module RPGGen.Core.Tests.WonTriesTests

open Expecto
open RPGGen.Core
open RPGGen.Core.WonTries
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private foeId = CharacterId "bandit"

let private change id (edit: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map edit) }

let private hurt id =
    change id (fun one ->
        { one with
            Hp = { one.Hp with Current = one.Hp.Max - 1 } })

let private whole id =
    change id (fun one ->
        { one with
            Hp = { one.Hp with Current = one.Hp.Max } })

/// Nobody is hurt, and Mira owns `things` alone.
let private ready (things: (string * ItemKind) list) =
    let thing = world.Items.Values |> Seq.head

    let items =
        things
        |> List.map (fun (name, kind) ->
            ItemId name,
            { thing with
                Id = ItemId name
                Name = name
                Kind = kind
                Holder = HeldBy miraId })

    { world with Items = Map.ofList items } |> whole miraId |> whole bramId

let private act intent : PlannedAction =
    { Actor = miraId
      Intent = intent
      Kind = Check("a try", SkillCheck Medicine, Difficulty.Easy, Normal, None) }

let private odds word others : Map<string, float> option =
    Some(Map.ofList ((word, 0.95) :: (others |> List.map (fun other -> other, 0.01))))

[<Tests>]
let tests =
    testList
        "what a won try gives (#400)"
        [ test "a wound is offered only for someone who is hurt" {
              let bound world = offered world None (act "Mira binds the wound") |> List.filter _.IsBound
              Expect.isEmpty (bound (ready [])) "nobody is hurt"
              Expect.equal (ready [] |> hurt bramId |> bound) [ Bound bramId ] "Bram is"
          }

          test "a friend is offered while alive, and a foe only when there is one" {
              let near world = offered world (Some foeId) (act "Mira runs to Bram")
              Expect.contains (near (ready [])) (Beside bramId) "Bram is there"
              Expect.contains (near (ready [])) (Sees foeId) "the foe"

              let gone = ready [] |> change bramId (fun one -> { one with Life = Dead })
              Expect.isFalse (near gone |> List.contains (Beside bramId)) "Bram is dead"
              Expect.isFalse (offered (ready []) None (act "Mira looks") |> List.exists _.IsSees) "no foe"
          }

          test "a thing in hand is the hero's own: the one the words name, else a weapon" {
              let world = ready [ "Dagger", Weapon "dagger"; "Tin Whistle", Gear ]
              let things intent = offered world None (act intent) |> List.filter _.IsInHand
              Expect.equal (things "Mira pulls out her whistle") [ InHand(ItemId "Tin Whistle") ] "named"
              Expect.equal (things "Mira gets ready") [ InHand(ItemId "Dagger") ] "a weapon"

              Expect.equal
                  (things "Mira lifts the guard's pouch")
                  [ InHand(ItemId "Dagger") ]
                  "never what is not theirs"
          }

          test "nobody who is held gets firm ground" {
              let world =
                  ready []
                  |> change miraId (fun one ->
                      { one with
                          Conditions = one.Conditions.Add(Grappled, None) })

              Expect.isFalse (offered world None (act "Mira gets up") |> List.contains Footing) "held"
          }

          test "a gain counts only when it is clear in both orders" {
              let gains = [ Breath; Footing ]
              let breath = odds "1" [ "2"; none ]
              Expect.equal (verdict gains [ breath; breath ]) (Some Breath) "clear"
              Expect.equal (verdict gains [ breath; odds "2" [ "1"; none ] ]) None "the orders differ"
              Expect.equal (verdict gains [ odds none [ "1"; "2" ]; odds none [ "1"; "2" ] ]) None "none of these"
              Expect.equal (verdict gains [ breath; None ]) None "a failed call"
          }

          test "a weapon taken in hand is ready and the other is put away; another thing changes nothing" {
              let dagger, sword = ItemId "Dagger", ItemId "Longsword"

              let world =
                  ready [ "Dagger", Weapon "dagger"; "Longsword", Weapon "longsword"; "Tin Whistle", Gear ]
                  |> change miraId (fun one ->
                      { one with
                          Equipped = Set.singleton sword })

              Expect.equal
                  (events world miraId (InHand dagger))
                  [ Unequipped(miraId, sword); Equipped(miraId, dagger) ]
                  "the dagger"

              Expect.isEmpty (events world miraId (InHand sword)) "in hand already"
              Expect.isEmpty (events world miraId (InHand(ItemId "Tin Whistle"))) "no weapon"
              Expect.isEmpty (events world miraId Footing) "no thing"
          }

          test "a broken thing and armour are not offered" {
              let world =
                  ready [ "Dagger", Weapon "dagger"; "Longsword", Weapon "longsword"; "Round Shield", Armor "shield" ]

              let broken =
                  { world with
                      Items =
                          world.Items.Change(
                              ItemId "Dagger",
                              Option.map (fun item ->
                                  { item with
                                      Tags = item.Tags.Add "destroyed" })
                          ) }

              let inHand =
                  possible broken None (act "Mira raises her shield, dagger and longsword") |> List.filter _.IsInHand

              Expect.equal inHand [ InHand(ItemId "Longsword") ] "the whole weapon"
          }

          test "a hero watches the foe that stood as the turn began, and no other in its place" {
              let foe id name life =
                  { world.Characters[miraId] with
                      Id = CharacterId id
                      Name = name
                      Life = life
                      Attitude = Hostile }

              let fighter id =
                  { Id = CharacterId id
                    Side = FoeSide
                    Initiative = 1
                    Zone = None }

              let began life =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.add (CharacterId "bandit") (foe "bandit" "Bandit" Alive)
                          |> Map.add (CharacterId "ogre") (foe "ogre" "Ogre" life)
                      Combat =
                          Some
                              { Round = 1
                                Order = [ fighter "bandit"; fighter "ogre" ]
                                Timers = []
                                StartedOnPage = 1
                                Fled = None
                                Edges = None } }

              Expect.equal (watched (began Alive) (act "Mira studies the ogre")) (Some(CharacterId "ogre")) "named"
              Expect.isNone (watched (began Dead) (act "Mira studies the ogre")) "dead already"

              let captain =
                  let began = began Dead

                  { began with
                      Characters =
                          began.Characters.Change(
                              CharacterId "ogre",
                              Option.map (fun one -> { one with Name = "Bandit Captain" })
                          ) }

              Expect.isNone (watched captain (act "Mira studies the bandit captain")) "not the bandit in his place"
              Expect.equal (watched captain (act "Mira studies the bandit")) (Some(CharacterId "bandit")) "the bandit"
              Expect.equal (watched (began Dead) (act "Mira looks about")) (Some(CharacterId "bandit")) "none named"
          }

          test "two right gains share the odds, and one is still given" {
              let shared = Some(Map.ofList [ "1", 0.3; "2", 0.65; none, 0.05 ])
              Expect.equal (verdict [ Breath; Footing ] [ shared; shared ]) (Some Footing) "the likelier"
              let doubtful = Some(Map.ofList [ "1", 0.3; "2", 0.35; none, 0.35 ])
              Expect.equal (verdict [ Breath; Footing ] [ shared; doubtful ]) None "one order is not sure of any"
          } ]
