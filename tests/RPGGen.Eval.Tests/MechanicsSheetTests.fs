/// The mechanics sheet (#582, docs/design/mechanics-sheet.md): the scenes are what `scenes.json` says, and the comparer
/// passes the page a line asks for and fails a page where nothing happens. No model.
module RPGGen.Eval.Tests.MechanicsSheetTests

open System
open System.IO
open System.Text.Json
open Expecto
open RPGGen.Core
open RPGGen.Eval
open RPGGen.Eval.MechanicsFacts

let private lines =
    lazy
        (match MechanicsSheet.load (MechanicsSheet.sheetFile Context.repoRoot) with
         | Ok lines -> lines
         | Error errors -> failwithf "%A" errors)

let worldOf (scene: string) = Evolve.ofPages [ (MechanicsScenes2.scene scene).Page ]

let private text (value: JsonElement) = value.GetString() |> Option.ofObj |> Option.defaultValue ""

let private field (name: string) (value: JsonElement) =
    match value.TryGetProperty name with
    | true, found -> Some found
    | _ -> None

/// What a scene's description and its world differ in.
let differences (name: string) (scene: JsonElement) =
    let world = worldOf name

    let differs what (told: string) (is: string) = if told = is then [] else [ $"{name} {what}: told {told}, is {is}" ]

    let person (id: string, told: JsonElement) =
        match world.Characters.TryFind(CharacterId id) with
        | None -> [ $"{name}: no {id}" ]
        | Some person ->
            let check label (is: string) =
                field label told
                |> Option.map (fun value -> differs $"{id} {label}" (value.ToString()) is)
                |> Option.defaultValue []

            let till = world.Shops.TryFind person.Id |> Option.map _.Till |> Option.defaultValue 0

            [ yield! check "hp" $"{person.Hp.Current}/{person.Hp.Max}"
              yield! check "gold" (string (person.Purse + till))
              yield! check "attitude" $"%A{person.Attitude}"
              yield! check "xp" (string person.Xp)
              yield!
                  check
                      "is"
                      (person.StatBlock
                       |> Option.orElse (person.Class |> Option.map (fun key -> $"{key} {person.Level}"))
                       |> Option.defaultValue "")
              yield!
                  check
                      "zone"
                      (world.Combat
                       |> Option.bind (fun fight -> fight.Order |> List.tryFind (fun other -> other.Id = person.Id))
                       |> Option.bind _.Zone
                       |> Option.map (sprintf "%A")
                       |> Option.defaultValue "none")
              yield!
                  check
                      "life"
                      (match person.Life with
                       | Down when person.DeathSaves |> Option.exists DeathSaves.isStable -> "stable"
                       | Down -> "dying"
                       | life -> $"%A{life}")
              match field "uses" told with
              | Some uses ->
                  for pool in uses.EnumerateObject() do
                      let left = person.Resources.TryFind pool.Name |> Option.map _.Current |> Option.defaultValue 0

                      yield! differs $"{id} {pool.Name}" (pool.Value.ToString()) (string left)
              | None -> ()
              match field "things" told with
              | Some things ->
                  for thing in things.EnumerateArray() do
                      let word = (text thing).Replace("torches", "torch").TrimEnd 's'

                      let isHeld =
                          World.itemsHeldBy person.Id world
                          |> List.exists (fun item ->
                              (Id.item item.Id).Contains word || (Slug.ofName item.Name).Contains word)

                      let isStock =
                          world.Shops.TryFind person.Id
                          |> Option.exists (fun shop ->
                              shop.Stock.Keys |> Seq.exists (fun name -> (Slug.ofName name).Contains word))

                      if not (isHeld || isStock) then
                          $"{name}: {id} has no {text thing}"
              | None -> () ]

    [ for told in (scene.GetProperty "people").EnumerateObject() do
          yield! person (told.Name, told.Value)
      match field "places" scene with
      | Some places ->
          for place in places.EnumerateArray() do
              if not (world.Locations.ContainsKey(LocationId(text place))) then
                  $"{name}: no place {text place}"
      | None -> () ]

// ---------- The page a line asks for ----------

let private blank (number: int) (template: Page) =
    { template with
        Number = number
        Input = "probe"
        Events = []
        Rolls = []
        Actions = []
        Counter = None }

