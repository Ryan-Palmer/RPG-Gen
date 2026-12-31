module RPGGen.Core.Tests.CommandsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private parse input = Commands.parse world mira input

let private parsed input = Expect.wantOk (parse input) $"{input} parses"

let private refused input reason = Expect.equal (parse input) (Error reason) $"{input} is refused"

let private only input =
    match parsed input with
    | [ action ] -> action
    | actions -> failtestf "%s: one action expected, got %A" input actions

let private withCharacter (update: Character -> Character) (id: CharacterId) (current: World) =
    { current with
        Characters = current.Characters.Add(id, update current.Characters[id]) }

/// The fixture with its one exit (up to the cave) hidden.
let private hiddenExit =
    let here = world.Locations[world.PartyLocation]

    let exits =
        here.Exits
        |> List.map (fun exit ->
            { exit with
                Tags = exit.Tags.Add "hidden" })

    { world with
        Locations = world.Locations.Add(here.Id, { here with Exits = exits }) }

/// The fixture mid-fight: Mira and Bram against the wolf (close).
let private fight =
    let combat =
        { Round = 1
          Order =
            [ { Id = mira
                Side = PartySide
                Initiative = 15
                Zone = None }
              { Id = CharacterId "wolf"
                Side = FoeSide
                Initiative = 12
                Zone = Some Close }
              { Id = bram
                Side = PartySide
                Initiative = 8
                Zone = None } ]
          Timers = []
          StartedOnPage = 1
          Fled = None
          Edges = None }

    { world with Combat = Some combat }

let private line input = Commands.ofInput fight input |> Option.get

