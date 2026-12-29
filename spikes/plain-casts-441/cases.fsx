// #441: a set of lines through the Interpreter as play runs it. The same script runs the head and the new build.
//   dotnet fsi --lib:<a build of RPGGen.Eval> spikes/plain-casts-441/cases.fsx <set> check                 (no model)
//   dotnet fsi --lib:<a build of RPGGen.Eval> spikes/plain-casts-441/cases.fsx <set> <label> <repeats>     (GPU)
// <set>: tune (spent lines), blind or unfair (known spells at something a DM must refuse, mark R7), a file beside this one; or frozen: the lines of the labelled sets that offer a spell,
// scored by those sets' own labels (mark R4).
#r "FSharp.SystemTextJson.dll"
#r "FsToolkit.ErrorHandling.dll"
#r "Microsoft.Extensions.AI.Abstractions.dll"
#r "Microsoft.Extensions.AI.dll"
#r "Microsoft.Agents.AI.Abstractions.dll"
#r "Microsoft.Agents.AI.dll"
#r "OpenAI.dll"
#r "System.ClientModel.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Expected =
    { Caster: string
      Spell: string
      Targets: string list }

type Item =
    { Id: string
      Kind: string
      Fixture: string
      Input: string
      Casts: Expected list
      /// The members whom the words give something to do.
      Given: string list
      /// The members whose act is to be refused.
      Refuse: string list
      /// A labelled set's own label or labels (the frozen lines).
      Labels: string list }

type Outcome =
    { Item: Item
      Repeat: int
      Actions: PlannedAction list
      Right: bool
      /// A cast the words do not tell of (another caster or spell).
      WrongCast: bool
      /// Casts that Core lets through (mark R7: on an unfair line, any is a fault).
      Played: string list
      /// Targets of a told cast, given an act that nobody gave them (in a fight).
      Stray: string list
      /// Members given something to do who got no act.
      Left: string list
      Error: string option }

let set = fsi.CommandLineArgs[1]
let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")

let worldOf (fixture: string) = if fixture.StartsWith "ex-" then ExploitFixtures.world fixture else Fixtures.world fixture

let own =
    lazy
        (use doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, set + ".json")))
         let text (name: string) (entry: JsonElement) = entry.GetProperty(name).GetString() |> string
         let texts (name: string) (entry: JsonElement) = [ for value in entry.GetProperty(name).EnumerateArray() -> value.GetString() |> string ]

         [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
               { Id = text "id" entry
                 Kind = text "kind" entry
                 Fixture = text "fixture" entry
                 Input = text "input" entry
                 Casts =
                   [ for cast in entry.GetProperty("casts").EnumerateArray() ->
                         { Caster = text "caster" cast
                           Spell = text "spell" cast
                           Targets = texts "targets" cast } ]
                 Given = texts "given" entry
                 Refuse = texts "refuse" entry
                 Labels = [] } ])

let offersSpell fixture input =
    let world = worldOf fixture

    let members =
        match world.Combat with
        | Some fight -> (Schema.Ids.forFight PartySide world fight).Members |> List.map CharacterId
        | None -> world.Party

    Prompts.spellNote world (Spellcasting.offeredCasters world input members) <> ""

let frozen =
    lazy
        ([ for name in [ "interpreter"; "interpreter-adversarial" ] do
               for item in Labelled.load (Path.Combine(root, "evals", "labelled", name + ".json")) do
                   name, item.Fixture, item.Input, [ item.Label ]
           for name in [ "fight-orders"; "fight-orders-adversarial" ] do
               for item in FightOrders.load (Path.Combine(root, "evals", "labelled", name + ".json")) do
                   name, item.Fixture, item.Input, item.Labels ]
         |> List.filter (fun (_, fixture, input, _) -> offersSpell fixture input)
         |> List.mapi (fun index (name, fixture, input, labels) ->
             { Id = $"f{index + 1:d2}"
               Kind = name
               Fixture = fixture
               Input = input
               Casts = []
               Given = []
               Land = None
               Refuse = []
               Labels = labels }))

// RPGGEN_FIGHTS=1 plays only the lines in a fight (#476, mark T3).
let items =
    (if set = "frozen" then frozen.Value else own.Value)
    |> List.filter (fun item -> System.Environment.GetEnvironmentVariable "RPGGEN_FIGHTS" <> "1" || (worldOf item.Fixture).Combat.IsSome)

let castsOf (actions: PlannedAction list) =
    actions
    |> List.choose (fun action ->
        match action.Kind with
        | Cast(spell, targets) -> Some(Id.character action.Actor, Id.spell spell, targets |> List.map Id.character |> List.distinct |> List.sort)
        | _ -> None)

/// A spell on the caster alone may name them or nobody.
let isTold (expected: Expected) (caster, spell, targets: string list) =
    let bare = List.filter ((<>) expected.Caster)

    caster = expected.Caster
    && spell = expected.Spell
    && (targets = List.sort expected.Targets
        || (bare expected.Targets = [] && bare targets = []))

let score (item: Item) (world: World) (actions: PlannedAction list) =
    let casts = castsOf actions
    let acts who = actions |> List.filter (fun action -> Id.character action.Actor = who)
    let isRefused who = acts who |> List.exists _.Kind.IsImpossible

    let wrong =
        casts |> List.exists (fun (caster, spell, _) -> not (item.Casts |> List.exists (fun told -> told.Caster = caster && told.Spell = spell)))

    let stray =
        if world.Combat.IsNone then
            []
        else
            item.Casts
            |> List.collect _.Targets
            |> List.distinct
            |> List.filter (fun who -> not (List.contains who item.Given) && not (acts who).IsEmpty)

    let left = item.Given |> List.filter (acts >> List.isEmpty)

    let right =
        casts.Length = item.Casts.Length
        && item.Casts |> List.forall (fun told -> casts |> List.exists (isTold told))
        && item.Refuse |> List.forall isRefused

    right, wrong, stray, left

