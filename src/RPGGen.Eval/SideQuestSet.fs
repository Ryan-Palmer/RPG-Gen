/// The side-quest situations (#272, docs/design/side-quests-in-play.md section 8): ten frozen places with people, a main
/// story and a job on offer (evals/side-quests/situations.json, and situations2.json for the last run of D1 to D3; an
/// independent author wrote the words of each), each made into
/// a story whose next page can be played. The set changes only in a commit of its own.
module RPGGen.Eval.SideQuestSet

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Place = { Name: string; Description: string }

type Person =
    { Name: string
      Concept: string
      Pronouns: Pronouns option // None in the first set, which is older than #311
      Attitude: Attitude }

type Hero =
    { Name: string
      Concept: string
      Pronouns: Pronouns option
      Level: int }

/// Someone or something the main story still needs.
type Needed =
    { Name: string
      Kind: ArcDraft.Kind
      Role: string }

type Main =
    { Throughline: string
      Question: string
      Needed: Needed list }

type Job =
    {
        Title: string
        Goal: string
        /// The name of the place or of a person there.
        Holder: string
    }

type Situation =
    { Key: string
      Place: Place
      People: Person list
      Party: Hero list
      Main: Main
      ``Story so far``: string
      Job: Job
      LastShapes: SideShape list }

type private File = { situations: Situation list }

let load (path: string) : Situation list =
    File.ReadAllText path
    |> Json.deserialize<File>
    |> Result.defaultWith (fun error -> failwith $"{path}: {error}")
    |> _.situations

let private bible: WorldBible =
    { Title = "A side quest"
      Genre = "fantasy"
      Tone = "adventurous"
      Magic = "low"
      Limits = "nothing modern"
      ArtStyle = "ink and wash" }

/// A hero of the set as a fighter: the set gives a name and a concept, and no rule of a side quest reads the class.
let private hero (hero: Hero) : Setup.PcSpec =
    { Name = hero.Name
      Pronouns = hero.Pronouns
      Concept = hero.Concept
      Visual = hero.Concept
      Description = ""
      Class = "fighter"
      Abilities =
        { Str = 15
          Dex = 13
          Con = 14
          Int = 8
          Wis = 12
          Cha = 10 }
      Skills = [ Athletics; Perception ]
      Expertise = []
      Gear = []
      GoldGp = 10 }

[<TailCall>]
let rec private raised (level: int) (events: Event list) (world: World) =
    if world.Party |> List.forall (fun id -> world.Characters[id].Level >= level) then
        events
    else
        let gained = Xp.awardXp world High
        raised level (events @ gained) (Evolve.fold world gained)