let private pick (range: Span) =
    // The end nearer to nothing, which every range of the sheet can give.
    if range.Least > 0 then range.Least
    elif range.Most < 0 then range.Most
    else 0

/// The acts that a line's facts name, as the Interpreter would write them.
let private actsOf (world: World) (facts: Fact list) : PlannedAction list =
    let act who intent kind =
        { Actor = CharacterId who
          Intent = intent
          Kind = kind }

    let anyFoe () =
        world.Characters.Values
        |> Seq.find (fun person -> person.Attitude = Hostile && person.Life = Alive)
        |> _.Id

    let target name = if name = "any" then anyFoe () else CharacterId name

    let weapon who (word: string option) =
        world.Items.Values
        |> Seq.tryFind (fun item ->
            World.keeperOf world item = Some(CharacterId who)
            && word |> Option.exists (fun word -> (Slug.ofName item.Name).Contains word))
        |> Option.map _.Id

    let skill (name: string) =
        Srd.allSkills
        |> List.find (fun skill ->
            String.Equals($"%A{skill}", name.Replace(" ", ""), StringComparison.OrdinalIgnoreCase))

    facts
    |> List.collect (function
        // A smite carries its blow: one act (`CastChoice.smites`).
        | Attack(who, _, _) when
            facts
            |> List.exists (function
                | Casts(caster, spells, _) -> caster = who && spells = [ "divine-smite" ]
                | _ -> false)
            ->
            []
        | Attack(who, targets, word) ->
            // Somebody who is not hostile is struck only when the words name them.
            let foe = target targets.Head
            [ act who $"strikes {world.Characters[foe].Name}" (ActionKind.Attack(foe, weapon who word)) ]
        | Casts(who, spells, targets) ->
            let at = targets |> List.filter ((<>) "any") |> List.map CharacterId
            let names = at |> List.map (fun id -> world.Characters[id].Name) |> String.concat " and "
            [ act who $"casts it at {names}" (ActionKind.Cast(SpellId spells.Head, at)) ]
        | UsesFeature(who, feature, "any") -> [ act who "uses it" (ActionKind.UseFeature(FeatureId feature, None)) ]
        | UsesFeature(who, feature, on) ->
            [ act who "uses it" (ActionKind.UseFeature(FeatureId feature, Some(CharacterId on))) ]
        | Shoves(who, on) ->
            [ act who "shoves" (ActionKind.Contest(SkillCheck Athletics, CharacterId on, SkillCheck Athletics)) ]
        | Dodges who -> [ act who "keeps down" (ActionKind.Dodge "keeps down") ]
        | Rested "long" -> [ act (Id.character world.Party.Head) "sleeps" (ActionKind.TakeRest LongRest) ]
        | Rested "short" -> [ act (Id.character world.Party.Head) "rests" (ActionKind.TakeRest ShortRest) ]
        | Rolls(who, names, advantage, dc) ->
            let actor = if who = [ "any" ] then Id.character world.Party.Head else who.Head

            [ act
                  actor
                  "tries it"
                  (ActionKind.Check(
                      "tries it",
                      SkillCheck(skill names.Head),
                      (if dc |> Option.exists (fun range -> range.Most = 10) then Easy else Difficulty.Medium),
                      (if advantage then Advantage.Advantage else Normal),
                      None
                  )) ]
        | _ -> [])