[<Tests>]
let fightTests =
    testList
        "commands in fights"
        [ test "somebody who stands by is no companion" {
              Expect.equal (line "/attack old tam") (Error "Old Tam is not in this fight") "the true reason"
          }

          test "/dodge is a Dodge for the default actor" {
              match line "/dodge" with
              | Ok [ action ] ->
                  Expect.equal action.Actor mira "default actor"
                  Expect.isTrue action.Kind.IsDodge "dodge"
              | other -> failtestf "%A" other
          }

          test "several orders on one line, one per member" {
              match line "/attack wolf; bram: /dodge" with
              | Ok [ first; second ] ->
                  Expect.equal first.Actor mira "first for the default actor"
                  Expect.isTrue first.Kind.IsAttack "attack"
                  Expect.equal second.Actor bram "named"
                  Expect.isTrue second.Kind.IsDodge "dodge"
              | other -> failtestf "%A" other
          }

          test "a semicolon inside quotes does not split" {
              match line "/say tam \"wait; listen\"; bram: /dodge" with
              | Ok [ _; _ ] -> ()
              | other -> failtestf "%A" other
          }

          test "a refused part refuses the whole line, with its reason" {
              Expect.equal (line "/dodge; bram: /attack dragon") (Error "there is no dragon here") "reason"
              Expect.equal (line "/dodge; nobody: /dodge") (Error "nobody is not in the party") "member"
          }

          test "two orders for one member are refused" {
              Expect.equal (line "/dodge; mira: /dodge") (Error "Mira has two orders; one for each member") "twice"
          }

          test "/flee and /yield are whole-party orders that stand alone" {
              match line "/flee ledge cave" with
              | Ok [ first; second ] ->
                  Expect.equal (first.Actor, second.Actor) (mira, bram) "everyone who can act (#304)"
                  Expect.isTrue (first.Kind.IsFlee && second.Kind = first.Kind) "the same way out"
                  Expect.equal (Commands.said [ first; second ]) (Commands.said [ first ]) "said once"
              | other -> failtestf "%A" other

              match line "/yield please, mercy" with
              | Ok [ first; second ] ->
                  Expect.equal (first.Actor, second.Actor) (mira, bram) "both"
                  Expect.equal (first.Kind, second.Kind) (Yield "please, mercy", Yield "please, mercy") "yield"
              | other -> failtestf "%A" other

              match line "/yield" with
              | Ok(action :: _) -> Expect.equal action.Kind (Yield "we yield") "default words"
              | other -> failtestf "%A" other

              let down =
                  { fight with
                      Characters =
                          fight.Characters.Add(
                              bram,
                              { fight.Characters[bram] with
                                  Life = Down }
                          ) }

              Expect.equal
                  (Commands.ofInput down "/yield" |> Option.map (Result.map (List.map _.Actor)))
                  (Some(Ok [ mira ]))
                  "a downed member gives no order"

              // Bram has joined the party since the fight began, so has no turn in it.
              let late =
                  { fight with
                      Combat =
                          fight.Combat
                          |> Option.map (fun combat ->
                              { combat with
                                  Order = combat.Order |> List.filter (fun combatant -> combatant.Id <> bram) }) }

              Expect.equal
                  (Commands.ofInput late "/yield" |> Option.map (Result.map (List.map _.Actor)))
                  (Some(Ok [ mira ]))
                  "nor does a member outside the fight"

              Expect.equal
                  (line "/yield; bram: /dodge")
                  (Error "fleeing or yielding is the whole party's order; give it alone")
                  "alone"

              Expect.equal (line "/flee") (Error "say more: /flee <exit>") "needs an exit"
          }

          test "/flee names an exit from here" {
              let exit = (Commands.exits fight).Head

              match line $"/flee {exit.Label}" with
              | Ok(action :: _) -> Expect.equal action.Kind (Flee exit.To) "toward the exit"
              | other -> failtestf "%A" other

              Expect.equal (line "/flee nowhere") (Error "there is no way nowhere from here") "no such exit"
          }

          test "a fight line may begin with the member it is for, and prose with a name stays prose (#582)" {
              match Commands.ofInput fight "bram: /dodge" with
              | Some(Ok [ action ]) ->
                  Expect.equal action.Actor bram "Bram"
                  Expect.isTrue action.Kind.IsDodge "dodges"
              | other -> failtestf "%A" other

              match Commands.ofInput fight "Bram: /dodge; mira: /attack wolf" with
              | Some(Ok actions) -> Expect.equal (actions |> List.map _.Actor) [ bram; mira ] "one each"
              | other -> failtestf "%A" other

              Expect.equal (Commands.ofInput fight "bram: /dance" |> Option.map Result.isError) (Some true) "refused"

              for prose in [ "Bram: hold them off!"; "Bram shouts: /dodge"; "Old Tam: /dodge"; "we wait" ] do
                  Expect.isNone (Commands.ofInput fight prose) prose

              Expect.isNone (Commands.ofInput world "bram: /check stealth") "only in a fight"
              Expect.isTrue (Commands.pays "bram: /pay") "whoever holds the purse out"
              Expect.isFalse (Commands.pays "Bram: we will pay") "words"
          }

          test "/flee by a way that is shut is refused before the round, and is not offered (#582)" {
              let here = fight.Locations[fight.PartyLocation]

              let barred =
                  { fight with
                      Locations =
                          fight.Locations.Add(
                              here.Id,
                              { here with
                                  Exits =
                                      here.Exits
                                      |> List.map (fun exit ->
                                          { exit with
                                              Tags = exit.Tags.Add "locked" }) }
                          ) }

              Expect.equal
                  (Commands.ofInput barred $"/flee {here.Exits.Head.Label}")
                  (Some(Error "that way is shut"))
                  "no round is lost"

              let offered =
                  [ for actor in (Commands.completions barred).Actors do
                        for verb in actor.Verbs do
                            if verb.Verb = "flee" then
                                yield! verb.Arguments |> List.collect _.Choices ]

              Expect.isEmpty offered "nowhere to flee to"
          }

          test "what lies in a member's own bag is theirs to use and give, and no weapon in the hand (#582)" {
              let holding holder name =
                  { (Seq.head world.Items.Values) with
                      Id = ItemId(Slug.ofName name)
                      Name = name
                      Holder = holder
                      Kind = Gear
                      Tags = Set.empty }

              let sack = holding (HeldBy mira) "Canvas Sack"
              let tallow = holding (InContainer sack.Id) "Tallow Candle"

              let packed =
                  { world with
                      Items = world.Items.Add(sack.Id, sack).Add(tallow.Id, tallow) }

              Expect.isOk (Commands.parse packed mira "/use tallow candle") "used"
              Expect.isOk (Commands.parse packed mira "/give tallow candle to bram") "given"
              Expect.isError (Commands.parse packed bram "/use tallow candle") "not by another"

              Expect.equal
                  (Commands.parse packed mira "/attack old tam with tallow candle")
                  (Error "Mira does not hold a tallow candle")
                  "a thing in a bag is not in the hand"
          }

          test "a thing in the hand is meant before a like one in a bag, and what is under a lock is not reached (#582)" {
              let holding id holder name tags =
                  { (Seq.head world.Items.Values) with
                      Id = ItemId id
                      Name = name
                      Holder = holder
                      Kind = Gear
                      Tags = tags }

              let having items =
                  { world with
                      Items = items |> List.fold (fun all (item: Item) -> all.Add(item.Id, item)) Map.empty }

              let twine = holding "twine" (HeldBy mira) "Twine" Set.empty
              let sack = holding "sack" (HeldBy mira) "Canvas Sack" Set.empty
              let more = holding "twine-2" (InContainer sack.Id) "Twine" Set.empty
              let cards = holding "cards" (InContainer sack.Id) "Sack of Marbles" Set.empty
              let packed = having [ twine; sack; more; cards ]

              let intent input = Commands.parse packed mira input |> Result.map (List.map _.Intent)

              Expect.equal (intent "/use twine") (Ok [ "Mira uses Twine" ]) "the one in the hand"
              Expect.equal (intent "/give sack to bram") (Ok [ "Mira gives Canvas Sack to Bram" ]) "not a thing in it"

              let coffer = holding "coffer" (HeldBy mira) "Coffer" (Set.singleton "locked")
              let locked = having [ coffer; holding "twine" (InContainer coffer.Id) "Twine" Set.empty ]
              Expect.isError (Commands.parse locked mira "/use twine") "under a lock"
          }

          test "a command leaves out those it gives no order; fleeing and yielding are the whole party's (#297)" {
              let leftOut input =
                  CombatOrders.leftOutByCommand fight fight.Combat.Value (Expect.wantOk (line input) input)

              Expect.equal (leftOut "/attack wolf") [ bram ] "Bram has none"
              Expect.isEmpty (leftOut "/attack wolf; bram: /dodge") "one each"
              Expect.isEmpty (leftOut "/yield") "everyone yields"
              Expect.isEmpty (leftOut $"/flee {(Commands.exits fight).Head.Label}") "everyone flees"
          }

          test "fight commands are refused outside a fight" {
              for verb in [ "/dodge"; "/flee up"; "/yield" ] do
                  match Commands.ofInput world verb with
                  | Some(Error reason) -> Expect.stringContains reason "there is no fight" verb
                  | other -> failtestf "%s: %A" verb other
          }

          test "resting and walking off are refused in a fight" {
              Expect.equal (line "/rest short") (Error "there is no time to rest in a fight") "rest"
              Expect.equal (line "/go up") (Error "the party cannot walk off in a fight; use /flee <exit>") "go"
          }

          test "a downed member cannot be ordered" {
              let down =
                  { fight with
                      Characters =
                          fight.Characters.Add(
                              bram,
                              { fight.Characters[bram] with
                                  Life = Down }
                          ) }

              Expect.equal
                  (Commands.ofInput down "/dodge; bram: /dodge")
                  (Some(Error "Bram cannot act right now"))
                  "down"
          }

          test "completions offer the fight commands only in a fight" {
              let verbsOf (current: World) = (Commands.completions current).Actors.Head.Verbs |> List.map _.Verb
              Expect.isFalse (verbsOf world |> List.contains "dodge") "none outside"
              Expect.isTrue (verbsOf fight |> List.contains "flee") "flee in a fight"
              Expect.isFalse (verbsOf fight |> List.contains "rest") "no rest in a fight"

              let attack =
                  (Commands.completions fight).Actors.Head.Verbs |> List.find (fun verb -> verb.Verb = "attack")

              Expect.equal (attack.Arguments.Head.Choices |> List.map _.Value) [ "Wolf" ] "only the foes in the fight"
              Expect.equal (attack.Arguments.Head.Choices.Head.Note) (Some "close") "with its zone"
          } ]

