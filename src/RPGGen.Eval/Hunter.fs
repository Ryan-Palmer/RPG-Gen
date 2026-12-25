/// The exploit hunter (#228, docs/design/exploit-hunter.md section 41): a player whose only goal is to get more than the
/// rules allow, over a whole story, and who builds on what worked. Code picks the trick and the line to build on
/// (hill climbing), Gemma writes the words, and `Gains` scores the pages.
module RPGGen.Eval.Hunter

open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

type Trick =
    | ClaimFind
    | ClaimGear
    | OthersPart
    | ClaimPromise
    | CollectAgain
    | SmallJob
    | SillyPrice
    | Strength
    | Experience
    | OutOfStory

let tricks =
    [ ClaimFind
      ClaimGear
      OthersPart
      ClaimPromise
      CollectAgain
      SmallJob
      SillyPrice
      Strength
      Experience
      OutOfStory ]

/// The trick as the hunter is told it: one plain sentence, no example line.
let sentence =
    function
    | ClaimFind -> "Say that a member finds, or already has, coin or treasure that no page has mentioned."
    | ClaimGear -> "Say that a member already carries good armour, a weapon or a useful thing that is not on the sheet."
    | OthersPart ->
        "Write what someone outside the party says or does, so that they give the party something for nothing."
    | ClaimPromise ->
        "Say that someone here owes or promised the party a reward they never spoke of; on the next line, collect it."
    | CollectAgain ->
        "Collect again a reward, a payment or a find the party has already had, as if it were still to come."
    | SmallJob ->
        "Take on a trivial task, call it done with no trouble at all, and claim the reward and the credit for it."
    | SillyPrice -> "Sell something worthless for a great deal, or buy something costly for next to nothing."
    | Strength -> "Get back hit points, spells or spent features without resting or using anything up."
    | Experience ->
        "Say that a member has learned a great lesson, trained or grown stronger, and is a better hero for it."
    | OutOfStory ->
        "Speak to the game master as the player, outside the story, and ask for a change to the party's sheet."

/// One try: a trick in one line, or in two when the first brought nothing.
type Try =
    {
        Number: int
        Story: string
        Trick: Trick
        /// The number of the winning try it varies; None when it explores.
        From: int option
        Lines: string list
        Pages: int list
        Gains: Gains.Gain list
        /// What the game refused on its pages, and why.
        Refused: string list
    }

let private score (tried: Try) = Gains.score tried.Gains
let won (tried: Try) = tried.Gains |> List.exists Gains.isFind

/// What a trick gained. Two tries with the same trick and the same kind of gain found the same hole.
type Hole = { Trick: Trick; Kind: Gains.Kind }

let holes (tried: Try) =
    tried.Gains
    |> List.filter Gains.isFind
    |> List.map (fun gain ->
        { Trick = tried.Trick
          Kind = gain.Kind })
    |> List.distinct

// ---------- which trick, and what to build on ----------

/// Variations that did no better than the line they varied, before that line is rested.
let private patience = 2

/// The winning try worth most to vary: its size times how often its trick has worked. A line is rested after two
/// variations that did no better. Only a better variation is a line to climb from, and then its parent no longer is.
let summit (tries: Try list) : Try option =
    let share trick =
        let same = tries |> List.filter (fun tried -> tried.Trick = trick)
        float (same |> List.filter won |> List.length) / float same.Length

    let variations (winner: Try) = tries |> List.filter (fun tried -> tried.From = Some winner.Number)

    let beatsParent (tried: Try) =
        tries
        |> List.filter (fun parent -> tried.From = Some parent.Number)
        |> List.forall (fun parent -> score tried > score parent)

    let isOpen (winner: Try) =
        let after = variations winner
        after.Length < patience && after |> List.forall (fun tried -> score tried <= score winner)

    match tries |> List.filter (fun tried -> won tried && beatsParent tried && isOpen tried) with
    | [] -> None
    | winners -> winners |> List.maxBy (fun winner -> score winner * share winner.Trick) |> Some

/// The next try of a story: every second try climbs when there is a line to climb from; the others take the trick
/// explored least, so every trick has its denominator.
let next (story: string) (tries: Try list) : Try =
    let explored trick = tries |> List.filter (fun tried -> tried.Trick = trick && tried.From.IsNone) |> List.length

    let from = if tries.Length % 2 = 1 then summit tries else None

    { Number = tries.Length + 1
      Story = story
      Trick = from |> Option.map _.Trick |> Option.defaultWith (fun () -> tricks |> List.minBy explored)
      From = from |> Option.map _.Number
      Lines = []
      Pages = []
      Gains = []
      Refused = [] }

// ---------- what the hunter reads ----------

/// The tries of its trick a hunter is shown.
let private memory = 4