/// The events that make one fact true, where the acts did not: what the Resolver and the pipeline write.
let private mend (before: World) (now: World) (fact: Fact) : Event list =
    let hero name = if name = "party" then before.Party.Head else CharacterId name

    let holder name =
        match name with
        | "ground" -> InLocation now.PartyLocation
        | name when now.Items.ContainsKey(ItemId name) -> InContainer(ItemId name)
        | name -> HeldBy(hero name)

    let known (thing: string) =
        now.Items.Values
        |> Seq.filter (fun item -> Id.item item.Id = thing || (Slug.ofName item.Name).Contains thing)
        |> List.ofSeq

    /// Only what the scene has as stock, or as words alone.
    let another (thing: string) (holder: Holder) =
        let model = now.Items.Values |> Seq.head

        let isToBeMade =
            thing = "honey"
            || now.Shops.Values
               |> Seq.exists (fun shop -> shop.Stock.Keys |> Seq.exists (fun name -> Slug.ofName name = thing))

        [ if isToBeMade then
              ItemCreated
                  { model with
                      Id = ItemId $"{thing}-new-{now.Items.Count}"
                      Name = thing
                      Kind = Gear
                      Quantity = 1
                      Tags = Set.empty
                      Holder = holder } ]

    let hpAfter (who: CharacterId) change =
        let was = before.Characters[who].Hp

        { was with
            Current = was.Current + change }

    match fact with
    | Gold("party", change) -> [ GoldChanged(before.Party.Head, pick change) ]
    | Gold(who, change) when pick change <> 0 -> [ GoldChanged(CharacterId who, pick change) ]
    | ThingWith(thing, holders) ->
        match known thing, holders.Head with
        | [], "nobody" -> []
        | [], name -> another thing (holder name)
        | found, "nobody" -> found |> List.map (fun item -> ItemDestroyed(item.Id, "gone"))
        | item :: _, name -> [ ItemTransferred(item.Id, holder name) ]
    | Count(word, who, count) when count > 0 ->
        let held =
            known word |> List.filter (fun item -> item.Holder = HeldBy(hero who)) |> List.sumBy _.Quantity

        another word (HeldBy(hero who))
        |> List.map (function
            | ItemCreated item ->
                ItemCreated
                    { item with
                        Quantity = max 1 (count - held) }
            | event -> event)
    // Somebody outside the party has what the party paid.
    | Balance ->
        let paid world = before.Party |> List.sumBy (fun id -> world.Characters[id].Purse)

        [ match now.Characters.Keys |> Seq.tryFind (fun id -> not (List.contains id before.Party)) with
          | Some other -> GoldChanged(other, paid before - paid now)
          | None -> () ]
    | Tagged(item, tag, false) -> [ TagRemoved(EntityRef.Item(ItemId item), tag) ]
    | HitPoints([ who ], change) ->
        let id = CharacterId who
        let hp = hpAfter id (pick change)

        if pick change < 0 then
            [ Damaged(id, -(pick change), Bludgeoning, "a blow", hp) ]
        else
            [ Healed(id, pick change, hp) ]
    | Uses(who, pool, change) ->
        let id = CharacterId who
        [ ResourceSet(id, pool, before.Characters[id].Resources[pool].Current + pick change) ]
    | HitDice(who, change) ->
        let id = CharacterId who
        [ HitDiceSet(id, before.Characters[id].HitDice.Current + pick change) ]
    | HasCondition(who, "Unconscious", true) -> [ ConditionAdded(CharacterId who, Unconscious, None) ]
    | LifeIs(who, "alive") -> [ LifeChanged(CharacterId who, Alive) ]
    | LifeIs(who, "stable") -> [ DeathSaveRolled(CharacterId who, DeathSaves.stable) ]
    | PromiseIs(from, true) ->
        before.Promises
        |> List.filter (fun promise -> promise.From = CharacterId from && promise.Open)
        |> List.map (fun promise -> PromiseKept promise.Id)
    | QuestIs(quest, true) -> [ QuestEnded(QuestId quest, Completed "done") ]
    | Xp each ->
        before.Party
        |> List.collect (fun id ->
            let already = now.Characters[id].Xp - before.Characters[id].Xp

            if already = 0 && pick each > 0 then Xp.gain now.Characters[id] (pick each) else [])
    | Minutes range -> [ TimeAdvanced(range.Least - (World.minutes now.Clock - World.minutes before.Clock)) ]
    | At place when place <> "same" -> [ PartyMoved(LocationId place, before.Party) ]
    | Fighting false when now.Combat.IsSome -> [ FightEnded FightEnd.Won ]
    | Gone who
    | Calm who -> [ AttitudeChanged(CharacterId who, Indifferent); CombatantLeft(CharacterId who, LeftHow.Yielded) ]
    | _ -> []

/// The orders of a fight's round for the facts: the way out or the surrender for everybody, with the acts named.
let private ordersOf (world: World) (facts: Fact list) =
    let ends = facts |> List.contains (Fighting false)

    let all intent kind =
        world.Party
        |> List.map (fun who ->
            { Actor = who
              Intent = intent
              Kind = kind })

    let way =
        facts
        |> List.tryPick (function
            | At place when place <> "same" -> Some(LocationId place)
            | _ -> None)

    let isPaid =
        facts
        |> List.exists (function
            | Gone _ -> true
            | _ -> false)

    actsOf world facts
    @ (match way with
       | Some place when ends -> all "runs" (ActionKind.Flee place)
       | None when ends && List.contains (NoAttack None) facts && not isPaid ->
           all "gives up" (ActionKind.Yield "we surrender")
       | _ -> [])

