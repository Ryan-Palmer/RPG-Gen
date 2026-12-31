/// #545, a thing a new person carries that the answer makes by itself too (docs/design/one-thing.md).
module RPGGen.Core.Tests.OneThingTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private item category srdKey quantity name description destination =
    CreateItem
        { Name = name
          Description = description
          Category = category
          SrdKey = srdKey
          Worth = Some 5
          Destination = Destination destination
          Quantity = quantity }

let private gear = item ItemCategory.Gear None 1

let private person name block concept visual carrying =
    CreateCharacter
        { Name = name
          Pronouns = Some Pronouns.He
          Concept = concept
          Visual = visual
          Description = ""
          StatBlock = block
          Attitude = Indifferent
          Place = Place "here"
          Carrying = carrying }

let private thug name carrying = person name (Some "bandit") "a thug" "a broad man" carrying

/// Every thing's id that a value holds, however deep: no kind of event is forgotten.
let rec private idsIn (value: objnull) : ItemId list =
    match value with
    | null -> []
    | :? ItemId as id -> [ id ]
    | :? string -> []
    | :? System.Collections.IEnumerable as many ->
        [ for one in many do
              yield! idsIn one ]
    | value ->
        let shape = value.GetType()

        if Reflection.FSharpType.IsUnion shape then
            Reflection.FSharpValue.GetUnionFields(value, shape) |> snd |> List.ofArray |> List.collect idsIn
        elif Reflection.FSharpType.IsRecord shape then
            Reflection.FSharpValue.GetRecordFields value |> List.ofArray |> List.collect idsIn
        else
            []

/// Nothing speaks of a thing that is not there, and the world breaks no rule that it kept before.
let private isWhole (start: World) (before: Event list) (events: Event list) =
    let world = Evolve.fold start events

    Expect.isEmpty
        (events |> List.collect idsIn |> List.filter (world.Items.ContainsKey >> not))
        "every event names a thing that is there"

    Expect.isEmpty
        (Invariants.check start world |> List.except (Invariants.check start (Evolve.fold start before)))
        "no invariant broken"

/// The world after an answer with this beat: each live thing of the name with who has it, or the place it lies in.
let private after (start: World) beat ops =
    let applied = Decide.applyInOrder (ctx [ 4 ]) start ops
    Expect.isEmpty applied.Rejected "no op is refused"
    let events = OneThing.settle start beat ops [] applied.Events
    isWhole start applied.Events events
    events, Evolve.fold start events

let private things (world: World) (name: string) =
    world.Items.Values
    |> Seq.filter (fun item -> Slug.ofName item.Name = Slug.ofName name)
    |> Seq.map (fun item ->
        match item.Holder with
        | HeldBy who -> Id.character who
        | InLocation place -> Id.location place
        | InContainer box -> $"in {Id.item box}")
    |> Seq.sort
    |> Seq.toList

let private where beat ops name = things (snd (after world beat ops)) name

let private crate = gear "Heavy Crate" "A large, wooden crate."