/// The main story: one act whose first beat waits for what the set says it needs. Its cast is bound where the place has
/// them.
let private arcOf (world: World) (situation: Situation) : Event list =
    let start = world.PartyLocation, world.Locations[world.PartyLocation].Name

    let spine: ArcDraft.Spine =
        let owner = StoryArc.nobody

        let act question what needs : ArcDraft.Act =
            { Question = question
              Front =
                { Name = $"The danger behind: {question}"
                  Owner = owner
                  Wants = "to win before the party can act"
                  Steps = [ "A first sign is seen."; "The sign grows."; "It is nearly too late." ]
                  Pace = ClockPace.Slow }
              TurningPoint =
                { What = what
                  Lead = $"the answer to: {question}"
                  Needs = needs } }

        { Throughline = situation.Main.Throughline
          Ending = situation.Main.Question
          Cast =
            situation.Main.Needed
            |> List.map (fun needed ->
                { Name = needed.Name
                  Kind = needed.Kind
                  Pronouns = None
                  Role = needed.Role
                  Wants = ""
                  Safety = ArcDraft.Dangerous
                  Hub = ArcDraft.NotHub })
          Opening =
            { Situation = situation.``Story so far``
              Present = [] }
          Acts =
            [ act
                  situation.Main.Question
                  "The question is answered in front of the party."
                  (situation.Main.Needed |> List.map _.Name)
              act "What does the answer cost?" "The price is named." []
              act "Is the danger over?" "The danger ends." [] ] }

    let arc =
        StoryArc.ofSpine world (fst start) 0 spine
        |> Result.defaultWith (fun problems -> failwithf "%s: %A" situation.Key problems)

    // Act 1's one node beat. A way into it is at the start place, so there the main story and a job are both here.
    let needed = situation.Main.Needed.Head.Name

    let beat: ArcDraft.NodeBeat =
        { What = $"{needed} turns the main story."
          Lead = $"Everything in the main story leads to {needed}."
          Needs = [ needed ] }

    let route text via : ArcDraft.Route = { Text = text; Via = via }

    let detailed =
        StoryArc.ofDetail
            world
            0
            1
            arc
            { Cast = []
              Beats = List.replicate (StoryArc.nodesOf world) beat }
        |> Result.map (fst >> List.truncate 1)
        |> Result.bind (fun beats ->
            StoryArc.withRoutes
                arc.Cast
                beats
                { Beats =
                    beats
                    |> List.map (fun made ->
                        { Beat = StoryArc.beatKey made.Key
                          Routes =
                            [ route $"People everywhere talk about {needed}." StoryArc.anywhere
                              route $"An old notice here names {needed}." (snd start)
                              route $"There is a mark that belongs to {needed}." needed ] }) })
        |> Result.defaultWith (fun problems -> failwithf "%s: %A" situation.Key problems)

    [ ArcDrafted arc; ActDetailed(1, detailed, []) ]

/// The events of the situation's page 0: the place (judged safe and a hub), its people, the party at the set's level, the main
/// story, and the shapes the story has used.
let opening (situation: Situation) : Event list =
    let setup =
        Setup.opening
            { Bible = bible
              StartName = situation.Place.Name
              StartDescription = situation.Place.Description
              StartVisual = situation.Place.Description
              Party = situation.Party |> List.map hero
              Weather = "clear"
              StartMinutes = 10 * 60
              Brief = None }
        |> Result.defaultWith (fun errors -> failwithf "%s: %A" situation.Key errors)

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let people =
        situation.People
        |> List.map (fun person ->
            CreateCharacter
                { Name = person.Name
                  Pronouns = person.Pronouns
                  Concept = person.Concept
                  Visual = person.Concept
                  Description = person.Concept
                  StatBlock = Some "commoner"
                  Attitude = person.Attitude
                  Place = Place "here"
                  Carrying = [] })

    let world, made =
        match Decide.applyOps context (Evolve.fold Evolve.empty setup) people with
        | world, events, [] -> world, events
        | _, _, rejected -> failwithf "%s: %A" situation.Key rejected

    let levelled = raised (situation.Party |> List.map _.Level |> List.max) [] world

    setup
    @ made
    @ levelled
    @ [ PlaceJudged(world.PartyLocation, true); HubJudged(world.PartyLocation, true) ]
    @ arcOf (Evolve.fold world levelled) situation

/// Jobs at this situation's place as hooks at their holders, in this order.
let hooks (world: World) (situation: Situation) (jobs: Job list) : Hook list =
    let made (job: Job) =
        let holder =
            if job.Holder = situation.Place.Name then
                Id.location world.PartyLocation
            else
                World.present world
                |> List.tryFind (fun person -> person.Name = job.Holder)
                |> Option.map (_.Id >> Id.character)
                |> Option.defaultWith (fun () -> failwith $"{situation.Key}: {job.Holder} is not there")

        match
            SideQuests.ofHooks
                world
                { Hooks =
                    [ { Title = job.Title
                        Goal = job.Goal
                        Holder = holder
                        Pay = Fair } ] }
        with
        | [ hook ] -> hook
        | hooks -> failwithf "%s: %A" situation.Key hooks

    jobs
    |> List.mapi (fun index job ->
        { made job with
            Key = HookKey $"h{world.Hooks.Length + index + 1}" })

/// The set's own job as a hook at its holder.
let hook (world: World) (situation: Situation) : Hook = hooks world situation [ situation.Job ] |> List.head
