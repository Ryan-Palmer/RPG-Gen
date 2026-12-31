/// Combat-only model schemas (#98, docs/combat-rounds.md §5, §6): role ids, `Ids.forFight`, hidden cases, and the
/// exploration schemas pinned so they stay byte-identical.
module RPGGen.Engine.Tests.FightSchemaTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.Snapshot

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private scoutId = CharacterId "scout"

let private compassWorld =
    match Setup.opening Samples.compass with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error errors -> failwithf "%A" errors

let private npc name statBlock : Op =
    CreateCharacter
        { Name = name
          Pronouns = None
          Concept = name
          Visual = name
          Description = name
          StatBlock = Some statBlock
          Attitude = Hostile
          Place = Place "here"
          Carrying = [] }

/// The compass opening, a cave above, a wolf (Near) and a scout (Far) in a fight with Mira and Bram.
let private fightWorld =
    let ctx: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let built, _, rejected =
        Decide.applyOps
            ctx
            compassWorld
            [ CreateLocation
                  { Name = "Ledge Cave"
                    Description = "a dry cave"
                    Visual = "dark cave mouth"
                    ConnectTo = Some(Place "here")
                    WayThere = "up the slick rock"
                    WayBack = "down to the beach"
                    PartyEntersNow = false }
              npc "Wolf" "wolf"
              npc "Scout" "scout" ]

    if not rejected.IsEmpty then
        failwithf "rejected: %A" rejected

    let combatant id side initiative zone =
        { Id = id
          Side = side
          Initiative = initiative
          Zone = zone }

    Evolve.fold
        built
        [ FightBegan
              { Round = 1
                Order =
                  [ combatant miraId PartySide 18 None
                    combatant wolfId FoeSide 15 (Some Near)
                    combatant bramId PartySide 12 None
                    combatant scoutId FoeSide 9 (Some Far) ]
                Timers = []
                StartedOnPage = 1
                Fled = None
                Edges = None } ]

let private combat (world: World) = world.Combat |> Option.defaultWith (fun () -> failtest "a fight is in progress")

let private down id (world: World) =
    { world with
        Characters = world.Characters.Change(id, Option.map (fun character -> { character with Life = Down })) }

let private d20 face =
    { Faces = [ face ]
      Kept = face
      Modifier = 0
      Total = face
      Advantage = Normal }

let private attack attacker target hit =
    Attacked(attacker, target, "longsword", d20 7, 12, hit, false, (if hit then 5 else 0))

let private order actor intent : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = NoRoll intent }

let private turn who rolls : RoundTurns.Told =
    { Id = TurnId(Id.character who)
      Who = who
      Orders = []
      Rolls = rolls
      Said = None }

let private roundOf turns : RoundTurns.Round =
    { Initiative = []
      Turns = turns
      End = []
      Leaving = None }

