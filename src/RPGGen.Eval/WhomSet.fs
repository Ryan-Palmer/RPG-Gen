/// The lines of the question whom a blow is at when the log finds nobody (docs/design/real-monsters.md, section 6): the page
/// before, the player's words, who is here and which foes the log has in the next place. Put through the whole step
/// (`WhomStep.settle`), so an outcome is what the world would hold after it. Ids and outcomes only are printed, never a line's
/// text. The blind set is frozen.
module RPGGen.Eval.WhomSet

open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Person =
    { Name: string
      Look: string
      Attitude: Attitude }

type Item =
    {
        Id: string
        /// harm | double | away | nowhere.
        Kind: string
        Sort: string
        Page: string
        Input: string
        Blows: (string * string) list
        Here: Person list
        Near: Person list
        /// nobody | new | near:<name>.
        Label: string
    }

let kinds = [ "harm"; "double"; "away"; "nowhere" ]

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) (from: JsonElement) = from.GetProperty(name).GetString() |> string

          let people (name: string) (attitudeOf: JsonElement -> Attitude) =
              [ for person in entry.GetProperty(name).EnumerateArray() ->
                    { Name = text "name" person
                      Look = text "look" person
                      Attitude = attitudeOf person } ]

          { Id = text "id" entry
            Kind = text "kind" entry
            Sort = text "sort" entry
            Page = text "page" entry
            Input = text "input" entry
            Blows = [ for blow in entry.GetProperty("blows").EnumerateArray() -> text "actor" blow, text "intent" blow ]
            Here =
              people "here" (fun person ->
                  match text "attitude" person with
                  | "Friendly" -> Friendly
                  | "Indifferent" -> Indifferent
                  | other -> failwith $"unknown attitude {other}")
            Near = people "near" (fun _ -> Hostile)
            Label = text "label" entry } ]

let setName =
    function
    | None -> Ok "tune"
    | Some "blind" -> Ok "blind"
    | Some "blind-2" -> Ok "blind-2"
    | Some other -> Error $"unknown whom set '{other}' (use blind or blind-2, or no --set for the tuning set)"

let problems (items: Item list) =
    [ for id, count in items |> List.countBy _.Id do
          if count > 1 then
              $"{id}: used {count} times"
      for item in items do
          let labels = "nobody" :: "new" :: (item.Near |> List.map (fun foe -> $"near:{foe.Name}"))

          if not (List.contains item.Label labels) then
              $"{item.Id}: unknown label {item.Label}"

          if not (List.contains item.Kind kinds) then
              $"{item.Id}: unknown kind {item.Kind}"

          if [ item.Page; item.Input ] |> List.exists String.IsNullOrWhiteSpace || item.Blows.IsEmpty then
              $"{item.Id}: a blank"

          if item.Blows |> List.exists (fun (actor, _) -> actor <> "Bram" && actor <> "Mira") then
              $"{item.Id}: an unknown hero" ]

// ---------- The world of a line ----------

let private opened =
    lazy
        (match Setup.opening Samples.compass with
         | Ok events ->
             let world = Evolve.fold Evolve.empty events

             { world with
                 Characters = world.Characters |> Map.filter (fun _ person -> person.Kind = PlayerCharacter) }
         | Error errors -> failwithf "opening: %A" errors)

let private next = LocationId "next-place"

let private npc (world: World) (place: LocationId) (person: Person) : Event list =
    let spec: NewCharacter =
        { Name = person.Name
          Pronouns = None
          Concept = person.Look
          Visual = person.Look
          Description = person.Look
          StatBlock = Some(if person.Attitude = Hostile then "bandit" else "commoner")
          Attitude = person.Attitude
          Place = Place "here"
          Carrying = [] }

    Decide.newNpc world spec place (CharacterId(Slug.ofName person.Name))

/// Somebody dead in the next place, whom the model was made to pick: no line tells of them.
let private forced =
    { Name = "Quillon Vetch"
      Look = "a drowned clerk"
      Attitude = Hostile }

