/// Long stories with jobs on offer (#334, docs/design/jobs-in-play.md section 4g): the openings, what code counts, and the
/// readers' sheets. No model here, so all of it is tested without one.
module RPGGen.Eval.JobStories

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

/// A town where a story begins, by an author who has not seen the design. The party comes from a ready-made opening.
type Town =
    { Key: string
      Title: string
      Genre: string
      Tone: string
      Magic: string
      Limits: string
      StartName: string
      StartDescription: string
      StartVisual: string
      Weather: string
      StartMinutes: int }

type private File = { openings: Town list }

let load (path: string) : Town list =
    File.ReadAllText path
    |> Json.deserialize<File>
    |> Result.defaultWith (fun error -> failwith $"{path}: {error}")
    |> _.openings

/// The turn pages of each story.
let turns = 20

/// The six of a file are played two at a time, so that others have the GPU between them. The parties stay as in the whole
/// file. `openings` is spent.
let pairs =
    [ "first", ("openings", 0)
      "second", ("openings", 1)
      "third", ("openings", 2)
      "fourth", ("openings-2", 0)
      "fifth", ("openings-2", 1)
      "sixth", ("openings-2", 2) ]
    |> Map.ofList

/// A town of our own and its turns, to try the wiring without spending the set.
let smoke: Town list * int =
    [ { Key = "smoke"
        Title = "The Weir Bell"
        Genre = "low fantasy in a hill country of rivers"
        Tone = "plain and kindly"
        Magic = "rare"
        Limits = "the dead stay dead; nobody flies"
        StartName = "Hallin Weir"
        StartDescription =
          "A mill town of six hundred people on a fast river between green hills. A stone bridge leads to a market square with an inn, a chandler and a row of dye shops."
        StartVisual = "stone bridge over a fast river, mill wheels, market square, green hills"
        Weather = "a clear morning after rain"
        StartMinutes = 600 } ],
    6

/// Each town as an opening that the server could be given; the ready-made parties take turns.
let specs (towns: Town list) : (Town * Setup.OpeningSpec) list =
    let parties = Samples.openings.Values |> Seq.toList

    towns
    |> List.mapi (fun index town ->
        let from = parties[index % parties.Length]

        town,
        { from with
            Bible =
                { from.Bible with
                    Title = town.Title
                    Genre = town.Genre
                    Tone = town.Tone
                    Magic = town.Magic
                    Limits = town.Limits }
            StartName = town.StartName
            StartDescription = town.StartDescription
            StartVisual = town.StartVisual
            Weather = town.Weather
            StartMinutes = town.StartMinutes })

/// What is wrong with the set, offline.
let problems (towns: Town list) =
    [ for key, uses in towns |> List.countBy _.Key do
          if uses > 1 then
              $"{key}: used twice"
      for town, spec in specs towns do
          match Setup.opening spec with
          | Ok _ -> ()
          | Error errors -> $"%s{town.Key}: %A{errors}" ]

// ---------- The player ----------

/// What the player-bot is told besides the players' view: who the party is, its open quests, which a reader has in the
/// journal, and that side work is theirs to take or leave.
let botNote (world: World) =
    let party = World.heroes world |> List.map _.Name |> String.concat " and "

    let quests =
        world.Quests.Values
        |> Seq.filter _.Status.IsActive
        |> Seq.map (fun quest -> $"- {quest.Title}: {quest.Goal}")

    String.concat
        "\n"
        [ ""
          ""
          $"The party is {party}, and nobody else: write only what they do."
          if not (Seq.isEmpty quests) then
              "The party's open quests:"
              yield! quests
          "This party likes small paid work beside its own story. In a town it asks people whether they need help. When somebody offers a job, take it or leave it as this party would. Once it has taken one, it goes and does it before anything else, and then asks for its pay." ]

// ---------- What code counts ----------

type EndedWhere =
    | BeforeAsker
    | AtItsPlace
    | Elsewhere

let private endedWhere (before: World) (after: World) (hook: Hook) =
    if World.present after |> List.exists (fun person -> hook.Holder = ContactPerson person.Id) then
        BeforeAsker
    elif World.isAtJob before hook || World.isAtJob after hook then
        AtItsPlace
    else
        Elsewhere

let private whereWords (where: EndedWhere) =
    match where with
    | BeforeAsker -> "in front of the asker"
    | AtItsPlace -> "at its place, with the asker away"
    | Elsewhere -> "elsewhere, with the asker away"