[<Tests>]
let tests =
    testList
        "commands"
        [ test "free text is not a command" {
              Expect.isNone (Commands.ofInput world "Mira climbs the cliff") "no slash"
              Expect.isSome (Commands.ofInput world "  /rest short") "a slash after spaces"
          }

          test "/rest short and long rest the party; anything else is refused" {
              Expect.equal (only "/rest short").Kind (TakeRest ShortRest) "short"
              Expect.equal (only "/REST Long").Kind (TakeRest LongRest) "long, any case"
              refused "/rest" "rest short or long: /rest short|long"
              refused "/rest forever" "rest short or long: /rest short|long"
          }

          test "/go takes an exit by its label, its place's name or id, or a prefix" {
              for input in [ "/go up the slick rock"; "/go Ledge Cave"; "/go ledge-cave"; "/go up"; "/go cave" ] do
                  let action = only input
                  Expect.equal action.Kind (NoRoll "moving along a known way") input
                  Expect.stringContains action.Intent "Ledge Cave" input
          }

          test "/go refuses a way that is not there" {
              refused "/go north" "there is no way north from here"
              refused "/go" "say more: /go <exit>"
              refused "/go -" "there is no way - from here"
          }

          test "a hidden exit is never accepted, with the same reason as no exit at all" {
              Expect.equal
                  (Commands.parse hiddenExit mira "/go ledge cave")
                  (Error "there is no way ledge cave from here")
                  "hidden"

              Expect.equal
                  (Commands.parse hiddenExit mira "/go up the slick rock")
                  (Error "there is no way up the slick rock from here")
                  "by label"
          }

          test "/attack a target, with a held weapon, else the one in hand (#582)" {
              let armed = only "/attack wolf with shortsword"
              Expect.equal armed.Kind (Attack(CharacterId "wolf", Some(ItemId "mira-shortsword"))) "with the shortsword"
              Expect.equal armed.Actor mira "Mira attacks"
              Expect.equal (only "/attack the Wolf").Kind armed.Kind "her sword, for she named none"

              let bare = Evolve.evolve world (ItemDestroyed(ItemId "mira-shortsword", "broken"))

              Expect.equal
                  (Commands.parse bare mira "/attack wolf" |> Result.map (List.map _.Kind))
                  (Ok [ Attack(CharacterId "wolf", None) ])
                  "unarmed only when she holds no weapon"

              let dog = world |> withCharacter (fun who -> { who with StatBlock = Some "mastiff" }) mira
              Expect.isTrue (World.isAnimal dog.Characters[mira]) "an animal, with the sword to carry"

              Expect.equal
                  (Commands.parse dog mira "/attack wolf" |> Result.map (List.map _.Kind))
                  (Ok [ Attack(CharacterId "wolf", None) ])
                  "its own bite"

              let asMonk weapon =
                  let monk =
                      world
                      |> withCharacter
                          (fun who ->
                              { who with
                                  Class = Some "monk"
                                  Equipped = Set.empty
                                  Level = 2 })
                          mira

                  { monk with
                      Items =
                          monk.Items.Change(
                              ItemId "mira-shortsword",
                              Option.map (fun item -> { item with Kind = Weapon weapon })
                          ) }

              for weapon, expected in [ "longsword", None; "shortsword", Some(ItemId "mira-shortsword") ] do
                  Expect.equal
                      (Commands.parse (asMonk weapon) mira "/attack wolf" |> Result.map (List.map _.Kind))
                      (Ok [ Attack(CharacterId "wolf", expected) ])
                      $"a Monk with a {weapon}"
          }

          test "/attack refuses the absent, the dead, companions and weapons not held" {
              refused "/attack goblin" "there is no goblin here"
              refused "/attack bram" "Mira will not attack Bram, a companion"
              refused "/attack wolf with longsword" "Mira does not hold a longsword"
              let dead = world |> withCharacter (fun wolf -> { wolf with Life = Dead }) (CharacterId "wolf")
              Expect.equal (Commands.parse dead mira "/attack wolf") (Error "Wolf is already dead") "dead"
          }

          test "/use an item, alone or on someone or something" {
              Expect.equal (only "/use rope").Intent "Mira uses Rope" "alone"

              Expect.equal
                  (only "/use rope on tam").Intent
                  "Mira uses Rope on Old Tam"
                  "on a character, by a word of the name"

              Expect.equal (only "/use rope on shortsword").Intent "Mira uses Rope on Shortsword" "on an item"
          }

          test
              "a thing that the hero hides on them is still theirs to use and give; one hidden in the place is not to be seen" {
              let rope = world.Items.Values |> Seq.find (fun item -> item.Name = "Rope")
              let hidden = Evolve.fold world [ TagSet(Item rope.Id, "hidden") ]
              Expect.isOk (Commands.parse hidden mira "/use rope") "used"
              Expect.isOk (Commands.parse hidden mira "/give rope to bram") "given"
              let lying = Evolve.fold hidden [ ItemTransferred(rope.Id, InLocation world.PartyLocation) ]
              Expect.isError (Commands.parse lying mira "/use rope") "hidden in the place"
          }

          test "/use an item on oneself, by name or by a self word (#149)" {
              Expect.equal (only "/use rope on mira").Intent "Mira uses Rope on Mira" "her own name"
              Expect.equal (only "/use rope on herself").Intent "Mira uses Rope on Mira" "herself"
              Expect.equal (only "/use rope on me").Intent "Mira uses Rope on Mira" "me"
              Expect.equal (only "/use rope on bram").Intent "Mira uses Rope on Bram" "a companion"
          }

          test "/use refuses what is not to hand and targets not here" {
              refused "/use lantern" "Mira has no lantern to hand"
              refused "/use rope on goblin" "there is no goblin here"
          }

          test "/give a held item to someone here" {
              let action = only "/give rope to bram"
              Expect.equal action.Intent "Mira gives Rope to Bram" "intent"
              Expect.equal action.Kind (NoRoll "handing something over") "no roll"
          }

          test "/give refuses things not held, people not here, and no receiver" {
              refused "/give longsword to bram" "Mira does not hold a longsword"
              refused "/give an apple to bram" "Mira does not hold an apple"
              refused "/give rope to goblin" "there is no goblin here"
              refused "/give rope" "say who gets it: /give <item> to <character>"
          }

          test "/check a skill, for the actor or another party member, at Medium" {
              let action = only "/check perception"
              Expect.equal action.Actor mira "Mira"

              Expect.equal
                  action.Kind
                  (Check("the player asked for a Perception check", SkillCheck Perception, Medium, Normal, None))
                  "kind"

              let forBram = only "/check sleight of hand for Bram"
              Expect.equal forBram.Actor bram "for Bram"
              Expect.equal forBram.Intent "Bram makes a Sleight of Hand check" "intent"
              Expect.equal (only "/check SleightOfHand").Actor mira "the skill's id"
          }

          test "/check refuses unknown skills, ambiguous prefixes and people outside the party" {
              refused "/check cooking" "there is no skill called cooking"
              refused "/check per" "\"per\" could be Perception, Performance or Persuasion; say which"
              refused "/check stealth for tam" "tam is not in the party"
          }

          test "/say words in quotes to someone here" {
              let action = only "/say tam \"Can you take us across?\""
              Expect.equal action.Intent "Mira says to Old Tam: \"Can you take us across?\"" "intent"
              Expect.equal action.Kind (NoRoll "talking") "no roll"
              Expect.equal (only "/say Bram “Quiet.”").Intent "Mira says to Bram: \"Quiet.\"" "curly quotes"
          }

          test "/say refuses words without quotes, nobody, and people not here" {
              refused "/say tam hello" "put the words in quotes: /say <character> \"...\""
              refused "/say \"hello\"" "say who to: /say <character> \"...\""
              refused "/say goblin \"hi\"" "there is no goblin here"
              refused "/say tam \"\"" "say something: /say <character> \"...\""
          }

          test "an unknown verb names the commands" {
              refused
                  "/dance"
                  "there is no /dance command; the commands are /rest, /go, /attack, /spare, /use, /give, /check, /say, /recruit, /power, and /ask for a question to the DM"

              refused
                  "/"
                  "type a command after the slash: /rest, /go, /attack, /spare, /use, /give, /check, /say, /recruit, /power"
          }

          test "a party member who cannot act is refused; the turn's actor is the first who can" {
              let downed = world |> withCharacter (fun mira -> { mira with Life = Down }) mira

              Expect.equal
                  (Commands.parse downed mira "/attack wolf")
                  (Error "Mira cannot act right now")
                  "Mira is down"

              Expect.equal
                  (Commands.parse downed mira "/check stealth")
                  (Error "Mira cannot act right now")
                  "no check either"

              match Commands.ofInput downed "/attack wolf" with
              | Some(Ok [ action ]) -> Expect.equal action.Actor bram "Bram acts"
              | other -> failtestf "expected Bram's attack, got %A" other

              Expect.equal
                  (Commands.parse world (CharacterId "old-tam") "/rest short")
                  (Error "only the party acts on the player's word")
                  "not party"
          }

          test "every accepted command gets through Mechanics without a refusal" {
              for input in
                  [ "/rest short"
                    "/go cave"
                    "/attack wolf with shortsword"
                    "/use rope on tam"
                    "/give rope to bram"
                    "/check stealth"
                    "/say tam \"hello\"" ] do
                  let outcome = Mechanics.run (Rng.fixedRolls [ 12; 12; 12; 12 ]) world (parsed input)

                  let refusals = outcome.Rolls |> List.filter _.IsRefused
                  Expect.isEmpty refusals input
          }

          test "a command's actions read as prose for the Resolver and Narrator" {
              Expect.equal (Commands.said (parsed "/give rope to bram")) "Mira gives Rope to Bram." "said"

              Expect.equal
                  (Commands.said (parsed "/say tam \"Across?\""))
                  "Mira says to Old Tam: \"Across?\""
                  "a quote ends it"

              Expect.equal
                  (Commands.said (parsed "/go cave"))
                  "Mira leads the party to Ledge Cave, up the slick rock."
                  "the way"
          }

          test "completions offer what the players can see, for each party member" {
              let completions = Commands.completions world
              Expect.equal completions.Default (Some "mira") "Mira acts by default"
              Expect.equal (completions.Actors |> List.map _.Actor) [ "mira"; "bram" ] "the party, in sheet order"
              let miras = completions.Actors.Head
              let arguments verb = (miras.Verbs |> List.find (fun choices -> choices.Verb = verb)).Arguments
              let values (argument: Commands.Argument) = argument.Choices |> List.map _.Value

              Expect.equal
                  (miras.Verbs |> List.map _.Verb)
                  [ "rest"; "go"; "attack"; "spare"; "use"; "give"; "check"; "say"; "recruit" ]
                  "verbs"

              Expect.equal (values (arguments "go").Head) [ "up the slick rock" ] "the exit"

              Expect.equal
                  (values (arguments "attack").Head |> List.sort)
                  [ "Old Tam"; "Wolf" ]
                  "targets: no companions"

              Expect.equal (values (List.item 1 (arguments "attack"))).Head "Shortsword" "weapons first"
              Expect.equal (List.item 1 (arguments "attack")).Keyword (Some "with") "keyword"
              Expect.containsAll (values (arguments "give").Head) [ "Rope"; "Shortsword" ] "what Mira holds"

              Expect.equal
                  (values (List.item 1 (arguments "give")) |> List.sort)
                  [ "Bram"; "Old Tam"; "Wolf" ]
                  "people here but Mira"

              let skills = (arguments "check").Head.Choices
              Expect.equal skills.Length 18 "every skill"

              Expect.equal
                  (skills
                   |> List.takeWhile (fun skill -> skill.Note = Some "proficient")
                   |> List.map _.Value
                   |> List.sort)
                  [ "Acrobatics"; "Athletics"; "Perception"; "Stealth" ]
                  "Mira's proficient skills first"

              Expect.equal (values (List.item 1 (arguments "check"))) [ "Mira"; "Bram" ] "the party"
          }

          test "two wolves: the live one is attacked, the id tells them apart, and completions insert ids" {
              let packed, _ = apply world [ npc "Wolf" (Some "wolf") ]
              let second = CharacterId "wolf-2"
              Expect.isTrue (packed.Characters.ContainsKey second) "a second wolf"

              let oneDead = packed |> withCharacter (fun wolf -> { wolf with Life = Dead }) (CharacterId "wolf")

              Expect.equal
                  (Commands.parse oneDead mira "/attack wolf" |> Result.map (List.map _.Kind))
                  (Ok [ Attack(second, Some(ItemId "mira-shortsword")) ])
                  "the live wolf"

              Expect.equal
                  (Commands.parse packed mira "/attack wolf" |> Result.map (List.map _.Kind))
                  (Ok [ Attack(CharacterId "wolf", Some(ItemId "mira-shortsword")) ])
                  "the id"

              Expect.equal
                  (Commands.parse packed mira "/attack wolf-2" |> Result.map (List.map _.Kind))
                  (Ok [ Attack(second, Some(ItemId "mira-shortsword")) ])
                  "the other id"

              Expect.equal
                  (Commands.parse packed mira "/give rope to wol")
                  (Error "\"wol\" could be Wolf (wolf) or Wolf (wolf-2); say which")
                  "a shared prefix is ambiguous, with ids"

              let attack =
                  (Commands.completions packed).Actors.Head.Verbs
                  |> List.find (fun choices -> choices.Verb = "attack")

              Expect.equal
                  (attack.Arguments.Head.Choices |> List.map _.Value |> List.sort)
                  [ "Old Tam"; "wolf"; "wolf-2" ]
                  "ids for the wolves"

              let afterOne =
                  (Commands.completions oneDead).Actors.Head.Verbs
                  |> List.find (fun choices -> choices.Verb = "attack")

              Expect.equal
                  (afterOne.Arguments.Head.Choices |> List.map _.Value |> List.sort)
                  [ "Old Tam"; "Wolf" ]
                  "the dead wolf is not a target"
          }

          test "completions never offer a hidden exit or a destroyed item" {
              let hidden = Commands.completions hiddenExit
              let go = hidden.Actors.Head.Verbs |> List.find (fun choices -> choices.Verb = "go")
              Expect.isEmpty go.Arguments.Head.Choices "no hidden exit"

              let ropeGone =
                  { world with
                      Items =
                          world.Items.Add(
                              ItemId "mira-rope",
                              { world.Items[ItemId "mira-rope"] with
                                  Tags = Set [ "destroyed" ] }
                          ) }

              let give =
                  (Commands.completions ropeGone).Actors.Head.Verbs
                  |> List.find (fun choices -> choices.Verb = "give")

              Expect.isFalse
                  (give.Arguments.Head.Choices |> List.exists (fun choice -> choice.Value = "Rope"))
                  "no destroyed rope"

              Expect.equal
                  (Commands.parse ropeGone mira "/give rope to bram")
                  (Error "Mira does not hold a rope")
                  "and not accepted"
          } ]

