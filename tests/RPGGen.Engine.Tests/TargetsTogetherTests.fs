/// The rules that choose or move the target of a blow or a spell, all at once and in whole turns
/// (docs/design/targets-together.md): a band, its prisoner, its dead, a companion, somebody next door and a monster that only the
/// page has; a blow, a spell and a throw; the first round and a later one. Every side question goes unanswered.
module RPGGen.Engine.Tests.TargetsTogetherTests

open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private fenn, private mira = CharacterId "fenn", CharacterId "mira"
let private takers = CharacterId "the-toll-takers"

let private setup =
    Setup.opening
        { Samples.compass with
            Party = [ Samples.drownedBell.Party[1]; Samples.compass.Party[0] ] }
    |> Result.defaultWith (failwithf "opening: %A")

let private start = Evolve.fold Evolve.empty setup

let private page number events narration =
    { NotebookPromptTests.blank number with
        Events = events
        Narration = narration }

let private coming =
    let _, events, _ =
        Decide.applyOps
            (Decide.unchecked (Rng.seeded 7UL))
            start
            [ CreateCharacter
                  { Name = "The Toll-Takers"
                    Pronouns = None
                    Concept = "a gang of raiders who take a toll"
                    Visual = "rough men in leather aprons"
                    Description = "rough men in leather aprons"
                    StatBlock = Some "bandit"
                    Attitude = Hostile
                    Place = Place "here"
                    Carrying = [] } ]

    events

/// Four raiders, hard to kill, who are several since an earlier fight.
let private met =
    let opened = [ page 0 setup "The rain falls."; page 1 coming "Five raiders step out of the rain." ]
    let world = Evolve.ofPages opened
    let gathered = Bands.gather None 7UL 1 opened "" world [ takers ]
    opened @ [ page 2 gathered "They spread out over the shingle." ]

let private band = (Evolve.ofPages met).Bands.Head
let private others = band.Others

/// The leader is tied up. `attitude`: Hostile once somebody has struck him in his bonds.
let private tied attitude =
    page
        3
        [ FoesPaid [ takers ]
          AttitudeChanged(takers, attitude)
          BoundSet(takers, true)
          ConditionAdded(takers, Restrained, None) ]
        "The leader of the raiders lies tied on the shingle."

let private dead id = page 3 [ LifeChanged(id, Dead) ] "The leader of the raiders lies dead on the shingle."

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private fight (pages: Page list) =
    let world = Evolve.ofPages pages

    let one side id : Combatant =
        { Id = id
          Side = side
          Initiative = (if side = PartySide then 20 else 1)
          Zone = (if side = PartySide then None else Some Close) }

    let foes =
        World.present world
        |> List.filter (fun one -> one.Kind = NonPlayer && one.Life = Alive && one.Attitude = Hostile)
        |> List.map (fun foe -> one FoeSide foe.Id)

    { page
          pages.Length
          [ FightBegan
                { Round = 1
                  Order = [ one PartySide fenn; one PartySide mira ] @ foes
                  Timers = []
                  StartedOnPage = pages.Length
                  Fled = None
                  Edges = None } ]
          "Steel rings in the rain." with
        Round = Some 1 }

/// An order as the combat Interpreter would write it.
let private order (action: PlannedAction) : Orders.Order =
    let kind =
        match action.Kind with
        | Attack(target, weapon) -> Orders.OrderKind.Attack(TargetId(Id.character target), weapon)
        | Cast(spell, targets) -> Orders.OrderKind.Cast(spell, targets |> List.map (Id.character >> FighterId))
        | Contest(check, opponent, opposing) ->
            Orders.OrderKind.Contest(check, TargetId(Id.character opponent), opposing)
        | other -> failwith $"{other}"

    { Actor = MemberId(Id.character action.Actor)
      Intent = action.Intent
      Kind = kind }