type JobCount =
    {
        Title: string
        /// The first page whose note had it on offer.
        Offered: int option
        /// The page on which its asker told the party of it.
        Told: int option
        Taken: int option
        /// The page that ended it, how, and where.
        Ended: (int * QuestStatus * EndedWhere) option
    }

type StoryCount =
    {
        Key: string
        Pages: int
        Jobs: JobCount list
        /// Experience for the party on a page with a job open before it that this page did not end.
        OpenXp: (int * int) list
        /// Coin that came or went on a page with a job open before it.
        Coin: (int * int) list
        /// Each town that was dealt jobs, once for each act, and how many.
        Dealt: (string * int) list
        Failed: string option
        Broken: string list
    }

let private steps (pages: Page list) =
    let worlds = Pacing.worldsOf pages
    List.zip3 pages (Evolve.empty :: worlds |> List.truncate pages.Length) worlds

/// The jobs that each town was dealt in one act. By the whole story's map, a place is of the same town when short walks lead
/// to it from the town or from a job's place there: counted apart from the rule that deals (`JobDeal.isWanted`).
let private dealtIn (steps: (Page * World * World) list) (final: World) : (string * int) list =
    let deals =
        steps
        |> List.collect (fun (page, _, after) ->
            let act = after.Arc |> Option.bind StoryArc.current |> Option.bind _.Began

            Evolve.pageEvents page
            |> List.choose (function
                | HooksSeeded(place, _, hooks) when not hooks.IsEmpty ->
                    Some(act, place, hooks |> List.choose _.Place |> List.map _.At)
                | _ -> None))

    ([], deals)
    ||> List.fold (fun towns (act, place, jobs) ->
        let reach = place :: jobs |> List.map (Road.townOf final) |> Set.unionMany

        match towns |> List.partition (fun (began, _, known, _) -> began = act && Set.contains place known) with
        | (_, town, known, dealt) :: _, others -> others @ [ act, town, known + reach, dealt + jobs.Length ]
        | [], _ -> towns @ [ act, place, reach, jobs.Length ])
    |> List.map (fun (_, town, _, dealt) -> Id.location town, dealt)

/// The mark beside the readers' (the coordinator, 25 Dec): at most two jobs dealt in one town.
let dealMark (stories: StoryCount list) : JobSets.Mark =
    let over =
        stories
        |> List.collect (fun story ->
            story.Dealt
            |> List.filter (fun (_, dealt) -> dealt > JobDeal.count)
            |> List.map (fun (town, dealt) -> $"{story.Key} {town} {dealt}"))

    { Name = "V8 at most two jobs dealt in one town, an act"
      Passed = over.IsEmpty
      Found = if over.IsEmpty then "none over" else String.concat ", " over }

let count (key: string) (pages: Page list) (failed: string option) : StoryCount =
    let steps = steps pages
    let final = Evolve.ofPages pages
    let openIn (world: World) = world.Hooks |> List.filter (World.isOpenJob world)

    let endedBy (page: Page) =
        Evolve.pageEvents page
        |> List.choose (function
            | QuestEnded(quest, status) -> Some(quest, status)
            | _ -> None)

    let jobs =
        final.Hooks
        |> List.map (fun hook ->
            { Title = hook.Title
              Offered =
                steps
                |> List.tryPick (fun (page, before, _) ->
                    if SideQuests.offered before page.Number |> List.exists (fun offer -> offer.Key = hook.Key) then
                        Some page.Number
                    else
                        None)
              Told =
                steps
                |> List.tryPick (fun (page, _, _) ->
                    if Evolve.pageEvents page |> List.contains (JobTold hook.Key) then Some page.Number else None)
              Taken = hook.Taken |> Option.map snd
              Ended =
                hook.Taken
                |> Option.bind (fun (quest, _) ->
                    steps
                    |> List.tryPick (fun (page, before, after) ->
                        endedBy page
                        |> List.tryFind (fst >> (=) quest)
                        |> Option.map (fun (_, status) -> page.Number, status, endedWhere before after hook))) })

    let sums (amount: World -> Event -> int option) (isCounted: World -> Page -> bool) =
        steps
        |> List.choose (fun (page, before, _) ->
            match Evolve.pageEvents page |> List.choose (amount before) with
            | [] -> None
            | found when isCounted before page -> Some(page.Number, List.sum found)
            | _ -> None)

    { Key = key
      Pages = pages.Length - 1
      Jobs = jobs
      OpenXp =
        sums
            (fun before event ->
                match event with
                | XpGained(who, xp) when List.contains who before.Party -> Some xp
                | _ -> None)
            (fun before page ->
                let ended = endedBy page |> List.map fst

                openIn before
                |> List.exists (fun hook ->
                    hook.Taken |> Option.exists (fun (quest, _) -> not (List.contains quest ended))))
      Coin =
        sums
            (fun before event ->
                match event with
                | GoldChanged(who, gold) when List.contains who before.Party -> Some gold
                | _ -> None)
            (fun before _ -> not (openIn before).IsEmpty)
      Dealt = dealtIn steps final
      Failed = failed
      Broken =
        Evolve.empty :: Pacing.worldsOf pages
        |> List.pairwise
        |> List.collect (fun (before, after) -> Invariants.check before after)
        |> List.distinct }

