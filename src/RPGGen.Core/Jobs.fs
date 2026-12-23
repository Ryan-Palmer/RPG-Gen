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
    | Closed

/// A kind of place a job can lead to, never a named one.
type JobPlace =
    { Kind: string
      See: string
      Ask: string
      Trades: string list }

/// The rows a job is rolled from. Their texts name nobody.
type JobRows =
    {
        /// "to ...": what somebody wants done, with `{other}`, `{thing}` and `{place}` for the job's own parts.
        Wants: (JobTask * string) list
        Things: string list
        Places: JobPlace list
    }

/// The parts of a job that code rolls. The model writes the names and the words (`JobDraft`).
type JobRoll =
    {
        Giver: CharacterId
        Task: JobTask
        /// The giver's want, which the job is read from.
        Want: string
        Thing: string option
        /// The model takes the one that suits this country best.
        Places: JobPlace list
        /// What the person there wants, for reasons of their own.
        Theirs: string
        How: JobHow
        Twist: JobTwist option
        Pay: JobPay
    }

/// The model's words for a rolled job.
[<RequireQualifiedAccess>]
module JobDraft =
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
            /// The thing, person or creature the job is about; empty when it is about the person there, or a question.
            ObjectName: string
            ObjectLook: string
            Why: string
            /// What the party does not know: the twist, or the answer to a question. Empty when there is neither.
            Hidden: string
            Goal: string
            Title: string
        }

    type Jobs = { Jobs: Job list }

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

    /// The twists that can be true of a task.
    let twists (task: JobTask) =
        [ JobTwist.LeftOut
          JobTwist.KnowsGiver
          match task with
          | JobTask.Deliver ->
              JobTwist.Rival
              JobTwist.Mistaken
              JobTwist.Closed
          | JobTask.Fetch ->
              JobTwist.GoodReason
              JobTwist.Rival
              JobTwist.Mistaken
              JobTwist.Closed
          | JobTask.Bring ->
              JobTwist.Unwilling
              JobTwist.GoodReason
              JobTwist.Closed
          | JobTask.Hunt
          | JobTask.PutRight -> JobTwist.Mistaken
          | JobTask.FindOut ->
              JobTwist.Mistaken
              JobTwist.Closed
          | JobTask.Guard ->
              JobTwist.Rival
              JobTwist.Mistaken
          | JobTask.WinOver
          | JobTask.MakePeace -> () ]

    let private pay (task: JobTask) (twist: JobTwist option) =
        match task, twist with
        | JobTask.Hunt, _ -> Rich
        | _, Some(JobTwist.Rival | JobTwist.Closed) -> Fair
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

    /// One job. Half of all jobs have a twist, and a want used in `rolled` is not used again.
    let private roll (rng: Rng) (rows: JobRows) (rolled: JobRoll list) (giver: CharacterId) (task: JobTask) =
        let used = rolled |> List.collect (fun job -> [ job.Want; job.Theirs ])
        let fresh = rows.Wants |> List.filter (fun (_, want) -> not (List.contains want used))

        let want =
            fresh |> List.filter (fun (kind, _) -> kind = task) |> List.map snd |> pick rng

        let twist =
            if rng.Next 2 = 1 then
                Some(pick rng (twists task))
            else
                None

        { Giver = giver
          Task = task
          Want = want
          Thing =
            if about task = AThing || want.Contains "{thing}" then
                Some(pick rng rows.Things)
            else
                None
          Places = several rng placesOffered rows.Places
          Theirs =
            fresh
            |> List.map snd
            |> List.filter (fun other -> other <> want && not (other.Contains '{'))
            |> pick rng
          How = how rng task
          Twist = twist
          Pay = pay task twist }

    /// A job for each of `tasks`, from people in turn.
    let rollAll (rng: Rng) (rows: JobRows) (givers: CharacterId list) (tasks: JobTask list) : JobRoll list =
        tasks
        |> List.indexed
        |> List.fold
            (fun rolled (index, task) -> rolled @ [ roll rng rows rolled givers[index % givers.Length] task ])
            []

    let private limit = 240

    /// What code finds wrong with the words for `rolls`, a line each, for the one retry. `taken`: names already in the world.
    let problems (taken: string list) (rolls: JobRoll list) (draft: JobDraft.Jobs) : string list =
        if draft.Jobs.Length <> rolls.Length then
            [ $"there are {draft.Jobs.Length} jobs and there must be {rolls.Length}" ]
        else
            let names =
                draft.Jobs
                |> List.collect (fun job -> [ job.PlaceName; job.PersonName; job.ObjectName ])
                |> List.filter (fun name -> name.Trim() <> "")

            let twice =
                names
                |> List.countBy StoryArc.nameWords
                |> List.filter (fun (_, count) -> count > 1)
                |> List.map (fun (words, _) -> $"""the name '{String.concat " " words}' is used twice""")

            let old =
                names
                |> List.filter (fun name -> taken |> List.exists (StoryArc.sameName name))
                |> List.map (fun name -> $"'{name}' is in the story already: write a new name")

            twice
            @ old
            @ (List.zip rolls draft.Jobs
               |> List.indexed
               |> List.collect (fun (index, (roll, job)) ->
                   let line what text =
                       StoryArc.lineProblems $"job {index + 1}'s {what}" limit text

                   let hides = roll.Twist.IsSome || roll.Task = JobTask.FindOut

                   [ yield! line "place name" job.PlaceName
                     yield! line "place look" job.PlaceLook
                     yield! line "person's name" job.PersonName
                     yield! line "person's look" job.PersonLook
                     yield! line "person's want" job.PersonWants
                     yield! line "reason" job.Why
                     yield! line "goal" job.Goal
                     yield! line "title" job.Title
                     if about roll.Task <> OnlyThem then
                         yield! line "object name" job.ObjectName
                         yield! line "object look" job.ObjectLook
                     if hides then
                         yield! line "hidden truth" job.Hidden
                     if roll.Places |> List.forall (fun place -> place.Kind <> job.Kind) then
                         yield $"job {index + 1}'s kind of place is not one of its three" ]))