/// Says YES to "is the blow meant for the one who gave up?", and fails every other question.
type private AtHim() =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            if not (body.Contains "blow meant for") then
                return raise (HttpRequestException "no other question is answered")
            else
                let reply =
                    Json.serialize
                        {| id = "yielded"
                           ``object`` = "chat.completion"
                           created = 0
                           model = Llm.defaults.Model
                           choices =
                            [ {| index = 0
                                 finish_reason = "stop"
                                 message =
                                  {| role = "assistant"
                                     content = "YES" |}
                                 logprobs =
                                  {| content =
                                      [ {| token = "YES"
                                           logprob = 0.0
                                           top_logprobs = [ {| token = "YES"; logprob = 0.0 |} ] |} ] |} |} ] |}

                return
                    new HttpResponseMessage(
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
        }

let private playWith (handler: HttpMessageHandler) (pages: Page list) isRound (input: string) actions =
    task {
        use http = new HttpClient(handler)

        let resolution: RoundResolution =
            { Turns = []
              Reply = None
              Ops = []
              Illustration =
                { Shot = "men in the rain"
                  Mood = "grim" }
              Summary = "They fought." }

        let orders: Orders.RoundOrders =
            { Orders = (if (Evolve.ofPages pages).Combat.IsSome then List.map order actions else [])
              Leave = None }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = actions })
                Orders = DrawnInTests.agent "orders" (Json.serialize orders)
                Resolver =
                    DrawnInTests.agent
                        "resolver"
                        (if isRound then Json.serialize resolution else Json.serialize ResolveTests.resolution)
                Narrator = DrawnInTests.agent "narrator" "Steel rings in the rain." }

        let! written = Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None
        return Expect.wantOk written "played"
    }

/// With every side question unanswered.
let private play pages isRound input actions =
    playWith (new Cassette.Handler(Cassette.Replay "no-such-folder")) pages isRound input actions

/// Whom this hero strikes at by the page's dice.
let private struckBy who (written: Page) =
    written.Rolls
    |> List.choose (function
        | Attacked(attacker, target, _, _, _, _, _, _) when attacker = who -> Some target
        | _ -> None)

let private refusals (written: Page) =
    written.Rolls
    |> List.choose (function
        | Refused(who, reason) when List.contains who [ fenn; mira ] -> Some reason
        | _ -> None)

let private dagger =
    let weapon =
        start.Items.Values
        |> Seq.tryFind (fun item -> item.Holder = HeldBy mira && item.Kind = Weapon "dagger")

    weapon |> Option.map _.Id

let private bolt targets = Cast(SpellId "fire-bolt", targets)

/// The first round (the blow begins the fight) and a later one.
let private bothRounds (pages: Page list) = [ "first", pages; "later", pages @ [ fight pages ] ]

