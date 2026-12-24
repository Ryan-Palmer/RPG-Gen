namespace RPGGen.Core

/// What a side job asks (#272, docs/design/jobs.md section 2).
[<RequireQualifiedAccess>]
type JobTask =
    | Deliver
    | Fetch
    | Bring
    | Hunt
    | FindOut
    | WinOver
    | MakePeace
    | Guard
    | PutRight

[<RequireQualifiedAccess>]
type JobHow =
    | AnyWay
    | Unseen
    | Unharmed

/// What the party does not know when it takes a job, until a page shows it.
[<RequireQualifiedAccess>]
type JobTwist =
    | GoodReason
    | Rival
    | LeftOut
    | Mistaken
    | Unwilling
    | KnowsGiver
    | KeptOut

/// A kind of place a job can lead to, never a named one.
type JobPlace = Tables.Rows.Place

/// What somebody wants done: "to ...", with `{other}`, `{thing}` and `{place}` for the job's own parts. `Answer`: what is
/// really so, for a thing to find out that the tables know the truth of.
type JobWant = { Text: string; Answer: string option }

/// The rows a job is rolled from. Their texts name nobody.
type JobRows =
    {
        /// In groups: each group of a task is as likely as the others.
        Wants: (JobTask * JobWant list) list
        /// What a person wants for themselves, with no slot for another person or a thing.
        Theirs: string list
        Things: string list
        Places: JobPlace list
    }

/// The parts of a job that code rolls. The model writes the names and the words (`JobDraft`).
type JobRoll =
    {
        Giver: CharacterId
        Task: JobTask
        /// The giver's want, which the job is read from.
        Want: JobWant
        /// What stands for the want's `{thing}`, if it has one.
        Thing: string option
        /// The model takes the one that suits this country best.
        Places: JobPlace list
        /// What the person there wants, for reasons of their own.
        Theirs: string
        /// What the person there can be called, and the second person of a job about two: no name is in both, so no two
        /// people share one.
        Names: string list
        OtherNames: string list
        How: JobHow
        Twist: JobTwist option
        Pay: JobPay
    }

/// The model's words for a rolled job.
[<RequireQualifiedAccess>]
module JobDraft =
    type Object = { Name: string; Look: string }

    /// Field order is the reasoning order: where and who first, then what is hidden, then what the giver says.
    type Job =
        {
            /// One of the rolled kinds.
            Kind: string
            PlaceName: string
            PlaceLook: string
            PersonName: string
            PersonLook: string
            PersonWants: string
            /// The thing, person or creature the job is about; None when it is about the person there, or a question.
            Object: Object option
            /// The stat block of a creature to hunt.
            Beast: string option
            Why: string
            /// What the party does not know: the twist, or the answer to a question. None when there is neither.
            Hidden: string option
            Goal: string
            Title: string
        }