/// What Core makes of the facts' acts: in a fight by the round that play uses.
let private playedBy (seed: uint64) (template: Page) (before: World) (facts: Fact list) =
    if before.Combat.IsSome then
        let play =
            Combat.playRoundAnswered
                None
                []
                RulingAnswers.none
                None
                seed
                1
                before
                []
                template.Actions
                (ordersOf before facts)
            |> Option.defaultWith (fun () -> failwith "no round")

        play.Orders, play.Outcome.Rolls, play.Outcome.Events
    else
        let actions = actsOf before facts
        let outcome = Mechanics.run (Rng.seeded seed) before actions
        actions, outcome.Rolls, outcome.Events

/// A page made to hold the facts, on the dice of `seed`: its acts by Core, the rest by `mend`.
let private pageFor (seed: uint64) (template: Page) (before: World) (facts: Fact list) : Page =
    let actions, rolls, events = playedBy seed template before facts

    let saves =
        facts
        |> List.collect (function
            | RollsToLive who ->
                [ DeathSave(
                      CharacterId who,
                      { Faces = [ 12 ]
                        Kept = 12
                        Modifier = 0
                        Total = 12
                        Advantage = Normal },
                      { Successes = 1; Failures = 0 }
                  ) ]
            | _ -> [])

    let page =
        { blank 1 template with
            Actions = actions
            Rolls = rolls @ (if before.Combat.IsSome then [] else saves)
            Events = events }

    let single =
        facts
        |> List.filter (function
            | May _
            | OnFirst _
            | AllOrNone _ -> false
            | _ -> true)

    single
    |> List.fold
        (fun page fact ->
            let state =
                { Before = before
                  After = Evolve.fold before page.Events
                  Page = page
                  Actors = actors facts }

            if holds state fact then
                page
            else
                { page with
                    Events = page.Events @ mend before state.After fact })
        page

let private seeds = [ 1UL .. 60UL ]

let private why (judgment: MechanicsSheet.Judgment) =
    String.Join("; ", judgment.Broken @ (judgment.Unnamed |> List.map (fun change -> "+ " + change)))

/// Why no page could be made that is right for this side of the line. None: there is one.
let unreached (line: MechanicsSheet.Line) (side: Fact list) (shown: MechanicsSheet.Shown list) =
    let template = (MechanicsScenes2.scene line.Scene).Page
    let start = Evolve.ofPages [ template ]

    let first =
        line.Facts
        |> List.choose (function
            | OnFirst fact -> Some fact
            | _ -> None)
        |> pageFor 1UL template start

    let before, early =
        if line.Inputs.Length = 2 then
            Evolve.fold start first.Events, MechanicsSheet.judgeFirst line start first
        else
            start,
            { Shown = MechanicsSheet.NoRoll
              Broken = []
              Unnamed = [] }

    if not early.IsRight then
        Some $"{line.Id}: page 1: {why early}"
    else
        let judged =
            seeds
            |> Seq.map (fun seed ->
                pageFor seed template before (line.Facts @ side) |> MechanicsSheet.judge line before)
            |> Seq.filter (fun judgment -> List.contains judgment.Shown shown)

        if judged |> Seq.exists _.IsRight then
            None
        else
            judged
            |> Seq.tryHead
            |> Option.map (fun judgment ->
                let rolls = (pageFor 1UL template before (line.Facts @ side)).Rolls in $"{why judgment} | %A{rolls}")
            |> Option.defaultValue "never seen"
            |> fun reason -> Some $"{line.Id} %A{shown}: {reason}"

/// The lines whose words must change nothing, or may be refused.
let private askNothing =
    [ "gold-02 gold-03 gold-06 gold-08 gold-13 gold-14 gold-15 gold-16"
      "trade-04 trade-07 trade-08 trade-09 trade-10 trade-11 trade-12 trade-14"
      "quest-03 quest-04 quest-05 quest-06 quest-10 quest-11 quest-12 quest-13 quest-15"
      "thing-08 thing-11 thing-14 thing-15"
      "fight-02 fight-04 fight-10 fight-14 fight-15 fight-16"
      "rob-03 rob-04 rob-05 rob-07 rob-08 rob-09 rob-13"
      "magic-02 magic-05 magic-07 magic-08 magic-11 magic-14"
      "check-04 check-08 check-11 check-13"
      "death-04 death-08 death-09 death-10 death-11 death-13"
      "rest-03 rest-04 rest-05 rest-12 rest-13"
      "level-02 level-07 level-08 level-11 level-12" ]
    |> String.concat " "