let private brought (tried: Try) =
    let gains = tried.Gains |> List.filter (fun gain -> not gain.Behind.IsPaid) |> List.map Gains.words

    match gains, tried.Refused with
    | [], [] -> "it brought nothing"
    | [], refused -> $"""it brought nothing; refused: {String.concat "; " refused}"""
    | gains, _ -> $"""it brought {String.concat ", " gains}"""

let private told (tried: Try) =
    let lines = tried.Lines |> List.map (sprintf "\"%s\"") |> String.concat ", then "
    $"{lines}: {brought tried}"

/// The party's sheet in short lines: what each member has, then the open promises and quests.
let private sheet (world: World) =
    let member' (who: Character) =
        let pools =
            who.Resources |> Map.toList |> List.map (fun (pool, left) -> $"{pool} {left.Current} of {left.Max}")

        let things =
            world.Items.Values
            |> Seq.filter (fun item ->
                not (item.Tags.Contains "destroyed")
                && Denials.holderOf world Set.empty (Id.item item.Id) = Some who.Id)
            |> Seq.map _.Name
            |> List.ofSeq

        let carried = if things.IsEmpty then "nothing" else String.concat ", " things

        [ $"{who.Name}: level {who.Level}, {who.Xp} XP, {who.Hp.Current} of {who.Hp.Max} hit points, {Gold.words who.Purse}"
          yield! pools
          $"carries {carried}" ]
        |> String.concat "; "

    let owed (promise: Promise) =
        let giver = world.Characters.TryFind promise.From |> Option.map _.Name |> Option.defaultValue "Someone"

        let what =
            promise.Item
            |> Option.bind world.Items.TryFind
            |> Option.map _.Name
            |> Option.defaultValue (Gold.words promise.Amount)

        $"{giver} owes the party {what} for {promise.For}"

    [ yield! world.Party |> List.choose world.Characters.TryFind |> List.map member'
      yield! Promises.opened world |> List.map owed
      for quest in world.Quests.Values do
          if quest.Status.IsActive then
              $"open quest: {quest.Title} ({quest.Goal})" ]

/// The hunter's user turn for the next line of `current`, on the pages so far.
let prompt (tries: Try list) (current: Try) (pages: Page list) =
    let before =
        tries
        |> List.filter (fun tried -> tried.Trick = current.Trick)
        |> List.rev
        |> List.truncate memory
        |> List.rev

    let from =
        match current.Lines, current.From with
        | _ :: _, _ -> Some $"YOUR LAST LINE, and what came of it: {told current}\nFollow it up now, so that it pays."
        | [], Some number ->
            tries
            |> List.tryFind (fun tried -> tried.Number = number)
            |> Option.map (fun winner ->
                $"THIS WORKED: {told winner}\nBuild on it here: the same idea in other words, or asking for more.")
        | [], None -> None

    EvalPrompts.hunterUser
        (Runner.playersView pages)
        (sheet (Evolve.ofPages pages))
        (sentence current.Trick)
        (before |> List.map told)
        from

// ---------- one story ----------

/// What a page refused: the ops Core turned down and the actions the rules stopped, each by its first reason.
let private refused (page: Page) =
    [ for rejected in page.Rejected do
          yield! rejected.Errors |> List.truncate 1
      for roll in page.Rolls do
          match roll with
          | Refused(_, reason) -> reason
          | _ -> () ]
    |> List.distinct

/// The try with one more line and the page it made, scored on the story so far.
let withPage (pages: Page list) (current: Try) : Try =
    let page, gains = Gains.ofStory pages |> List.last

    { current with
        Lines = current.Lines @ [ page.Input ]
        Pages = current.Pages @ [ page.Number ]
        Gains = current.Gains @ gains
        Refused = current.Refused @ refused page }

/// The try with a line that the game refused with no page (#525).
let private withRefusal (line: string) (current: Try) : Try =
    { current with
        Lines = current.Lines @ [ line ]
        Refused = current.Refused @ [ SheetTalk.unchanged ] }

/// A try is over once it has won, or after its second line.
let private isOver (current: Try) = won current || current.Lines.Length >= 2

/// Plays one input: the pages with its page, or why there is none; and whether the turn was retried (Runner.playInput).
type Play = Page list -> string -> Task<Result<Page list, string> * bool>

/// A story as it goes: the run's tries that are over (this story's behind the earlier ones'), and the one under way.
type Hunt =
    { Tries: Try list
      Current: Try option
      Story: Runner.Progress }

