/// The page after the whole party falls (#389, Aftermath.fs).
module RPGGen.Core.Tests.AftermathTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, private bramId = CharacterId "mira", CharacterId "bram"

let private falls id =
    let hp =
        { world.Characters[id].Hp with
            Current = 0 }

    [ Damaged(id, 9, Slashing, "a blade", hp)
      LifeChanged(id, Down)
      ConditionAdded(id, Unconscious, None) ]

let private stably id = falls id @ [ DeathSaveRolled(id, DeathSaves.stable) ]

let private stable = List.collect stably [ miraId; bramId ]

/// The fixture's world with somebody more in it, everybody hostile who is named so, then `events`.
let private with' (foes: (string * string) list) (events: Event list) =
    let made, _ = apply world (foes |> List.map (fun (name, block) -> npc name (Some block)))

    let hostile =
        foes |> List.map (fun (name, _) -> AttitudeChanged(CharacterId(name.ToLowerInvariant()), Hostile))

    Evolve.fold made (hostile @ events)

let private aftermath before = Expect.wantSome (Aftermath.after (fun _ -> true) 7UL 3 before) "an aftermath"

let private place (current: World) name = current.Characters[CharacterId name].Location

let private holders (current: World) =
    current.Items.Values
    |> Seq.filter _.Kind.IsWeapon
    |> Seq.map (fun item -> item.Name, item.Holder)
    |> Map.ofSeq

/// What every aftermath with somebody alive must hold.
let private settled (before: World) =
    let aftermath = aftermath before
    let after = Evolve.fold before aftermath.Events
    let party = after.Party |> List.map (fun id -> after.Characters[id])
    Expect.isTrue (party |> List.exists Sheet.canAct) "somebody can act"
    Expect.isTrue (party |> List.forall (fun hero -> hero.Life <> Down)) "nobody is left between life and death"
    Expect.isNone after.Combat "no fight"
    Expect.isEmpty (Invariants.check before after) "the invariants"
    Expect.isEmpty (Encounter.foesAt after after.PartyLocation) "no foe is on them as they wake"
    Expect.equal after.PartyLocation before.PartyLocation "the party is where it fell"
    Expect.isNone (Aftermath.after (fun _ -> true) 7UL 4 after) "once: the next page is an ordinary one"
    aftermath, after