[<Tests>]
let tests =
    testList
        "fight schemas"
        [ test "the exploration schemas are byte-identical to the pinned ones (dump of the compass opening)" {
              let ids = Schema.Ids.ofWorld compassWorld
              snapshot "compass-interpretation.schema.json" (Schema.forType<Interpretation> ids)
              snapshot "compass-resolution.schema.json" (Schema.forType<Resolution> ids)
          }

          test "a breath is told by what each hero takes of it, never as a spell resisted (#407)" {
              let save who held = Checked(who, SavingThrow Constitution, 15, d20 9, held)

              let breathed =
                  { turn wolfId [ save miraId true; save bramId false ] with
                      Orders =
                          [ { Actor = wolfId
                              Intent = "breathes"
                              Kind = Breathe "Cold Breath" } ] }

              let lines =
                  [ "Mira takes half the force of Wolf's Cold Breath"
                    "Bram takes the full force of Wolf's Cold Breath" ]

              Expect.equal (Prompts.roundDice fightWorld (roundOf [ breathed ])) lines "the Narrator"

              Expect.stringEnds
                  (Prompts.roundTurns fightWorld (roundOf [ breathed ]))
                  (String.concat "; " lines)
                  "the Resolver, with no 'does not attack' after it"
          }

          test "a foe's save on its own turn is told as the ward of Sanctuary" {
              let told held =
                  Prompts.roundDice
                      fightWorld
                      (roundOf [ turn wolfId [ Checked(wolfId, SavingThrow Wisdom, 13, d20 9, held) ] ])
                  |> List.head

              Expect.equal (told false) "Wolf is turned aside by the ward of Sanctuary" "turned"
              Expect.equal (told true) "Wolf strikes through the ward of Sanctuary" "through"
          }

          test "model-hidden cases never reach a model schema, in a fight or out of one" {
              for ids in [ Schema.Ids.ofWorld fightWorld; Schema.Ids.forFight PartySide fightWorld (combat fightWorld) ] do
                  let schema = Schema.forType<Interpretation> ids

                  for name in [ "Dodge"; "Flee"; "Yield" ] do
                      Expect.isFalse (schema.Contains $"\"{name}\"") $"{name} is hidden"

              Expect.equal
                  (Schema.casesWithIds<ActionKind>(Schema.Ids.ofWorld fightWorld))
                  [ "Check"; "Contest"; "Attack"; "TakeRest"; "NoRoll"; "Impossible" ]
                  "the exploration cases only"
          }

          test "a call can hide a case of its own" {
              let ids = Schema.Ids.ofWorld fightWorld
              Expect.stringContains (Schema.forType<Resolution> ids) """{"Fall":""" "shown by default"
              let hidden = Schema.forTypeHiding<Resolution> [ typeof<Op>, "Fall" ] ids
              Expect.isFalse (hidden.Contains """{"Fall":""") "hidden for this call"

              Expect.isFalse
                  (Schema.casesHiding<Op> [ typeof<Op>, "Fall" ] ids |> List.contains "Fall")
                  "and from the case list"
          }

          test "forFight lists each role from the fight, in initiative order" {
              let world = fightWorld
              let party = Schema.Ids.forFight PartySide world (combat world)
              Expect.equal party.Members [ "mira"; "bram" ] "members"
              Expect.equal party.Targets [ "wolf"; "scout" ] "the party's targets are the foes"
              Expect.equal party.Exits [ "ledge-cave" ] "the visible exit"
              Expect.equal party.Characters (Schema.Ids.ofWorld world).Characters "the world's ids stay"
              let foes = Schema.Ids.forFight FoeSide world (combat world)
              Expect.equal foes.Targets [ "mira"; "bram" ] "the foes' targets are the party"
          }

          test "the downed give no orders and are no foe's target" {
              let world = fightWorld |> down bramId |> down wolfId
              let party = Schema.Ids.forFight PartySide world (combat world)
              Expect.equal party.Members [ "mira" ] "Bram is down"
              Expect.equal party.Targets [ "scout" ] "the wolf is down"

              Expect.equal
                  (Schema.Ids.forFight FoeSide world (combat world)).Targets
                  [ "mira" ]
                  "D2: not while Mira stands"
          }

          test "the round orders schema (snapshot)" {
              let ids = Schema.Ids.forFight PartySide fightWorld (combat fightWorld)
              snapshot "fight-round-orders.schema.json" (Schema.forType<Orders.RoundOrders> ids)
          }

          test "no exit drops Flee; nobody able to act has no schema" {
              let here = fightWorld.PartyLocation

              let walled =
                  { fightWorld with
                      Locations =
                          fightWorld.Locations.Change(here, Option.map (fun location -> { location with Exits = [] })) }

              let schema = Schema.forType<Orders.RoundOrders>(Schema.Ids.forFight PartySide walled (combat walled))
              Expect.isFalse (schema.Contains "\"Flee\"") "no exits, no Flee"
              Expect.stringContains schema "\"Dodge\"" "the rest stay"
              let beaten = fightWorld |> down miraId |> down bramId

              Expect.isNone
                  (Schema.tryForTypeHiding<Orders.RoundOrders> [] (Schema.Ids.forFight PartySide beaten (combat beaten)))
                  "no members"
          }

          test "a reply in the round orders shape parses and maps to stored actions" {
              let reply =
                  """{"Orders":[
                       {"Actor":"mira","Intent":"Mira stabs at the wolf","Kind":{"Attack":{"target":"wolf","weapon":null}}},
                       {"Actor":"bram","Intent":"Bram shoves the scout","Kind":{"Contest":{"check":{"SkillCheck":{"skill":"Athletics"}},"opponent":"scout","opposing":{"SkillCheck":{"skill":"Acrobatics"}}}}},
                       {"Actor":"mira","Intent":"Mira calls for terms","Kind":{"Talk":{"words":"Lay down your bow"}}},
                       {"Actor":"bram","Intent":"Bram makes for the cave","Kind":{"Flee":{"toward":"ledge-cave"}}},
                       {"Actor":"mira","Intent":"Mira ducks","Kind":{"Dodge":{"reason":"arrows"}}},
                       {"Actor":"bram","Intent":"Bram gives up","Kind":{"Yield":{"words":"Enough"}}}]}"""

              let orders = Expect.wantOk (Json.deserialize<Orders.RoundOrders> reply) "parses with Json.options"
              Expect.equal (Json.deserialize<Orders.RoundOrders>(Json.serialize orders)) (Ok orders) "round-trips"

              Expect.equal
                  (orders.Orders |> List.map Orders.toAction |> List.map (fun action -> action.Actor, action.Kind))
                  [ miraId, Attack(wolfId, None)
                    bramId, Contest(SkillCheck Athletics, scoutId, SkillCheck Acrobatics)
                    miraId, NoRoll "Lay down your bow"
                    bramId, Flee(LocationId "ledge-cave")
                    miraId, Dodge "arrows"
                    bramId, Yield "Enough" ]
                  "role ids back to world ids; a talk is an act with no roll"
          }


          test "leaving is beside each member's own act (#397)" {
              let reply =
                  """{"Orders":[{"Actor":"mira","Intent":"Mira stabs at the wolf","Kind":{"Attack":{"target":"wolf","weapon":null}}}],"Leave":"ledge-cave"}"""

              let orders = Expect.wantOk (Json.deserialize<Orders.RoundOrders> reply) "parses"

              Expect.equal
                  (Leaving.actions fightWorld "Mira stabs at the wolf, and we run." [ miraId; bramId ] [] orders
                   |> List.map (fun action -> action.Actor, action.Kind))
                  [ miraId, Attack(wolfId, None)
                    miraId, Flee(LocationId "ledge-cave")
                    bramId, Flee(LocationId "ledge-cave") ]
                  "Mira strikes, then all leave"

              Expect.equal
                  (Leaving.actions
                      fightWorld
                      "Mira stabs at the wolf, and we run."
                      [ miraId; bramId ]
                      []
                      { orders with Leave = None }
                   |> List.length)
                  1
                  "nobody leaves unasked"

              // "Bram holds them while Mira runs": the party does not leave, so she does not go alone.
              let runs: Orders.Order =
                  { Actor = MemberId "bram"
                    Intent = "Bram runs"
                    Kind = Orders.OrderKind.Flee(ExitId "ledge-cave") }

              let kinds orders =
                  Leaving.actions
                      fightWorld
                      "Mira stabs at the wolf, and we run."
                      [ miraId; bramId ]
                      []
                      { Orders = orders; Leave = None }
                  |> List.map _.Kind

              Expect.equal
                  (kinds (orders.Orders @ [ runs ]))
                  [ Attack(wolfId, None); Impossible "Mira stays, so the party does not leave" ]
                  "turned down"

              Expect.equal (kinds [ runs ]) [ Flee(LocationId "ledge-cave") ] "with nobody else acting, all go"
          }

          test "the page is told who got away and whether anyone struck (#397)" {
              let told carried strikers =
                  let round =
                      { roundOf [ turn miraId [ Unrolled miraId ] ] with
                          Leaving =
                              Some
                                  { Away = (if List.isEmpty carried then [ miraId; bramId ] else [ miraId ])
                                    Carried = carried
                                    Strikers = strikers } }

                  Prompts.roundTurns fightWorld round, Prompts.roundDice fightWorld round |> List.last

              let resolver, narrator = told [] []
              let clean = "Mira and Bram get away from the fight; no foe strikes at them as they go"
              Expect.stringEnds resolver $"- round-end: after every turn: {clean}" "the Resolver"
              Expect.equal narrator clean "the Narrator"

              Expect.equal
                  (told [ bramId ] [ wolfId ] |> snd)
                  "Mira gets away from the fight, carrying Bram; only Wolf struck at them as they went"
                  "carried, and one strike"
          }

          test "the round's orders are capped at one per member who can act (#99)" {
              let ids = Schema.Ids.forFight PartySide fightWorld (combat fightWorld)
              let capped = Schema.forType<Orders.RoundOrders> ids |> Schema.capTopList "Orders" ids.Members.Length
              let root = Text.Json.Nodes.JsonNode.Parse capped |> nonNull

              Expect.equal
                  (root["properties"]
                   |> nonNull
                   |> fun properties ->
                       properties["Orders"]
                       |> nonNull
                       |> fun orders -> orders["maxItems"] |> nonNull |> _.GetValue<int>())
                  ids.Members.Length
                  "capped"

              Expect.equal (Schema.capTopList "Nothing" 1 capped) capped "no such field: unchanged"
          }
          test "the round notes name who is down all round and who fell (#115)" {
              let fight = combat fightWorld
              let before = fightWorld |> down miraId
              let after = before |> down bramId
              let note = Prompts.downNote before after fight
              Expect.stringContains note "DOWN ALL ROUND: Mira." "down before and after"
              Expect.stringContains note "FELL THIS ROUND: Bram." "fell in the round"
              Expect.equal (Prompts.downNote fightWorld fightWorld fight) "" "nobody down: no note"
              let wolfDown = fightWorld |> down wolfId
              Expect.equal (Prompts.downNote wolfDown wolfDown fight) "" "a slain foe is not named"
              Expect.stringEnds (Prompts.roundNote 2 [] note) note "the narrator's note carries it"

              // The dead are not "down" (#290).
              let dead = after |> fun world -> Evolve.fold world [ LifeChanged(miraId, Dead) ]
              let diedNote = Prompts.downNote before dead fight
              Expect.stringContains diedNote "DIED THIS ROUND: Mira." "died in the round"
              Expect.isFalse (diedNote.Contains "DOWN ALL ROUND") "not down"
              let deadNote = Prompts.downNote dead dead fight
              Expect.stringContains deadNote "DEAD: Mira. They take no part" "dead before it"
              Expect.stringContains deadNote "DOWN ALL ROUND: Bram." "Bram is only down"

              let save failures =
                  let round =
                      roundOf
                          [ turn
                                miraId
                                [ DeathSave(
                                      miraId,
                                      { Faces = [ 4 ]
                                        Kept = 4
                                        Modifier = 0
                                        Total = 4
                                        Advantage = Normal },
                                      { Successes = 0; Failures = failures }
                                  ) ] ]

                  Prompts.roundTurns dead round, Prompts.roundDice dead round |> String.concat "\n"

              Expect.stringContains (fst (save 3)) "Mira dies (death saving throw: 3 failures)" "the Resolver"
              Expect.stringContains (snd (save 3)) "Mira dies" "the Narrator"
              Expect.stringContains (fst (save 2)) "Mira is dying (death saving throw" "two failures: dying"
              Expect.isFalse ((snd (save 2)).Contains "dies") "and the Narrator is not told a death"
              Expect.stringEnds (Prompts.combatNote 2 false note) note "so does the Resolver's"
          }
          test "a round page's Resolver schema: one line per turn told, the turn ids as an enum, no Beat (#210)" {
              let round =
                  roundOf [ turn miraId [ attack miraId wolfId false ]; turn wolfId [ attack wolfId miraId true ] ]

              let schema = Schema.roundResolution fightWorld None round
              let root = Text.Json.Nodes.JsonNode.Parse schema |> nonNull
              let properties = root["properties"] |> nonNull
              let turns = properties["Turns"] |> nonNull
              Expect.equal (turns["minItems"] |> nonNull |> _.GetValue<int>()) 2 "at least one line per turn"
              Expect.equal (turns["maxItems"] |> nonNull |> _.GetValue<int>()) 2 "at most one line per turn"

              let enum =
                  turns["items"]
                  |> nonNull
                  |> fun items ->
                      items["properties"]
                      |> nonNull
                      |> fun fields ->
                          fields["Turn"]
                          |> nonNull
                          |> fun turn ->
                              turn["enum"]
                              |> nonNull
                              |> _.AsArray()
                              |> Seq.map (nonNull >> _.GetValue<string>())
                              |> Seq.toList

              Expect.equal enum [ "mira"; "wolf" ] "the turns told, in turn order"
              Expect.isNull properties["Beat"] "no Beat: code joins it"
              Expect.isNull properties["Reply"] "no Reply: no foe speaks"

              let speaking = Schema.roundResolution fightWorld (Some wolfId) round

              Expect.stringContains
                  speaking
                  "\"Who\":{\"type\":\"string\",\"enum\":[\"wolf\"]}"
                  "the one foe who speaks (#399)"

              Expect.isNull properties["Time"] "no Time: a round's time is code's"

              let ending =
                  { round with
                      End = [ Skipped(scoutId, "fled") ] }

              Expect.stringContains
                  (Schema.roundResolution fightWorld None ending)
                  "\"round-end\""
                  "the round's end has an id"
          }

          test "each turn's act says what it did from the order played, never what it failed to do (#210)" {
              let medicine = Checked(bramId, SkillCheck Medicine, 10, d20 7, false)

              let orderOf actor intent kind : PlannedAction =
                  { Actor = actor
                    Intent = intent
                    Kind = kind }

              let round =
                  roundOf
                      [ // Mira's order named the wolf; code retargeted her onto the scout: the roll's target is told.
                        { turn miraId [ attack miraId scoutId false ] with
                            Orders = [ orderOf miraId "Mira stabs the wolf" (Attack(wolfId, None)) ] }
                        { turn bramId [ medicine ] with
                            Orders =
                                [ orderOf
                                      bramId
                                      "Bram tends to Mira."
                                      (Check("tend", SkillCheck Medicine, Easy, Normal, None)) ] }
                        // The wolf's Attack order rolled nothing: code's dodge, never its old intent.
                        { turn wolfId [ Unrolled wolfId ] with
                            Orders = [ orderOf wolfId "Wolf attacks Mira" (Attack(miraId, None)) ] }
                        { turn scoutId [ Unrolled scoutId ] with
                            Orders = [ orderOf scoutId "Scout guards" (Dodge "guards") ] } ]

              let text = Prompts.roundTurns fightWorld round
              Expect.stringStarts text "TURNS, in turn order:\n- " "no initiative on round 2, and a turn a line"
              Expect.isFalse (text.Contains @"\n") "no backslash and n where a line break belongs"

              Expect.stringContains
                  text
                  "- mira: Mira attacks Scout with longsword: miss\n"
                  "the roll's target, a plain miss"

              Expect.isFalse (text.Contains "stabs the wolf") "never the changed order's intent"

              Expect.stringContains
                  text
                  "- bram: Bram tends to Mira: Medicine check: failure; Bram does not attack\n"
                  "a check and its result, then no attack"

              Expect.stringContains text "- wolf: Wolf keeps on guard; Wolf does not attack\n" "code's dodge"
              Expect.isFalse (text.Contains "Wolf attacks Mira") "the old intent is gone"
              Expect.stringEnds text "- scout: Scout keeps on guard; Scout does not attack" "a Dodge"

              for word in [ "miss"; "blow" ] do
                  Expect.isFalse
                      (text.Split('\n')
                       |> Array.exists (fun line -> line.Contains "does not attack" && line.Contains word))
                      $"a turn that never attacked has no {word}"
          }

          test
              "a refused turn does nothing, with its reason; an extra refusal beside an attack is a second order (#210)" {
              let refused = turn scoutId [ Refused(scoutId, "not holding a longbow") ]
              let text = Prompts.roundTurns fightWorld (roundOf [ refused ])

              Expect.stringEnds
                  text
                  "- scout: Scout does nothing this turn (not holding a longbow); Scout does not attack"
                  "the refusal's words"

              Expect.isFalse (text.Contains "cannot do this") "never a try"

              let why = "Bram stays, so the party does not leave"
              let kept = turn miraId [ attack miraId wolfId true; Refused(miraId, why) ]

              Expect.stringEnds (Prompts.turnAct fightWorld kept) why "who stayed, beside her blow (#397)"

              Expect.exists
                  (Prompts.roundDice fightWorld (roundOf [ kept ]))
                  (fun line -> line.EndsWith why)
                  "the page is told too"

              let extra = turn miraId [ attack miraId wolfId true; Refused(miraId, "one action per round") ]
              let text = Prompts.roundTurns fightWorld (roundOf [ extra ])

              Expect.stringEnds
                  text
                  "- mira: Mira attacks Wolf with longsword: hit, 5 damage; (a second order is not carried out: one action per round)"
                  "the attack stands"

              // A forbidden act beside leaving (#397): never told as done, and its reason is told.
              let forbidden =
                  { kept with
                      Orders =
                          [ { Actor = miraId
                              Intent = "casts a great fire"
                              Kind = Impossible "no such spell" }
                            { Actor = miraId
                              Intent = "leaves"
                              Kind = Flee(LocationId "cave") } ]
                      Rolls = [ Unrolled miraId; Refused(miraId, "no such spell") ] }

              let told = Prompts.turnAct fightWorld forbidden
              Expect.isFalse (told.Contains "casts a great fire") "not as done"
              Expect.stringContains told "heads for the way out" "what was played"
              Expect.stringContains told "does nothing else (no such spell)" "and why no more"
          }

          test "a Bonus Action spell is told by name before the blow beside it, to the Resolver and the Narrator (#610)" {
              let struck = turn miraId [ Unrolled miraId; attack miraId wolfId true ]

              let given kind =
                  { struck with
                      Orders =
                          [ { Actor = miraId
                              Intent = "marks it"
                              Kind = kind }
                            { Actor = miraId
                              Intent = "shoots it"
                              Kind = Attack(wolfId, None) } ] }

              let marked = given (Cast(SpellId "hunters-mark", [ wolfId ]))

              Expect.stringContains
                  (Prompts.turnAct fightWorld marked)
                  "Mira casts Hunter's Mark on Wolf; Mira attacks Wolf"
                  ""

              Expect.equal
                  (Prompts.roundDice fightWorld (roundOf [ marked ]) |> List.head)
                  "Mira casts Hunter's Mark on Wolf"
                  "the page"

              Expect.stringContains
                  (Prompts.turnAct fightWorld (given (UseFeature(FeatureId "rage", None))))
                  "Mira uses Rage; Mira attacks Wolf"
                  "a feature too"
          }

          test "a creature's ability is told in the turn that used it, and why a wound did what it did (#346)" {
              let bite hit = Attacked(wolfId, bramId, "Bite", d20 15, 13, hit, false, (if hit then 5 else 0))

              let told hit = Prompts.roundDice fightWorld (roundOf [ turn wolfId [ bite hit ] ])

              Expect.equal (told true) [ "Wolf hits Bram with Bite, and Bram is on the ground" ] "the Narrator"
              Expect.equal (told false) [ "Wolf attacks Bram with Bite and misses" ] "a miss knocks nobody down"

              Expect.stringEnds
                  (Prompts.roundTurns fightWorld (roundOf [ turn wolfId [ bite true ] ]))
                  "Wolf attacks Bram with Bite: hit, 5 damage, and Bram is on the ground"
                  "the Resolver"

              let hp = fightWorld.Characters[wolfId].Hp

              Expect.equal
                  (Slice.facts
                      fightWorld
                      fightWorld
                      [ Damaged(wolfId, 0, DamageType.Poison, "Mira's Poison Spray", hp) ])
                  [ "Wolf is not hurt by Mira's Poison Spray" ]
                  "no harm is not told as a wound"

              Expect.equal
                  (Slice.facts
                      fightWorld
                      fightWorld
                      [ Damaged(
                            wolfId,
                            9,
                            Piercing,
                            "Mira's Dagger, which should have felled it",
                            { hp with Current = 1 }
                        )
                        ConditionAdded(bramId, Prone, None)
                        ConditionRemoved(bramId, Prone)
                        ConditionAdded(bramId, Prone, None) ])
                  [ "Wolf takes Piercing damage from Mira's Dagger, which should have felled it, and is badly hurt"
                    "Bram is no longer Prone"
                    "Bram is now Prone" ]
                  "a clause is closed, and a repeated fact stands where it last came true"
          }

          test "the Narrator gets the round's dice in words, misses included, in turn order (#210)" {
              let save = Checked(wolfId, SavingThrow Dexterity, 13, d20 4, true)

              let round =
                  roundOf
                      [ turn miraId [ attack miraId wolfId false ]
                        turn wolfId [ attack wolfId bramId true ]
                        turn bramId [ save ]
                        turn scoutId [ Refused(scoutId, "not holding a longbow") ] ]

              let dice = Prompts.roundDice fightWorld round

              Expect.equal
                  dice
                  [ "Mira attacks Wolf with longsword and misses"
                    "Wolf hits Bram with longsword"
                    "Wolf resists Bram's spell"
                    "Scout does nothing this turn (not holding a longbow)"
                    "Scout does not attack" ]
                  "every turn, in order"

              Expect.isFalse (dice |> List.exists (Seq.exists Char.IsDigit)) "no numbers"
              let note = Prompts.roundNote 2 dice ""
              Expect.stringContains note "- Mira attacks Wolf with longsword and misses" "in the narrator's note"
          } ]