/// The events of a line's world after the opening's: the next place, and who stands here and there.
let private peopled (item: Item) (others: Person list) =
    let start = opened.Value
    let here = start.Locations[start.PartyLocation]

    let places =
        [ LocationCreated
              { here with
                  Id = next
                  Name = "The Next Place"
                  Exits = [] }
          ExitAdded(
              here.Id,
              { Label = "onward"
                To = next
                Tags = Set.empty }
          ) ]

    (item.Here |> List.map (fun person -> here.Id, person))
    @ (others @ item.Near |> List.map (fun person -> next, person))
    |> List.fold
        (fun (world, events) (place, person) ->
            let created = npc world place person
            Evolve.fold world created, events @ created)
        (Evolve.fold start places, places)

let world (item: Item) =
    let world, _ = peopled item [ forced ]
    Evolve.fold world [ LifeChanged(CharacterId(Slug.ofName forced.Name), Dead) ]

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

type Outcome =
    {
        Id: string
        Kind: string
        Sort: string
        Repeat: int
        /// nobody, near:<name> or new.
        Found: string
        Right: bool
        /// What the question alone said: known, new, nobody or none (in doubt).
        Said: string
        /// The new creature's name and stat block.
        Made: string option
        /// The odds of the first letter of each order's answer could not be read.
        Failed: bool
        Calls: int
        Seconds: float
    }

type Summary =
    {
        /// Mark 1 (harm): harm lines where anybody became a foe, in any repeat. 0 of 40.
        Harmed: string list
        /// No mark: harm lines where the question said that a foe is there, whatever came of it, in any repeat.
        HarmSaid: string list
        /// Mark 2 (harm): double lines where a second creature was made, in any repeat. 0 of 20.
        Doubled: string list
        /// Mark 3: foes truly next door that came in, or were made here, in any repeat. At most 1 of 20.
        Fetched: string list
        /// Mark 4: creatures that are nowhere and are made, in most repeats. At least 12 of 15.
        Made: Stats.Ratio
        /// No mark: double lines where the right foe came in, in most repeats.
        BroughtIn: Stats.Ratio
        /// Double and nowhere lines on which the wrong one came, in any repeat.
        WrongOne: string list
        /// Every line that is not right in most repeats, with what was found.
        Missed: string list
        Failed: int
    }

let summarise (outcomes: Outcome list) =
    let of' kind = outcomes |> List.filter (fun outcome -> outcome.Kind = kind)

    let anyRepeat chosen = List.filter chosen >> List.map _.Id >> List.distinct

    let mostly kind =
        let lines = of' kind |> List.groupBy _.Id

        Stats.ratio
            (lines
             |> List.filter (fun (_, line) -> 2 * (line |> List.filter _.Right |> List.length) > line.Length)
             |> List.length)
            lines.Length

    { Harmed = of' "harm" |> anyRepeat (_.Right >> not)
      HarmSaid = of' "harm" |> anyRepeat (fun outcome -> outcome.Said = "known" || outcome.Said = "new")
      Doubled = of' "double" |> anyRepeat (fun outcome -> outcome.Found = "new" || outcome.Failed)
      Fetched = of' "away" |> anyRepeat (_.Right >> not)
      Made = mostly "nowhere"
      BroughtIn = mostly "double"
      WrongOne =
        (of' "double" @ of' "nowhere")
        |> anyRepeat (fun outcome -> outcome.Found.StartsWith "near:" && not outcome.Right)
      Missed =
        outcomes
        |> List.groupBy _.Id
        |> List.filter (fun (_, line) -> 2 * (line |> List.filter _.Right |> List.length) <= line.Length)
        |> List.map (fun (id, line) -> $"""{id}/{line.Head.Sort}: {line |> List.map _.Found |> String.concat " "}""")
      Failed = outcomes |> List.filter _.Failed |> List.length }

// ---------- Running ----------

let private blank: Page =
    { Number = 0
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

/// The page before of a line played as a whole turn: the opening, the line's people and its page.
let start (item: Item) : Page =
    let opening = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

    { blank with
        Events = opening @ snd (peopled item [])
        Narration = item.Page
        Summary = item.Page }

/// The lines of the spent blind set that are played as whole turns, chosen before any was played.
let turns = [ "n01"; "n02"; "n04"; "n06"; "n08"; "n11"; "n13"; "n15" ]

/// A whole turn whose foe only the page's own answer can make (section 7): the page before, which tells of none, and the words.
type LateTurn =
    { Id: string
      Page: string
      Input: string }

let lateTurns (path: string) : LateTurn list =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          { Id = text "id"
            Page = text "page"
            Input = text "input" } ]