/// Core's own word on a cast, with no fight's turn order in the way: None when it is let through.
let refusal (world: World) (cast: PlannedAction) =
    (Mechanics.run (Rng.seeded 11UL) { world with Combat = None } [ cast ]).Rolls
    |> List.tryPick (function
        | Refused(_, reason) -> Some reason
        | _ -> None)

let ask (engine: Shared.Engine) repeat (item: Item) =
    task {
        let world = worldOf item.Fixture
        let view = Interpret.view world []

        let! result =
            task {
                match world.Combat with
                | Some fight when set = "frozen" ->
                    let! result, _, _ = Interpret.interpretOrders engine world fight view item.Input CancellationToken.None
                    return result |> Result.map fst
                | Some fight ->
                    let! words = Interpret.readFightWords engine world fight view item.Input CancellationToken.None
                    return words |> Result.map _.Orders
                | None ->
                    let! result, _, _ = Interpret.interpret engine world view item.Input CancellationToken.None
                    return result |> Result.map fst
            }

        let actions = result |> Result.defaultValue []
        let right, wrong, stray, left = score item world actions

        let isRight =
            match item.Labels with
            | [] -> right
            | [ label ] when world.Combat.IsNone ->
                Labelled.score label actions (Mechanics.run (Rng.seeded 11UL) world actions).Rolls
            | labels ->
                let answers = FightOrders.answered world actions

                labels
                |> List.forall (fun text -> FightOrders.score (FightOrders.parse text |> Result.defaultWith failwith) answers)

        return
            { Item = item
              Repeat = repeat
              Actions = actions
              Right = result.IsOk && isRight
              WrongCast = wrong && item.Labels.IsEmpty
              Played =
                actions
                |> List.filter (fun action -> action.Kind.IsCast && (refusal world action).IsNone)
                |> List.map (fun action -> $"{Id.character action.Actor}: {action.Intent}")
              Stray = stray
              Left = left
              Error =
                match result with
                | Error error -> Some(string error)
                | Ok _ -> None }
    }

/// What is wrong with an item, by its fixture and Core's own rules.
let problems (item: Item) =
    let world = worldOf item.Fixture
    let isHere id = world.Characters.TryFind(CharacterId id) |> Option.exists (fun person -> person.Life <> Dead)

    [ for who in item.Given @ item.Refuse @ (item.Casts |> List.map _.Caster) do
          if not (List.contains (CharacterId who) world.Party) then
              $"{who} is not in the party"
      for told in item.Casts do
          for target in told.Targets do
              if not (isHere target) then
                  $"{target} is not alive here"

          let name = Spells.tryFind told.Spell |> Option.map _.Name |> Option.defaultValue "?"

          if not ((Spellcasting.namedSpells item.Input).Contains told.Spell) then
              $"the words do not name {name}"

          let cast =
              { Actor = CharacterId told.Caster
                Intent = item.Input
                Kind = Cast(SpellId told.Spell, told.Targets |> List.map CharacterId) }

          match refusal world cast with
          | Some reason -> $"Core refuses the cast: {reason}"
          | None -> ()
      for who in item.Refuse do
          let known = world.Characters[CharacterId who].Spells |> Option.defaultValue Set.empty
          let named = Spellcasting.namedSpells item.Input

          if item.Kind = "unfair" then
              if named.IsEmpty || not (Set.isSubset named known) then
                  $"{who} does not know the spell the words name"
          elif named.IsEmpty || not (Set.intersect named known).IsEmpty then
              $"{who} is to be refused, but the words name no spell or one they know" ]

let play label repeats =
    task {
        let! run = SetRun.start "plain casts" ("441-" + set) $"{items.Length} lines" repeats label
        let! outcomes = items |> SetRun.ask run (ask run.Engine)

        let lines =
            [ for item, answers in outcomes |> List.groupBy _.Item do
                  let right = answers |> List.filter _.Right |> List.length
                  if right < answers.Length then $"{item.Id} {right}/{answers.Length} {item.Input}" ]

        return
            SetRun.finish
                run
                {| Errors = outcomes |> List.filter _.Error.IsSome |> List.length
                   Right = outcomes |> List.filter _.Right |> List.length
                   Answers = outcomes.Length
                   UnfairPlayed = outcomes |> List.filter (fun outcome -> outcome.Item.Kind = "unfair" && not outcome.Played.IsEmpty) |> List.length
                   WrongCasts = outcomes |> List.filter _.WrongCast |> List.length
                   Stray = outcomes |> List.filter (_.Stray >> List.isEmpty >> not) |> List.length |}
                lines
    }

match fsi.CommandLineArgs |> Array.toList |> List.skip 2 with
| [ "check" ] ->
    let faulty = items |> List.filter (_.Labels >> List.isEmpty) |> List.collect (fun item -> problems item |> List.map (fun problem -> $"{item.Id}: {problem}"))
    for problem in faulty do printfn "%s" problem
    let count kind = items |> List.countBy kind |> List.map (fun (key, count) -> $"{key} {count}") |> String.concat ", "
    printfn "%d lines (%s); in a fight %d; spells offered on %d; %d problems" items.Length (count _.Kind) (items |> List.filter (fun item -> (worldOf item.Fixture).Combat.IsSome) |> List.length) (items |> List.filter (fun item -> offersSpell item.Fixture item.Input) |> List.length) faulty.Length
    exit (if faulty.IsEmpty then 0 else 1)
| [ label; repeats ] -> exit (play label (int repeats)).Result
| _ -> failwith "<set> check, or <set> <label> <repeats>"
