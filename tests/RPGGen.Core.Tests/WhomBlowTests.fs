/// Whom a blow is at when the log finds nobody (docs/design/real-monsters.md, section 6).
module RPGGen.Core.Tests.WhomBlowTests

open Expecto
open RPGGen.Core
open RPGGen.Core.WhomBlow
open RPGGen.Core.Tests.Fixture

let private bram = CharacterId "bram"
let private mira = CharacterId "mira"
let private tam = CharacterId "old-tam"
let private hunter = CharacterId "marsh-hunter"
let private cave = LocationId "ledge-cave"

let private update id change (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

/// The fixture without its wolf, and with a foe in the cave.
let private scene =
    let made, _ = apply world [ npc "Marsh Hunter" (Some "bandit") ]

    { made with
        Characters = made.Characters.Remove(CharacterId "wolf") }
    |> update hunter (fun one ->
        { one with
            Attitude = Hostile
            Location = cave })

let private blow actor target intent : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = Attack(target, Some(ItemId "bram-longsword")) }

let private refused (action: PlannedAction) =
    { action with
        Kind = Impossible(AttackChoice.nobodyReason action.Intent) }

let private at = blow bram tam "Bram hacks at the thing in the reeds"

let private page narration : Page =
    { NotebookTests.blank with
        Narration = narration }

let private told =
    "The reeds parted. A bloated thing with a lamp for an eye stood up out of the water. The bloated thing came at them, and the boat went over."

let private pages =
    [ { page told with
          Number = 0
          Events = setupEvents } ]

let private odds (share: (Whom * float) list) (listed: Whom list) =
    let letters = Creatures.letters listed.Length

    listed,
    Some(
        List.zip letters listed
        |> List.map (fun (letter, whom) ->
            letter, share |> List.tryFind (fst >> (=) whom) |> Option.map snd |> Option.defaultValue 0.0)
        |> Map.ofList
    )

let private all = options [ scene.Characters[hunter] ] (bystanders scene)