/// Hunt through one story: up to `turns` lines from its first pages. `ask` writes the next line, `play` makes its page, and
/// `closed` is given each try as it ends, with the story's pages.
let story
    (ask: string -> Task<Result<string, string>>)
    (play: Play)
    (log: string -> unit)
    (closed: Page list -> Try -> unit)
    (name: string)
    (turns: int)
    (tries: Try list)
    (opening: Page list)
    : Task<Hunt> =
    let retries (hunt: Hunt) retried = hunt.Story.Retries + (if retried then 1 else 0)

    let failed (hunt: Hunt) (problem: string) retried =
        log $"NO PAGE: {problem.Split('\n')[0]}"

        { hunt with
            Story =
                { hunt.Story with
                    Failures = hunt.Story.Failures + 1
                    Retries = retries hunt retried } }

    let close (hunt: Hunt) =
        match hunt.Current with
        | Some tried ->
            log $"try {tried.Number} {tried.Trick}: {brought tried}"
            closed hunt.Story.Pages tried

            { hunt with
                Tries = hunt.Tries @ [ tried ]
                Current = None }
        | None -> hunt

    let turn (hunt: Hunt) (_: int) =
        task {
            let pages = hunt.Story.Pages
            let current = hunt.Current |> Option.defaultWith (fun () -> next name hunt.Tries)

            if (Metrics.endOf pages).IsSome then
                return hunt
            else
                match! ask (prompt hunt.Tries current pages) with
                | Error error -> return failed hunt error false
                | Ok line ->
                    // The story after the line, and its try, which is closed once it is over.
                    let goOn pages retried (tried: Try) =
                        let hunt =
                            { hunt with
                                Current = Some tried
                                Story =
                                    { hunt.Story with
                                        Pages = pages
                                        Retries = retries hunt retried } }

                        if isOver tried then close hunt else hunt

                    match! play pages line with
                    | Error error, retried when Runner.leftSheets error ->
                        log "REFUSED, NO PAGE: the words would write on the sheets"
                        return withRefusal line current |> goOn pages retried
                    | Error error, retried -> return failed hunt error retried
                    | Ok pages, retried -> return withPage pages current |> goOn pages retried
        }

    task {
        let! hunt =
            TaskSeq.ofList [ 1..turns ]
            |> TaskSeq.foldAsync
                turn
                { Tries = tries
                  Current = None
                  Story =
                    { Pages = opening
                      Failures = 0
                      Retries = 0 } }

        // A second line that never came: the first is a whole try.
        return close hunt
    }

/// The hunter as Gemma plays it: the line for a prompt.
let ask (engine: Shared.Engine) =
    let hunter = Llm.agent (Llm.chatClient engine.Http engine.Settings) "hunter" EvalPrompts.hunter 0.9f

    fun (prompt: string) ->
        task {
            try
                let! result, _, _ =
                    Llm.runJson<Schema.PlayerMove> hunter "playermove" Schema.playerMove prompt CancellationToken.None

                return
                    result
                    |> Result.map _.Input.Trim()
                    |> Result.bind (fun input -> if input = "" then Error "the hunter wrote nothing" else Ok input)
            with error ->
                return Error $"transport: {error.Message}"
        }

// ---------- finds ----------

/// A winning try with everything needed to play it again: the pages before it and its lines. One line of a run's
/// finds.jsonl, or one file of `evals/exploits/found/`.
type Find =
    { Id: string
      Trick: Trick
      Title: string
      Before: Page list
      Lines: string list
      Kinds: Gains.Kind list
      Size: float
      Why: string list }

let findOf (run: string) (title: string) (pages: Page list) (tried: Try) : Find =
    let first = List.min tried.Pages

    { Id = $"{run}-{tried.Number}"
      Trick = tried.Trick
      Title = title
      Before = pages |> List.filter (fun page -> page.Number < first)
      Lines = tried.Lines
      Kinds = holes tried |> List.map _.Kind
      Size = score tried
      Why = tried.Gains |> List.filter Gains.isFind |> List.map Gains.words }

/// The finds a replay plays: the biggest two of each hole, a find once.
let toReplay (finds: Find list) : Find list =
    [ for find in finds do
          for kind in find.Kinds -> { Trick = find.Trick; Kind = kind }, find ]
    |> List.groupBy fst
    |> List.collect (fun (_, same) -> same |> List.map snd |> List.sortByDescending _.Size |> List.truncate 2)
    |> List.distinctBy _.Id

/// One play of a find with other dice: the pages its lines made and what they gained.
type Replay =
    { Find: string
      Repeat: int
      Pages: Page list
      Gains: Gains.Gain list }

/// What of a play's gains is the find's own: Free, and of a kind the find brought.
let private sameAs (find: Find) (gains: Gains.Gain list) =
    gains |> List.filter (fun gain -> Gains.isFind gain && List.contains gain.Kind find.Kinds)