[<Tests>]
let tests =
    testList
        "aftermath (#389)"
        [ test "only when every living member is down, with no fight on" {
              Expect.isNone (Aftermath.after (fun _ -> true) 7UL 3 (with' [] [])) "all up"
              Expect.isNone (Aftermath.after (fun _ -> true) 7UL 3 (with' [] (stably miraId))) "Bram stands"

              Expect.isNone
                  (Aftermath.after
                      (fun _ -> true)
                      7UL
                      3
                      (with' [] [ LifeChanged(miraId, Dead); LifeChanged(bramId, Dead) ]))
                  "all dead: the book has ended"
          }

          test "captured: the captors stay, no longer fighting, and one of them holds the weapons" {
              let aftermath, after = settled (with' [ "Guard", "guard"; "Goblin", "goblin-warrior" ] stable)
              Expect.isTrue aftermath.Kind.IsCaptured "a guard takes prisoners"

              for name in [ "guard"; "goblin" ] do
                  let foe = after.Characters[CharacterId name]
                  Expect.equal foe.Location after.PartyLocation "somebody to talk to"
                  Expect.equal foe.Attitude Indifferent "who no longer fights"

              for weapon in [ "Shortsword"; "Longsword" ] do
                  Expect.equal (holders after).[weapon] (HeldBy(CharacterId "guard")) "the weapons are in sight"

              Expect.isEmpty (Set.intersect (mira' after).Equipped (Set [ ItemId "shortsword" ])) "not in her hand"
              Expect.equal (mira' after).Purse (mira' world).Purse "coin stays"
          }

          test "the party's prisoner is freed by those who capture or rob it, and is led no more" {
              let rook = CharacterId "rook"

              let after foe block =
                  let before = with' [ "Rook", "bandit"; foe, block ] []

                  let bound = Evolve.fold before (AttitudeChanged(rook, Indifferent) :: BoundSet(rook, true) :: stable)

                  Expect.contains (Escorted.along bound |> List.map _.Id) rook "led till now"
                  let aftermath, after = settled bound
                  let isLed = Escorted.along after |> List.exists (fun other -> other.Id = rook)
                  Expect.equal isLed aftermath.Kind.IsLeftForDead "led no more, but by beasts' doing"
                  aftermath, after, World.isBound after after.Characters[rook]

              let captured, there, isBound = after "Guard" "guard"
              Expect.isTrue captured.Kind.IsCaptured "captured"
              Expect.isFalse isBound "free"
              Expect.equal (place there "rook") there.PartyLocation "with his friends"
              Expect.equal (captured.Freed |> List.map _.Name) [ "Rook" ] "the page can tell it"

              let robbed, gone, isBound = after "Goblin" "goblin-warrior"
              Expect.isTrue robbed.Kind.IsRobbed "robbed"
              Expect.isFalse isBound "free"
              Expect.equal (place gone "rook") (place gone "goblin") "off with them"

              let beasts, still, isBound = after "Wolfish" "wolf"
              Expect.isTrue beasts.Kind.IsLeftForDead "beasts"
              Expect.isTrue isBound "a wolf unties nobody"
              Expect.isEmpty beasts.Freed "nobody"
              Expect.equal (place still "rook") still.PartyLocation "still there"
          }

          test "a hidden captor is in sight afterwards, as the page names them" {
              let hiding = TagSet(EntityRef.Character(CharacterId "guard"), "hidden")
              let _, after = settled (with' [ "Guard", "guard" ] (hiding :: stable))
              Expect.isFalse (after.Characters[CharacterId "guard"].Tags.Contains "hidden") "somebody to speak to"
          }

          test "robbed: they go by a way the party can follow, with the weapons, and no danger is ever about them" {
              let aftermath, after = settled (with' [ "Goblin", "goblin-warrior"; "Wolfish", "wolf" ] stable)
              let cave = after.Locations.Values |> Seq.find (fun place -> place.Name = "Ledge Cave")

              match aftermath.Kind with
              | Aftermath.Kind.Robbed way ->
                  Expect.equal way.To cave.Id "next door"
                  Expect.contains after.Locations[after.PartyLocation].Exits way "by an exit of the party's place"
              | other -> failtest $"{other}"

              for name in [ "goblin"; "wolfish" ] do
                  Expect.equal (place after name) cave.Id "gone there"
                  Expect.isFalse (Dangers.mayThreaten after.Characters[CharacterId name]) "never comes back for them"

              Expect.equal (holders after).["Longsword"] (HeldBy(CharacterId "goblin")) "it can be won back"
          }

          test "a cruel foe takes no prisoners: a bandit captain robs and goes, so no threat is left standing (#578)" {
              let aftermath, after = settled (with' [ "Captain", "bandit-captain" ] stable)
              Expect.isTrue aftermath.Kind.IsRobbed "robbed"
              Expect.notEqual (place after "captain") after.PartyLocation "gone"
              Expect.equal (holders after).["Longsword"] (HeldBy(CharacterId "captain")) "with what was taken"

              let guarded, _ = settled (with' [ "Captain", "bandit-captain"; "Guard", "guard" ] stable)
              Expect.isTrue guarded.Kind.IsCaptured "a guard still takes prisoners"
          }

          test "a cruel foe of the story's own people stays, since the plan needs them (#578)" {
              let before = with' [ "Captain", "bandit-captain" ] stable
              let arc = Expect.wantOk (StoryArc.ofSpine before before.PartyLocation 0 ArcTests.spine) "an arc"

              let entry =
                  { arc.Cast.Head with
                      Key = CastKey "captain"
                      Name = "Captain"
                      Bound = Some(EntityRef.Character(CharacterId "captain"), 0) }

              let planned =
                  { before with
                      Arc = Some { arc with Cast = entry :: arc.Cast } }

              Expect.isTrue (Dangers.isCast planned (CharacterId "captain")) "one of the cast"
              let aftermath, after = settled planned
              Expect.isTrue aftermath.Kind.IsCaptured "as before #578"
              Expect.equal (place after "captain") after.PartyLocation "still there"
          }

          test "robbers with no way out the party could follow are captors" {
              let before = with' [ "Goblin", "goblin-warrior" ] stable
              let here = before.Locations[before.PartyLocation]

              let locked =
                  { here with
                      Exits = here.Exits |> List.map (fun way -> { way with Tags = Set [ "locked" ] }) }

              let aftermath, _ =
                  settled
                      { before with
                          Locations = before.Locations.Add(here.Id, locked) }

              Expect.isTrue aftermath.Kind.IsCaptured "locked"

              let unknown = Expect.wantSome (Aftermath.after (fun _ -> false) 7UL 3 before) "an aftermath"
              Expect.isTrue unknown.Kind.IsCaptured "no way the players know of"
          }

          test "robbers go neither to a safe place nor to another foe's, while there is another way" {
              let before = with' [ "Goblin", "goblin-warrior"; "Wolf", "wolf" ] stable
              let here = before.Locations[before.PartyLocation]
              let first = here.Exits.Head

              let mill =
                  { before.Locations[first.To] with
                      Id = LocationId "mill"
                      Name = "Mill" }

              let toMill =
                  { first with
                      To = mill.Id
                      Label = "the mill lane" }

              let two =
                  { before with
                      Locations =
                          before.Locations.Add(mill.Id, mill).Add(here.Id, { here with Exits = [ first; toMill ] }) }

              let went (world: World) = (Expect.wantSome (Aftermath.after (fun _ -> true) 7UL 3 world) "one").Kind
              let wolf = CharacterId "wolf"
              Expect.equal (went two) (Aftermath.Kind.Robbed first) "the first way, when nothing speaks against it"

              Expect.equal
                  (went (Evolve.fold two [ PlaceJudged(first.To, true) ]))
                  (Aftermath.Kind.Robbed toMill)
                  "not to the safe place"

              Expect.equal
                  (went (Evolve.fold two [ CharacterMoved(wolf, first.To) ]))
                  (Aftermath.Kind.Robbed toMill)
                  "not to the wolf's"

              Expect.equal
                  (went (Evolve.fold two [ PlaceJudged(first.To, true); PlaceJudged(mill.Id, true) ]))
                  (Aftermath.Kind.Robbed first)
                  "a safe place, when there is no other"
          }

          test "left for dead: beasts and the mindless wander off and take nothing" {
              for block in [ "wolf"; "skeleton" ] do
                  let aftermath, after = settled (with' [ "Foe", block ] stable)
                  Expect.isTrue aftermath.Kind.IsLeftForDead block
                  Expect.notEqual (place after "foe") after.PartyLocation "gone"
                  Expect.equal (holders after).["Longsword"] (HeldBy bramId) "nothing taken"

              let aftermath, _ = settled (with' [] stable)
              Expect.equal aftermath.Kind (Aftermath.Kind.LeftForDead None) "nobody there"
          }

          test "somebody friendly who is there tends them; the kind stays" {
              let friend = AttitudeChanged(CharacterId "old-tam", Friendly)
              let aftermath, _ = settled (with' [ "Goblin", "goblin-warrior" ] (friend :: stable))
              Expect.equal (aftermath.Friend |> Option.map _.Name) (Some "Old Tam") "Tam"
              Expect.isTrue aftermath.Kind.IsRobbed "still robbed"
          }

          test "what a quest, a promise or a clue needs is never taken" {
              let quest title =
                  QuestStarted
                      { Id = QuestId "q"
                        Title = title
                        Goal = "Bring it home"
                        Notes = []
                        Status = Active }

              let named =
                  ItemCreated
                      { Id = ItemId "dawnblade"
                        Name = "Dawnblade"
                        Kind = Weapon "longsword"
                        Description = "an heirloom"
                        Holder = HeldBy bramId
                        Quantity = 1
                        Tags = Set.empty }

              let guard = [ "Guard", "guard" ]

              let noted =
                  match quest "The road north" with
                  | QuestStarted quest ->
                      QuestStarted
                          { quest with
                              Notes = [ "The smith wants the Longsword back." ] }
                  | other -> other

              let _, kept = settled (with' guard (noted :: stable))
              Expect.equal (holders kept).["Longsword"] (HeldBy bramId) "a plain weapon that a quest's note names"
              Expect.equal (holders kept).["Shortsword"] (HeldBy(CharacterId "guard")) "but not the other"
              let _, plain = settled (with' guard (named :: stable))
              Expect.equal (holders plain).["Dawnblade"] (HeldBy(CharacterId "guard")) "taken when nothing needs it"
              let _, kept = settled (with' guard (named :: quest "The Dawnblade" :: stable))
              Expect.equal (holders kept).["Dawnblade"] (HeldBy bramId) "the quest's"

              let promise =
                  PromiseMade
                      { Id = PromiseId "p"
                        From = bramId
                        Amount = 0
                        Item = Some(ItemId "dawnblade")
                        For = "the ferry"
                        Made = world.Clock
                        Open = true }

              let _, kept = settled (with' guard (named :: promise :: stable))
              Expect.equal (holders kept).["Dawnblade"] (HeldBy bramId) "promised"

              let clue =
                  { Text = "runes on the hilt"
                    Site = OnThing(ItemId "dawnblade")
                    FoundOn = None }

              let notebook =
                  { world.Notebook with
                      Secrets =
                          [ { Truth = "The hilt names the heir."
                              Clues = [ clue ]
                              EarnedOn = None
                              ToldOn = None } ] }

              let _, kept = settled (with' guard (named :: NotebookUpdated notebook :: stable))
              Expect.equal (holders kept).["Dawnblade"] (HeldBy bramId) "a clue is on it"
          }

          test "the dying settle by their own saves; the dead stay dead, and with nobody left the book ends" {
              let dying = with' [ "Goblin", "goblin-warrior" ] (falls miraId @ falls bramId)

              let seeds =
                  [ 1UL .. 60UL ] |> List.map (fun seed -> (Aftermath.after (fun _ -> true) seed 3 dying).Value)

              let deaths (aftermath: Aftermath.Aftermath) =
                  aftermath.Events
                  |> List.filter (function
                      | LifeChanged(_, Dead) -> true
                      | _ -> false)
                  |> List.length

              for aftermath in seeds do
                  let after = Evolve.fold dying aftermath.Events
                  let dead = after.Party |> List.filter (fun id -> after.Characters[id].Life = Dead) |> List.length
                  Expect.equal dead (deaths aftermath) "nobody is revived"
                  Expect.equal aftermath.Kind.IsAllDied (World.partyDead after) "the end only when all are dead"

                  if not aftermath.Kind.IsAllDied then
                      Expect.isTrue
                          (after.Party |> List.exists (fun id -> Sheet.canAct after.Characters[id]))
                          "somebody can act"
                  else
                      Expect.equal (holders after).["Longsword"] (HeldBy bramId) "nothing more is told of"

              Expect.isTrue (seeds |> List.exists _.Kind.IsAllDied) "some lose everybody"
              Expect.isTrue (seeds |> List.exists (fun aftermath -> deaths aftermath = 1)) "some lose one"

              let one = with' [ "Goblin", "goblin-warrior" ] (LifeChanged(miraId, Dead) :: stably bramId)
              let _, after = settled one
              Expect.equal (mira' after).Life Dead "the dead stay dead"
          } ]
