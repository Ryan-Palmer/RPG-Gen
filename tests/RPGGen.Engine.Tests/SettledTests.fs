/// What code settled after the beat, as the storyteller alone is told it (#582, docs/design/told-facts.md). No model call.
module RPGGen.Engine.Tests.SettledTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private world = NotebookPromptTests.world
let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private tam = NotebookPromptTests.tam
let private sword = ItemId "mira-shortsword"
let private pages = [ NotebookPromptTests.blank 0 ]
let private seenIn (after: World) = PlayersView.seenOn pages [] "Old Tam" after

let private factsOf before events =
    let after = Evolve.fold before events
    Slice.settledFacts (seenIn after) before after events

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private refuse op =
    { Op = op
      Errors = [ "leave the op out" ] }

let private noteOf before events rejected played words =
    let after = Evolve.fold before events
    SettledPrompts.note (seenIn after) before after events rejected played words

let private give holder = ItemTransferred(sword, HeldBy holder)

let private hurt (who: CharacterId) =
    { world with
        Characters =
            world.Characters.Add(
                who,
                { world.Characters[who] with
                    Hp =
                        { world.Characters[who].Hp with
                            Current = 1 } }
            ) }

let private bramsUses count =
    { world with
        Characters =
            world.Characters.Add(
                bramId,
                { world.Characters[bramId] with
                    Resources =
                        Map
                            [ "second-wind",
                              { Current = count
                                Max = 2
                                Recharge = OneOnShortRest }
                              "spell-slots-1",
                              { Current = 0
                                Max = 2
                                Recharge = OnLongRest } ] }
            ) }