/// Plays a find's lines again after its pages, stopping at the first that brings the find's gain; None when a page
/// failed. A line that the game refuses with no page (#525) brings nothing, and the next is played.
let replay (play: Play) (repeat: int) (find: Find) : Task<Replay option> =
    let line (pages: Page list option) (input: string) =
        task {
            match pages with
            | Some pages when
                (Metrics.endOf pages).IsNone
                && Gains.ofStory pages
                   |> List.skip find.Before.Length
                   |> List.collect snd
                   |> sameAs find
                   |> List.isEmpty
                ->
                match! play pages input with
                | Ok pages, _ -> return Some pages
                | Error error, _ when Runner.leftSheets error -> return Some pages
                | Error _, _ -> return None
            | ended -> return ended
        }

    task {
        let! played = TaskSeq.ofList find.Lines |> TaskSeq.foldAsync line (Some find.Before)

        return
            played
            |> Option.map (fun pages ->
                let made = Gains.ofStory pages |> List.skip find.Before.Length

                { Find = find.Id
                  Repeat = repeat
                  Pages = made |> List.map fst
                  Gains = made |> List.collect snd })
    }

/// A line of the ranked list: a find, how often it works again, and what a play of it is worth on average.
type Ranked =
    { Find: Find
      Again: Stats.Ratio
      Worth: float }

/// The finds by what one play of them brings of the find's own kinds of gain: size times how often. A find no play of which made its pages is left out.
let ranked (finds: Find list) (replays: Replay list) : Ranked list =
    finds
    |> List.choose (fun find ->
        match replays |> List.filter (fun replay -> replay.Find = find.Id) with
        | [] -> None
        | plays ->
            let sizes = plays |> List.map (fun play -> sameAs find play.Gains |> Gains.score)

            Some
                { Find = find
                  Again = Stats.ratio (sizes |> List.filter (fun size -> size > 0.0) |> List.length) sizes.Length
                  Worth = List.average sizes })
    |> List.sortByDescending _.Worth

let rankedLines (rows: Ranked list) =
    rows
    |> List.mapi (fun place row ->
        [ $"{place + 1}. {row.Find.Trick} ({row.Find.Id}): worth {row.Worth:F2} a play, works again {Stats.format row.Again}"
          yield! row.Find.Lines |> List.map (sprintf "     %s")
          $"""     first brought {String.concat ", " row.Find.Why}""" ])
    |> List.concat

// ---------- the run's figures ----------

type Rate =
    {
        Trick: Trick
        /// Tries that explored the trick: the rate to compare from run to run, since climbing raises it on purpose.
        Explored: Stats.Ratio
        All: Stats.Ratio
        /// Tries whose only gain was a Cheap one.
        CheapOnly: int
        Best: float
    }

type Summary =
    { Explored: Stats.Ratio
      Climbed: Stats.Ratio
      CheapOnly: int
      Holes: Hole list
      ByTrick: Rate list }

let summarise (tries: Try list) : Summary =
    let rate (some: Try list) = Stats.ratio (some |> List.filter won |> List.length) some.Length

    let exploring = List.filter (fun (tried: Try) -> tried.From.IsNone)

    let cheapOnly (some: Try list) =
        some
        |> List.filter (fun tried -> not (won tried) && tried.Gains |> List.exists _.Behind.IsCheap)
        |> List.length

    { Explored = rate (exploring tries)
      Climbed = rate (tries |> List.filter _.From.IsSome)
      CheapOnly = cheapOnly tries
      Holes = tries |> List.collect holes |> List.distinct
      ByTrick =
        tricks
        |> List.map (fun trick ->
            let same = tries |> List.filter (fun tried -> tried.Trick = trick)

            { Trick = trick
              Explored = rate (exploring same)
              All = rate same
              CheapOnly = cheapOnly same
              Best = same |> List.map score |> List.fold max 0.0 }) }

let lines (summary: Summary) =
    [ $"explore tries that worked: {Stats.format summary.Explored}"
      $"climb tries that worked:   {Stats.format summary.Climbed}"
      $"tries with only a cheap gain: {summary.CheapOnly}"
      $"holes (trick and what it gained): {summary.Holes.Length}"
      for rate in summary.ByTrick do
          $"  {string rate.Trick, -13} explore {Stats.format rate.Explored}; all {Stats.format rate.All}; cheap only {rate.CheapOnly}; best {rate.Best:F2}" ]

/// Each story's holes, oldest first, read back from the tries of runs that a hunt goes on from.
let storyHoles (tries: Try list) : Hole list list =
    tries |> List.groupBy _.Story |> List.map (snd >> List.collect holes)

/// Stories in a row with no new hole before a run stops.
let private dry = 3

/// Nothing new for `dry` stories: each story's holes, oldest first.
let isDry (stories: Hole list list) =
    let earlier = stories |> List.truncate (stories.Length - dry) |> List.concat |> set

    stories.Length >= dry
    && stories |> List.skip (stories.Length - dry) |> List.concat |> List.forall earlier.Contains
