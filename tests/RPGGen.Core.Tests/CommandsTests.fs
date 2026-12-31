module RPGGen.Core.Tests.CommandsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private parse input = Commands.parse world mira input

let private parsed input = Expect.wantOk (parse input) $"{input} parses"

/// Refused for this reason; what the player can do instead follows it (`waysOnTests`).
let private isRefusedFor reason message (result: Result<PlannedAction list, string>) =
    Expect.stringStarts (Expect.wantError result message) reason message

let private refused input reason = parse input |> isRefusedFor reason $"{input} is refused"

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
              line "/attack old tam" |> isRefusedFor "Old Tam is not in this fight" "the true reason"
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
              line "/dodge; bram: /attack dragon" |> isRefusedFor "there is no dragon here" "reason"
              line "/dodge; nobody: /dodge" |> isRefusedFor "nobody is not in the party" "member"
          }

          test "two orders for one member are refused" {
              line "/dodge; mira: /dodge" |> isRefusedFor "Mira has two orders; one for each member" "twice"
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

              line "/yield; bram: /dodge"
              |> isRefusedFor "fleeing or yielding is the whole party's order; give it alone" "alone"

              line "/flee" |> isRefusedFor "say more: /flee <exit>" "needs an exit"
          }

          test "/flee names an exit from here" {
              let exit = (Commands.exits fight).Head

              match line $"/flee {exit.Label}" with
              | Ok(action :: _) -> Expect.equal action.Kind (Flee exit.To) "toward the exit"
              | other -> failtestf "%A" other

              line "/flee nowhere"
              |> isRefusedFor "no way from here is called \"nowhere\"; you can flee to Ledge Cave" "no such exit"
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

              Expect.isNone (Commands.ofInput fight "a sign: /keep out") "no hero's name"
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
                  (Some(Error "that way is shut, and no other is known; fight on, or /yield"))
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

              Commands.parse packed mira "/attack old tam with tallow candle"
              |> isRefusedFor "Mira does not hold a tallow candle" "a thing in a bag is not in the hand"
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

          test "/dodge says so when more is asked of it" {
              for words in [ "the wolf and attack it"; "then attack"; "behind the cart, then attack the wolf" ] do
                  line $"/dodge {words}" |> isRefusedFor "/dodge is all that Mira does" words

              for words in [ "the wolf"; "the claws and teeth"; "the wolf and the bear"; "and weave" ] do
                  Expect.isOk (line $"/dodge {words}") words
          }

          test "fight commands are refused outside a fight" {
              for verb in [ "/dodge"; "/flee up"; "/yield" ] do
                  match Commands.ofInput world verb with
                  | Some(Error reason) -> Expect.stringContains reason "there is no fight" verb
                  | other -> failtestf "%s: %A" verb other
          }

          test "resting and walking off are refused in a fight" {
              line "/rest short" |> isRefusedFor "there is no time to rest in a fight" "rest"
              line "/go up" |> isRefusedFor "the party cannot walk off in a fight; use /flee <exit>" "go"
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

              Commands.ofInput down "/dodge; bram: /dodge"
              |> Option.get
              |> isRefusedFor "Bram cannot act right now" "down"
          }

          test "only class powers are marked, for the quill to offer them by the hero's name" {
              let barbarian =
                  { world.Characters[bram] with
                      Class = Some "barbarian"
                      Level = 2 }

              let marked =
                  [ for actor in
                        (Commands.completions (
                            { fight with
                                Characters = fight.Characters.Add(bram, barbarian) }
                        ))
                            .Actors do
                        for verb in actor.Verbs do
                            if verb.Power = Some true then
                                actor.Name, verb.Verb ]

              Expect.contains marked ("Bram", "reckless") "a blow with a power"

              Expect.isFalse
                  (marked |> List.exists (fun (_, verb) -> verb = "attack" || verb = "dodge"))
                  "not a plain order"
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
        [ test "a command after a hero's name is that hero's, outside a fight too (#582)" {
              let actors input =
                  Expect.wantOk (Expect.wantSome (Commands.ofInput world input) input) input |> List.map _.Actor

              let bram = CharacterId "bram"
              Expect.equal (actors "bram: /check stealth") [ bram ] "Bram's"
              Expect.equal (actors "Bram: /attack wolf") [ bram ] "a capital"
              Expect.equal (actors "mira: /rest long") (actors "/rest long") "a rest is everybody's"

              Expect.equal
                  (Commands.recruit world "bram: /recruit tam" |> Option.map _.By)
                  (Some bram)
                  "he is the one who asks"

              Commands.ofInput world "bram: /dance"
              |> Option.get
              |> isRefusedFor "there is no /dance command" "refused"

              Expect.isTrue (Commands.isOrder world "bram: /check stealth") "an order"

              for words in [ "Bram: we go north"; "a sign: /keep out"; "Bram climbs" ] do
                  Expect.isNone (Commands.ofInput world words) words
                  Expect.isFalse (Commands.isOrder world words) words

              Commands.ofInput world "bram: /check stealth; mira: /check stealth"
              |> Option.get
              |> isRefusedFor "outside a fight a command stands alone" "one at a time"
          }

          test "free text is not a command" {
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
              refused "/go north" "no way from here is called \"north\"; you can go to Ledge Cave"
              refused "/go" "say more: /go <exit>"
              refused "/go -" "no way from here is called \"-\""
          }

          test "a hidden exit is never accepted, with the same reason as no exit at all" {
              Commands.parse hiddenExit mira "/go ledge cave"
              |> isRefusedFor "no way from here is called \"ledge cave\"; no way out of here is known" "hidden"

              Commands.parse hiddenExit mira "/go up the slick rock"
              |> isRefusedFor "no way from here is called \"up the slick rock\"; no way out of here is known" "by label"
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
              Commands.parse dead mira "/attack wolf" |> isRefusedFor "Wolf is already dead" "dead"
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

              // The hero with no "for", before or after (docs/design/evening6-small.md).
              Expect.equal (only "/check bram sleight of hand") forBram "Bram first"
              Expect.equal (only "/check sleight of hand bram") forBram "Bram last"
              refused "/check tam perception" "there is no skill called tam perception"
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
                  "there is no /dance command; the commands are /rest, /go, /attack, /spare, /use, /give, /check, /say, /recruit, and /ask for a question to the DM; for the book, /tear-out, /party, /quests, /places, /journal, /gallery, /bestiary, /bind"

              refused
                  "/"
                  "type a command after the slash: /rest, /go, /attack, /spare, /use, /give, /check, /say, /recruit"
          }

          test "a party member who cannot act is refused; the turn's actor is the first who can" {
              let downed = world |> withCharacter (fun mira -> { mira with Life = Down }) mira

              Commands.parse downed mira "/attack wolf" |> isRefusedFor "Mira cannot act right now" "Mira is down"

              Commands.parse downed mira "/check stealth"
              |> isRefusedFor "Mira cannot act right now" "no check either"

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

          test "a page is headed by a command in words, and by the player's own words as they are" {
              for typed, shown in
                  [ "/go cave", "Mira leads the party to Ledge Cave, up the slick rock"
                    "/check stealth for Bram", "Bram makes a Stealth check"
                    "/rest short", "The party rests for about an hour"
                    "/give rope to Bram", "Mira gives Rope to Bram"
                    "Bram: /check athletics", "Bram makes an Athletics check"
                    "We go up to the cave.", "We go up to the cave."
                    "/go nowhere", "/go nowhere" ] do
                  Expect.equal (Commands.inWords world typed) shown typed
          }

          test "a way out whose words name its place says it once" {
              let here = world.Locations[world.Characters[CharacterId "mira"].Location]

              let named =
                  { world with
                      Locations =
                          world.Locations.Add(
                              here.Id,
                              { here with
                                  Exits =
                                      here.Exits
                                      |> List.map (fun exit ->
                                          { exit with
                                              Label = "the path to Ledge Cave" }) }
                          ) }

              let go = (Commands.completions named).Actors.Head.Verbs |> List.find (fun verb -> verb.Verb = "go")

              Expect.equal (go.Arguments.Head.Choices |> List.map _.Note) [ None ] "no second time"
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
                  ((arguments "go").Head.Choices |> List.map _.Note)
                  [ Some "Ledge Cave" ]
                  "with the place it leads to"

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

              Commands.parse packed mira "/give rope to wol"
              |> isRefusedFor
                  "\"wol\" could be Wolf (wolf) or Wolf (wolf-2); say which"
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

              Commands.parse ropeGone mira "/give rope to bram"
              |> isRefusedFor "Mira does not hold a rope" "and not accepted"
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
              for input in [ "/attack tam"; "/use rope on tam"; "/give rope to tam"; "/say tam \"hi\"" ] do
                  let refusal = Commands.parse withHidden mira input
                  refusal |> isRefusedFor "there is no tam here" input

                  Expect.isFalse
                      ((Expect.wantError refusal input).Contains "Old Tam")
                      "nor is he named among those here"
          }

          test "a hidden item lying here is refused like an absent one" {
              Commands.parse withHidden mira "/use key" |> isRefusedFor "Mira has no key to hand" "use"

              Commands.parse withHidden mira "/use rope on brass key"
              |> isRefusedFor "there is no brass key here" "use on"
          }

          test "/give to the dead or the downed is refused, and they are not offered" {
              let dead = world |> withCharacter (fun tam -> { tam with Life = Dead }) (CharacterId "old-tam")
              let down = world |> withCharacter (fun tam -> { tam with Life = Down }) (CharacterId "old-tam")
              Commands.parse dead mira "/give rope to tam" |> isRefusedFor "Old Tam is dead" "dead"
              Commands.parse down mira "/give rope to tam" |> isRefusedFor "Old Tam is down" "down"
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

              Commands.parse alone mira $"/give {item.Name} to guard"
              |> isRefusedFor "Guard is dead" "and the reason when there is no other"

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

              Commands.parse tamsin mira $"/give {item.Name} to tam"
              |> isRefusedFor "Old Tam is dead" "nobody else is meant"
          } ]

/// Every command, with right, wrong and missing words, in peace and in a fight, with the heroes up, down and dead.
[<Tests>]
let waysOnTests =
    let withParty update current =
        current.Party |> List.fold (fun current id -> withCharacter update id current) current

    let down (hero: Character) =
        { hero with
            Life = Down
            Hp = { hero.Hp with Current = 0 } }

    let states =
        [ "peace", world
          "no way out", hiddenExit
          "a hero down", world |> withCharacter down mira
          "all down", world |> withParty down
          "all dead", world |> withParty (fun hero -> { down hero with Life = Dead })
          "a fight", fight
          "a fight, a hero down", fight |> withCharacter down mira
          "a fight, all down", fight |> withParty down ]

    let words =
        [ ""
          " wolf"
          " goblin"
          " bram"
          " me"
          " wolf with"
          " wolf with banana"
          " rope to goblin"
          " rope on"
          " banana"
          " nowhere"
          " 5 gold to bram"
          " cooking"
          " stealth for goblin"
          " wolf, bram: /dodge"
          " wolf; bram: /dance" ]

    let verbs =
        (Commands.verbs @ Commands.fightVerbs |> List.map _.Verb)
        @ [ "power"; "surge"; "pay"; "cast"; "trade"; "roll"; "sleep"; "undo"; "ask"; "dance"; "" ]

    let refusals =
        [ for state, current in states do
              for verb in verbs do
                  for said in words do
                      match Commands.ofInput current $"/{verb}{said}" with
                      | Some(Error reason) -> $"{state}: /{verb}{said}", reason
                      | _ -> () ]

    testList
        "every refusal says what the player can do"
        [ test "it names a command, what there is, or the player's own words" {
              let waysOn =
                  [ "/"
                    " can "
                    "in your own words"
                    "the party is "
                    "the skills are "
                    " has "
                    "say which"
                    "write anything"
                    "tear out the last page"
                    "alone"
                    "once it is over"
                    "in the party already"
                    "ask with " ]

              let bare =
                  refusals
                  |> List.filter (fun (_, reason) ->
                      // What follows the reason: "there is no /dance command" is no way on by itself.
                      let rest = reason.Substring(1 + reason.IndexOfAny [| ';'; ':' |])

                      let isWhole =
                          rest = reason && not (reason.StartsWith "there is no") && not (reason.Contains " has no ")

                      not ((rest <> reason || isWhole) && waysOn |> List.exists rest.Contains))
                  |> List.distinctBy snd

              Expect.isGreaterThan refusals.Length 1000 "refusals enough to judge by"
              Expect.equal bare [] "a refusal with no way on"
          }

          test "a hero is never told of a command that is not there" {
              for line, reason in refusals do
                  Expect.isFalse (reason.Contains "\n") line
                  Expect.isFalse (line.Contains "/ask" && reason.Contains "the commands are") line
          }

          test "words that say a little more than the command needs are taken" {
              Expect.equal (parsed "/rest long rest.") (parsed "/rest long") "a long rest"
              Expect.equal (parsed "/rest\nlong") (parsed "/rest long") "on two lines"
              Expect.equal (parsed "/ rest long") (parsed "/rest long") "a space after the slash"
              Expect.equal (parsed "/go to the Ledge Cave") (parsed "/go ledge cave") "to the cave"

              Expect.equal
                  (Commands.ofInput world "/rest long;")
                  (Commands.ofInput world "/rest long")
                  "a last semicolon"
          }

          test "/dodge with another hero's name is no dodge by the one who acts" {
              line "/dodge bram" |> isRefusedFor "for Bram to dodge, write bram: /dodge" "Bram's"
              Expect.isOk (line "/dodge mira") "her own name"
              Expect.isOk (line "/dodge the claws") "words"
          }

          test "what a refusal offers is not refused in its turn" {
              let refusal current input =
                  Expect.wantError (Expect.wantSome (Commands.ofInput current input) input) input

              let tamDead = world |> withCharacter (fun tam -> { tam with Life = Dead }) (CharacterId "old-tam")
              Expect.isFalse ((refusal tamDead "/recruit zzz").Contains "Old Tam") "the dead join nobody"
              Expect.isFalse ((refusal world "/recruit zzz").Contains "Bram") "a member is in the party already"
              Expect.isFalse ((refusal tamDead "/give rope to zzz").Contains "Old Tam") "the dead take nothing"

              let noWay =
                  { fight with
                      Locations = hiddenExit.Locations }

              for input in [ "/rest long"; "/go north"; "/flee north" ] do
                  let reason = refusal noWay input
                  Expect.isFalse (reason.Contains "/flee") $"{input}: no way to flee by"
                  Expect.stringContains reason "/yield" input

              Expect.stringContains (refusal fight "/sleep") "once the fight is over" "no sleep in a fight"
              Expect.stringContains (refusal fight "/trade") "once the fight is over" "nor trade"
          }

          test "what lies on the ground is not the hero's" {
              let rope = world.Items.Values |> Seq.find (fun item -> item.Name = "Rope")
              let dropped = Evolve.fold world [ ItemTransferred(rope.Id, InLocation world.PartyLocation) ]
              let reason = Expect.wantError (Commands.parse dropped mira "/use zzz") "no such thing"
              Expect.isFalse (reason.Contains "Rope") "on the ground"
          }

          test "a silver dagger is a thing, and coin is coin" {
              parse "/give silver ring to bram" |> isRefusedFor "Mira does not hold a silver ring" "a ring"

              for coins in [ "5 gold"; "20 gold pieces"; "all our money"; "a few coins" ] do
                  parse $"/give {coins} to bram" |> isRefusedFor "no command moves coin" coins
          }

          test "\"me\" is the one who acts" {
              Expect.equal (parsed "/check stealth for me") (parsed "/check stealth") "for me"
              Expect.equal (parsed "/recruit tam by me") (parsed "/recruit tam") "by me"
          }

          test "nothing typed is quietly left out of an order" {
              for input in [ "/say wolf \"stop\" and lower my sword"; "/say bram \"hi\" and tam \"yo\"" ] do
                  parse input |> isRefusedFor "end with the words in quotes" input

              Expect.isError (line "/dodge and attack wolf") "a dodge is the whole act"
              let surrender = Expect.wantOk (line "/yield we give up; do not hurt us") "the words of one yield"
              Expect.stringContains surrender.Head.Intent "do not hurt us" "whole"
          }

          test "two ways of one label are told apart by where they lead" {
              let ledge = world.Locations[world.PartyLocation]
              let way = ledge.Exits.Head

              let twins =
                  { world with
                      Locations =
                          world.Locations.Add(
                              ledge.Id,
                              { ledge with
                                  Exits =
                                      [ way
                                        { way with
                                            To = LocationId "the-street"
                                            Label = way.Label.ToUpperInvariant() } ] }
                          ) }

              let offered = choiceValues twins "go" 0
              Expect.hasLength (List.distinct offered) 2 "two choices"

              for value in offered do
                  Expect.isOk (Commands.parse twins mira $"/go {value}") value

              Commands.parse twins mira $"/go {way.Label}"
              |> fun refused ->
                  Expect.stringContains (Expect.wantError refused "either") "the-street" "their ids are shown"
          }

          test "a command about the book with more words is told to go alone" {
              for input in [ "/party mira"; "/journal 3"; "/tear-out it" ] do
                  let verb = input.Split(' ')[0]
                  parse input |> isRefusedFor $"{verb} goes alone" input
          }

          test "refusals read well" {
              parse "/attack the goblin" |> isRefusedFor "there is no goblin here" "one article"
              parse "/use the potion" |> isRefusedFor "Mira has no potion to hand" "one article"
              parse "/attack wolf with fists" |> isRefusedFor "Mira does not hold fists" "many"
              parse "/check insight on tam" |> isRefusedFor "name the skill alone" "on whom"
          }

          test "who has the thing is told, but never what lies hidden" {
              parse "/give longsword to tam"
              |> isRefusedFor "Mira does not hold a longsword; Bram has it" "Bram's sword"

              let rope = world.Items.Values |> Seq.find (fun item -> item.Name = "Rope")

              let hidden =
                  Evolve.fold
                      world
                      [ ItemTransferred(rope.Id, InLocation world.PartyLocation); TagSet(Item rope.Id, "hidden") ]

              let reason = Expect.wantError (Commands.parse hidden mira "/use lantern") "no lantern"
              Expect.isFalse (reason.Contains "Rope") "hidden"
          } ]
