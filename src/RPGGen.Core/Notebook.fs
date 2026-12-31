namespace RPGGen.Core

/// The plotter's drafts (#30, docs/design/dm-notebook.md §3): the words of a plan, written by the model. Code checks
/// them and makes notebook entries of the ones it asked for (Notebook.merge). A module of their own, not opened: their
/// names repeat the notebook's.
[<RequireQualifiedAccess>]
module Plot =
    type Clue = { Clue: string; Where: ClueSite }

    /// Field order is the reasoning order: the truth, then the ways to it.
    type Secret = { Truth: string; Clues: Clue list }

    /// Someone's aim, or a danger. No steps and no pace (#561): nothing moves it on (#339).
    type Aim =
        { Name: string
          Owner: OwnerId
          Wants: string }

    type Scene =
        { Question: string
          Endings: string list }

    /// A whole plan: what is hidden, who wants what, then the scene the party is in.
    type Plan =
        { Secrets: Secret list
          Aims: Aim list
          Scene: Scene }

    /// Only the next scene (the usual refresh, when a scene's question has been answered).
    type NextScene = { Scene: Scene }

/// The DM's notebook in motion (#30, docs/design/dm-notebook.md). Pure and with no dice: after each page, `advance`
/// applies what the page earned; `needs` says what the plotter must write; `merge` checks its
/// drafts. Code owns every trigger and reveal; the model only writes words and answers narrow questions.
module Notebook =
    open FsToolkit.ErrorHandling

    /// Found clues that earn a secret.
    let cluesToEarn = 2

    /// The most clues a secret keeps.
    let maxClues = 3

    /// The most ways a scene may end.
    let maxEndings = 4

    /// Unearned secrets and running clocks the notebook holds at most.
    let maxOpenSecrets = 2

    let maxRunningClocks = 2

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

    /// The earned truths still to be told that the Resolver's note holds at once, the newest.
    let waitingShown = 3

    /// The longest line the notebook keeps.
    let maxLine = 240

    /// Finished entries the plotter is still shown, the newest of each kind (#164): earned secrets, and clocks that
    /// are done or stopped. Older ones stay in the notebook and leave the prompt, so the prompt does not grow with
    /// the story.
    let pastShown = 3

    /// How many secrets that lead nowhere any more the plotter is told of, in one line.
    let overShown = 6

    // ---------- Reading the notebook ----------

    let isEmpty (notebook: DmNotebook) = notebook = DmNotebook.Empty

    /// Every step was done, in a story from before #339. An aim with no steps (#561) is never done.
    let isDone (clock: ProgressClock) = not clock.Steps.IsEmpty && clock.Filled >= clock.Steps.Length

    let running (clock: ProgressClock) = not clock.Stopped && not (isDone clock)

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

    let private newest (count: int) (entries: 'entry list) = entries |> List.skip (max 0 (entries.Length - count))

    /// The truths earned that no page has told yet (#507), the newest `waitingShown`, the newest last. The truth of a
    /// story's beat waits while another story is served, and no longer than its beat is ahead. What the lore holds was told:
    /// stories from before #507 have no `ToldOn`.
    let waiting (world: World) =
        let spent = World.spentLeads world

        let isInLore (truth: string) =
            not world.Lore.IsEmpty && world.Lore |> List.exists (Copies.givesAway world truth)

        world.Notebook.Secrets
        |> List.filter (fun secret ->
            earned secret
            && secret.ToldOn.IsNone
            && not (spent.Contains secret.Truth)
            // Learned over there, not days off (#365).
            && not (World.isAbroad world && World.storyOf world secret.Truth = Some None)
            && (world.Sides.IsEmpty || World.storyOf world secret.Truth |> Option.forall ((=) world.Serving))
            && not (isInLore secret.Truth))
        |> List.sortBy _.EarnedOn
        |> newest waitingShown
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

    /// The secrets not yet earned and not parked (`World.parked`), in the notebook's order.
    let openSecrets (parked: Set<string>) (notebook: DmNotebook) =
        notebook.Secrets
        |> List.filter (fun secret -> not (earned secret) && not (parked.Contains secret.Truth))

    /// The last `pastShown` secrets the party earned, the newest last.
    let pastSecrets (notebook: DmNotebook) =
        notebook.Secrets |> List.filter earned |> List.sortBy _.EarnedOn |> newest pastShown

    /// The last `overShown` secrets that the party never earned and that lead nowhere any more (`over`: `World.overLeads`), in the
    /// notebook's order. No page tells of them, but the plotter would write them again.
    let overSecrets (over: Set<string>) (notebook: DmNotebook) =
        notebook.Secrets
        |> List.filter (fun secret -> not (earned secret) && over.Contains secret.Truth)
        |> newest overShown

    /// The last `pastShown` clocks that are done or stopped, in the notebook's order (the order they were written).
    let pastClocks (notebook: DmNotebook) = notebook.Clocks |> List.filter (running >> not) |> newest pastShown

    /// The running clocks, by their place in the notebook.
    let runningClocks (notebook: DmNotebook) = notebook.Clocks |> List.indexed |> List.filter (snd >> running)

    // ---------- The side questions' answers ----------

    /// The threshold of the scene, clue and job questions.
    let threshold = 0.8

    /// The scene is answered, or the clue found: YES in every order, by at least `threshold` (normalised over YES and NO,
    /// which must hold at least half the mass). Any missing odds mean no (nothing changes).
    let yes (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds

    /// What the page just written did, as far as the side questions could tell.
    type Answers =
        { SceneAnswered: bool
          Found: ClueRef list }

    let noAnswers = { SceneAnswered = false; Found = [] }

    // ---------- After a page ----------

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

    /// The notebook after the last of `pages` (a turn page), given what the side questions answered about it.
    /// - Found clues are marked; a secret with enough found clues is earned. A stranded secret's unfound clues can
    ///   turn up anywhere from now on (`stranded`).
    /// - A clock whose owner is dead stops. Nothing else moves one (#339): no count of pages, no stall.
    /// - An agenda is kept only while its owner has a running clock (#164).
    /// - An answered scene is closed, and so is one from another land than the party is in now (#365).
    /// The pending notes are replaced, but wait through a journey's page (#348): code writes it, so no Resolver read them. After a round page nothing moves: a fight is not judged, and the notes wait.
    let advance (pages: Page list) (answers: Answers) : DmNotebook =
        let world = Evolve.ofPages pages
        let notebook = world.Notebook

        match List.tryLast pages with
        | None -> notebook
        | Some page when page.Round.IsSome || page.Number = 0 -> notebook
        | Some page ->
            let marked = notebook |> resite (stranded pages) |> markFound page.Number answers.Found

            let clocks =
                marked.Clocks
                |> List.map (fun clock ->
                    match clock.Owner with
                    | Some owner when running clock && not (alive world owner) -> { clock with Stopped = true }
                    | _ -> clock)

            // What a scene of the land they left asked is not answered in this one.
            let isBehind (scene: Scene) =
                world.Regions.Length > 1
                && (Evolve.ofPages (List.truncate (scene.Began + 1) pages)).Land <> world.Land

            let scene, over =
                match marked.Scene with
                | Some scene when answers.SceneAnswered || isBehind scene -> None, [ SceneOver scene.Question ]
                | scene -> scene, []

            let planning (owner: CharacterId) =
                clocks |> List.exists (fun clock -> running clock && clock.Owner = Some owner)

            let unread = if page.Events |> List.exists _.IsRoadTaken then marked.Pending else []

            { marked with
                Clocks = clocks
                Agendas = marked.Agendas |> Map.filter (fun owner _ -> planning owner)
                Scene = scene
                Pending = unread @ over |> List.distinct }

    // ---------- The plotter ----------

    /// These truths were told on page `number` (#507): they wait no more.
    /// The party has this truth from page `number` on, whether or not a clue was found (#469: an event's lead).
    let earn (number: int) (truth: string) (notebook: DmNotebook) =
        let had = notebook.Secrets |> List.exists (fun secret -> secret.Truth = truth)

        { notebook with
            Secrets =
                if had then
                    notebook.Secrets
                    |> List.map (fun secret ->
                        if secret.Truth = truth && secret.EarnedOn.IsNone then
                            { secret with EarnedOn = Some number }
                        else
                            secret)
                else
                    notebook.Secrets
                    @ [ { Truth = truth
                          Clues = []
                          EarnedOn = Some number
                          ToldOn = None } ] }

    let told (number: int) (truths: string list) (notebook: DmNotebook) =
        { notebook with
            Secrets =
                notebook.Secrets
                |> List.map (fun secret ->
                    if secret.ToldOn.IsNone && List.contains secret.Truth truths then
                        { secret with ToldOn = Some number }
                    else
                        secret) }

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

    /// One line, trimmed, however long.
    let oneLine (text: string) =
        System.String.Join(" ", text.Split([| ' '; '\t'; '\r'; '\n' |], System.StringSplitOptions.RemoveEmptyEntries))

    /// One line, trimmed, at most `maxLine` characters.
    let tidy (text: string) =
        let line = oneLine text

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
                  EarnedOn = None
                  ToldOn = None }

    /// The word for a clock that is nobody's plan.
    let nobody = "nobody"

    /// A drafted owner, if they are a living non-player.
    let private ownerOf (world: World) (OwnerId owner) =
        Some(CharacterId owner)
        |> Option.filter (fun id -> owner <> nobody && isNonPlayer world id && alive world id)

    let private clockOf (world: World) (draft: Plot.Aim) : (ProgressClock * string) option =
        match tidy draft.Name with
        | "" -> None
        | name ->
            Some(
                { Name = name
                  Owner = ownerOf world draft.Owner
                  Steps = []
                  Filled = 0
                  Stopped = false },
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
                plan.Aims |> List.choose (clockOf world) |> List.truncate (max 0 room)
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
