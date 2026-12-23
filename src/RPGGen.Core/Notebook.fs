namespace RPGGen.Core

/// The plotter's drafts (#30, docs/design/dm-notebook.md §3): the words of a plan, written by the model. Code checks
/// them and makes notebook entries of the ones it asked for (Notebook.merge). A module of their own, not opened: their
/// names repeat the notebook's.
[<RequireQualifiedAccess>]
module Plot =
    type Clue = { Clue: string; Where: ClueSite }

    /// Field order is the reasoning order: the truth, then the ways to it.
    type Secret = { Truth: string; Clues: Clue list }

    /// Someone's plan (or a danger) as a countdown: what they want, then the steps in order, the outcome last.
    type Clock =
        { Name: string
          Owner: OwnerId
          Wants: string
          Steps: string list
          Comes: Arrival
          Pace: ClockPace }

    type Scene =
        { Question: string
          Endings: string list }

    /// A whole plan: what is hidden, what is in motion, then the scene the party is in.
    type Plan =
        { Secrets: Secret list
          Clocks: Clock list
          Scene: Scene }

    /// Only the next scene (the usual refresh, when a scene's question has been answered).
    type NextScene = { Scene: Scene }

/// The DM's notebook in motion (#30, docs/design/dm-notebook.md). Pure and with no dice: after each page, `advance`
/// applies what the page earned and ticks the clocks; `needs` says what the plotter must write; `merge` checks its
/// drafts. Code owns every tick, trigger and reveal; the model only writes words and answers narrow questions.
module Notebook =
    open FsToolkit.ErrorHandling

    /// Found clues that earn a secret.
    let cluesToEarn = 2

    /// The most clues a secret keeps.
    let maxClues = 3

    /// The fewest and most steps a clock may have.
    let minSteps = 2

    let maxSteps = 6

    /// The most ways a scene may end.
    let maxEndings = 4

    /// Unearned secrets and running clocks the notebook holds at most.
    let maxOpenSecrets = 2

    let maxRunningClocks = 2

    /// Stuck turn pages in a row (Pacing.stuckRun) that call for a complication: one short of a stall (#122), so the
    /// nudge comes before the metric counts one. Once for each run of stuck pages (#164): the pages that stay stuck
    /// after it get no second one.
    let nudgeAfter = Pacing.stallLength - 1

    /// Turn pages after which a scene has run long.
    let sceneLong = 6

    /// Turn pages in a row with none of a secret's unfound clues on offer, after which those clues can turn up
    /// anywhere (#163): a clue at a place the party never goes back to must not hold the secret, and every secret
    /// after it, for the rest of the story.
    let strandedAfter = 6

    /// Pages after a clue is found on which its secret offers no other (12 Dec). With one clue of a secret on offer
    /// at a time, a secret takes at least three pages to earn: on the passive set 14 of 21 earned secrets came
    /// within two pages of being written, 10 of them with two clues found on one page (DECISIONS 12 Dec).
    let clueRest = 1

    /// Pages for which an earned truth stays in the Resolver's note.
    let earnedShown = 3

    /// The longest line the notebook keeps.
    let maxLine = 240

    /// Finished entries the plotter is still shown, the newest of each kind (#164): earned secrets, and clocks that
    /// are done or stopped. Older ones stay in the notebook and leave the prompt, so the prompt does not grow with
    /// the story.
    let pastShown = 3

    let pagesPerStep (pace: ClockPace) =
        match pace with
        | ClockPace.Fast -> 2
        | ClockPace.Steady -> 3
        | ClockPace.Slow -> 5

    // ---------- Reading the notebook ----------

    let isEmpty (notebook: DmNotebook) = notebook = DmNotebook.Empty

    let running (clock: ProgressClock) = not clock.Stopped && clock.Filled < clock.Steps.Length

    let earned (secret: Secret) = secret.EarnedOn.IsSome

    let private alive (world: World) (id: CharacterId) =
        World.tryCharacter id world |> Option.exists (fun character -> character.Life <> Dead)

    let private isNonPlayer (world: World) (id: CharacterId) =
        World.tryCharacter id world |> Option.exists (fun character -> character.Kind = NonPlayer)

    /// The holder outside every container around a thing (a letter in a box in a pack: whoever carries the pack).
    /// None when the chain is broken or loops, which the invariants forbid.
    [<TailCall>]
    let rec private outermost (world: World) (seen: Set<ItemId>) (holder: Holder) =
        match holder with
        | InContainer box ->
            match World.tryItem box world with
            | Some container when not (seen.Contains box) -> outermost world (seen.Add box) container.Holder
            | _ -> None
        | outside -> Some outside

    /// The party can come upon the clue now: they stand at its place, its person is with them, its thing is here or
    /// carried, in a container or not (#163). A clue whose person has died or whose thing is destroyed or lost can
    /// turn up anywhere, so no secret is lost.
    let reachable (world: World) (site: ClueSite) =
        match site with
        | Anywhere _ -> true
        | AtPlace place -> place = world.PartyLocation || not (world.Locations.ContainsKey place)
        | WithPerson person ->
            match World.tryCharacter person world with
            | Some character -> character.Life = Dead || character.Location = world.PartyLocation
            | None -> true
        | OnThing thing ->
            match World.tryItem thing world with
            | None -> true
            | Some item when item.Tags.Contains "destroyed" -> true
            | Some item ->
                match outermost world Set.empty item.Holder with
                | Some(InLocation place) -> place = world.PartyLocation
                | Some(HeldBy holder) ->
                    World.tryCharacter holder world |> Option.exists (fun who -> who.Location = world.PartyLocation)
                | Some(InContainer _)
                | None -> true

    /// A clue by its place in the notebook.
    type ClueRef = { Secret: int; Clue: int }

    /// The clues on offer on page `number` (the page being written; `world` is the state before it): for each secret
    /// not yet earned, the first of its clues that is not yet found and is reachable now. One at a time, and none
    /// while the secret rests after a find (`clueRest`), so a secret is earned over several pages. None of a parked secret
    /// (`World.parked`).
    let cluesOnOffer (world: World) (number: int) : (ClueRef * Clue) list =
        let parked = World.parked world

        [ for secretIndex, secret in List.indexed world.Notebook.Secrets do
              let resting =
                  secret.Clues
                  |> List.exists (fun clue -> clue.FoundOn |> Option.exists (fun found -> number - found <= clueRest))

              if not (earned secret) && not (parked.Contains secret.Truth) && not resting then
                  yield!
                      secret.Clues
                      |> List.indexed
                      |> List.filter (fun (_, clue) -> clue.FoundOn.IsNone && reachable world clue.Site)
                      |> List.truncate 1
                      |> List.map (fun (clueIndex, clue) ->
                          { Secret = secretIndex
                            Clue = clueIndex },
                          clue) ]

    /// Truths earned that may now be told on the page after `pages` (`world`: before it), each for `earnedShown` pages.
    /// The truth of a story's beat is told only while that story is served, and only those pages count.
    let recentlyEarned (world: World) (pages: Page list) =
        // Whose note each page had: the story served after the page before it.
        let served = if world.Sides.IsEmpty then [] else Pacing.worldsOf pages |> List.map _.Serving

        world.Notebook.Secrets
        |> List.filter (fun secret ->
            match secret.EarnedOn, (if served.IsEmpty then None else World.storyOf world secret.Truth) with
            | None, _ -> false
            | Some earned, None -> pages.Length - earned <= earnedShown
            | Some earned, Some story ->
                world.Serving = story
                && served |> List.skip earned |> List.filter ((=) story) |> List.length <= earnedShown)
        |> List.map _.Truth

    /// What each living non-player with the party wants.
    let agendasHere (world: World) =
        World.present world
        |> List.filter (fun character -> character.Kind = NonPlayer && character.Life <> Dead)
        |> List.choose (fun character ->
            world.Notebook.Agendas.TryFind character.Id |> Option.map (fun wants -> character, wants))

    /// Turn pages played since the scene was written.
    let sceneAge (pages: Page list) (scene: Scene) =
        pages |> List.filter (fun page -> page.Number > scene.Began && page.Round.IsNone) |> List.length

    let private newest (count: int) (entries: 'entry list) = entries |> List.skip (max 0 (entries.Length - count))

    /// The secrets not yet earned and not parked (`World.parked`), in the notebook's order.
    let openSecrets (parked: Set<string>) (notebook: DmNotebook) =
        notebook.Secrets
        |> List.filter (fun secret -> not (earned secret) && not (parked.Contains secret.Truth))

    /// The last `pastShown` secrets the party earned, the newest last.
    let pastSecrets (notebook: DmNotebook) =
        notebook.Secrets |> List.filter earned |> List.sortBy _.EarnedOn |> newest pastShown

    /// The last `pastShown` clocks that are done or stopped, in the notebook's order (the order they were written).
    let pastClocks (notebook: DmNotebook) = notebook.Clocks |> List.filter (running >> not) |> newest pastShown

    /// The running clocks, by their place in the notebook.
    let runningClocks (notebook: DmNotebook) = notebook.Clocks |> List.indexed |> List.filter (snd >> running)

    // ---------- The side questions' answers ----------

    /// The scene and clue questions' threshold.
    let private threshold = 0.8

    /// The hinder question's own threshold (spike, 12 Dec, DECISIONS): at 0.8 it took 2 of 7 pages that set no plan
    /// back for a YES (YES shares 0.93 and 0.94); at 0.95 none, with the same 3 of 5 true ones accepted.
    let private hinderThreshold = 0.95

    /// YES in every order, by at least `atLeast` (normalised over YES and NO, which must hold at least half the
    /// mass). Any missing odds mean no (nothing changes).
    let private yesAt (atLeast: float) = Odds.allAtLeast atLeast [ "YES"; "NO" ] "YES"

    /// The scene is answered, or the clue found: YES at `threshold`.
    let yes (odds: Map<string, float> option list) = yesAt threshold odds

    /// The plan is set back: YES at `hinderThreshold`.
    let hindered (odds: Map<string, float> option list) = yesAt hinderThreshold odds

    /// What the page just written did, as far as the side questions could tell.
    type Answers =
        {
            SceneAnswered: bool
            Found: ClueRef list
            /// Running clocks (by index) whose plan the party set back.
            Hindered: int list
        }

    let noAnswers =
        { SceneAnswered = false
          Found = []
          Hindered = [] }

    // ---------- After a page ----------

    let private longRest (page: Page) =
        page.Actions
        |> List.exists (fun action ->
            match action.Kind with
            | TakeRest LongRest -> true
            | _ -> false)

    let private markFound (number: int) (found: ClueRef list) (notebook: DmNotebook) =
        let secrets =
            notebook.Secrets
            |> List.mapi (fun secretIndex secret ->
                let clues =
                    secret.Clues
                    |> List.mapi (fun clueIndex clue ->
                        let hit =
                            found
                            |> List.contains
                                { Secret = secretIndex
                                  Clue = clueIndex }

                        if hit && clue.FoundOn.IsNone then { clue with FoundOn = Some number } else clue)

                let foundCount = clues |> List.filter _.FoundOn.IsSome |> List.length

                { secret with
                    Clues = clues
                    EarnedOn =
                        match secret.EarnedOn with
                        | Some page -> Some page
                        | None when foundCount >= min cluesToEarn clues.Length && foundCount > 0 -> Some number
                        | None -> None })

        { notebook with Secrets = secrets }

    /// The secrets (by their place in the notebook) that are stranded after the last of `pages`: not earned, and none
    /// of their unfound clues was on offer on any of the last `strandedAfter` turn pages, nor is one now. A secret
    /// written fewer turn pages ago than that is never stranded, nor is a parked one; pages on which it was parked do not
    /// count.
    let stranded (pages: Page list) : int list =
        let worlds = Pacing.worldsOf pages

        // What the Resolver was shown on each turn page: the world after the page before it.
        let shown =
            pages
            |> List.indexed
            |> List.filter (fun (index, page) -> index > 0 && page.Round.IsNone)
            |> List.map (fun (index, _) -> worlds[index - 1], World.parked worlds[index - 1])
            |> List.rev

        match List.tryLast worlds with
        | Some now ->
            let parkedNow = World.parked now

            let watched (secret: Secret) =
                shown
                |> List.filter (fun (_, parked) -> not (parked.Contains secret.Truth))
                |> List.truncate strandedAfter
                |> List.map fst

            let outOfReach (index: int) (secret: Secret) (world: World) =
                match List.tryItem index world.Notebook.Secrets with
                | Some past when past.Truth = secret.Truth ->
                    past.Clues |> List.forall (fun clue -> clue.FoundOn.IsSome || not (reachable world clue.Site))
                | _ -> false

            now.Notebook.Secrets
            |> List.indexed
            |> List.filter (fun (index, secret) ->
                not (earned secret)
                && not (parkedNow.Contains secret.Truth)
                && outOfReach index secret now
                && (let before = watched secret
                    before.Length = strandedAfter && before |> List.forall (outOfReach index secret)))
            |> List.map fst
        | _ -> []

    /// A stranded secret's unfound clues, moved to where the party is: anywhere.
    let private resite (lost: int list) (notebook: DmNotebook) =
        let secrets =
            notebook.Secrets
            |> List.mapi (fun index secret ->
                if List.contains index lost then
                    { secret with
                        Clues =
                            secret.Clues
                            |> List.map (fun clue ->
                                if clue.FoundOn.IsSome then clue else { clue with Site = Anywhere "" }) }
                else
                    secret)

        { notebook with Secrets = secrets }

    /// The running clock nearest its end (the largest share filled; the first of equals), `paused` ones left out.
    let private fullest (paused: ProgressClock -> bool) (clocks: ProgressClock list) =
        clocks
        |> List.indexed
        |> List.filter (fun (_, clock) -> running clock && not (paused clock))
        |> List.sortByDescending (fun (_, clock) -> float clock.Filled / float clock.Steps.Length)
        |> List.tryHead
        |> Option.map fst

    /// One step of a clock: the note it makes and the clock after.
    let private tick (clock: ProgressClock) =
        clock.Steps[clock.Filled],
        { clock with
            Filled = clock.Filled + 1
            Waited = 0 }

    /// The notebook after the last of `pages` (a turn page), given what the side questions answered about it.
    /// - Found clues are marked; a secret with enough found clues is earned. A stranded secret's unfound clues can
    ///   turn up anywhere from now on (`stranded`).
    /// - A clock whose owner is dead stops. A hindered clock starts its wait again. Any other running clock waits one
    ///   more page, and ticks when it has waited `Every` pages or the party took a long rest.
    /// - On the page that makes `nudgeAfter` stuck pages in a row, the fullest running clock ticks now, as a
    ///   complication. Later stuck pages of the same run bring no other (#164).
    /// - In a safe place (#211 §7) no clock ticks or waits, a long rest there included, and no nudge comes.
    /// - While a side quest is served, the main front's clock stands still the same way (#227, `World.waitingFront`).
    /// - An agenda is kept only while its owner has a running clock (#164).
    /// - An answered scene is closed.
    /// The pending notes are replaced. After a round page nothing moves: a fight is not judged, and the notes wait.
    let advance (pages: Page list) (answers: Answers) : DmNotebook =
        let world = Evolve.ofPages pages
        let notebook = world.Notebook

        match List.tryLast pages with
        | None -> notebook
        | Some page when page.Round.IsSome || page.Number = 0 -> notebook
        | Some page ->
            let marked = notebook |> resite (stranded pages) |> markFound page.Number answers.Found
            let rested = longRest page

            let stopped =
                marked.Clocks
                |> List.map (fun clock ->
                    match clock.Owner with
                    | Some owner when running clock && not (alive world owner) -> { clock with Stopped = true }
                    | _ -> clock)

            // In a safe place (#211 §7: a town, an inn, a camp) nothing presses the party: no clock ticks or waits,
            // and no stall nudge comes.
            let safe = world.Judged.TryFind world.PartyLocation = Some true

            let waiting = World.waitingFront world
            let paused (clock: ProgressClock) = Some clock.Name = waiting

            let nudged =
                if not safe && Pacing.stuckRun pages = nudgeAfter then Some(fullest paused stopped) else None

            let clocks, notes =
                stopped
                |> List.mapi (fun index clock ->
                    if not (running clock) || safe || paused clock then
                        clock, None
                    elif nudged = Some(Some index) then
                        let step, after = tick clock
                        after, Some(Complication(Some step))
                    elif List.contains index answers.Hindered then
                        { clock with Waited = 0 }, None
                    elif rested || clock.Waited + 1 >= clock.Every then
                        let step, after = tick clock
                        after, Some(Meanwhile step)
                    else
                        { clock with Waited = clock.Waited + 1 }, None)
                |> List.unzip

            let complication = if nudged = Some None then [ Complication None ] else []

            let scene, over =
                match marked.Scene with
                | Some scene when answers.SceneAnswered -> None, [ SceneOver scene.Question ]
                | scene -> scene, []

            let planning (owner: CharacterId) =
                clocks |> List.exists (fun clock -> running clock && clock.Owner = Some owner)

            { marked with
                Clocks = clocks
                Agendas = marked.Agendas |> Map.filter (fun owner _ -> planning owner)
                Scene = scene
                Pending = over @ complication @ List.choose id notes }

    // ---------- The plotter ----------

    /// What the notebook lacks.
    type Needs =
        { Scene: bool
          Secret: bool
          Clock: bool }

        member needs.Any = needs.Scene || needs.Secret || needs.Clock

    let needs (parked: Set<string>) (notebook: DmNotebook) : Needs =
        { Scene = notebook.Scene.IsNone
          Secret = (openSecrets parked notebook).IsEmpty
          Clock = notebook.Clocks |> List.forall (running >> not) }

    /// One line, trimmed, at most `maxLine` characters.
    let tidy (text: string) =
        let line =
            System.String.Join(
                " ",
                text.Split([| ' '; '\t'; '\r'; '\n' |], System.StringSplitOptions.RemoveEmptyEntries)
            )

        if line.Length <= maxLine then line else line.Substring(0, maxLine).TrimEnd()

    let private tidyAll (lines: string list) = lines |> List.map tidy |> List.filter ((<>) "")

    /// A drafted clue's site, if code can use it: a known place, a living non-player, a thing that still exists.
    let private usableSite (world: World) (site: ClueSite) =
        match site with
        | Anywhere how -> Some(Anywhere(tidy how))
        | AtPlace place when world.Locations.ContainsKey place -> Some site
        | WithPerson person when isNonPlayer world person && alive world person -> Some site
        | OnThing thing when
            World.tryItem thing world |> Option.exists (fun item -> not (item.Tags.Contains "destroyed"))
            ->
            Some site
        | _ -> None

    let private secretOf (world: World) (draft: Plot.Secret) : Secret option =
        let clues =
            draft.Clues
            |> List.choose (fun clue ->
                match tidy clue.Clue, usableSite world clue.Where with
                | "", _
                | _, None -> None
                | text, Some site ->
                    Some
                        { Text = text
                          Site = site
                          FoundOn = None })
            |> List.truncate maxClues

        match tidy draft.Truth with
        | "" -> None
        | _ when clues.Length < cluesToEarn -> None
        | truth ->
            Some
                { Truth = truth
                  Clues = clues
                  EarnedOn = None }

    /// The word for a clock that is nobody's plan.
    let nobody = "nobody"

    /// A drafted owner, if they are a living non-player.
    let private ownerOf (world: World) (OwnerId owner) =
        Some(CharacterId owner)
        |> Option.filter (fun id -> owner <> nobody && isNonPlayer world id && alive world id)

    /// Who the draft says comes, if code can use it: a living non-player, or a new foe with a name.
    let private arrivalOf (world: World) (comes: Arrival) =
        match comes with
        | Arrival.Someone who when isNonPlayer world who && alive world who -> Some comes
        | Arrival.NewFoe foe when tidy foe.Name <> "" ->
            Some(
                Arrival.NewFoe
                    { foe with
                        Name = tidy foe.Name
                        Look = tidy foe.Look }
            )
        | Arrival.Nobody _ -> Some comes
        | Arrival.Someone _
        | Arrival.NewFoe _ -> None

    let private clockOf (world: World) (draft: Plot.Clock) : (ProgressClock * string) option =
        let steps = tidyAll draft.Steps |> List.truncate maxSteps

        match tidy draft.Name with
        | "" -> None
        | _ when steps.Length < minSteps -> None
        | name ->
            Some(
                { Name = name
                  Owner = ownerOf world draft.Owner
                  Steps = steps
                  Filled = 0
                  Every = pagesPerStep draft.Pace
                  Waited = 0
                  Stopped = false
                  Comes = arrivalOf world draft.Comes },
                tidy draft.Wants
            )

    let private sceneOf (number: int) (draft: Plot.Scene) : Scene option =
        match tidy draft.Question with
        | "" -> None
        | question ->
            Some
                { Question = question
                  Endings = tidyAll draft.Endings |> List.truncate maxEndings
                  Began = number }

    /// A question's words: its letters and digits in lower case, and everything else a break between words. Two
    /// questions with the same words are the same question, whatever their case and marks.
    let private wordsOf (question: string) =
        let spaced =
            question.ToLowerInvariant()
            |> String.map (fun letter -> if System.Char.IsLetterOrDigit letter then letter else ' ')

        spaced.Split([| ' ' |], System.StringSplitOptions.RemoveEmptyEntries) |> Array.toList

    /// Every scene question that the story has closed, the newest first (#201): the one that this step has just
    /// closed (in `notebook`, as `advance` left it) and the ones that earlier steps closed. Nothing new is stored:
    /// each page's `Plotted` holds the note of a scene that the step after it closed, so the pages are the record.
    let closedQuestions (pages: Page list) (notebook: DmNotebook) : string list =
        let over (pending: DmNote list) =
            pending
            |> List.choose (fun note ->
                match note with
                | SceneOver question -> Some question
                | Meanwhile _
                | Complication _ -> None)

        let earlier =
            pages
            |> List.rev
            |> List.collect (fun page ->
                page.Plotted |> Option.map (fun plotted -> over plotted.Pending) |> Option.defaultValue [])

        over notebook.Pending @ earlier |> List.distinct

    /// The drafted scene asks a closed question again (#201: the plotter did so in 17 of 152 drafts, and the
    /// Resolver then played the finished event a second time).
    let private closedAgain (closed: string list) (scene: Scene) =
        closed |> List.exists (fun question -> wordsOf question = wordsOf scene.Question)

    /// The notebook with the plan's drafts that `wanted` asks for and that pass code's checks, written after page
    /// `number`. Anything not asked for is dropped: the plotter never rewrites what is still in play. A drafted scene
    /// that repeats one of the story's `closed` questions (`closedQuestions`) is dropped too: no scene until a later
    /// step drafts another.
    let merge
        (world: World)
        (number: int)
        (wanted: Needs)
        (closed: string list)
        (plan: Plot.Plan)
        (notebook: DmNotebook)
        : DmNotebook =
        let secrets =
            if wanted.Secret then
                let room = maxOpenSecrets - (openSecrets (World.parked world) notebook).Length
                plan.Secrets |> List.choose (secretOf world) |> List.truncate (max 0 room)
            else
                []

        let clocks =
            if wanted.Clock then
                let room = maxRunningClocks - (notebook.Clocks |> List.filter running |> List.length)
                plan.Clocks |> List.choose (clockOf world) |> List.truncate (max 0 room)
            else
                []

        let agendas =
            clocks
            |> List.fold
                (fun (agendas: Map<CharacterId, string>) (clock, wants) ->
                    match clock.Owner with
                    | Some owner when wants <> "" -> agendas.Add(owner, wants)
                    | _ -> agendas)
                notebook.Agendas

        { notebook with
            Secrets = notebook.Secrets @ secrets
            Clocks = notebook.Clocks @ List.map fst clocks
            Agendas = agendas
            Scene =
                if wanted.Scene then
                    sceneOf number plan.Scene
                    |> Option.filter (closedAgain closed >> not)
                    |> Option.orElse notebook.Scene
                else
                    notebook.Scene }