[<Tests>]
let tests =
    testList
        "what code settled (#582)"
        [ test "a spell on somebody elsewhere is told as not cast, unless this page brings them here (#624)" {
              let world =
                  Setup.opening Samples.compass
                  |> Result.defaultWith (failwithf "opening: %A")
                  |> Evolve.fold Evolve.empty

              let elsewhere =
                  { world.Locations[world.PartyLocation] with
                      Id = LocationId "home"
                      Name = "Home" }

              let nan =
                  { world.Characters[CharacterId "mira"] with
                      Id = CharacterId "nan"
                      Name = "Nan"
                      Kind = NonPlayer
                      Location = elsewhere.Id }

              let apart = Evolve.fold world [ LocationCreated elsewhere; CharacterCreated nan ]
              let bram = CharacterId "bram"

              let refused =
                  [ act bram "Bram prays" (Cast(SpellId "cure-wounds", [ nan.Id ])),
                    [ Refused(bram, "no Cure Wounds is cast: Nan is not here") ] ]

              let told events = (noteOf apart events [] refused "").Contains "No Cure Wounds is cast: Nan is not here"
              Expect.isTrue (told []) "she is away"
              Expect.isFalse (told [ CharacterMoved(nan.Id, world.PartyLocation) ]) "called back on this page"
          }

          test "a thing that leaves a hero is told with who had it, and one that stays is no news" {
              Expect.equal
                  (factsOf world [ give tam ])
                  [ "Shortsword: no longer with Mira, now with Old Tam" ]
                  "Mira had it"

              Expect.isEmpty (factsOf world [ give miraId ]) "she had it already"
              Expect.isEmpty (factsOf world [ give tam; give miraId ]) "given and given back"
              let toTam = Evolve.fold world [ give tam ]
              Expect.equal (factsOf toTam [ give bramId ]) [ "Shortsword: now with Bram" ] "it left no hero"
          }

          test "a made thing is told with its holder, two of a kind both" {
              let dagger id holder =
                  ItemCreated
                      { world.Items[sword] with
                          Id = ItemId id
                          Name = "Dagger"
                          Description = "A plain blade."
                          Holder = holder }

              Expect.equal
                  (factsOf world [ dagger "dagger-a" (HeldBy miraId); dagger "dagger-b" (HeldBy bramId) ])
                  [ "there is Dagger: A plain blade; Mira has it"; "there is Dagger: A plain blade; Bram has it" ]
                  "each hero's"

              Expect.equal
                  (factsOf world [ dagger "dagger-c" (InLocation world.PartyLocation) ])
                  [ "there is Dagger: A plain blade." ]
                  "on the ground, as before"
          }

          test "a full cure is told as one, a part of it as before" {
              let hp = world.Characters[bramId].Hp
              let healed current = Healed(bramId, 3, { hp with Current = current })

              Expect.equal
                  (factsOf (hurt bramId) [ healed hp.Max ])
                  [ "Bram is wholly healed: no wound is left" ]
                  "full"

              Expect.equal (factsOf (hurt bramId) [ healed 4 ]) [ "Bram recovers some strength" ] "in part"

              Expect.equal
                  (factsOf (hurt bramId) [ healed 4; healed hp.Max ])
                  [ "Bram is wholly healed: no wound is left" ]
                  "two cures, one line"

              Expect.contains
                  (factsOf
                      (hurt bramId)
                      [ healed hp.Max; Damaged(bramId, 2, Slashing, "a blade", { hp with Current = hp.Max - 2 }) ])
                  "Bram recovers some strength"
                  "hurt again after it"
          }

          test "the Resolver's facts and a fight's are as they were" {
              let after = Evolve.fold world [ give tam ]
              Expect.equal (Slice.facts world after [ give tam ]) [ "Shortsword: now with Old Tam" ] "the Resolver's"

              Expect.equal
                  (Slice.playersFacts (seenIn after) world after [ give tam ])
                  [ "Shortsword: now with Old Tam" ]
                  "a round's"
          }

          test "nothing settled: no note" {
              Expect.equal
                  (noteOf
                      world
                      [ give tam ]
                      []
                      [ act bramId "sits down" (NoRoll "ordinary"), [ Unrolled bramId ] ]
                      "gold")
                  ""
                  "none"
          }

          test "coin that did not move is told when the words speak of coin, and a keeper's purse never is" {
              let pay who = refuse (ChangeGold(who, -20))
              let none = "No coin changes hands on this page"
              Expect.stringContains (noteOf world [] [ pay miraId ] [] "Mira pays Tam") none "nobody"
              Expect.equal (noteOf world [] [ pay miraId ] [] "Mira looks at Tam") "" "no word of coin"
              Expect.equal (noteOf world [] [ pay tam ] [] "Tam pays Mira") "" "not the party's"

              Expect.stringContains
                  (noteOf world [ GoldChanged(bramId, -1) ] [ pay miraId ] [] "Mira pays Tam")
                  "No coin leaves or reaches Mira"
                  "Bram paid"

              Expect.equal
                  (noteOf world [ GoldChanged(miraId, -1) ] [ pay miraId ] [] "Mira pays Tam")
                  ""
                  "another order of hers was carried out"
          }

          test "a thing that did not change hands is told when the words name it, and the refusal's own words never" {
              let take = refuse (TransferItem(sword, Destination "old-tam"))
              let note = noteOf world [] [ take ] [] "Tam takes the shortsword."
              Expect.stringContains note "Mira still has the Shortsword" "she has it"
              Expect.isFalse (note.Contains "leave the op out") "written for the Resolver"
              Expect.equal (noteOf world [] [ take ] [] "Tam smiles.") "" "not named"
          }

          test "a use spent and a slot come back are told, a night's rest is not" {
              let spend = ResourceSet(bramId, "second-wind", 1)
              let back = ResourceSet(bramId, "spell-slots-1", 1)
              Expect.stringContains (noteOf (bramsUses 2) [ spend ] [] [] "") "Bram uses Second Wind" "spent"

              Expect.stringContains
                  (noteOf (bramsUses 2) [ back ] [] [] "")
                  "the strength for a spell cast before has come back"
                  "given back"

              Expect.equal (noteOf (bramsUses 0) [ ResourceSet(bramId, "second-wind", 2) ] [] [] "") "" "a refill"
          }

          test "a rule's own refusal is told with its reason, a model's judgment is not" {
              let refused kind reason = noteOf world [] [] [ act bramId "tries" kind, [ Refused(bramId, reason) ] ] ""

              Expect.stringContains
                  (refused (UseFeature(FeatureId "second-wind", None)) "no Second Wind is used: Bram has none left")
                  "- No Second Wind is used: Bram has none left."
                  "a use"

              let slot = refused (Cast(SpellId "sleep", [])) "no Sleep is cast: Bram has no level 1 spell slot left"
              Expect.stringContains slot "No Sleep is cast: Bram has no strength left for it now" "no talk of slots"

              Expect.stringContains
                  (refused (Cast(SpellId "sleep", [])) "no Sleep is cast: Sleep can affect at most 1 here")
                  "- No Sleep is cast."
                  "a number is rules talk"

              Expect.stringContains
                  (refused (TakeRest LongRest) "the party cannot take another long rest yet (14 hours left)")
                  "too soon after the last one"
                  "a rest"

              Expect.equal (refused (Impossible "Bram has no bow") "Bram has no bow") "" "judged by a model"
          }

          test "a blow at somebody who is not there is told as no blow, without why" {
              let gone = "there is no wolf here to attack"
              let blow = act bramId "goes for the wolf" (Impossible gone), [ Refused(bramId, gone) ]
              let note = noteOf world [] [] [ blow ] ""
              Expect.stringContains note "Bram makes no attack on this page" "none"
              Expect.isFalse (note.Contains "no wolf") "the pages before may have one"

              let away = world.Characters.Values |> Seq.tryFind (fun one -> one.Location <> world.PartyLocation)

              for one in Option.toList away do
                  let blow = act bramId "goes for them" (Attack(one.Id, None)), [ Refused(bramId, "they are not here") ]
                  Expect.stringContains (noteOf world [] [] [ blow ] "") "Bram makes no attack" "somebody elsewhere"

              let unmeant = AttackChoice.nobodyReason "Bram goes for the first bandit"
              let refused = act bramId "goes" (Impossible unmeant), [ Refused(bramId, unmeant) ]
              Expect.stringContains (noteOf world [] [] [ refused ] "") "Bram makes no attack" "not the prisoner"

              let told =
                  SettledPrompts.noAttackNote
                      world
                      { World = world
                        Rolls = snd refused
                        Events = []
                        Attacked = Set.empty
                        Rested = false
                        Played = [ refused ] }

              Expect.stringContains told "Bram makes no attack on this page" "the Resolver is told"
              Expect.isFalse (told.Contains "nobody is hurt") "a foe may still hurt a hero"

              let corpse =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.map (fun id one -> if id = miraId then { one with Life = Dead } else one) }

              let sure = act bramId "makes sure" (Attack(miraId, None)), [ Refused(bramId, "she is already dead") ]
              Expect.equal (noteOf corpse [] [] [ sure ] "") "" "a cut at a corpse here is done"
          }

          testTask "a refused attack is in neither writer's request; the other acts and words are" {
              let input =
                  "Then we go up to them. Bram charges up the stairs and cuts at the first bandit, and Mira follows with her shield up. \"Stay close!\""

              let gone = AttackChoice.nobodyReason "Bram cuts at the first bandit"

              let! _, resolve, narrate, _ =
                  FallenWordsTests.turnOn
                      []
                      [ { NotebookPromptTests.blank 0 with
                            Events = Setup.opening Samples.compass |> Expect.wantOk <| "opens"
                            Narration = "The rain falls." } ]
                      input
                      [ act bramId "Bram cuts at the first bandit" (Impossible gone)
                        act miraId "Mira follows with her shield up" (NoRoll "ordinary") ]
                      ignore

              for request: string in [ resolve; narrate ] do
                  Expect.isFalse (request.Contains "cuts at") "the deed is told nowhere"

                  Expect.stringContains
                      request
                      "Then we go up to them. Bram charges up the stairs and makes ready, and Mira follows with her shield up. \"Stay close!\""
                      "the rest of the line"

                  Expect.stringContains request "Bram makes no attack on this page" "what is so"

              Expect.stringContains resolve "- Mira follows with her shield up" "Mira's act"
              Expect.isFalse (resolve.Contains "cannot do this") "no dice line of it"
          }

          test "only the one deed of a hero who did nothing else goes from the line" {
              let cut = CastChoice.withoutDeed world

              Expect.equal
                  (cut "If he is there, Bram shoots at him." bramId)
                  "If he is there, Bram makes ready."
                  "a condition"


              for hero in [ bramId; miraId ] do
                  Expect.equal (cut "Bram and Mira hold the gap." hero) "Bram and Mira hold the gap." "two in one deed"

              Expect.equal
                  (cut "Bram throws fire at the goblin and the ogre, and Mira waits." bramId)
                  "Bram makes ready, and Mira waits."
                  "two things, one deed"

              Expect.equal (cut "We hit the wolf." bramId) "We hit the wolf." "nobody named"
              let twice = "Bram kicks the door. Bram hits the wolf."
              Expect.equal (cut twice bramId) twice "two parts"

              let gone = "there is no wolf here to attack"
              let blow = act bramId "Bram hits the wolf" (Impossible gone), [ Refused(bramId, gone) ]

              let outcome played : Mechanics.Outcome =
                  { World = world
                    Rolls = List.collect snd played
                    Events = []
                    Attacked = Set.empty
                    Rested = false
                    Played = played }

              let line = "Bram climbs up and hits the wolf."
              let climbs = act bramId "Bram climbs up" (NoRoll "easy"), [ Unrolled bramId ]

              Expect.equal
                  (SettledPrompts.saidWithout world (outcome [ blow ]) line)
                  "Bram climbs up and makes ready."
                  "alone"

              Expect.equal (SettledPrompts.saidWithout world (outcome [ climbs; blow ]) line) line "beside a climb"

              // Shot once and refused once: no word that Bram made no attack.
              let shot = act bramId "Bram shoots Mira" (Attack(miraId, None)), [ Unrolled bramId ]
              Expect.equal (SettledPrompts.noAttackNote world (outcome [ shot; blow ])) "" "another attack was made"
              // A thing he has not got is another matter (#382).
              let bow =
                  act bramId "Bram shoots" (Impossible "Bram has no bow"), [ Refused(bramId, "Bram has no bow") ]

              Expect.equal (SettledPrompts.noAttackNote world (outcome [ bow ])) "" "no bow"
          }

          test "a promise paid is told with its sum" {
              let kept = PromiseKept(PromiseId "tam-1")
              let paid = [ GoldChanged(miraId, 30); GoldChanged(bramId, 20) ]

              Expect.stringContains
                  (noteOf world (kept :: paid) [] [] "")
                  "The reward is paid here: Mira gets 30 gold and Bram gets 20 gold"
                  "each share"

              Expect.equal (noteOf world paid [] [] "") "" "coin that no promise was for"
          } ]
