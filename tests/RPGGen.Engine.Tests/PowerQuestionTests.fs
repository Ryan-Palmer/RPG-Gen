/// The power question (#588, `PlainPowers`) with a fake server: which acts are asked about, and what the answers do.
module RPGGen.Engine.Tests.PowerQuestionTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Replies in turn; one that is empty fails the call.
type private Server(replies: string list) =
    inherit HttpMessageHandler()
    let left = ConcurrentQueue<string>(replies)
    let bodies = ConcurrentQueue<string>()
    member _.Bodies = List.ofSeq bodies

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            bodies.Enqueue body

            let content =
                match left.TryDequeue() with
                | true, reply -> reply
                | _ -> failwith "more calls than replies"

            let reply =
                Json.serialize
                    {| id = "cast"
                       ``object`` = "chat.completion"
                       created = 0
                       model = Llm.defaults.Model
                       choices =
                        [ {| index = 0
                             finish_reason = "stop"
                             message =
                              {| role = "assistant"
                                 content = content |}
                             // A closed question's answer: all the odds on its word.
                             logprobs =
                              {| content =
                                  [ {| token = content
                                       logprob = 0.0
                                       top_logprobs = [ {| token = content; logprob = 0.0 |} ] |} ] |} |} ] |}

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                )
        }

let private hero, friend, foe = CharacterId "mira", CharacterId "bram", CharacterId "goblin-lookout"

/// Compass Bay with Mira a wizard, or whatever `heroClass` says, and a goblin; `isFight`: in the first round of a fight.
let private worldOf (heroClass: string) (spells: string list) (isFight: bool) =
    let opened =
        Setup.opening Samples.compass
        |> Result.defaultWith (failwithf "opening: %A")
        |> Evolve.fold Evolve.empty

    let goblin =
        { opened.Characters[friend] with
            Id = foe
            Name = "Goblin Lookout"
            Kind = NonPlayer
            Class = None
            Attitude = Hostile }

    let staff =
        { (opened.Items.Values |> Seq.find _.Kind.IsWeapon) with
            Id = ItemId "quarterstaff"
            Name = "Quarterstaff"
            Holder = HeldBy hero }

    let ready =
        { opened with
            Characters =
                opened.Characters
                |> Map.add foe goblin
                |> Map.add
                    hero
                    { opened.Characters[hero] with
                        Class = Some heroClass
                        Spells = (if spells.IsEmpty then None else Some(Set spells)) }
            // No armour, which her new class may not be trained with.
            Items = opened.Items |> Map.filter (fun _ item -> item.Holder <> HeldBy hero) |> Map.add staff.Id staff }

    if isFight then
        { ready with
            Combat =
                Some
                    { Round = 1
                      Order =
                        [ for id, side in [ hero, PartySide; friend, PartySide; foe, FoeSide ] ->
                              { Id = id
                                Side = side
                                Initiative = 10
                                Zone = (if side = FoeSide then Some Close else None) } ]
                      Timers = []
                      StartedOnPage = 1
                      Fled = None
                      Edges = None } }
    else
        ready

/// The world with these uses left of a pool of the hero's.
let private withPool pool left (world: World) =
    let mira = world.Characters[hero]

    { world with
        Characters =
            world.Characters.Add(
                hero,
                { mira with
                    Resources =
                        mira.Resources.Add(
                            pool,
                            { Current = left
                              Max = 3
                              Recharge = OnLongRest }
                        ) }
            ) }

let private withFriend (change: Character -> Character) (world: World) =
    { world with
        Characters = world.Characters.Add(friend, change world.Characters[friend]) }

let private wounded (person: Character) =
    { person with
        Hp = { person.Hp with Current = 1 } }

let private wizard isFight =
    worldOf "wizard" [ "fire-bolt"; "magic-missile"; "light"; "sleep" ] isFight
    |> withPool "spell-slots-1" 2

let private does kind intent : PlannedAction =
    { Actor = hero
      Intent = intent
      Kind = kind }

let private staffBlow = Attack(foe, Some(ItemId "quarterstaff"))

let private says (power: string) (people: string list) = Json.serialize {| Power = power; People = people |}

let private ask (world: World) input (actions: PlannedAction list) replies =
    task {
        let server = new Server(replies)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults

        let! settled, calls =
            SideQuestions.askPowers engine world PlainBlasts.Before.None "" input actions actions CancellationToken.None

        let count agent = calls |> List.filter (fun call -> call.Agent = agent) |> List.length
        return settled |> List.map _.Kind, (count "powers", count "powermade")
    }