// ---------- #156: what the players cannot see, the dead, and a comma ----------

let private withHidden =
    let tagged =
        world
        |> withCharacter
            (fun tam ->
                { tam with
                    Tags = tam.Tags.Add "hidden" })
            (CharacterId "old-tam")

    let key =
        { Id = ItemId "brass-key"
          Name = "Brass Key"
          Kind = Gear
          Description = "a small brass key"
          Holder = InLocation world.PartyLocation
          Quantity = 1
          Tags = Set.singleton "hidden" }

    { tagged with
        Items = tagged.Items.Add(key.Id, key) }

let private choiceValues (current: World) verb argument =
    let miras = (Commands.completions current).Actors.Head
    let found = miras.Verbs |> List.find (fun choices -> choices.Verb = verb)
    found.Arguments |> List.item argument |> _.Choices |> List.map _.Value

[<Tests>]
let sightTests =
    testList
        "commands: only what the party can see (#156)"
        [ test "a hidden person is not offered by any verb" {
              for verb, argument in [ "attack", 0; "use", 1; "give", 1; "say", 0 ] do
                  Expect.isFalse (choiceValues withHidden verb argument |> List.contains "Old Tam") $"{verb} hides Tam"

              Expect.isTrue (choiceValues world "attack" 0 |> List.contains "Old Tam") "a visible Tam is offered"
          }

          test "a hidden item lying here is not offered" {
              Expect.isFalse (choiceValues withHidden "use" 0 |> List.contains "Brass Key") "item"
              Expect.isFalse (choiceValues withHidden "use" 1 |> List.contains "Brass Key") "target"
          }

          test "a hidden person is refused like an absent one" {
              let attackHidden = Commands.parse withHidden mira "/attack old tam"
              Expect.equal attackHidden (Error "there is no old tam here") "attack"
              Expect.equal (Commands.parse withHidden mira "/use rope on tam") (Error "there is no tam here") "use on"
              Expect.equal (Commands.parse withHidden mira "/give rope to tam") (Error "there is no tam here") "give"
              Expect.equal (Commands.parse withHidden mira "/say tam \"hi\"") (Error "there is no tam here") "say"
          }

          test "a hidden item lying here is refused like an absent one" {
              Expect.equal (Commands.parse withHidden mira "/use key") (Error "Mira has no key to hand") "use"

              Expect.equal
                  (Commands.parse withHidden mira "/use rope on brass key")
                  (Error "there is no brass key here")
                  "use on"
          }

          test "/give to the dead or the downed is refused, and they are not offered" {
              let dead = world |> withCharacter (fun tam -> { tam with Life = Dead }) (CharacterId "old-tam")
              let down = world |> withCharacter (fun tam -> { tam with Life = Down }) (CharacterId "old-tam")
              Expect.equal (Commands.parse dead mira "/give rope to tam") (Error "Old Tam is dead") "dead"
              Expect.equal (Commands.parse down mira "/give rope to tam") (Error "Old Tam is down") "down"
              Expect.isFalse (choiceValues dead "give" 1 |> List.contains "Old Tam") "dead not offered"
              Expect.isFalse (choiceValues down "give" 1 |> List.contains "Old Tam") "down not offered"
              Expect.equal (only "/give rope to tam").Intent "Mira gives Rope to Old Tam" "a living one still gets it"
          }

          test "/say accepts a name followed by a comma or a colon" {
              Expect.equal (only "/say bram, \"wait\"").Intent "Mira says to Bram: \"wait\"" "comma"
              Expect.equal (only "/say bram: \"wait\"").Intent "Mira says to Bram: \"wait\"" "colon"
              Expect.equal (only "/say old tam , “wait”").Intent "Mira says to Old Tam: \"wait\"" "spaced comma"
              refused "/say , \"wait\"" "say who to: /say <character> \"...\""
          }

          test "a whole word of a name goes before the start of a longer one, and an owner is not the owned (#582)" {
              let tam = world.Characters[CharacterId "old-tam"]

              let beside name =
                  let id = CharacterId(Slug.ofName name)

                  { world with
                      Characters = world.Characters.Add(id, { tam with Id = id; Name = name }) }

              let asked name = Commands.parse (beside name) mira "/say tam \"Hello.\""
              Expect.equal (asked "Tamsin") (parse "/say tam \"Hello.\"") "Old Tam, not Tamsin"
              Expect.isError (asked "Tam's Widow") "which of the two?"
          }

          test "a dead namesake does not stand in the way of a gift or an ask (#582)" {
              let tam = world.Characters[CharacterId "old-tam"]

              let withDead =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.remove tam.Id
                          |> Map.add
                              (CharacterId "guard")
                              { tam with
                                  Id = CharacterId "guard"
                                  Name = "Guard"
                                  Life = Dead }
                          |> Map.add
                              (CharacterId "guard-2")
                              { tam with
                                  Id = CharacterId "guard-2"
                                  Name = "Guard" } }

              let item = (World.itemsHeldBy mira world).Head
              Expect.isOk (Commands.parse withDead mira $"/give {item.Name} to guard") "the living one"

              Expect.equal
                  (Commands.recruit withDead "/recruit guard" |> Option.map _.Who)
                  (Some(CharacterId "guard-2"))
                  "asked"

              let alone =
                  { withDead with
                      Characters = withDead.Characters.Remove(CharacterId "guard-2") }

              Expect.equal
                  (Commands.parse alone mira $"/give {item.Name} to guard")
                  (Error "Guard is dead")
                  "and the reason when there is no other"

              let tamsin =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.add tam.Id { tam with Life = Dead }
                          |> Map.add
                              (CharacterId "tamsin")
                              { tam with
                                  Id = CharacterId "tamsin"
                                  Name = "Tamsin" } }

              Expect.equal
                  (Commands.parse tamsin mira $"/give {item.Name} to tam")
                  (Error "Old Tam is dead")
                  "nobody else is meant"
          } ]