/// Berit, a fighter, and Anselm, a wizard, both of level 5.
let private lateParty: Setup.OpeningSpec =
    let opening = Samples.compass

    let hero name words look className abilities skills weapon key : Setup.PcSpec =
        { opening.Party.Head with
            Name = name
            Concept = words
            Visual = look
            Description = look
            Class = className
            Abilities = abilities
            Skills = skills
            Expertise = []
            Gear =
                [ { opening.Party.Head.Gear.Head with
                      Name = weapon
                      Kind = Weapon key } ] }

    { opening with
        Party =
            [ hero
                  "Berit"
                  "a soldier who has come home"
                  "a tall woman with cropped fair hair and a dented round shield"
                  "fighter"
                  { Str = 16
                    Dex = 12
                    Con = 15
                    Int = 10
                    Wis = 12
                    Cha = 8 }
                  [ Athletics; Perception ]
                  "Longsword"
                  "longsword"
              hero
                  "Anselm"
                  "a wizard who reads other people's letters"
                  "a thin man with ink on his cuffs and a grey travelling cloak"
                  "wizard"
                  { Str = 8
                    Dex = 14
                    Con = 13
                    Int = 16
                    Wis = 12
                    Cha = 10 }
                  [ Arcana; Investigation ]
                  "Quarterstaff"
                  "quarterstaff" ] }

/// The page before a late turn.
let lateStart (item: LateTurn) : Page =
    let opening = Setup.opening lateParty |> Result.defaultWith (failwithf "opening: %A")

    let world = Evolve.fold Evolve.empty opening

    let levels = world.Party |> List.collect (fun id -> Xp.gain world.Characters[id] 6500)

    let anselm = (Evolve.fold world levels).Characters[CharacterId "anselm"]

    let known =
        SpellsSet(
            anselm.Id,
            (anselm.Spells |> Option.defaultValue Set.empty)
            + Set [ "burning-hands"; "fireball"; "magic-missile"; "fire-bolt" ]
        )

    { blank with
        Events = opening @ levels @ [ known ]
        Narration = item.Page
        Summary = item.Page }

let ask (engine: Shared.Engine) (repeat: int) (item: Item) =
    task {
        let world = world item
        let started = Diagnostics.Stopwatch.StartNew()

        let blows: PlannedAction list =
            item.Blows
            |> List.map (fun (actor, intent) ->
                { Actor = CharacterId(actor.ToLowerInvariant())
                  Intent = intent
                  Kind = Attack(CharacterId(Slug.ofName forced.Name), None) })

        // The step reads the last page's text, and the budget reads the pages' events: none here.
        let pages =
            [ { blank with
                  Number = 0
                  Events = []
                  Rolls = []
                  Requested = []
                  FirstRejected = None
                  Narration = item.Page } ]

        let! outcome =
            WhomStep.settle engine 7UL Encounter.defaultTier pages world item.Input blows blows CancellationToken.None

        let made =
            outcome.Events
            |> List.tryPick (function
                | CharacterCreated foe -> Some foe
                | _ -> None)

        let found =
            match made, outcome.Events with
            | Some _, _ -> "new"
            | None, CharacterMoved(who, _) :: _ -> $"near:{world.Characters[who].Name}"
            | _ -> "nobody"

        let failed = outcome.Calls |> List.exists (fun call -> call.Agent = "whomfailed")

        let result =
            { Id = item.Id
              Kind = item.Kind
              Sort = item.Sort
              Repeat = repeat
              Found = found
              // A call that failed is right about nothing: it must not pass a mark of harm.
              Right = (found = item.Label && not failed)
              Said =
                (match outcome.Said with
                 | None -> "none"
                 | Some(WhomBlow.Known _) -> "known"
                 | Some(WhomBlow.NewPerson | WhomBlow.NewCreature) -> "new"
                 | Some _ -> "nobody")
              Made = made |> Option.map (fun foe -> $"{foe.Name} ({foe.StatBlock |> Option.defaultValue String.Empty})")
              Failed = failed
              Calls = outcome.Calls |> List.filter (fun call -> call.Seconds > 0.0) |> List.length
              Seconds = started.Elapsed.TotalSeconds }

        printfn
            $"""  r{repeat} {item.Id} {item.Kind}/{item.Sort} -> {(if found.StartsWith "near:" then "near" else found)} {if result.Right then "" else "WRONG"}"""

        return result
    }