let private offered world input action = PlainPowers.offered world input [ action ] action |> List.map PlainPowers.keyOf

let private bolt = Cast(SpellId "fire-bolt", [ foe ])

[<Tests>]
let tests =
    testList
        "the power question (#588)"
        [ testTask
              "both orders say it is the spell: the blow, or the refusal, becomes the cast, in a fight and outside one" {
              for isFight in [ true; false ] do
                  for kind in [ staffBlow; Attack(foe, None); Impossible "spellcasting is not an attack" ] do
                      let! (kinds: ActionKind list), counts =
                          ask
                              (wizard isFight)
                              "Mira throws a dart of flame at the goblin."
                              [ does kind "Mira throws flame at the Goblin Lookout" ]
                              [ says "fire-bolt" [ "goblin-lookout" ]; says "fire-bolt" [ "goblin-lookout" ] ]

                      Expect.equal kinds [ bolt ] $"%A{kind}"
                      Expect.equal counts (2, 1) "two calls, one power"
          }

          testTask "either order says no, they differ, or a call fails: the act stays" {
              let yes = says "fire-bolt" [ "goblin-lookout" ]

              for replies in
                  [ [ says "NONE" [ "NOBODY" ] ]
                    [ yes; says "NONE" [ "NOBODY" ] ]
                    [ yes; says "magic-missile" [ "goblin-lookout" ] ]
                    [ yes; says "fire-bolt" [ "bram" ] ]
                    [ "" ]
                    [ yes; "" ] ] do
                  let! (kinds: ActionKind list), counts =
                      ask (wizard true) "Mira strikes at the goblin." [ does staffBlow "Mira strikes" ] replies

                  Expect.equal kinds [ staffBlow ] $"as it was: %A{replies}"
                  Expect.equal counts (replies.Length, 0) "asked, nothing changed"
          }

          testTask "an act that only magic could do is one of the hero's own spells before it is refused" {
              let before =
                  does
                      (Check("faith", SkillCheck Religion, Medium, Normal, None))
                      "Mira calls light down on her friends"

              let refused reason = { before with Kind = Impossible reason }
              let noMagic = "only magic could do that, and Mira casts no spell for it"
              let knowing = worldOf "cleric" [ "bless"; "light"; "fog-cloud" ] false |> withPool "spell-slots-1" 2

              let ownBeside others input reason replies =
                  task {
                      let server = new Server(replies)
                      let engine = Shared.create (new HttpClient(server)) Llm.defaults

                      let! act, _ =
                          SideQuestions.askOwnMagic
                              engine
                              knowing
                              PlainBlasts.Before.None
                              ""
                              input
                              others
                              (before, refused reason)
                              CancellationToken.None

                      return act.Kind, String.concat "" server.Bodies
                  }

              let own input = ownBeside [] input
              let blesses = says "bless" [ "bram"; "mira" ]
              let line = "Mira blesses them all."

              let cast =
                  { before with
                      Kind = Cast(SpellId "bless", []) }

              let! (kind: ActionKind), _ = ownBeside [ cast ] line noMagic [ blesses; blesses ]
              Expect.equal kind (Impossible noMagic) "one power a turn"
              let! (kind: ActionKind), (bodies: string) = own line noMagic [ blesses; blesses ]
              Expect.equal kind (Cast(SpellId "bless", [ friend; hero ])) "the spell"
              Expect.stringContains bodies "add 1d4 to their attacks" "what a told spell does"
              Expect.isFalse (bodies.Contains "fog-cloud") "a slot for a told spell only by its name"

              let! (kind: ActionKind), (bodies: string) =
                  own "Mira hides them in a fog cloud." noMagic [ says "NONE" [ "NOBODY" ] ]

              Expect.equal kind (Impossible noMagic) "none of them: refused as it was"
              Expect.stringContains bodies "fog-cloud" "named"

              let! (kind: ActionKind), _ = own line "Bram is not here" []
              Expect.equal kind (Impossible "Bram is not here") "another reason: not asked"
          }

          testTask "a blast told in plain words is the attack cantrip last used (docs/design/blast-again.md)" {
              let none = says "NONE" [ "NOBODY" ]
              let know = worldOf "wizard" [ "fire-bolt"; "ray-of-frost"; "magic-missile" ]
              let refused = Impossible "only magic could do that, and Mira casts no spell for it"
              let cast spell targets = Cast(SpellId spell, targets)

              let after acts =
                  PlainBlasts.before
                      [ { NotebookPromptTests.blank 1 with
                            Actions = acts } ]

              let played world before input kind replies =
                  task {
                      let server = new Server(replies)
                      let engine = Shared.create (new HttpClient(server)) Llm.defaults
                      let act = does kind "Mira strikes with her staff"

                      let! settled, _ =
                          SideQuestions.askPowers engine world before "" input [ act ] [ act ] CancellationToken.None

                      return settled.Head, String.concat "\n" server.Bodies
                  }

              let frost = after [ does (cast "ray-of-frost" [ foe ]) "" ]
              let missile = after [ does (cast "ray-of-frost" [ foe ]) ""; does (cast "magic-missile" [ foe ]) "" ]
              let staff = after [ does staffBlow "" ]
              let again = "Mira blasts it again."

              // Which spell: one letter each, the one last used first.
              for before, which, spell in
                  [ frost, [ "OPEN"; "OPEN" ], "ray-of-frost"
                    missile, [ "OPEN"; "OPEN" ], "ray-of-frost"
                    frost, [ "B"; "B" ], "fire-bolt"
                    frost, [ "B"; "OPEN" ], "ray-of-frost"
                    staff, [ "OPEN"; "OPEN" ], "fire-bolt" ] do
                  let! (act: PlannedAction), _ =
                      played (know true) before again staffBlow ([ none; "YES"; "YES" ] @ which)

                  Expect.equal act.Kind (cast spell [ foe ]) $"{spell} %A{which}"
                  Expect.isFalse (act.Intent.Contains "staff") "no weapon that the player did not write"

              let! (act: PlannedAction), (bodies: string) = played (know true) frost again staffBlow [ none; "NO" ]
              Expect.equal act.Kind staffBlow "no magic: the blow stays"

              Expect.stringContains
                  bodies
                  "Last time Mira cast the spell Ray of Frost at Goblin Lookout."
                  "what she did last"

              let! (act: PlannedAction), _ = played (know true) frost again staffBlow [ none; "YES"; "NO" ]
              Expect.equal act.Kind staffBlow "the orders differ"

              let! (act: PlannedAction), (bodies: string) =
                  played
                      (worldOf "wizard" [ "magic-missile" ] true |> withPool "spell-slots-1" 2)
                      frost
                      again
                      staffBlow
                      [ none ]

              Expect.equal act.Kind staffBlow "no attack cantrip"
              Expect.isFalse (bodies.Contains "attack by magic now") "not asked"

              let! (act: PlannedAction), _ =
                  played
                      (know true)
                      frost
                      again
                      (Impossible "no spell is named")
                      ([ none; "YES"; "YES"; "THING"; "THING" ] @ [ "OPEN"; "OPEN" ])

              Expect.equal act.Kind (cast "ray-of-frost" [ foe ]) "a refusal in a fight: at the one foe there is"

              // An act that only magic could do: a blow at a thing, or a claim of other magic.
              for aims, expected in
                  [ [ "THING"; "THING"; "OPEN"; "OPEN" ], cast "ray-of-frost" []
                    [ "OTHER" ], refused
                    [ "THING"; "OTHER" ], refused ] do
                  let server = new Server([ none; "YES"; "YES" ] @ aims)

                  let act =
                      does (Check("striking a thing", AbilityCheck Strength, Easy, Normal, None)) "Mira blasts the door"

                  let! (own: PlannedAction), _ =
                      SideQuestions.askOwnMagic
                          (Shared.create (new HttpClient(server)) Llm.defaults)
                          (know false)
                          frost
                          ""
                          "Mira blasts the door."
                          []
                          (act, { act with Kind = refused })
                          CancellationToken.None

                  Expect.equal own.Kind expected $"%A{aims}"
          }

          testTask "orders that name some of the same people: the spell is cast at those" {
              let! (kinds: ActionKind list), _ =
                  ask
                      (worldOf "wizard" [ "magic-missile" ] true |> withPool "spell-slots-1" 1)
                      "Mira flings darts of light."
                      [ does staffBlow "Mira flings darts" ]
                      [ says "magic-missile" [ "goblin-lookout"; "bram" ]; says "magic-missile" [ "goblin-lookout" ] ]

              Expect.equal kinds [ Cast(SpellId "magic-missile", [ foe ]) ] "at the goblin"

              let both = says "fire-bolt" [ "goblin-lookout"; "mira" ]

              let! (kinds: ActionKind list), _ =
                  ask (wizard true) "Mira hurls fire at the goblin." [ does staffBlow "Mira hurls fire" ] [ both; both ]

              Expect.equal kinds [ bolt ] "nobody burns themself"
          }

          testTask "a hero has one power a turn: the second act is not asked about and stays" {
              let! (kinds: ActionKind list), counts =
                  ask
                      (wizard false)
                      "Mira flings fire about."
                      [ does staffBlow "Mira flings fire"; does (Attack(foe, None)) "Mira flings more" ]
                      [ says "fire-bolt" [ "goblin-lookout" ]; says "fire-bolt" [ "goblin-lookout" ] ]

              Expect.equal kinds [ bolt; Attack(foe, None) ] "one cast"
              Expect.equal counts (2, 1) "one act asked"
          }

          testTask "a refusal that code made is not asked about" {
              let refused = does (Impossible "the goblin is dead") "Mira throws flame"
              let engine = Shared.create (new HttpClient(new Server([]))) Llm.defaults

              let! settled, calls =
                  SideQuestions.askPowers
                      engine
                      (wizard true)
                      PlainBlasts.Before.None
                      ""
                      "Mira throws flame."
                      [ does staffBlow "Mira throws flame" ]
                      [ refused ]
                      CancellationToken.None

              Expect.equal settled [ refused ] "it stays"
              Expect.isEmpty calls "no call"
          }

          testTask "a song that puts heart into a friend is Bardic Inspiration, never for a foe or oneself" {
              let bard = worldOf "bard" [] true |> withPool "bardic-inspiration" 2
              let song = Check("a stirring song", SkillCheck Performance, Easy, Normal, None)

              for target, expected in
                  [ "bram", UseFeature(FeatureId "bardic-inspiration", Some friend)
                    "goblin-lookout", song
                    "mira", song ] do
                  let answer = says "bardic-inspiration" [ target ]

                  let! (kinds: ActionKind list), _ =
                      ask bard "Mira sings to give Bram courage." [ does song "Mira sings" ] [ answer; answer ]

                  let kept = if expected = song then [] else [ song ]
                  Expect.equal kinds (expected :: kept) $"{target}: the check stays beside it"
          }

          test "a name counts when the player gives it, not when the Interpreter's rewording does" {
              let bard = worldOf "bard" [] true |> withPool "bardic-inspiration" 2
              let song intent = does (Check("music", SkillCheck Performance, Easy, Normal, None)) intent

              let guard =
                  { does (Dodge "no order") "Bram keeps on guard" with
                      Actor = friend }

              for input, intent, isAsked in
                  [ "Mira plays Bram a rousing tune.", "Mira plays to inspire her companion", true
                    "Mira inspires Bram.", "Mira inspires Bram", false
                    "Bram flies into a rage while Mira plays him a tune.", "Mira plays to inspire Bram", true ] do
                  let act = song intent

                  Expect.equal (PlainPowers.offered bard input [ act; guard ] act |> List.isEmpty |> not) isAsked input
          }

          testTask "a power that Core would refuse leaves the blow or the check as it was" {
              let care = Check("care", SkillCheck Medicine, Easy, Normal, None)

              let everyoneHurt =
                  withFriend wounded
                  >> (fun world ->
                      { world with
                          Characters = world.Characters.Add(hero, wounded world.Characters[hero]) })

              for world, kind, power, people in
                  [ wizard true, staffBlow, "fire-bolt", [ "bram"; "goblin-lookout" ]
                    wizard true |> withPool "spell-slots-1" 0, staffBlow, "magic-missile", [ "goblin-lookout" ]
                    worldOf "cleric" [ "cure-wounds" ] false |> withPool "spell-slots-1" 0 |> withFriend wounded,
                    care,
                    "cure-wounds",
                    [ "bram" ]
                    worldOf "cleric" [ "cure-wounds" ] false |> withPool "spell-slots-1" 2 |> everyoneHurt,
                    care,
                    "cure-wounds",
                    [ "bram"; "mira" ] ] do
                  let answer = says power people

                  let! (kinds: ActionKind list), counts =
                      ask world "Mira does it." [ does kind "Mira does it" ] [ answer; answer ]

                  Expect.equal (kinds, counts) ([ kind ], (2, 0)) $"{power} %A{people}"

              // The Interpreter's own refusal has no roll to lose: Core says why not.
              let answer = says "magic-missile" [ "goblin-lookout" ]

              let! (kinds: ActionKind list), _ =
                  ask
                      (wizard true |> withPool "spell-slots-1" 0)
                      "Mira does it."
                      [ does (Impossible "no") "Mira does it" ]
                      [ answer; answer ]

              Expect.equal kinds [ Cast(SpellId "magic-missile", [ foe ]) ] "refused by Core later"
          }

          test "neither a Rage nor talk in a fight is asked about" {
              let song = Check("a song", SkillCheck Performance, Easy, Normal, None)

              let asked heroClass kind =
                  offered (worldOf heroClass [] true) "Mira bids Bram take heart." (does kind "Mira speaks")

              Expect.equal (asked "bard" song) [ "bardic-inspiration" ] "a check"
              Expect.isEmpty (asked "bard" (NoRoll "talk")) "talk"
              Expect.isEmpty (asked "barbarian" song) "Rage"
          }

          testTask "a friend who is inspired already, or hears nothing, leaves the song a check" {
              let bard = worldOf "bard" [] true |> withPool "bardic-inspiration" 2
              let song = Check("a song", SkillCheck Performance, Easy, Normal, None)

              let inspired =
                  Evolve.fold bard [ FeatureStarted(friend, ClassFeatures.lasting bard (Inspired(6, hero)) 60) ]

              let asleep =
                  bard
                  |> withFriend (fun bram ->
                      { bram with
                          Conditions = bram.Conditions.Add(Unconscious, None) })

              for world in [ inspired; asleep ] do
                  let answer = says "bardic-inspiration" [ "bram" ]

                  let! (kinds: ActionKind list), _ =
                      ask world "Mira keeps up her song for Bram." [ does song "Mira sings on" ] [ answer; answer ]

                  Expect.equal kinds [ song ] "the roll stays"
          }

          testTask "healing goes only to those who are hurt" {
              let care = Check("care", SkillCheck Medicine, Easy, Normal, None)
              let cleric = worldOf "cleric" [ "cure-wounds" ] false |> withPool "spell-slots-1" 2
              let paladin = worldOf "paladin" [] false |> withPool "lay-on-hands" 5
              let heals ids = Cast(SpellId "cure-wounds", ids)
              let lays = UseFeature(FeatureId "lay-on-hands", Some friend)

              let poisoned (bram: Character) =
                  { bram with
                      Conditions = bram.Conditions.Add(Poisoned, None) }

              for world, power, people, expected in
                  [ cleric, "cure-wounds", [ "bram" ], care
                    withFriend wounded cleric, "cure-wounds", [ "bram" ], heals [ friend ]
                    withFriend wounded cleric, "cure-wounds", [ "bram"; "mira" ], heals [ friend ]
                    paladin, "lay-on-hands", [ "bram" ], care
                    withFriend wounded paladin, "lay-on-hands", [ "bram" ], lays
                    withFriend poisoned paladin, "lay-on-hands", [ "bram" ], care ] do
                  let answer = says power people

                  let! (kinds: ActionKind list), _ =
                      ask world "Mira touches Bram's brow." [ does care "Mira feels for a fever" ] [ answer; answer ]

                  Expect.equal kinds [ expected ] $"{power} %A{people}"
          }

          test "which powers are offered" {
              let blow words = offered (wizard true) words (does staffBlow "Mira attacks the Goblin Lookout")
              Expect.equal (blow "Mira hurls fire at it.") [ "fire-bolt"; "magic-missile"; "sleep" ] "those that harm"

              for words in
                  [ "Mira hits it with her staff."; "Mira swings the quarterstaff."; "Mira casts magic missile." ] do
                  Expect.isEmpty (blow words) $"named already: {words}"

              Expect.isEmpty
                  (offered (wizard false) "Mira hums." (does (NoRoll "easy") "Mira hums"))
                  "an ordinary act outside a fight"

              Expect.isEmpty
                  (offered (worldOf "fighter" [] true) "Mira hits it." (does staffBlow "Mira hits it"))
                  "a hero with no such power"

              let foes =
                  { does staffBlow "The goblin hits" with
                      Actor = foe }

              Expect.isEmpty (offered (wizard true) "Mira waits." foes) "a foe's act"
          } ]