[<Tests>]
let tests =
    testList
        "whom a blow is at when the log finds nobody"
        [ test "a blow counts as missed when the log has nobody there for it, and keeps its weapon" {
              let missed current answer actions = missed current answer actions |> List.map snd
              Expect.equal (missed scene [ at ] [ at ]) [ at ] "at somebody here who is no enemy and is not named"

              Expect.equal
                  (missed scene [ at ] [ refused at ])
                  [ at ]
                  "refused, and the Interpreter's own act has the weapon"

              let named = blow bram tam "Bram punches Old Tam"
              Expect.isEmpty (missed scene [ named ] [ named ]) "Tam is struck"

              let away = scene |> update tam (fun one -> { one with Location = cave })
              Expect.isEmpty (missed away [ named ] [ named ]) "named and no enemy: it was at him"
              Expect.equal (missed away [ at ] [ at ]) [ at ] "a man far away was only picked"

              let foe = blow bram hunter "Bram strikes the hunter"
              Expect.equal (missed scene [ foe ] [ foe ]) [ foe ] "an enemy who is somewhere else"

              let near =
                  scene
                  |> update hunter (fun one ->
                      { one with
                          Location = world.PartyLocation })

              Expect.isEmpty (missed near [ foe ] [ foe ]) "an enemy who is here"
              Expect.isEmpty (missed near [ at ] [ refused at ]) "the page may show the enemy who is here"

              let body = near |> update hunter (fun one -> { one with Life = Dead })

              Expect.isEmpty (missed body [ foe ] [ foe ]) "his body lies here, and the words name it"

              let shove =
                  refused
                      { at with
                          Intent = "Bram shoves it into the water" }

              Expect.equal
                  (missed scene [ at ] [ refused at; shove ])
                  [ at ]
                  "another act of his that was refused is no blow"

              let other =
                  { at with
                      Kind = Impossible "Bram has no wings" }

              Expect.isEmpty (missed scene [ at ] [ other ]) "refused for another reason"
          }

          test "a prisoner beside the heroes is no foe who was found, unless the words name them" {
              let made, _ = apply scene [ npc "Corin Sallow" (Some "bandit") ]
              let corin = CharacterId "corin-sallow"

              let current =
                  made
                  |> update corin (fun one ->
                      { one with
                          Attitude = Hostile
                          Tags = one.Tags.Add "captive" })

              let other = blow bram corin "Bram hacks at the masked raider"
              Expect.equal (missed current [ other ] [ other ]) [ 0, other ] "somebody else is meant"
              let named = blow bram corin "Bram hacks at Corin Sallow"
              Expect.isEmpty (missed current [ named ] [ named ]) "the prisoner is meant"
          }

          test "a harmful spell counts, one for a friend or for a place does not" {
              let cast spell targets =
                  { at with
                      Kind = Cast(SpellId spell, targets) }

              let isMissed action = not (missed scene [ action ] [ action ]).IsEmpty
              Expect.isTrue (isMissed (cast "fire-bolt" [ tam ])) "Fire Bolt"
              Expect.isFalse (isMissed (cast "cure-wounds" [ tam ])) "Cure Wounds"
              Expect.isFalse (isMissed (cast "burning-hands" [])) "at a place"
          }

          test "the foes offered stand in the next place or are named by the page, and none is dead or hidden" {
              let names current = known pages current |> List.map _.Name
              Expect.equal (names scene) [ "Marsh Hunter" ] "in the cave"
              Expect.isEmpty (names (scene |> update hunter (fun one -> { one with Life = Dead }))) "dead"

              Expect.isEmpty
                  (names (
                      scene
                      |> update hunter (fun one ->
                          { one with
                              Tags = Set.singleton "hidden" })
                  ))
                  "hidden"

              Expect.isEmpty (names (scene |> update hunter (fun one -> { one with Attitude = Friendly }))) "a friend"

              let far =
                  scene
                  |> update hunter (fun one ->
                      { one with
                          Location = LocationId "far-shed" })

              Expect.isEmpty (names far) "far off"

              Expect.equal
                  (known [ page "The Hunter came up the path." ] far |> List.map _.Name)
                  [ "Marsh Hunter" ]
                  "but told of"
          }

          test "an answer counts at 0.8 in every order; a person and a creature count together" {
              let both share = verdict [ odds share all; odds share (List.rev all) ]
              Expect.equal (both [ Known hunter, 0.9; NewCreature, 0.1 ]) (Some(Known hunter)) "known"
              Expect.equal (both [ NewCreature, 0.6; NewPerson, 0.3; NoEnemy, 0.1 ]) (Some NewCreature) "new"
              Expect.equal (both [ NewCreature, 0.2; NewPerson, 0.7; NoEnemy, 0.1 ]) (Some NewPerson) "a person"
              Expect.isNone (both [ Known hunter, 0.5; NewCreature, 0.5 ]) "which of them is in doubt"
              Expect.isNone (both [ Bystander tam, 1.0 ]) "somebody here"
              Expect.isNone (both [ NoEnemy, 1.0 ]) "nobody"

              Expect.isNone
                  (verdict [ odds [ NewCreature, 1.0 ] all; odds [ NewCreature, 0.7; NoEnemy, 0.3 ] (List.rev all) ])
                  "the second order doubts"

              Expect.isNone (verdict [ all, None ]) "no odds"
              Expect.isNone (verdict []) "not asked"
          }

          test "a name is copied from the page, and is nobody else's" {
              let named = nameFrom scene told "I hit it"
              Expect.equal (named "the bloated thing") (Some "Bloated Thing") "without its article"
              Expect.equal (named "thing with a lamp") (Some "Thing with a Lamp") "small words"
              Expect.isNone (named "Drowned King") "not on the page"
              Expect.equal (named "Swamp Thing") (Some "Swamp Thing") "one telling word of it is on the page"
              Expect.isNone (named "King with the crown") "a little word tells nothing"
              Expect.isNone (named "") "nothing"

              Expect.isNone
                  (nameFrom scene (told + " The old hunter.") "" "old hunter")
                  "it could mean the Marsh Hunter"

              Expect.equal
                  (lookFrom told "Bloated Thing")
                  "A bloated thing with a lamp for an eye stood up out of the water. The bloated thing came at them, and the boat went over."
                  "the page's own sentences"

              Expect.equal
                  (lookFrom
                      "The light was grey. The grey river ran high. A brute with cracked hide came in. The grey brute roared."
                      "Grey Brute")
                  "A brute with cracked hide came in. The grey brute roared."
                  "not the first sentences with some word of it"
          }

          test "nobody is asked about while somebody unmet may be the one" {
              let unmet id current =
                  current
                  |> update id (fun one ->
                      { one with
                          Tags = one.Tags.Add "hidden" })

              Expect.isFalse (hidesSomebody scene scene) "all are met"
              Expect.isTrue (hidesSomebody scene (unmet tam scene)) "here"
              Expect.isTrue (hidesSomebody scene (unmet hunter scene)) "an enemy next door"
              let friend = scene |> update hunter (fun one -> { one with Attitude = Friendly })
              Expect.isFalse (hidesSomebody friend (unmet hunter friend)) "next door and no enemy"
          }

          test "a new one is made by the rules and is struck; the budget holds" {
              let missedBlows = missed scene [ at ] [ at ]

              let op block =
                  CreateCharacter
                      { made NewCreature "Bloated Thing" "A bloated thing." Pronouns.It with
                          StatBlock = Some block }

              let bring current block = bringNew 7UL 1 Moderate pages current missedBlows [ at ] (op block)

              let foeOf events =
                  events
                  |> List.tryPick (function
                      | CharacterCreated foe -> Some foe
                      | _ -> None)
                  |> Option.get

              match bring scene "wolf" with
              | Some(events, [ struck ]) ->
                  let foe = foeOf events

                  Expect.equal
                      (foe.Name, foe.Attitude, foe.Location)
                      ("Bloated Thing", Hostile, scene.PartyLocation)
                      "here, an enemy"

                  Expect.equal struck.Kind (Attack(foe.Id, Some(ItemId "bram-longsword"))) "and struck"
              | other -> failtestf "%A" other

              match bring scene "ogre" with
              | Some(events, _) -> Expect.equal (foeOf events).StatBlock (Some "brown-bear") "too strong: a weaker one"
              | None -> failtest "nobody came"

              // Another hero's spell at it, which the model put on its own caster or on a companion.
              let burn targets intent =
                  { Actor = mira
                    Intent = intent
                    Kind = Cast(SpellId "burning-hands", targets) }

              let besideBlow spell =
                  bringNew 7UL 1 Moderate pages scene missedBlows [ at; spell ] (op "wolf")
                  |> Option.map (fun (events, struck) -> (foeOf events).Id, struck[1])

              for targets, intent in
                  [ [ mira ], "Mira burns the bloated thing"
                    [ mira; bram ], "Mira sends fire into the creature"
                    [ bram ], "Mira burns the crawling monster" ] do
                  match besideBlow (burn targets intent) with
                  | Some(foe, spell) -> Expect.equal spell.Kind (Cast(SpellId "burning-hands", [ foe ])) intent
                  | None -> failtest intent

              for left in
                  [ burn [ mira ] "Mira burns the old barrel"
                    burn [ bram ] "Mira burns Bram and the creature"
                    burn [ mira ] "Mira casts Burning Hands at the oil barrel beside the creature"
                    burn [ mira ] "Mira casts Burning Hands at the oil barrel to stop the creature"
                    burn [ mira ] "Mira sets the straw alight behind the creature"
                    burn [ mira ] "Mira casts Burning Hands on herself as the bloated thing comes"
                    burn [ bram ] "Mira burns her friend before he reaches the creature"
                    { burn [ mira ] "Mira shields herself from the creature" with
                        Kind = Cast(SpellId "shield", [ mira ]) } ] do
                  Expect.equal (besideBlow left |> Option.map snd) (Some left) left.Intent

              let bear, _ = apply scene [ npc "Brown Bear" (Some "brown-bear") ]
              let crowded = bear |> update (CharacterId "brown-bear") (fun one -> { one with Attitude = Hostile })
              Expect.isNone (bring crowded "wolf") "no room beside a bear"
          }
          test "a foe whom the page's own answer makes takes the refused blows that name them, with what they carry" {
              let answer = [ npc "Marsh Bandit" (Some "bandit") ]
              let after, events = apply scene answer
              let bandit = CharacterId "marsh-bandit"

              let hostile = after |> update bandit (fun one -> { one with Attitude = Hostile })

              let events =
                  events
                  |> List.map (function
                      | CharacterCreated one -> CharacterCreated { one with Attitude = Hostile }
                      | other -> other)

              let named = blow bram tam "Bram hacks at the bandit"
              let other = blow mira tam "Mira stabs the thing in the reeds"
              let acts = [ named; other ]
              let find after events = late 7UL 1 scene after events acts (acts |> List.map refused)

              match find hostile events with
              | Some found ->
                  Expect.equal found.Foe.Id bandit "that one"
                  Expect.equal found.Events events "with their gear"
                  Expect.equal found.At (Set [ 0 ]) "only the act that names them"

                  Expect.equal
                      (found.Struck |> List.map _.Kind)
                      [ Attack(bandit, Some(ItemId "bram-longsword")); (refused other).Kind ]
                      "aimed, and the other as it was"
              | None -> failtest "nobody"

              // A spell read as a roll was refused in other words, and is the cast again.
              let fire = Spells.tryFind "burning-hands" |> Option.get

              let waits =
                  CastChoice.onNobody
                      fire
                      { named with
                          Actor = bram
                          Intent = "Bram burns the bandit" }

              let caster =
                  scene
                  |> update bram (fun one ->
                      { one with
                          Class = Some "wizard"
                          Equipped = Set.empty
                          Spells = Some(Set [ fire.Key ])
                          Resources =
                              one.Resources.Add(
                                  Spellcasting.slotPool 1,
                                  { Current = 1
                                    Max = 1
                                    Recharge = OnLongRest }
                              ) })

              match late 7UL 1 caster hostile events [ waits ] [ waits ] with
              | Some found ->
                  Expect.equal (found.Struck |> List.map _.Kind) [ Cast(SpellId fire.Key, [ bandit ]) ] "cast at them"
              | None -> failtest "the spell waits still"

              // A commoner whose look names a thing comes with it in hand.
              let farmer =
                  match npc "Marsh Farmer" (Some "commoner") with
                  | CreateCharacter spec ->
                      CreateCharacter
                          { spec with
                              Visual = "a lean man with a pitchfork"
                              Description = "a lean man with a pitchfork"
                              Attitude = Hostile }
                  | other -> other

              let armed, his = apply scene [ farmer ]
              Expect.isTrue (his |> List.exists _.IsTookUp) "he has taken it up"
              let strikes = blow bram tam "Bram hacks at the farmer"

              Expect.equal
                  (late 7UL 1 scene armed his [ strikes ] [ refused strikes ] |> Option.map _.Events)
                  (Some his)
                  "all that makes him comes along"

              // The model picked a thing that is not the hero's: it takes no blow from them.
              let borrowed =
                  { named with
                      Kind = Attack(tam, Some(ItemId "nobody-s-axe")) }

              match late 7UL 1 scene hostile events [ borrowed ] [ refused borrowed ] with
              | Some found ->
                  Expect.equal (found.Struck |> List.map _.Kind) [ Attack(bandit, None) ] "the weapon is asked about"
              | None -> failtest "refused for the axe"

              // With no enemy to pick, the model puts the spell on the caster or on a companion.
              let castOn targets intent =
                  { waits with
                      Intent = intent
                      Kind = Cast(SpellId fire.Key, targets) }

              let isAimed (act: PlannedAction) =
                  late 7UL 1 caster hostile events [ act ] [ act ]
                  |> Option.exists (fun found -> found.Struck.Head.Kind = Cast(SpellId fire.Key, [ bandit ]))

              Expect.isTrue (isAimed (castOn [ bram ] "Bram burns the bandit")) "on himself"
              Expect.isTrue (isAimed (castOn [ bram; mira ] "Bram burns the bandit")) "and on a companion"
              Expect.isFalse (isAimed (castOn [ mira ] "Bram burns Mira and the bandit")) "a companion who is named"
              Expect.isFalse (isAimed (castOn [ bram ] "Bram burns the barrel")) "the words name no newcomer"

              let isLeft (why: string) after = Expect.isNone (find after events) why
              isLeft "no enemy in the end" after
              isLeft "dead in the end" (hostile |> update bandit (fun one -> { one with Life = Dead }))
              isLeft "gone in the end" (hostile |> update bandit (fun one -> { one with Location = cave }))
              isLeft "the party has gone" { hostile with PartyLocation = cave }
          } ]
