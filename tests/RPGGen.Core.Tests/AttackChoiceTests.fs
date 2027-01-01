/// The attack question (#180): what it offers, and how its answer becomes the attack.
module RPGGen.Core.Tests.AttackChoiceTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private tamId = CharacterId "old-tam"

let private update id (change: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

/// The fixture with the wolf hostile, plus a dead Scarred Wolf, a hidden Goblin Lookout and a Grey Wolf in the cave.
let private scene =
    let built, _ =
        apply
            world
            [ npc "Scarred Wolf" (Some "wolf")
              npc "Goblin Lookout" (Some "goblin-warrior")
              npc "Grey Wolf" (Some "wolf") ]

    let cave = world.Locations.Values |> Seq.find (fun place -> place.Name = "Ledge Cave")

    built
    |> update wolfId (fun character -> { character with Attitude = Hostile })
    |> update (CharacterId "scarred-wolf") (fun character -> { character with Life = Dead })
    |> update (CharacterId "goblin-lookout") (fun character ->
        { character with
            Tags = character.Tags.Add "hidden" })
    |> update (CharacterId "grey-wolf") (fun character ->
        { character with
            Location = cave.Id
            Attitude = Hostile })

let private itemNamed (name: string) = scene.Items.Values |> Seq.find (fun item -> item.Name = name) |> _.Id

let private shortsword = itemNamed "Shortsword"
let private rope = itemNamed "Rope"

let private attack actor intent target weapon : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = Attack(target, weapon) }

let private settled (action: PlannedAction) target weapon = (AttackChoice.settle scene "" action target weapon).Kind

let private gull = attack miraId "Mira hurls a stone at the nearest gull" miraId (Some shortsword)

/// One order's odds of the blow question: this share for THING, the rest for SOMEONE.
let private blow (thing: float) = Some(Map [ AttackChoice.AtThing, thing; AttackChoice.AtSomeone, 1.0 - thing ])