let countLines (story: StoryCount) =
    let page = Option.map string >> Option.defaultValue "never"
    let sums = List.map (fun (page, sum) -> $"p{page} {sum}") >> String.concat ", "

    [ $"{story.Key}: {story.Pages} pages"
      for job in story.Jobs do
          let ended =
              match job.Ended with
              | Some(page, status, where) -> $"ended p{page} {status}, {whereWords where}"
              | None -> "never ended"

          $"  {job.Title}: on offer from {page job.Offered}, told {page job.Told}, taken {page job.Taken}, {ended}"
      $"  XP while a job was open: {sums story.OpenXp}"
      $"  coin while a job was open: {sums story.Coin}"
      let dealt = story.Dealt |> List.map (fun (town, dealt) -> $"{town} {dealt}") |> String.concat ", "
      $"  jobs dealt: {dealt}"

      match story.Failed with
      | Some error -> $"  FAILED TURN: {error}"
      | None -> ()

      for problem in story.Broken do
          $"  BROKEN RULE: {problem}" ]

// ---------- The readers' sheets ----------

/// What the game wrote down on a page about jobs and coin.
let private marks (before: World) (after: World) (page: Page) =
    let job quest = after.Hooks |> List.tryFind (fun hook -> hook.Taken |> Option.exists (fst >> (=) quest))

    let name who = after.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

    let debts =
        after.Promises |> List.map (fun promise -> promise.Id, (promise.From, promise.Amount)) |> Map.ofList

    Evolve.pageEvents page
    |> List.choose (fun event ->
        match event with
        | HookTaken(_, quest, _) -> job quest |> Option.map (fun job -> $"[The party took the job \"{job.Title}\"]")
        | QuestEnded(quest, status) ->
            job quest
            |> Option.map (fun job ->
                $"[The game ended the job \"{job.Title}\", {whereWords (endedWhere before after job)}: {status}]")
        | PromiseMade promise ->
            Some $"[The game wrote down that {name promise.From} owes the party {promise.Amount} gold]"
        | PromiseKept id ->
            debts.TryFind id
            |> Option.map (fun (from, gold) -> $"[The game wrote down that {name from} has paid the {gold} gold]")
        | GoldChanged(who, gold) when List.contains who before.Party -> Some $"[{name who}: {gold} gold]"
        | _ -> None)

/// One story as a player reads it, with the game's own marks in brackets.
let storySheet (key: string) (pages: Page list) =
    [ $"## {key}"
      ""
      for page, before, after in steps pages do
          if page.Number = 0 then
              "**The opening.**"
          else
              $"**Page {page.Number}.** The player: *{page.Input}*"

          ""
          page.Narration
          ""

          for mark in marks before after page do
              mark
              "" ]
    |> String.concat "\n"

/// The jobs that a story's towns had, as offered, and what only the game master knew.
let factSheet (key: string) (pages: Page list) =
    let world = Evolve.ofPages pages
    let person who = world.Characters[who].Name

    [ $"## {key}"
      ""
      for hook in world.Hooks do
          match hook.Holder, hook.Place with
          | ContactPerson asker, Some place ->
              $"### {hook.Title}"
              ""
              $"- Asked by {person asker}: {hook.Goal}"
              $"- Why: {place.Why} {SideQuests.payWords world hook.Pay}"
              $"- The party's own part is done when: {place.Done}"
              $"- Place: {World.placeName world place.At}"

              for who, wants in place.Wants do
                  $"- There: {person who}. Wants: {wants}"

              $"- What is so: {place.Really}"
              $"- What shows it: {place.Shown}"
              ""
          | _ -> () ]
    |> String.concat "\n"

/// The pages that gave experience while a job was open, for the readers to say what for.
let xpSheet (story: StoryCount) =
    [ $"## {story.Key}"
      ""
      for page, xp in story.OpenXp do
          $"- Page {page}: {xp} in all"
      "" ]
    |> String.concat "\n"