/// Side jobs: a few facts of the world, rolled by code and worded by the model. Pure.
module Jobs =
    /// What a job is about, beside the person at its place.
    type About =
        | AThing
        | APerson
        | ACreature
        | OnlyThem

    let about (task: JobTask) =
        match task with
        | JobTask.Deliver
        | JobTask.Fetch
        | JobTask.Guard
        | JobTask.PutRight -> AThing
        | JobTask.Bring
        | JobTask.MakePeace -> APerson
        | JobTask.Hunt -> ACreature
        | JobTask.FindOut
        | JobTask.WinOver -> OnlyThem

    /// Whether the job hides anything: its twist, or the answer to its question.
    let hides (roll: JobRoll) = roll.Twist.IsSome || roll.Task = JobTask.FindOut

    let tasks =
        [ JobTask.Deliver
          JobTask.Fetch
          JobTask.Bring
          JobTask.Hunt
          JobTask.FindOut
          JobTask.WinOver
          JobTask.MakePeace
          JobTask.Guard
          JobTask.PutRight ]

    /// What people want done about a beast: the roll tables have no such rows. No deadline, and nobody is named.
    let private hunts =
        [ "to be rid of the boar that digs up the turnip pits and has put two dogs on a roof"
          "to have something done about the bear that takes the honey and sits in the cart while eating it"
          "to be rid of the wolf that has learned to walk behind the milk cart"
          "to know what is pulling sheep down through the roof of the old ice house, and to have it stopped"
          "to walk the top path again without the big cat that lies along the wall"
          "to be rid of the rats as big as terriers that have taken over the mill floor"
          "to have the great snake out of the well house, where it sleeps on the pipes"
          "to stop the huge owl that takes hats, and lately a small dog" ]

    /// The roll tables' rows (#364) that need no magic and no gods.
    let rows: JobRows =
        let taskOf (kind: Tables.Rows.WantKind) =
            match kind with
            | Tables.Rows.WantKind.Fetch -> Some JobTask.Fetch
            | Tables.Rows.WantKind.Deliver -> Some JobTask.Deliver
            | Tables.Rows.WantKind.Bring -> Some JobTask.Bring
            | Tables.Rows.WantKind.FindOut -> Some JobTask.FindOut
            | Tables.Rows.WantKind.WinOver -> Some JobTask.WinOver
            | Tables.Rows.WantKind.MakePeace -> Some JobTask.MakePeace
            | Tables.Rows.WantKind.Guard -> Some JobTask.Guard
            | Tables.Rows.WantKind.PutRight -> Some JobTask.PutRight
            | Tables.Rows.WantKind.Private -> None

        let wants = Tables.Wants.wants |> List.filter _.Needs.IsEmpty

        let plain text = { Text = text; Answer = None }

        // Troubles and rumours are things to find out, and the tables know what is so.
        let rumours =
            Tables.Rumours.rumours
            |> List.filter _.Needs.IsEmpty
            |> List.map (fun row ->
                { Text = $"to know what there is in what people say: \"{row.Text}\""
                  Answer = Some row.Really })

        let threats =
            Tables.Threats.threats
            |> List.filter _.Needs.IsEmpty
            |> List.map (fun row ->
                { Text = $"to know who is behind this, and why: {row.What}"
                  Answer = Some $"One person there is behind it, {row.Driver}." })

        { Wants =
            (wants
             |> List.choose (fun row -> taskOf row.Kind |> Option.map (fun task -> task, plain row.Text))
             |> List.groupBy fst
             |> List.map (fun (task, rows) -> task, List.map snd rows))
            @ [ JobTask.Hunt, List.map plain hunts; JobTask.FindOut, rumours; JobTask.FindOut, threats ]
          Theirs =
            wants
            |> List.map _.Text
            |> List.filter (fun text -> not (text.Contains "{other}") && not (text.Contains "{thing}"))
          Things = Tables.Things.things |> List.filter _.Needs.IsEmpty |> List.map _.Nature
          Places = Tables.Places.places |> List.filter _.Needs.IsEmpty }

    /// The twists that can be true of a task.
    let twists (task: JobTask) =
        [ JobTwist.LeftOut
          JobTwist.KnowsGiver
          match task with
          | JobTask.Deliver ->
              JobTwist.Rival
              JobTwist.Mistaken
              JobTwist.KeptOut
          | JobTask.Fetch ->
              JobTwist.GoodReason
              JobTwist.Rival
              JobTwist.Mistaken
              JobTwist.KeptOut
          | JobTask.Bring ->
              JobTwist.Unwilling
              JobTwist.GoodReason
              JobTwist.KeptOut
          | JobTask.Hunt
          | JobTask.PutRight -> JobTwist.Mistaken
          | JobTask.FindOut -> JobTwist.KeptOut
          | JobTask.Guard ->
              JobTwist.Rival
              JobTwist.Mistaken
          | JobTask.WinOver
          | JobTask.MakePeace -> () ]

    let private pay (task: JobTask) (twist: JobTwist option) =
        match task, twist with
        | JobTask.Hunt, _ -> Rich
        | _, Some(JobTwist.Rival | JobTwist.KeptOut) -> Fair
        | (JobTask.Fetch | JobTask.Bring | JobTask.FindOut | JobTask.Guard), _ -> Fair
        | _ -> Small

    /// The person or creature is wanted whole, or the giver is not to be found out: one job in four of those it suits.
    let private how (rng: Rng) (task: JobTask) =
        match task with
        | JobTask.Fetch
        | JobTask.Deliver
        | JobTask.FindOut when rng.Next 4 = 1 -> JobHow.Unseen
        | JobTask.Hunt
        | JobTask.Guard when rng.Next 4 = 1 -> JobHow.Unharmed
        | _ -> JobHow.AnyWay

    let private pick (rng: Rng) (rows: 'row list) = rows[rng.Next rows.Length - 1]

    /// How many kinds of place the model chooses from.
    let placesOffered = 3

    let private several (rng: Rng) (count: int) (rows: 'row list) =
        rows
        |> List.map (fun row -> rng.Next 1_000_000, row)
        |> List.sortBy fst
        |> List.truncate count
        |> List.map snd

    /// How many names the model chooses from for a person.
    let namesOffered = 4

    /// One job. Half of all jobs have a twist, and a want used in `rolled` is not used again.
    let private roll (rng: Rng) (rows: JobRows) (names: string list) (rolled: JobRoll list) giver (task: JobTask) =
        let used = rolled |> List.collect (fun job -> [ job.Want.Text; job.Theirs ])
        let fresh text = not (List.contains text used)

        let want =
            rows.Wants
            |> List.filter (fun (kind, _) -> kind = task)
            |> List.map (snd >> List.filter (_.Text >> fresh))
            |> List.filter (_.IsEmpty >> not)
            |> pick rng
            |> pick rng

        let twist = if rng.Next 2 = 1 then Some(pick rng (twists task)) else None

        let called =
            let offered = rolled |> List.collect (fun job -> job.Names @ job.OtherNames)

            names
            |> List.filter (fun name -> not (List.contains name offered))
            |> several rng (2 * namesOffered)

        { Giver = giver
          Task = task
          Want = want
          Thing = if want.Text.Contains "{thing}" then Some(pick rng rows.Things) else None
          Places = several rng placesOffered rows.Places
          Theirs = rows.Theirs |> List.filter (fun text -> fresh text && text <> want.Text) |> pick rng
          Names = List.truncate namesOffered called
          OtherNames = if about task = APerson then List.skip namesOffered called else []
          How = how rng task
          Twist = twist
          Pay = pay task twist }

    /// A job for each of `tasks`, from people in turn. The new people of one town have names of one sound, none of them in
    /// `taken`.
    let rollAll (rng: Rng) (rows: JobRows) (taken: string list) (givers: CharacterId list) (tasks: JobTask list) =
        let names =
            pick rng Tables.PeopleNames.families
            |> Tables.Rows.names
            |> List.filter (fun name -> not (taken |> List.exists (StoryArc.sameName name)))

        tasks
        |> List.indexed
        |> List.fold
            (fun rolled (index, task) -> rolled @ [ roll rng rows names rolled givers[index % givers.Length] task ])
            []

    let private limit = 240

    /// What code finds wrong with the words for `roll`, a line each, for the one retry. `taken`: names already in the world.
    let problems (taken: string list) (roll: JobRoll) (job: JobDraft.Job) : string list =
        let names = [ job.PlaceName; job.PersonName; yield! job.Object |> Option.map _.Name |> Option.toList ]

        let twice =
            names
            |> List.filter (fun name -> name.Trim() <> "")
            |> List.countBy StoryArc.nameWords
            |> List.filter (fun (_, count) -> count > 1)
            |> List.map (fun (words, _) -> $"""the name '{String.concat " " words}' is used twice""")

        let old =
            names
            |> List.filter (fun name -> taken |> List.exists (StoryArc.sameName name))
            |> List.map (fun name -> $"'{name}' is in the story already: write a new name")

        let line what text = StoryArc.lineProblems $"the {what}" limit text

        [ yield! twice
          yield! old
          yield! line "place name" job.PlaceName
          yield! line "place look" job.PlaceLook
          yield! line "person's name" job.PersonName
          yield! line "person's look" job.PersonLook
          yield! line "person's want" job.PersonWants
          yield! line "reason" job.Why
          yield! line "goal" job.Goal
          yield! line "title" job.Title
          if about roll.Task <> OnlyThem then
              yield! line "object's name" (job.Object |> Option.map _.Name |> Option.defaultValue "")
              yield! line "object's look" (job.Object |> Option.map _.Look |> Option.defaultValue "")
          if hides roll then
              yield! line "hidden truth" (job.Hidden |> Option.defaultValue "")
          if roll.Places |> List.forall (fun place -> place.Name <> job.Kind) then
              yield "the kind of place is not one of the three" ]

    /// The job's parts as ops, in order: its place, one way from the party's, the person there, and what it is about. A
    /// thing to deliver is with the party; one that somebody has a reason to keep is in their hands. `world`: where it is
    /// offered.
    let parts (world: World) (roll: JobRoll) (job: JobDraft.Job) : Op list =
        let place = Slug.unique (World.idTaken world) (Slug.ofName job.PlaceName)
        let person = Slug.unique (World.idTaken world) (Slug.ofName job.PersonName)

        let someone name look block attitude =
            CreateCharacter
                { Name = name
                  Pronouns = None
                  Concept = look
                  Visual = look
                  Description = look
                  StatBlock = Some block
                  Attitude = attitude
                  Place = Place place
                  Carrying = [] }

        let holder =
            match roll.Task, roll.Twist, world.Party with
            | JobTask.Deliver, _, first :: _ -> Id.character first
            | _, Some JobTwist.GoodReason, _ -> person
            | _ -> place

        [ CreateLocation
              { Name = job.PlaceName
                Description = job.PlaceLook
                Visual = job.PlaceLook
                ConnectTo = Some(Place "here")
                WayThere = $"the way to {job.PlaceName}"
                WayBack = "the way back"
                PartyEntersNow = false }
          someone job.PersonName job.PersonLook "commoner" Indifferent
          match about roll.Task, job.Object with
          | AThing, Some thing ->
              CreateItem
                  { Name = thing.Name
                    Description = thing.Look
                    Category = ItemCategory.Gear
                    SrdKey = None
                    ValueCp = None
                    Destination = Destination holder
                    Quantity = 1 }
          | APerson, Some other -> someone other.Name other.Look "commoner" Indifferent
          | ACreature, Some creature ->
              someone creature.Name creature.Look (job.Beast |> Option.defaultValue "wolf") Hostile
          | _ -> () ]