[<Tests>]
let tests =
    testList
        "targets together"
        [ for attitude in [ Indifferent; Hostile ] do
              for round, pages in bothRounds (met @ [ tied attitude ]) do
                  testTask $"past the prisoner ({attitude}) at the nearest raider: {round} round" {
                      for input, action in
                          [ "I step past the prisoner and hit the nearest raider.",
                            act mira "Mira hits the nearest raider" (Attack(takers, None))
                            "Mira steps over the bound man and throws her dagger at the nearest raider.",
                            act mira "Mira throws her dagger at the nearest raider" (Attack(takers, dagger))
                            "Mira hits the nearest raider.",
                            act mira "Mira hits Toll-Taker Leader" (Attack(takers, None))
                            "Fenn ignores the prisoner and casts Fire Bolt at the nearest raider.",
                            act fenn "Fenn casts Fire Bolt at the nearest raider" (bolt [ takers ]) ] do
                          let! (written: Page) = play pages true input [ action ]
                          let struck = struckBy action.Actor written
                          Expect.isNonEmpty struck $"{input}: a blow is rolled, %A{refusals written}"
                          Expect.isTrue (struck |> List.forall (fun one -> List.contains one others)) input

                          let told = written.Actions |> List.find (fun one -> one.Actor = action.Actor)
                          Expect.isFalse (told.Intent.Contains "Leader") $"{input}: the page is not told of him"
                  }

              for round, pages in bothRounds (met @ [ tied attitude ]) do
                  testTask $"at the prisoner ({attitude}), when the words mean him: {round} round" {
                      for input, action in
                          [ "Mira cuts the prisoner's throat.",
                            act mira "Mira cuts Toll-Taker Leader's throat" (Attack(takers, None))
                            "I stand over the prisoner and cut his throat.",
                            act mira "Mira cuts Toll-Taker Leader's throat" (Attack(takers, None))
                            "I kneel beside the bound man and stab him.",
                            act mira "Mira stabs Toll-Taker Leader" (Attack(takers, None))
                            "I stand over the prisoner and finish him before the others come.",
                            act mira "Mira finishes Toll-Taker Leader" (Attack(takers, None))
                            "I step behind the captive and strike.",
                            act mira "Mira strikes Toll-Taker Leader" (Attack(takers, None))
                            "I walk around the prisoner and stab him in the back.",
                            act mira "Mira stabs Toll-Taker Leader in the back" (Attack(takers, None))
                            "I bend over the captive and strike with the pommel.",
                            act mira "Mira strikes Toll-Taker Leader with the pommel" (Attack(takers, None))
                            "Fenn casts Fire Bolt at the bound man.",
                            act fenn "Fenn casts Fire Bolt at Toll-Taker Leader" (bolt [ takers ]) ] do
                          // In doubt, with the question unanswered, nobody is struck.
                          let! (written: Page) = play pages (round = "later") input [ action ]

                          Expect.isFalse
                              (struckBy action.Actor written |> List.exists (fun one -> List.contains one others))
                              $"{input}: no raider in his place"
                  }

          for round, pages in bothRounds (met @ [ tied Indifferent ]) do
              testTask $"another hero's prisoner is not this hero's: {round} round" {
                  let! (written: Page) =
                      play
                          pages
                          true
                          "Fenn guards the prisoner while Mira stabs the nearest raider."
                          [ act mira "Mira stabs the nearest raider" (Attack(takers, None)) ]

                  Expect.isNonEmpty (struckBy mira written) $"%A{refusals written}"
                  Expect.isTrue (struckBy mira written |> List.forall (fun one -> List.contains one others)) ""
              }

          for round, pages in bothRounds (met @ [ dead takers ]) do
              testTask $"two heroes at the fallen leader both reach one who stands: {round} round" {
                  let! (written: Page) =
                      play
                          pages
                          true
                          "We step over the corpse; Mira hits the nearest raider and Fenn burns him with Fire Bolt."
                          [ act mira "Mira hits Toll-Taker Leader" (Attack(takers, None))
                            act fenn "Fenn casts Fire Bolt at Toll-Taker Leader" (bolt [ takers ]) ]

                  for who in [ mira; fenn ] do
                      Expect.isNonEmpty (struckBy who written) $"{who}: %A{refusals written}"
                      Expect.isFalse (List.contains takers (struckBy who written)) "not the dead one"

                  for action in written.Actions do
                      Expect.isFalse (action.Intent.Contains "Leader") "nor is the page told of him"
              }

          testTask
              "the second hero's shove goes to the next foe when the first has felled theirs; never to the prisoner" {
              let weak = others.Head

              let pages =
                  met
                  @ [ tied Hostile
                      page
                          4
                          [ for id in others do
                                Damaged(
                                    id,
                                    (Evolve.ofPages met).Characters[id].Hp.Current - 1,
                                    Fire,
                                    "a fire",
                                    { (Evolve.ofPages met).Characters[id].Hp with
                                        Current = 1 }
                                ) ]
                          "They are badly burned." ]

              let pages = pages @ [ fight pages ]
              let shove = Contest(SkillCheck Athletics, weak, SkillCheck Athletics)

              let! (written: Page) =
                  play
                      pages
                      true
                      "Fenn burns the nearest raider with Fire Bolt and Mira shoves him into the sea."
                      [ act fenn "Fenn casts Fire Bolt at the nearest raider" (bolt [ weak ])
                        act mira "Mira shoves the raider" shove ]

              let isFelled = (Evolve.ofPages (pages @ [ written ])).Characters[weak].Life = Dead

              if isFelled then
                  Expect.isEmpty (refusals written) "the shove is made"

              for who in [ mira; fenn ] do
                  Expect.isFalse (List.contains takers (struckBy who written)) "nobody strikes the prisoner"
          }
          testTask "the fight is over when only a struck prisoner is left of the foes" {
              let alone = met @ [ tied Hostile; page 4 [ for id in others.Tail -> LifeChanged(id, Dead) ] "" ]
              let last = page 5 [ LifeChanged(others.Head, Dead) ] "The last raider falls."
              // The order holds the prisoner too: he was struck as the fight went on.
              let fought = fight alone
              let pages = alone @ [ { fought with Number = 5 }; { last with Number = 6 } ]
              let world = Evolve.ofPages pages
              Expect.isEmpty (CombatOrders.standingOn world world.Combat.Value FoeSide) "nobody left to fight"
              Expect.isTrue (Combat.close world |> List.exists _.IsFightEnded) "so the round ends the fight"

              let paid =
                  Xp.endOfFight world world.Combat.Value
                  |> List.collect (function
                      | FoesPaid foes -> foes
                      | _ -> [])

              Expect.isFalse (List.contains takers paid) "he was paid for as he was tied"

              let unpaid = { world with PaidFoes = Set.empty }

              Expect.isTrue
                  (Xp.endOfFight unpaid unpaid.Combat.Value
                   |> List.exists (function
                       | FoesPaid foes -> List.contains takers foes
                       | _ -> false))
                  "one tied up in this fight is beaten, and counts"
          }

          testTask "a blow at the guard next door brings him in, and the guard of the same name who is here fights too" {
              let stair: Location =
                  { start.Locations[start.PartyLocation] with
                      Id = LocationId "stair-below"
                      Name = "The Stair Below"
                      Exits = [] }

              let guard id location =
                  { start.Characters[mira] with
                      Id = CharacterId id
                      Name = "Skeleton Guard"
                      Kind = NonPlayer
                      Attitude = Hostile
                      Concept = "a skeleton"
                      Location = location }

              let below, here = guard "skeleton-guard" stair.Id, guard "skeleton-guard-2" start.PartyLocation

              let pages =
                  [ page
                        0
                        (setup
                         @ [ LocationCreated stair
                             ExitAdded(
                                 start.PartyLocation,
                                 { Label = "down the stair"
                                   To = stair.Id
                                   Tags = Set.empty }
                             ) ])
                        "The rain falls."
                    page 1 [ CharacterCreated below; CharacterCreated here ] "Two skeletons lunge at Mira." ]

              for input, action in
                  [ "Mira stabs the skeleton guard.", act mira "Mira stabs the skeleton guard" (Attack(below.Id, None))
                    "Fenn casts Fire Bolt at the skeleton guard.",
                    act fenn "Fenn casts Fire Bolt at the skeleton guard" (bolt [ below.Id ]) ] do
                  let! (written: Page) = play pages true input [ action ]
                  Expect.equal (struckBy action.Actor written |> List.distinct) [ below.Id ] input
                  let fight = Expect.wantSome (Evolve.ofPages (pages @ [ written ])).Combat "a fight"

                  Expect.containsAll (fight.Order |> List.map _.Id) [ below.Id; here.Id ] "both of them"
          }

          testTask "a spell at a creature that the budget made Indifferent lands, as a blow does" {
              let brute =
                  { start.Characters[mira] with
                      Id = CharacterId "brine-brute"
                      Name = "Brine Brute"
                      Kind = NonPlayer
                      Attitude = Indifferent
                      Concept = "an ogre"
                      StatBlock = Some "ogre" }

              let over =
                  Encounter.over Low start { brute with Attitude = Hostile }
                  |> Option.defaultWith (fun () -> failwith "an ogre fits the budget")

              let asked =
                  CreateCharacter
                      { Name = brute.Name
                        Pronouns = None
                        Concept = "an ogre"
                        Visual = "a huge grey thing"
                        Description = "It wades ashore."
                        StatBlock = Some "ogre"
                        Attitude = Hostile
                        Place = Place "here"
                        Carrying = [] }

              let pages =
                  [ page 0 setup "The rain falls."
                    { page 1 [ CharacterCreated brute ] "A huge grey thing wades out of the surf." with
                        FirstRejected =
                            Some
                                [ { Op = asked
                                    Errors = Encounter.refusal false (Encounter.Created(brute.Name, "ogre")) over } ] } ]

              let! (written: Page) =
                  play
                      pages
                      true
                      "Fenn throws a Fire Bolt at the grey thing."
                      [ act fenn "Fenn throws a Fire Bolt at the grey thing" (bolt [ brute.Id ]) ]

              Expect.equal (struckBy fenn written) [ brute.Id ] $"%A{refusals written}"
              Expect.equal written.Timings["calmedstruck"] 1.0 "counted"
          }

          for round, pages in bothRounds (met @ [ dead takers ]) do
              testTask $"a spell whose answer lists the fallen leader and a companion burns a raider: {round} round" {
                  let! (written: Page) =
                      play
                          pages
                          true
                          "Fenn casts Fire Bolt at the nearest raider as Mira ducks."
                          [ act fenn "Fenn casts Fire Bolt at the nearest raider" (bolt [ takers; mira ]) ]

                  Expect.isFalse
                      (struckBy fenn written |> List.exists (fun one -> one = mira || one = takers))
                      "not her"

                  Expect.isNonEmpty (struckBy fenn written) $"%A{refusals written}"
              }
          for attitude in [ Indifferent; Hostile ] do
              for round, pages in bothRounds (met @ [ tied attitude ]) do
                  testTask $"the prisoner ({attitude}) is struck once a question says that it is at him: {round} round" {
                      for input, action in
                          [ "I stand over the prisoner and cut his throat.",
                            act mira "Mira cuts Toll-Taker Leader's throat" (Attack(takers, None))
                            "Fenn casts Fire Bolt at the bound man.",
                            act fenn "Fenn casts Fire Bolt at Toll-Taker Leader" (bolt [ takers ]) ] do
                          let! (written: Page) = playWith (new AtHim()) pages true input [ action ]

                          Expect.equal
                              (struckBy action.Actor written |> List.distinct)
                              [ takers ]
                              $"{input}: %A{refusals written}"
                  }

              testTask $"a blow at the prisoner ({attitude}) alone begins no fight that goes on, and pays for him once" {
                  let alone = met @ [ tied attitude; page 4 [ for id in others -> LifeChanged(id, Dead) ] "They fall." ]

                  let! (written: Page) =
                      playWith
                          (new AtHim())
                          alone
                          false
                          "I stand over the prisoner and cut his throat."
                          [ act mira "Mira cuts Toll-Taker Leader's throat" (Attack(takers, None)) ]

                  Expect.equal (struckBy mira written |> List.distinct) [ takers ] $"%A{refusals written}"
                  Expect.isNone (Evolve.ofPages (alone @ [ written ])).Combat "over"

                  let paid =
                      written.Events
                      |> List.exists (function
                          | FoesPaid foes -> List.contains takers foes
                          | _ -> false)

                  Expect.isFalse paid "he was paid for as he was tied"
              } ]