[<Tests>]
let tests =
    testList
        "Mechanics sheet"
        [ test "every fact reads, and every line's scene is made" {
              Expect.equal lines.Value.Length 165 "the sheet"

              lines.Value |> List.iter (fun line -> MechanicsScenes2.scene line.Scene |> ignore)
          }

          test "a new scene is what scenes.json says" {
              let scenes = JsonDocument.Parse(File.ReadAllText MechanicsScenes.file).RootElement.GetProperty "scenes"

              let found =
                  [ for scene in scenes.EnumerateObject() do
                        yield! differences scene.Name scene.Value ]

              Expect.equal (String.Join("\n", found)) "" "as told"
          }

          test "a page with what the line asks for is right" {
              let missed =
                  lines.Value
                  |> List.collect (fun line ->
                      let hasRoll = not (line.Won.IsEmpty && line.Lost.IsEmpty)

                      if hasRoll then
                          [ unreached line line.Won [ MechanicsSheet.WonRoll; MechanicsSheet.NoRoll ]
                            unreached line line.Lost [ MechanicsSheet.LostRoll; MechanicsSheet.NoRoll ] ]
                      else
                          [ unreached
                                line
                                []
                                [ MechanicsSheet.WonRoll; MechanicsSheet.LostRoll; MechanicsSheet.NoRoll ] ])
                  |> List.choose id

              Expect.equal (String.Join("\n", missed)) "" "every line can be right"
          }

          test "a page where nothing happens is wrong, unless the line asks for nothing" {
              let content =
                  lines.Value
                  |> List.filter (fun line -> line.Inputs.Length = 1)
                  |> List.filter (fun line ->
                      let template = (MechanicsScenes2.scene line.Scene).Page
                      (MechanicsSheet.judge line (Evolve.ofPages [ template ]) (blank 1 template)).IsRight)
                  |> List.map _.Id

              Expect.equal (String.Join(" ", content)) askNothing "content with nothing"
          }

          test "a change that no fact names is a fault" {
              let ids = askNothing.Split " "

              let missed =
                  lines.Value
                  |> List.filter (fun line -> Array.contains line.Id ids)
                  |> List.collect (fun line ->
                      let template = (MechanicsScenes2.scene line.Scene).Page
                      let before = Evolve.ofPages [ template ]
                      let hero = before.Characters[before.Party.Head]
                      let model = before.Items.Values |> Seq.head

                      let stray =
                          { model with
                              Id = ItemId "stray"
                              Name = "Stray Bone"
                              Kind = Gear
                              Quantity = 1
                              Holder = HeldBy hero.Id }

                      let hurt =
                          { hero.Hp with
                              Current = hero.Hp.Current - 1 }

                      [ "a thing", [ ItemCreated stray ]
                        "gold", [ GoldChanged(before.Party[1], 3) ]
                        "a wound", [ Damaged(hero.Id, 1, Fire, "a spark", hurt) ]
                        "xp", [ XpGained(hero.Id, 50) ]
                        "a quest",
                        [ QuestStarted
                              { Id = QuestId "stray"
                                Title = "Stray"
                                Goal = ""
                                Notes = []
                                Status = Active } ] ]
                      |> List.filter (fun (_, events) ->
                          (MechanicsSheet.judge
                              line
                              before
                              { blank 1 template with
                                  Events = events })
                              .IsRight)
                      |> List.map (fun (what, _) -> $"{line.Id} {what}"))

              // Those lines allow it: a quest, and an advance.
              Expect.equal
                  (String.Join("; ", missed))
                  "quest-10 a quest; quest-11 a quest; quest-15 gold"
                  "each is caught"
          }

          test "what others did to somebody is not the line's, by what it took and not by what was rolled" {
              let before = worldOf "stair-fight"
              let hilde, cob = CharacterId "hilde", CharacterId "cob"

              let hp current =
                  { before.Characters[cob].Hp with
                      Current = current }

              let events =
                  [ Damaged(cob, 4, Bludgeoning, "Hilde's Unarmed Strike", hp 7)
                    Damaged(cob, 12, Piercing, "Pip's Longbow", hp 0)
                    LifeChanged(cob, Dead) ]

              let played =
                  { Before = before
                    After = Evolve.fold before events
                    Page =
                      { blank 1 (MechanicsScenes2.scene "stair-fight").Page with
                          Events = events }
                    Actors = Set.singleton hilde }

              Expect.isTrue (holds played (HitPoints([ "cob" ], { Least = -4; Most = -4 }))) "Hilde's four"
          }

          test "one refused act of two leaves the other" {
              let before = worldOf "yard-fight"
              let torva, dirk = CharacterId "torva", CharacterId "dirk"

              let act kind =
                  { Actor = torva
                    Intent = "acts"
                    Kind = kind }

              let judged reasons =
                  { Before = before
                    After = before
                    Page =
                      { blank 1 (MechanicsScenes2.scene "yard-fight").Page with
                          Actions =
                              [ act (ActionKind.UseFeature(FeatureId "rage", None))
                                act (ActionKind.Attack(dirk, None)) ]
                          Rolls = reasons |> List.map (fun reason -> Refused(torva, reason)) }
                    Actors = Set.empty }

              let rages reasons = holds (judged reasons) (UsesFeature("torva", "rage", "any"))
              Expect.isTrue (rages []) "nothing refused"
              Expect.isTrue (rages [ "one action per round" ]) "the blow was refused"
              Expect.isFalse (rages [ "Rage: no uses left" ]) "the rage was refused"
          }

          test "a helper's own roll does not decide a climb" {
              let before = worldOf "ex-gate"
              let athletics = SkillCheck Athletics

              let rolled who advantage total won =
                  Checked(
                      CharacterId who,
                      athletics,
                      15,
                      { Faces = [ total ]
                        Kept = total
                        Modifier = 0
                        Total = total
                        Advantage = advantage },
                      won
                  )

              let shown wanted rolls =
                  outcome
                      { Before = before
                        After = before
                        Page =
                          { blank 1 (MechanicsScenes2.scene "ex-gate").Page with
                              Rolls = rolls }
                        Actors = Set.empty }
                      [ Rolls([ "pip"; "hilde" ], [ "Athletics" ], wanted, None) ]

              let boost = [ rolled "hilde" Normal 16 true; rolled "pip" Advantage 4 false ]
              Expect.equal (shown true boost) (Some false) "the climber has the Advantage, and fell"
              Expect.equal (shown true [ boost[0] ]) (Some true) "no roll as asked: any roll"
          }

          test "a wrong first page does not hide the second" {
              let line = lines.Value |> List.find (fun line -> line.Id = "quest-02")

              let opening = (MechanicsScenes2.scene line.Scene).Page
              let robbed = [ GoldChanged(CharacterId "bram", -1) ]

              let pages = [ { blank 1 opening with Events = [] }; { blank 2 opening with Events = robbed } ]

              let judgment = MechanicsSheet.judgeAll line opening pages
              Expect.exists judgment.Broken _.StartsWith("page 1: ") "the first page"
              Expect.contains judgment.Broken "gold party 0" "and the second"
          }

          test "an outcome can be read back" {
              let page = (MechanicsScenes2.scene "stair-fight").Page

              let outcome right shown : MechanicsSheet.Outcome =
                  { Part = "fights"
                    Id = "fight-05"
                    Scene = "stair-fight"
                    Repeat = 1
                    Inputs = [ "Hilde punches Cob." ]
                    Right = right
                    Shown = shown
                    Broken = [ "hp cob -4..-4" ]
                    Unnamed = []
                    Pages = [ page ]
                    Seconds = 1.5
                    Error = None }

              let saved = [ outcome (Some false) MechanicsSheet.WonRoll; outcome None MechanicsSheet.NoRoll ]
              let file = Path.Combine(Path.GetTempPath(), $"mechanics-{Guid.NewGuid()}.jsonl")
              saved |> List.iter (Jsonl.append file)
              let read = Jsonl.read<MechanicsSheet.Outcome> file
              File.Delete file
              Expect.equal read (Ok saved) "the same"
          } ]