[<Tests>]
let tests =
    testList
        "the attack question (#180)"
        [ test "it offers everyone here who is alive and not hidden, companions too, never the attacker" {
              let offered = AttackChoice.offeredTargets scene (mira' scene) |> List.map _.Id
              Expect.equal offered [ bramId; tamId; wolfId ] "sorted by id; no Mira, no dead, hidden or absent wolf"
          }

          test "it offers the attacker's own weapons only" {
              Expect.equal
                  (AttackChoice.offeredWeapons scene (mira' scene) |> List.map _.Id)
                  [ shortsword ]
                  "Mira's shortsword: not her armour or rope, not Bram's longsword"
          }

          test "it is asked for a party member's attack only" {
              Expect.isTrue (AttackChoice.asks scene gull) "Mira's attack"

              Expect.isFalse (AttackChoice.asks scene (attack wolfId "the wolf bites Mira" miraId None)) "a non-member"

              Expect.isFalse
                  (AttackChoice.asks
                      scene
                      { gull with
                          Kind = NoRoll "looks around" })
                  "not an attack"
          }

          test "NOBODY on an attack the Interpreter aimed at the attacker is refused with a true reason" {
              Expect.equal
                  (settled gull AttackChoice.Nobody AttackChoice.Improvised)
                  (Impossible(AttackChoice.nobodyReason gull.Intent))
                  "the gull"
          }

          test "NOBODY on an attack aimed at a companion, or at someone here not hostile and not named, is refused" {
              let atBram = attack miraId "Mira shoots at shadows" bramId None
              Expect.isTrue (settled atBram AttackChoice.Nobody AttackChoice.Unarmed).IsImpossible "a companion"

              let atTam = attack miraId "Mira shoots at shadows" tamId None
              Expect.isTrue (settled atTam AttackChoice.Nobody AttackChoice.Unarmed).IsImpossible "Old Tam, not named"
          }

          test "NOBODY keeps a lawful target, and one that code refuses for being away or dead" {
              let atWolf = attack miraId "Mira stabs the wolf" wolfId (Some shortsword)

              Expect.equal
                  (settled atWolf AttackChoice.Nobody (Id.item shortsword))
                  (Attack(wolfId, Some shortsword))
                  "a hostile wolf here stays"

              let atTam = attack miraId "Mira stabs Old Tam" tamId None
              Expect.equal (settled atTam AttackChoice.Nobody AttackChoice.Unarmed) (Attack(tamId, None)) "named"

              let away = attack miraId "Mira stabs the grey wolf" (CharacterId "grey-wolf") None

              Expect.equal
                  (settled away AttackChoice.Nobody AttackChoice.Unarmed)
                  (Attack(CharacterId "grey-wolf", None))
                  "elsewhere: Mechanics refuses it as before"

              let dead = attack miraId "Mira stabs the scarred wolf" (CharacterId "scarred-wolf") None

              Expect.equal
                  (settled dead AttackChoice.Nobody AttackChoice.Unarmed)
                  (Attack(CharacterId "scarred-wolf", None))
                  "dead: Mechanics refuses it as before"
          }

          test
              "whom the player names is struck, though the Interpreter's words describe them, and a fight begins (#477)" {
              let reworded =
                  attack miraId "Mira lunges at the frightened fisherman with her shortsword." tamId (Some shortsword)

              for input in [ "Mira attacks Old Tam with the shortsword."; "mira attacks old tam"; "Mira stabs Tam" ] do
                  let struck = AttackChoice.settle scene input reworded "old-tam" (Id.item shortsword)
                  Expect.equal struck.Kind (Attack(tamId, Some shortsword)) input

                  Expect.contains
                      (Combat.partyAttacks 7UL 3 scene [ struck ] |> Combat.startingFoes scene |> List.map fst)
                      tamId
                      "a fight with him"

              Expect.isEmpty (Combat.partyAttacks 7UL 3 scene [ reworded ]) "refused as it stood"
          }

          test "a word that only describes somebody does not name them: the Lost Boy is not struck (#477)" {
              let withBoy = apply scene [ npc "Lost Boy" None ] |> fst
              let boy = CharacterId "lost-boy"

              let guards = attack bramId "draw his longsword and stand ready to protect the child" boy None

              let input =
                  "Bram draws his weapon and prepares to defend the boy, while Mira approaches the cave mouth."

              let kept = AttackChoice.settle withBoy input guards "lost-boy" AttackChoice.Unarmed
              Expect.equal kept.Intent guards.Intent "no name given"
              Expect.isEmpty (Combat.partyAttacks 7UL 3 withBoy [ kept ]) "no blow at him"
          }

          test "somebody the player only mentions is not made the target (#477)" {
              let input = "Mira attacks the wolf to protect Old Tam"
              let atWolf = attack miraId "Mira stabs the wolf" wolfId (Some shortsword)

              for answer in [ "wolf"; "old-tam"; AttackChoice.Nobody ] do
                  let kept = AttackChoice.settle scene input atWolf answer (Id.item shortsword)
                  Expect.equal kept atWolf $"the wolf, when the question says {answer}"

              let forced = attack miraId "Mira stabs at the shadows" tamId (Some shortsword)

              Expect.isTrue
                  (AttackChoice.settle scene input forced AttackChoice.Nobody (Id.item shortsword)).Kind.IsImpossible
                  "a forced id and NOBODY: refused"
          }

          test "a beaten foe who gave up can be struck without a name (#588), and nobody else is by this rule" {
              let left attitude isPaid =
                  scene
                  |> update tamId (fun tam -> { tam with Attitude = attitude })
                  |> fun world ->
                      { world with
                          PaidFoes = (if isPaid then Set [ tamId ] else Set.empty) }

              let input = "Mira kills him anyway."
              let blow = attack miraId "Mira strikes the surrendering robber" tamId (Some shortsword)

              let lands world blow answer =
                  let struck = AttackChoice.settle world input blow answer (Id.item shortsword)
                  not (Combat.partyAttacks 7UL 3 world [ struck ]).IsEmpty

              for world, isAsked, words in
                  [ left Indifferent true, true, "beaten"
                    left Indifferent false, false, "never a foe"
                    left Friendly true, false, "a friend since"
                    left Hostile true, false, "hostile, and needs no name" ] do
                  for answer in [ AttackChoice.Nobody; "old-tam" ] do
                      let foe = AttackChoice.yieldedTarget world input blow answer
                      Expect.equal foe.IsSome isAsked $"{words}, {answer}: asked about by name"

                      if isAsked then
                          Expect.isFalse (lands world blow answer) $"{answer}: not struck without the question"
                          let named = AttackChoice.atYielded blow foe.Value
                          Expect.isTrue (lands world named "old-tam") $"{answer}: struck after a yes"

                  Expect.isNone (AttackChoice.yieldedTarget world input blow "wolf") $"{words}: the answer is another"

              Expect.isNone
                  (AttackChoice.yieldedTarget (left Indifferent true) "Mira kills Old Tam." blow "old-tam")
                  "the player names him: no question"

              let yes share = Some(Map [ "YES", share; "NO", 1.0 - share ])
              Expect.isTrue (AttackChoice.isAtYielded [ yes 0.9; yes 0.85 ]) "both orders sure"
              Expect.isFalse (AttackChoice.isAtYielded [ yes 0.9; yes 0.6 ]) "one in doubt"
              Expect.isFalse (AttackChoice.isAtYielded [ yes 0.9; None ]) "one with no odds"
          }

          test "somebody named for another reason is not struck when the plan aims at another (#526)" {
              let withMachine = apply scene [ npc "Iron Scavenger" None ] |> fst

              let input = "Bram rushes toward Old Tam to provide cover, while Mira strikes at the construct's joints."

              let atMachine =
                  attack
                      miraId
                      "Mira strikes at the construct's joints"
                      (CharacterId "iron-scavenger")
                      (Some shortsword)

              let kept = AttackChoice.settle withMachine input atMachine "old-tam" (Id.item shortsword)
              Expect.equal kept.Intent atMachine.Intent "no name given"
              Expect.isEmpty (Combat.partyAttacks 7UL 3 withMachine [ kept ]) "no blow at Old Tam"
          }

          test "a name for one or many names them when it is written as the name is (#478)" {
              for name, input, lands in
                  [ "Watchers in the Dark", "Mira swings at the Watcher to drive it away", true
                    "Customs Watcher", "Mira swings at the Watchers", true
                    "The Gulls", "Mira hurls a stone at the nearest gull", false
                    "Harbour Boss", "Mira swings at the Bos", false ] do
                  let withThem = apply scene [ npc name None ] |> fst
                  let them = withThem.Characters.Values |> Seq.find (fun one -> one.Name = name)
                  let reworded = attack miraId "Mira swings her shortsword" them.Id (Some shortsword)
                  let struck = AttackChoice.settle withThem input reworded (Id.character them.Id) (Id.item shortsword)
                  Expect.equal (struck.Intent <> reworded.Intent) lands input
                  Expect.equal (Combat.partyAttacks 7UL 3 withThem [ struck ] <> []) lands $"a blow: {input}"
          }

          test "a companion, or somebody whom the players cannot see, stays refused though named (#477)" {
              let atBram = attack miraId "Mira stabs her friend" bramId None
              let input = "Mira stabs Bram and then the Goblin Lookout"
              Expect.equal (AttackChoice.settle scene input atBram "bram" AttackChoice.Unarmed) atBram "a companion"

              let hidden = attack miraId "Mira stabs the watcher" (CharacterId "goblin-lookout") None

              Expect.equal
                  (AttackChoice.settle scene input hidden "goblin-lookout" AttackChoice.Unarmed)
                  hidden
                  "hidden: never offered, so never named"

              Expect.isEmpty (Combat.partyAttacks 7UL 3 scene [ atBram; hidden ]) "no fight"
          }

          test "a target answer turns a forced self-target onto the one asked" {
              Expect.equal (settled gull "wolf" AttackChoice.Unarmed) (Attack(wolfId, None)) "Mira to the wolf"
          }

          test "a target answer code would refuse never replaces the Interpreter's lawful one" {
              let atWolf = attack miraId "Mira stabs the wolf" wolfId (Some shortsword)

              Expect.equal (settled atWolf "bram" (Id.item shortsword)) (Attack(wolfId, Some shortsword)) "a companion"

              Expect.equal
                  (settled atWolf "old-tam" (Id.item shortsword))
                  (Attack(wolfId, Some shortsword))
                  "a bystander not named"
          }

          test "a target answer code would refuse is kept when the Interpreter's was no better" {
              Expect.equal (settled gull "bram" AttackChoice.Unarmed) (Attack(bramId, None)) "code refuses Bram"
          }

          test "a target answer not offered keeps the Interpreter's" {
              Expect.equal (settled gull "goblin-lookout" AttackChoice.Unarmed) (Attack(miraId, None)) "hidden"
          }

          test "the weapon answer: a held weapon, UNARMED, IMPROVISED" {
              let atWolf weapon = attack miraId "Mira strikes the wolf" wolfId weapon

              Expect.equal (settled (atWolf None) "wolf" (Id.item shortsword)) (Attack(wolfId, Some shortsword)) "own"
              Expect.equal (settled (atWolf (Some shortsword)) "wolf" AttackChoice.Unarmed) (Attack(wolfId, None)) ""

              Expect.equal
                  (settled (atWolf (Some rope)) "wolf" AttackChoice.Improvised)
                  (Attack(wolfId, Some rope))
                  "a held object that is not a weapon stays (Sheet.attackWith improvises with it)"

              Expect.equal
                  (settled (atWolf (Some shortsword)) "wolf" AttackChoice.Improvised)
                  (Attack(wolfId, None))
                  "a stone picked up is no item: unarmed numbers"

              let longsword = itemNamed "Longsword"

              Expect.equal
                  (settled (atWolf (Some longsword)) "wolf" "longsword-x")
                  (Attack(wolfId, Some longsword))
                  "an answer not offered keeps the Interpreter's weapon"
          }

          test "code refuses an attack on the attacker" {
              let outcome = Mechanics.run (Rng.fixedRolls [ 10 ]) scene [ gull ]
              Expect.equal outcome.Rolls [ Refused(miraId, "Mira has no one here to attack") ] "no dice"
          }

          test "a refused blow is played unless both orders say SOMEONE (#314)" {
              let door = attack miraId "Mira stabs the boathouse door" miraId (Some shortsword)
              let refused = AttackChoice.settle scene "" door AttackChoice.Nobody (Id.item shortsword)
              Expect.isTrue refused.Kind.IsImpossible "refused before the question"
              let settled = AttackChoice.settleBlow scene door (Id.item shortsword) refused

              let played =
                  { door with
                      Kind = Check(AttackChoice.ThingReason, AbilityCheck Strength, Easy, Normal, None) }

              Expect.equal (settled [ blow 0.95; blow 0.9 ]) played "a thing"
              Expect.equal (settled [ blow 0.4; blow 0.1 ]) played "one order in doubt: an honest act is not refused"
              Expect.equal (settled [ blow 0.1; blow 0.15 ]) refused "somebody absent"
              Expect.equal (settled [ blow 0.9; None ]) refused "a call that failed changes nothing"
              Expect.equal (settled []) refused "no answer changes nothing"
          }

          test "a blow the enum forced onto a hostile creature is played only when both orders say THING (#314)" {
              let chest = attack miraId "Mira stabs at the chest" wolfId (Some shortsword)
              let kept = AttackChoice.settle scene "" chest AttackChoice.Nobody (Id.item shortsword)
              Expect.isTrue kept.Kind.IsAttack "the wolf stays the target before the question"
              let settled = AttackChoice.settleBlow scene chest (Id.item shortsword) kept

              Expect.isTrue (settled [ blow 0.95; blow 0.9 ]).Kind.IsCheck "a thing"
              Expect.equal (settled [ blow 0.95; blow 0.6 ]) kept "doubt never takes an attack away"
              Expect.equal (settled [ blow 0.05; blow 0.1 ]) kept "somebody"
              Expect.equal (settled [ blow 0.95; None ]) kept "a call that failed changes nothing"
          }

          test "a shot at a thing with a ranged weapon is a Dexterity check (#314)" {
              let longbow = ItemId "longbow"

              let armed =
                  { scene with
                      Items =
                          scene.Items.Add(
                              longbow,
                              { scene.Items[shortsword] with
                                  Id = longbow
                                  Name = "Longbow"
                                  Kind = Weapon "longbow" }
                          ) }

              let shot = attack miraId "Mira shoots the lamp" miraId None
              let refused = AttackChoice.settle armed "" shot AttackChoice.Nobody "longbow"

              Expect.equal
                  (AttackChoice.settleBlow armed shot "longbow" refused [ blow 0.9; blow 0.9 ]).Kind
                  (Check(AttackChoice.ThingReason, AbilityCheck Dexterity, Easy, Normal, None))
                  "Dexterity"
          }

          test "only a clear NOT in every order takes an attack away (#317)" {
              let ready = attack miraId "Mira raises her shortsword to strike. " wolfId (Some shortsword)
              let odds share = Some(Map [ AttackChoice.Strike, 1.0 - share; AttackChoice.NoStrike, share ])
              let settled = AttackChoice.settleStrike ready

              Expect.equal
                  (settled [ odds 0.95; odds 0.92 ])
                  { ready with
                      Intent = "Mira raises her shortsword to strike (no blow is struck)"
                      Kind = NoRoll AttackChoice.NoBlowReason }
                  "no blow"

              Expect.equal (settled [ odds 0.95; odds 0.85 ]) ready "doubt keeps the attack"
              Expect.equal (settled [ odds 0.95; None ]) ready "a call that failed changes nothing"
              Expect.equal (settled []) ready "no answer changes nothing"
          } ]

/// Mira holds a Dagger too, the wolf a Shortsword and a Longsword of its own, and a branch lies on the ground.
let private armed =
    let thing (name: string) (kind: ItemKind) holder =
        { scene.Items[shortsword] with
            Id = ItemId(name.ToLowerInvariant().Replace(' ', '-'))
            Name = name
            Kind = kind
            Holder = holder }

    let added =
        [ thing "Bone Dagger" (Weapon "dagger") (HeldBy miraId)
          thing "Rusted Shortsword" (Weapon "shortsword") (HeldBy wolfId)
          thing "Notched Longbow" (Weapon "longbow") (HeldBy wolfId)
          thing "Heavy Branch" (Weapon "club") (InLocation scene.Characters[miraId].Location) ]

    { scene with
        Items = added |> List.fold (fun items item -> items.Add(item.Id, item)) scene.Items }

[<Tests>]
let ownWeaponTests =
    let dagger, foesSword, foesBow, branch =
        ItemId "bone-dagger", ItemId "rusted-shortsword", ItemId "notched-longbow", ItemId "heavy-branch"

    let struckWith input intent weapon =
        match (AttackChoice.ownWeapon armed input (attack miraId intent wolfId weapon)).Kind with
        | Attack(target, weapon) ->
            Expect.equal target wolfId "the foe stays"
            weapon
        | other -> failtest $"no attack: {other}"

    testList
        "a round's blow with a thing the hero does not hold (#518)"
        [ test "a weapon of the hero's own that the words name is used" {
              Expect.equal
                  (struckWith "They strike." "Mira stabs the wolf with her dagger" (Some foesBow))
                  (Some dagger)
                  "the dagger"
          }
          test "the foe's weapon of a kind the hero holds becomes the hero's own" {
              Expect.equal
                  (struckWith "They strike." "Mira strikes at the wolf" (Some foesSword))
                  (Some shortsword)
                  "her own shortsword"
          }
          test "a thing that somebody else holds stays when the player or the order names it" {
              for input, intent in
                  [ "They strike.", "Mira swings the longbow at the wolf"
                    "Mira steals the longbow and swings it.", "Mira swings it at the wolf" ] do
                  Expect.equal (struckWith input intent (Some foesBow)) (Some foesBow) "the rules refuse it"
          }
          test "teeth, a stone or a branch is an Unarmed Strike, whatever item the model took for it" {
              Expect.equal (struckWith "She bites." "Mira bites the wolf's ear" (Some foesBow)) None "teeth"

              Expect.equal
                  (struckWith "A stone!" "Mira swings a heavy stone" (Some(ItemId "crate")))
                  None
                  "no such item"

              Expect.equal
                  (struckWith "The branch!" "Mira swings the heavy branch" (Some branch))
                  None
                  "nobody's branch"
          }
          test "a companion's own blow in the player's line does not refuse this one" {
              let bramsSword = armed.Items.Values |> Seq.find (fun item -> item.Name = "Longsword") |> _.Id
              let input = "Bram swings his longsword while Mira punches the wolf."
              Expect.equal (struckWith input "Mira punches the wolf" (Some bramsSword)) None "a punch"

              Expect.equal
                  (struckWith input "Mira swings Bram's longsword at the wolf" (Some bramsSword))
                  (Some bramsSword)
                  "her own order names it: refused"
          }
          test "which orders of a later round may be a blow with the body (#558)" {
              let sword = attack miraId "Mira attacks the wolf" wolfId (Some shortsword)
              let brams = attack bramId "Bram attacks the wolf" wolfId (Some(itemNamed "Longsword"))
              let both = [ sword; brams ]
              let actors voice actions = AttackChoice.mayBeBare scene voice actions |> List.map _.Actor

              for voice, expected in
                  [ "They keep at it.", [ miraId; bramId ]
                    "Mira kicks the wolf and Bram holds it.", [ miraId; bramId ]
                    // Who "I" is, is not clear.
                    "I kick the wolf while the others keep at it.", []
                    "I kick the wolf while Bram swings at it.", [ miraId ]
                    "I, Mira, kick the wolf while the others keep at it.", [ miraId ]
                    "I kick the wolf, and Mira and Bram swing at it.", [] ] do
                  Expect.equal (actors voice both) expected voice

              Expect.equal (actors "I kick the wolf." [ sword ]) [ miraId ] "the only order"

              let line = "Mira cuts the wolf, then surges and kicks it."
              Expect.equal (actors line [ sword; sword; brams ]) [ bramId ] "two blows of one hero"

              let flurry =
                  { sword with
                      Kind = UseFeature(FeatureId "flurry-of-blows", Some wolfId) }

              Expect.isEmpty (actors "Mira cuts the wolf, then a flurry of fists." [ flurry; sword ]) "a Flurry's fists"
              Expect.isEmpty (actors "Mira kicks the wolf." [ attack miraId "kicks" wolfId None ]) "a fist already"

              // The orders call often writes a kick as a contest (#613).
              let contest who skill opponent =
                  { sword with
                      Actor = who
                      Kind = Contest(SkillCheck skill, opponent, SkillCheck Athletics) }

              let kick = contest miraId Athletics wolfId
              let kicks voice actions = AttackChoice.mayBeKick scene voice actions |> List.map _.Actor
              Expect.equal (kicks "Mira kicks the wolf." [ kick; brams ]) [ miraId ] "a contest with a foe"

              Expect.equal
                  (kicks "I kick it while Bram trips it." [ kick; contest bramId Athletics wolfId ])
                  [ miraId ]
                  "the speaker's"

              Expect.isEmpty (kicks "Mira cuts and kicks the wolf." [ sword; kick ]) "one blow already"

              Expect.isEmpty
                  (kicks "Mira trips and kicks the wolf." [ kick; contest miraId Acrobatics wolfId ])
                  "which of the two?"

              for skill in [ Stealth; Intimidation; SleightOfHand ] do
                  Expect.isEmpty (kicks "Mira slaps it." [ contest miraId skill wolfId ]) $"{skill}"

              let friendly = Evolve.fold scene [ AttitudeChanged(wolfId, Friendly) ]
              Expect.isEmpty (AttackChoice.mayBeKick friendly "Mira kicks the wolf." [ kick ]) "a bout among friends"
              Expect.isEmpty (kicks "Mira kicks Bram." [ contest miraId Athletics bramId ]) "a friend"

              let held = Evolve.fold scene [ ConditionAdded(miraId, Grappled, None) ]
              Expect.isEmpty (AttackChoice.mayBeKick held "Mira kicks free." [ kick ]) "she breaks free"
          }

          test "a blow whose weapon nobody named is made with the one in hand" {
              let bow = ItemId "her-bow"

              let owned =
                  { armed.Items[foesBow] with
                      Id = bow
                      Name = "Shortbow"
                      Kind = Weapon "shortbow"
                      Holder = HeldBy miraId }

              let ready =
                  Evolve.fold
                      { armed with
                          Items = armed.Items.Add(bow, owned) }
                      [ Unequipped(miraId, shortsword); Equipped(miraId, bow) ]

              let order = attack miraId "Mira strikes at the wolf with her shortsword." wolfId (Some shortsword)
              let struck = AttackChoice.ownWeapon ready "Bram and Mira attack" order
              Expect.equal struck.Kind (Attack(wolfId, Some bow)) "the bow, in a round"
              Expect.stringContains struck.Intent "Shortbow" "and the page is told so"

              let first =
                  AttackChoice.settle ready "Mira attacks the wolf" order (Id.character wolfId) (Id.item shortsword)

              Expect.equal first.Kind (Attack(wolfId, Some bow)) "the bow, in the first blow"

              for input in [ "Mira attacks with her shortsword"; "Mira stabs the wolf"; "Mira draws steel and attacks" ] do
                  Expect.equal (AttackChoice.ownWeapon ready input order) order input

              let empty = Evolve.fold ready [ Unequipped(miraId, bow) ]
              Expect.equal (AttackChoice.ownWeapon empty "Mira attacks" order) order "nothing in hand"
          }

          test "an attack with a thing the hero holds, an unarmed one and a foe's are left alone" {
              let bite = "Mira bites the wolf with her dagger by"
              Expect.equal (struckWith "" bite (Some rope)) (Some rope) "held, no weapon"
              Expect.equal (struckWith "" bite (Some shortsword)) (Some shortsword) "held, though the words say dagger"
              Expect.equal (struckWith "" bite None) None "unarmed"
              let foes = attack wolfId "The wolf strikes Mira" miraId (Some dagger)
              Expect.equal (AttackChoice.ownWeapon armed "" foes) foes "not of the party"
          } ]
