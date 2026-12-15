namespace RPGGen.Core

/// The plotter's drafts (#30, docs/design/dm-notebook.md §3): the words of a plan, written by the model. Code checks
/// them and makes notebook entries of the ones it asked for (Notebook.merge). A module of their own, not opened: their
/// names repeat the notebook's.
[<RequireQualifiedAccess>]
module Plot =
    /// How fast a clock moves: turn pages per step (Notebook.pagesPerStep).
    type Pace =
        | Fast
        | Steady
        | Slow

    type Clue = { Clue: string; Where: ClueSite }

    /// Field order is the reasoning order: the truth, then the ways to it.
    type Secret = { Truth: string; Clues: Clue list }

    /// Someone's plan (or a danger) as a countdown: what they want, then the steps in order, the outcome last.
    type Clock =
        { Name: string
          Owner: OwnerId
          Wants: string
          Steps: string list
          Pace: Pace }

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

    let pagesPerStep (pace: Plot.Pace) =
        match pace with
        | Plot.Fast -> 2
        | Plot.Steady -> 3
        | Plot.Slow -> 5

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
    /// while the secret rests after a find (`clueRest`), so a secret is earned over several pages.
    let cluesOnOffer (world: World) (number: int) : (ClueRef * Clue) list =
        [ for secretIndex, secret in List.indexed world.Notebook.Secrets do
              let resting =
                  secret.Clues
                  |> List.exists (fun clue -> clue.FoundOn |> Option.exists (fun found -> number - found <= clueRest))

              if not (earned secret) && not resting then
                  yield!
                      secret.Clues
                      |> List.indexed
                      |> List.filter (fun (_, clue) -> clue.FoundOn.IsNone && reachable world clue.Site)
                      |> List.truncate 1
                      |> List.map (fun (clueIndex, clue) ->
                          { Secret = secretIndex
                            Clue = clueIndex },
                          clue) ]

    /// Truths earned in the last `earnedShown` pages before page `number`: they may now be told.
    let recentlyEarned (number: int) (notebook: DmNotebook) =
        notebook.Secrets
        |> List.filter (fun secret -> secret.EarnedOn |> Option.exists (fun page -> number - page <= earnedShown))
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

    /// The secrets not yet earned, in the notebook's order.
    let openSecrets (notebook: DmNotebook) = notebook.Secrets |> List.filter (earned >> not)

    /// The last `pastShown` secrets the party earned, the newest last.
    let pastSecrets (notebook: DmNotebook) =
        notebook.Secrets |> List.filter earned |> List.sortBy _.EarnedOn |> newest pastShown

    /// The last `pastShown` clocks that are done or stopped, in the notebook's order (the order they were written).
    let pastClocks (notebook: DmNotebook) = notebook.Clocks |> List.filter (running >> not) |> newest pastShown

    /// The running clocks, by their place in the notebook.
    let runningClocks (notebook: DmNotebook) = notebook.Clocks |> List.indexed |> List.filter (snd >> running)

    // ---------- The side questions' answers ----------

    /// The scene and clue questions' threshold.
    let threshold = 0.8

    /// The hinder question's own threshold (spike, 12 Dec, DECISIONS): at 0.8 it took 2 of 7 pages that set no plan
    /// back for a YES (YES shares 0.93 and 0.94); at 0.95 none, with the same 3 of 5 true ones accepted.
    let hinderThreshold = 0.95

    /// YES in every order, by at least `atLeast` (normalised over YES and NO, which must hold at least half the
    /// mass). Any missing odds mean no (nothing changes).
    let yesAt (atLeast: float) (odds: Map<string, float> option list) =
        let yesShare (answers: Map<string, float>) =
            let get answer = answers.TryFind answer |> Option.defaultValue 0.0
            let mass = get "YES" + get "NO"
            if mass < 0.5 then None else Some(get "YES" / mass)

        match odds |> List.map (Option.bind yesShare) |> List.sequenceOptionM with
        | Some(_ :: _ as shares) -> shares |> List.forall (fun share -> share >= atLeast)
        | _ -> false

    /// The scene is answered, or the clue found: YES at `threshold`.
    let yes (odds: Map<string, float> option list) = yesAt threshold odds

    /// The stale question's threshold (#201; spikes/phase6/notebook_stale_scene_20261215.txt: the same result from
    /// 0.5 to 0.95 on the tune half, so the scene check's value is kept).
    let staleThreshold = 0.8

    /// A drafted scene question is stale (the page it was drafted after already settled it): YES at
    /// `staleThreshold`.
    let stale (odds: Map<string, float> option list) = yesAt staleThreshold odds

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

    // ---------- What a failed roll costs (fail forward) ----------

    /// The complication the stall nudge left for the next page, when it is a clock's step.
    let private pendingComplication (notebook: DmNotebook) =
        notebook.Pending
        |> List.tryPick (fun note ->
            match note with
            | Complication(Some step) -> Some step
            | _ -> None)

    /// A cost may fill the clock's next step: the clock runs, and the step is not its last. A clock's last step is its
    /// outcome, and that comes by time or by a stall, never as the price of one roll.
    let private costMayFill (clock: ProgressClock) = running clock && clock.Filled < clock.Steps.Length - 1

    /// The step after the last page moved the clock: its newest filled step is among the pending notes.
    let private justMoved (notebook: DmNotebook) (clock: ProgressClock) =
        clock.Filled > 0
        && notebook.Pending
           |> List.exists (fun note ->
               match note with
               | Meanwhile step
               | Complication(Some step) -> step = clock.Steps[clock.Filled - 1]
               | Complication None
               | SceneOver _ -> false)

    /// The clock a failed roll may move on the next page (#30 round 3), by its place in the notebook: one that runs,
    /// has more than one step left, and was not moved by the step after the last page (two steps of one clock on one
    /// page are too many). Of several, the one with the most steps left, the first of equals: the cost brings no
    /// clock's end near faster than it must.
    let costClock (notebook: DmNotebook) : int option =
        notebook.Clocks
        |> List.indexed
        |> List.filter (fun (_, clock) -> costMayFill clock && not (justMoved notebook clock))
        |> List.sortByDescending (fun (_, clock) -> clock.Steps.Length - clock.Filled)
        |> List.tryHead
        |> Option.map fst

    /// The words of the step a cost names, in `notebook` as it stood before the page; None for a cost that names no
    /// step.
    let costStep (notebook: DmNotebook) (cost: FailCost) : string option =
        match cost with
        | ClockStep index ->
            List.tryItem index notebook.Clocks
            |> Option.filter costMayFill
            |> Option.map (fun clock -> clock.Steps[clock.Filled])
        | PendingStep -> pendingComplication notebook
        | WorsePosition
        | LostGear -> None

    /// A gear cost comes only when none of this many costs before it was one (#30 round 4): in a story of 15 pages
    /// that is two at most. Round 3 took a thing on every third failed roll, about four a story.
    let gearGap = 6

    /// A condition is not asked for again while one of this many cost pages before gave it (#30 round 4).
    let conditionGap = 3

    /// The pages that recorded a cost, oldest first.
    let private costPages (pages: Page list) = pages |> List.filter _.Cost.IsSome

    /// The party members who failed a check or lost a contest among `rolls`, in roll order.
    let private failers (world: World) (rolls: RollResult list) =
        rolls
        |> List.choose (fun roll ->
            match roll with
            | Checked(actor, _, _, _, false)
            | Contested(actor, _, _, _, false) when List.contains actor world.Party -> Some actor
            | _ -> None)
        |> List.distinct

    /// The things a gear cost may take on the page after `pages` (#30 round 4), three at most: plain gear in a party
    /// member's own hands, never a weapon, armour or treasure (a fight needs the first two), and never a thing that
    /// a cost page already dropped, marked or destroyed, so that no thing is taken twice. Those of whoever failed
    /// come first. Code names them, and the note offers no other.
    let costItems (world: World) (pages: Page list) (rolls: RollResult list) : Item list =
        let taken =
            costPages pages
            |> List.collect _.Events
            |> List.choose (fun event ->
                match event with
                | ItemTransferred(id, _)
                | ItemDestroyed(id, _)
                | TagSet(Item id, _) -> Some id
                | _ -> None)
            |> Set.ofList

        let failed = failers world rolls

        let rank (item: Item) =
            match item.Holder with
            | HeldBy who when List.contains who failed -> 0
            | _ -> 1

        world.Items.Values
        |> Seq.filter (fun item ->
            item.Kind.IsGear
            && not (item.Tags.Contains "destroyed")
            && not (taken.Contains item.Id)
            && (match item.Holder with
                | HeldBy who -> List.contains who world.Party
                | InLocation _
                | InContainer _ -> false))
        |> Seq.sortBy (fun item -> rank item, item.Id)
        |> Seq.truncate 3
        |> Seq.toList

    /// The conditions that the last `conditionGap` cost pages put on party members (#30 round 4), in the order of
    /// the Condition type: the position note asks for another one. Round 3 gave one member Prone on four of twenty
    /// cost pages.
    let costConditions (world: World) (pages: Page list) : Condition list =
        costPages pages
        |> List.rev
        |> List.truncate conditionGap
        |> List.collect _.Events
        |> List.choose (fun event ->
            match event with
            | ConditionAdded(who, condition, _) when List.contains who world.Party -> Some condition
            | _ -> None)
        |> List.distinct
        |> List.sort

    /// What a failed roll on the page after `pages` costs the party (#30); `world` is the state before that page and
    /// `rolls` are the page's. None when no party member failed a check or lost a contest (Pacing.failed), and in a
    /// fight. The kinds come round in order, after the last cost a page recorded (Page.Cost): a step, position, and
    /// then gear when a gear cost is due, else the step again.
    /// - The step is the pending complication when the stall nudge left one (its step is already filled, so no clock
    ///   moves twice), else the next step of `costClock`.
    /// - Gear is due when none of the last `gearGap` costs was gear and `costItems` has a thing to offer.
    /// - With no step to give (no notebook, or no clock that may move), the cost is position, and gear when due.
    /// No dice: a story's costs depend only on its pages.
    let failCost (world: World) (pages: Page list) (rolls: RollResult list) : FailCost option =
        if world.Combat.IsSome || not (Pacing.failed world.Party rolls) then
            None
        else
            let step =
                match pendingComplication world.Notebook with
                | Some _ -> Some PendingStep
                | None -> costClock world.Notebook |> Option.map ClockStep

            let costs = pages |> List.choose _.Cost

            let gearDue =
                not (costs |> List.rev |> List.truncate gearGap |> List.contains LostGear)
                && not (costItems world pages rolls).IsEmpty

            match List.tryLast costs, step with
            | Some WorsePosition, _ when gearDue -> Some LostGear
            | Some(ClockStep _), _
            | Some PendingStep, _ -> Some WorsePosition
            | (None | Some LostGear | Some WorsePosition), Some step -> Some step
            | (None | Some LostGear | Some WorsePosition), None -> Some WorsePosition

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
    /// written fewer turn pages ago than that is never stranded.
    let stranded (pages: Page list) : int list =
        let worlds = Pacing.worldsOf pages

        // What the Resolver was shown on each turn page: the world after the page before it.
        let shown =
            pages
            |> List.indexed
            |> List.filter (fun (index, page) -> index > 0 && page.Round.IsNone)
            |> List.map (fun (index, _) -> worlds[index - 1])

        match List.tryLast worlds with
        | Some now when shown.Length >= strandedAfter ->
            let watched = now :: (shown |> List.rev |> List.truncate strandedAfter)

            let outOfReach (index: int) (secret: Secret) (world: World) =
                match List.tryItem index world.Notebook.Secrets with
                | Some past when past.Truth = secret.Truth ->
                    past.Clues |> List.forall (fun clue -> clue.FoundOn.IsSome || not (reachable world clue.Site))
                | _ -> false

            now.Notebook.Secrets
            |> List.indexed
            |> List.filter (fun (index, secret) ->
                not (earned secret) && watched |> List.forall (outOfReach index secret))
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

    /// The running clock nearest its end (the largest share filled; the first of equals), `except` one.
    let private fullest (except: int option) (clocks: ProgressClock list) =
        clocks
        |> List.indexed
        |> List.filter (fun (index, clock) -> running clock && Some index <> except)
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
    /// - The clock step that the page's failed roll cost (Page.Cost, fail forward) is filled, with no note: it
    ///   happened on the page. That clock gets no other tick from this page. Without a recorded cost nothing differs.
    /// - On the page that makes `nudgeAfter` stuck pages in a row, the fullest running clock ticks now, as a
    ///   complication. Later stuck pages of the same run bring no other (#164).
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

            let paid =
                match page.Cost with
                | Some(ClockStep index) ->
                    List.tryItem index stopped |> Option.filter costMayFill |> Option.map (fun _ -> index)
                | _ -> None

            let nudged = if Pacing.stuckRun pages = nudgeAfter then Some(fullest paid stopped) else None

            let clocks, notes =
                stopped
                |> List.mapi (fun index clock ->
                    if not (running clock) then
                        clock, None
                    elif paid = Some index then
                        snd (tick clock), None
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
                | Some scene -> Some scene, []
                // No scene since the last one closed (its next draft was refused, or the plotter failed): the closed
                // question is carried, so the plotter is told again what ended and a redraft of it is still refused
                // (#201).
                | None -> None, notebook.Pending |> List.filter _.IsSceneOver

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

    let needs (notebook: DmNotebook) : Needs =
        { Scene = notebook.Scene.IsNone
          Secret = notebook.Secrets |> List.forall earned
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

    /// A question's letters and digits, lower case: two questions with the same words are the same question.
    let private wordsOf (question: string) =
        question.ToLowerInvariant().Split([| ' ' |], System.StringSplitOptions.RemoveEmptyEntries)
        |> Array.map (String.filter System.Char.IsLetterOrDigit)
        |> Array.filter (fun word -> word <> "")
        |> Array.toList

    /// The drafted scene asks again the question of the scene that this step has just closed (#201: the plotter
    /// did so in 17 of 152 drafts, and the Resolver then played the finished event a second time).
    let private closedAgain (notebook: DmNotebook) (scene: Scene) =
        notebook.Pending
        |> List.exists (fun note ->
            match note with
            | SceneOver question -> wordsOf question = wordsOf scene.Question
            | Meanwhile _
            | Complication _ -> false)

    /// The notebook with the plan's drafts that `wanted` asks for and that pass code's checks, written after page
    /// `number`. Anything not asked for is dropped: the plotter never rewrites what is still in play. A drafted scene
    /// that repeats the question just closed is dropped too: no scene until the next step drafts one.
    let merge (world: World) (number: int) (wanted: Needs) (plan: Plot.Plan) (notebook: DmNotebook) : DmNotebook =
        let secrets =
            if wanted.Secret then
                let room = maxOpenSecrets - (notebook.Secrets |> List.filter (earned >> not) |> List.length)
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
                    |> Option.filter (closedAgain notebook >> not)
                    |> Option.orElse notebook.Scene
                else
                    notebook.Scene }