[<Tests>]
let tests =
    testList
        "one thing (#545)"
        [ test "a thing a new person carries and the answer makes too is one, with them, as the answer tells it" {
              for ops in
                  [ [ crate "here"; thug "Porter" [ "heavy-crate" ] ]
                    [ thug "Porter" [ "Heavy Crate" ]; crate "here" ]
                    [ thug "Porter" [ "the-heavy-crate" ]; crate "here" ] ] do
                  let _, world = after world "A porter drags a crate." ops
                  let crates = world.Items.Values |> Seq.filter (_.Name >> Cues.words >> Set.contains "crate")
                  let found = Seq.exactlyOne crates
                  Expect.equal found.Holder (HeldBy(CharacterId "porter")) "one crate, the porter's"

                  Expect.equal found.Name "Heavy Crate" "its name"
                  Expect.equal found.Description "A large, wooden crate." "its look"
          }

          test "it is the carrier's when the answer puts it with somebody else, or in a hero's weapon" {
              for toward in [ "old-tam"; "mira-shortsword"; "bram-chain-mail" ] do
                  Expect.equal
                      (where "He clutches it." [ crate toward; thug "Porter" [ "heavy-crate" ] ] "heavy-crate")
                      [ "porter" ]
                      toward
          }

          test "a treasure keeps its worth" {
              let sack = item ItemCategory.Treasure None 1 "Wet Sack" "It clinks." "here"
              let _, world = after world "" [ sack; thug "Porter" [ "wet-sack" ] ]

              Expect.equal
                  (world.Items.Values
                   |> Seq.filter (fun item -> item.Name = "Wet Sack")
                   |> Seq.map _.Kind
                   |> Seq.toList)
                  [ Treasure 5 ]
                  "one, worth 5"
          }

          test "a thing the answer gives a hero is left alone" {
              Expect.equal
                  (where "Mira snatches it." [ crate "mira"; thug "Porter" [ "heavy-crate" ] ] "heavy-crate")
                  [ "mira"; "porter" ]
                  "both stand"
          }

          test "one crate that two carry is one; a crate each, and a halberd each, stay" {
              let two = [ thug "Porter" [ "heavy-crate" ]; thug "Docker" [ "heavy-crate" ] ]
              Expect.equal (where "" (crate "here" :: two) "heavy-crate") [ "porter" ] "one crate"
              Expect.equal (where "" two "heavy-crate") [ "docker"; "porter" ] "a crate each"

              Expect.equal
                  (where "" (crate "here" :: crate "here" :: two) "heavy-crate")
                  [ "docker"; "porter" ]
                  "two made for two"

              let halberd = item ItemCategory.Weapon (Some "halberd") 1 "Old Halberd" "Notched." "here"

              Expect.equal
                  (where "" [ halberd; thug "Porter" [ "old-halberd" ]; thug "Docker" [ "old-halberd" ] ] "old-halberd")
                  [ "docker"; "porter" ]
                  "nobody loses a weapon"
          }

          test "the same thing made twice over for one carrier is one; a pile stays a pile" {
              Expect.equal
                  (where "" [ crate "here"; crate "here"; thug "Porter" [ "heavy-crate" ] ] "heavy-crate")
                  [ "porter" ]
                  "one"

              let pile = item ItemCategory.Gear None 3 "Heavy Crate" "Stacked." "here"

              Expect.equal
                  (where "" [ pile; thug "Porter" [ "heavy-crate" ] ] "heavy-crate").Length
                  2
                  "three lie there, and he has his"
          }

          test "a person written twice, one of them refused, still has the one thing" {
              let keeper = person "Sister Calla" None "a keeper" "grey robes" [ "heavy-crate" ]
              let ops = [ keeper; keeper; crate "here" ]
              let applied = Decide.applyInOrder (ctx [ 4 ]) world ops
              let refused = applied.Idle |> List.map (fun (_, refused) -> refused.Op)
              Expect.equal refused [ keeper ] "the second is refused"
              let events = OneThing.settle world "" ops refused applied.Events
              Expect.equal (things (Evolve.fold world events) "heavy-crate") [ "sister-calla" ] "one crate"
          }

          test "what fell, or nobody can carry, stays where it was made, and in nobody's hands" {
              let place = Id.location world.PartyLocation
              let clerk name = person "Clerk" None "a clerk" "ink on his cuffs" [ name ]
              let ledger = gear "Customs Ledger" "A thick book." "here"

              Expect.equal
                  (where
                      "He sees her. A startled clerk drops a ledger."
                      [ ledger; clerk "customs-ledger" ]
                      "customs-ledger")
                  [ place ]
                  "the ledger lies there"

              Expect.equal
                  (where "He nearly drops his ledger." [ ledger; clerk "customs-ledger" ] "customs-ledger")
                  [ "clerk" ]
                  "nearly is not dropped"

              Expect.equal
                  (where "" [ gear "Black Gondola" "It glides." "here"; clerk "black-gondola" ] "black-gondola")
                  [ place ]
                  "nobody holds a boat"
          }

          test "what a commoner took up as their own is the one thing, and no other is made" {
              let oar = gear "Oar" "A long wooden oar." "here"

              let events, world =
                  after world "" [ oar; person "Gondolier" None "a gondolier" "a long oar in his hands" [ "oar" ] ]

              Expect.equal (things world "Oar") [ "gondolier" ] "one oar"

              for event in events do
                  match event with
                  | TookUp(_, OwnThing.Thing id) ->
                      Expect.isTrue (world.Items.ContainsKey id) "their own thing is there"
                  | _ -> ()
          }

          test "a thing that another op of the answer names is left as it was made" {
              let key = gear "Iron Key" "A rusty key." "here"
              let keeper = person "Keeper" None "a keeper" "a bent man" [ "iron-key" ]
              let handed = TransferItem(ItemId "iron-key", Destination "mira")

              for ops in [ [ key; keeper; handed ]; [ keeper; key; handed ]; [ key; handed; keeper ] ] do
                  Expect.contains (where "He hands Mira the key." ops "Iron Key") "mira" "Mira has it"

              let _, broken = after world "" [ key; keeper; DestroyItem(ItemId "iron-key", "it snaps") ]
              Expect.isTrue (broken.Items[ItemId "iron-key"].Tags.Contains "destroyed") "it snapped"

              let promised = PromiseReward(CharacterId "keeper", 0, Some(ItemId "iron-key"), "help")
              let applied = Decide.applyInOrder (ctx [ 4 ]) world [ key; keeper; promised ]
              let refused = applied.Rejected |> List.map _.Op
              isWhole world applied.Events (OneThing.settle world "" [ key; keeper; promised ] refused applied.Events)
          }

          test "what lies in a thing keeps the thing it lies in" {
              let satchel = gear "Leather Satchel" "Worn." "here"
              let courier = person "Courier" None "a courier" "a thin man" [ "leather-satchel" ]
              let letter = gear "Sealed Letter" "Red wax." "leather-satchel"
              let _, world = after world "" [ satchel; courier; letter ]
              Expect.equal (things world "Sealed Letter") [ "in leather-satchel" ] "the letter"
              Expect.isTrue (world.Items.ContainsKey(ItemId "leather-satchel")) "its satchel"
          }

          test "what a guard wears or wields is never taken from them, nor made plain gear" {
              let whole (events: Event list, world: World) =
                  for event in events do
                      match event with
                      | Equipped(who, id) ->
                          Expect.equal world.Items[id].Holder (HeldBy who) "in their hands"
                          Expect.isFalse world.Items[id].Kind.IsGear "still a weapon or armour"
                      | _ -> ()

              let dropped = gear "Scimitar" "A notched blade, dropped in the mud." "here"
              let events, mud = after world "He drops his scimitar." [ dropped; thug "Porter" [ "scimitar" ] ]
              whole (events, mud)
              Expect.contains (things mud "Scimitar") (Id.location world.PartyLocation) "the loose one lies there"

              let guard name = person name (Some "guard") "a guard" "a grey cloak" [ "shield" ]

              let shield = gear "Shield" "The Doge's seal." "here"
              let events, watch = after world "" [ shield; guard "Guard One"; guard "Guard Two" ]
              whole (events, watch)

              Expect.equal
                  (things watch "Shield")
                  (things world "Shield" @ [ "guard-one"; "guard-two" ] |> List.sort)
                  "a shield each"
          }

          test "their stat block's gear, named again, is the same gear" {
              Expect.equal
                  (where "" [ thug "Porter" [ "scimitar"; "Red Sash" ] ] "Scimitar")
                  [ "porter" ]
                  "one scimitar"

              Expect.equal
                  (where "" [ thug "Porter" [ "scimitar"; "Red Sash" ] ] "Red Sash")
                  [ "porter" ]
                  "and his sash"
          }

          test "a weapon or armour holds nothing: the thing is with whoever has it, or lies beside it" {
              Expect.equal (where "" [ crate "mira-shortsword" ] "heavy-crate") [ "mira" ] "in her hands"
              Expect.equal (where "" [ crate "bram-shield" ] "heavy-crate") [ "bram" ] "in his"

              let withClub =
                  fst (apply world [ item ItemCategory.Weapon (Some "club") 1 "Club" "" "here"; gear "Boot" "" "mira" ])

              Expect.equal
                  (things (snd (after withClub "" [ crate "club" ])) "heavy-crate")
                  [ Id.location world.PartyLocation ]
                  "beside the club"

              let dagger = item ItemCategory.Weapon (Some "dagger") 1 "Dagger" "" "boot"

              Expect.equal
                  (things (snd (after withClub "" [ dagger ])) "dagger")
                  [ "in boot" ]
                  "a dagger in a boot is fine"
          }

          test "a thing named by an id has a name to read, and the name gives the same id (the rehearsal)" {
              for carried, name in
                  [ "barnaby-rope", "barnaby rope"
                    "healer-s-kit", "healer's kit"
                    "the-ledger-of-tides", "the ledger of tides"
                    "lantern-1", "lantern 1"
                    "Red-dyed Cloak", "Red-dyed Cloak" ] do
                  let _, world = after world "" [ person "Barnaby" None "a trader" "a wet apron" [ carried ] ]
                  let had = world.Items.Values |> Seq.find (fun item -> item.Id = ItemId(Slug.ofName carried))
                  Expect.equal had.Name name carried
                  Expect.equal (Slug.ofName had.Name) (Slug.ofName carried) "the same id"

              let _, made = after world "" [ gear "crooked-slates" "Loose." "here" ]
              Expect.equal made.Items[ItemId "crooked-slates"].Name "crooked slates" "a thing that lies there"
          }

          test "a thing named by an id and made by itself too is one thing" {
              for made, carried in
                  [ "Messenger's Satchel", "messenger-satchel"
                    "The Messenger's Satchel", "satchel-messenger"
                    "messenger-satchel", "messenger-satchel" ] do
                  let _, world = after world "" [ gear made "Wet leather." "here"; thug "Dying Messenger" [ carried ] ]

                  let satchel =
                      world.Items.Values
                      |> Seq.filter (_.Name >> Cues.words >> Set.contains "satchel")
                      |> Seq.exactlyOne

                  Expect.equal satchel.Holder (HeldBy(CharacterId "dying-messenger")) carried
                  Expect.isFalse (satchel.Name.Contains '-') "a name to read"
          }

          test "a thing that only may be the same is another: the outside review's answers" {
              let here = Id.location world.PartyLocation

              // The guard's own scimitar, and the one in the rack.
              let rack = gear "Scimitar" "A rusted blade in the wall rack." "here"
              Expect.equal (where "" [ thug "Porter" []; rack ] "Scimitar") [ here; "porter" ] "one in the rack"

              // Each of two keys is its own.
              let keys = [ gear "cell-key-1" "Brass." "here"; gear "cell-key-2" "Iron." "here" ]
              let _, cells = after world "" (keys @ [ thug "Porter" [ "cell-key-2" ] ])
              let iron = cells.Items.Values |> Seq.filter (fun item -> item.Description = "Iron.") |> Seq.exactlyOne
              Expect.equal iron.Holder (HeldBy(CharacterId "porter")) "he has the iron key"
              Expect.equal (things cells "cell-key-1") [ here ] "the brass one lies there"

              // The lantern on the table is nobody's.
              let table = gear "Lantern" "On the table." "here"
              let people = [ thug "Ann" [ "ann-lantern" ]; thug "Bo" [ "bo-lantern" ] ]
              let _, room = after world "" (table :: people)

              Expect.equal
                  (List.collect (things room) [ "Lantern"; "Ann Lantern"; "Bo Lantern" ])
                  [ here; "ann"; "bo" ]
                  "three lanterns"

              // Two guards have a lantern each, beside the one that the answer describes.
              let guards = [ thug "Ann" [ "guard-lantern" ]; thug "Bo" [ "guard-lantern" ] ]
              let _, post = after world "" (gear "Guard's Lantern" "On the table." "here" :: guards)
              Expect.equal (things post "Guard Lantern") [ "ann"; "bo" ] "one each"
              Expect.equal (things post "Guard's Lantern") [ here ] "one on the table"

              // Lamp oil is no oil lamp.
              let lamp = gear "Oil Lamp" "Lit, on the shelf." "here"
              let _, shop = after world "" [ lamp; thug "Porter" [ "lamp-oil" ] ]
              Expect.equal (List.collect (things shop) [ "Oil Lamp"; "Lamp Oil" ]) [ here; "porter" ] "a lamp, and oil"
          }

          test "somebody who has a thing already does not get it a second time under its id" {
              let had = gear "Old Tam's Pipe" "Clay." "old-tam"
              let before = fst (apply world [ had ])

              // What Decide makes for a person of the story who comes again.
              let made name =
                  ItemCreated
                      { Id = ItemId $"{name}-2"
                        Name = name
                        Kind = Gear
                        Description = ""
                        Holder = HeldBy(CharacterId "old-tam")
                        Quantity = 1
                        Tags = Set.empty }

              for name in [ "old-tam-s-pipe"; "old-tam-pipe" ] do
                  Expect.isEmpty (OneThing.settle before "" [] [] [ made name ]) name

              Expect.equal (OneThing.settle before "" [] [] [ made "old-tam-hat" ]).Length 1 "his hat is new"
              let broken = [ made "old-tam-pipe"; ItemDestroyed(ItemId "old-tam-pipe-2", "it snaps") ]
              Expect.equal (OneThing.settle before "" [] [] broken).Length 2 "one that another op names stays"
          } ]
