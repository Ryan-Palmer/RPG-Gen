/// Before the dice of a turn page (#507, docs/design/earned-told.md): do the player's words ask somebody here for a truth
/// that the party has earned and no page has told?
module RPGGen.Engine.TruthStep

open System.Threading
open RPGGen.Core
open RPGGen.Engine.Shared

/// Whom the words are put to, as far as code can tell: whoever `actions` roll against for an answer, else whom they
/// name, else everybody here who can talk.
let private spokenTo world players company answer actions said =
    match Truths.pressed world company actions, Addressed.onPage players company answer None said with
    | (_ :: _ as pressed), _ -> pressed
    | [], (Addressed.Only people | Addressed.Perhaps people) -> people
    | [], Addressed.AnyoneHere -> company

/// The waiting truth the words ask for, the surest first when there are more, and who may tell it; and the calls. No
/// question when nothing waits or nobody can answer. Whoever `actions` roll against for an answer is the one asked.
/// `odds` asks one question (`askSecretOdds`, or a fake in tests).
let ask
    (odds:
        string
            -> string
            -> string
            -> string list
            -> CancellationToken
            -> System.Threading.Tasks.Task<Map<string, float> option * Llm.CallRecord>)
    (world: World)
    (pages: Page list)
    (answer: Asked.Answer option)
    (actions: PlannedAction list)
    (said: string)
    (ct: CancellationToken)
    =
    task {
        let players = PlayersView.world pages world
        let company = Asked.company players

        let people = spokenTo world players company answer actions said

        let page = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
        let truths = if people.IsEmpty then [] else Notebook.waiting world

        let! answers =
            truths
            |> inOrder (fun truth ->
                task {
                    let question =
                        NotebookPrompts.askedForQuestion
                            (StoryArc.withPlace world truth)
                            (people |> List.map _.Name)
                            page
                            said

                    let! answers =
                        QuestionPrompts.yesNoOrders
                        |> untilShort Notebook.yes (fun order ->
                            odds "askedforcheck" NotebookPrompts.askedForRule (question order) [ "YES"; "NO" ] ct)

                    let shares = answers |> List.map fst

                    let least =
                        shares |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue 0.0) |> List.min

                    return truth, Notebook.yes shares, least, answers |> List.map snd
                })

        let asked =
            answers
            |> List.filter (fun (_, isAsked, _, _) -> isAsked)
            |> List.sortByDescending (fun (_, _, least, _) -> least)
            |> List.tryHead
            |> Option.map (fun (truth, _, _, _) -> { Truth = truth; People = people }: Truths.Asked)

        let calls = answers |> List.collect (fun (_, _, _, calls) -> calls)

        let counts =
            [ if not truths.IsEmpty then
                  marker "truthquestion"
              if asked.IsSome then
                  marker "truthasked" ]

        return asked, calls @ counts
    }

/// Of several people here, no more than these are asked about.
let private mostAsked = 3

/// Of today's lost rolls against one person, no more than these are asked about, the newest first.
let private mostLost = 3

/// What the dice do when the words go for what somebody here hides (#444, docs/design/hides.md).
type Pressed =
    /// Nobody rolls for it yet: one roll.
    | Rolls of Character
    /// A roll for it was lost today: none until the next day, whoever asks.
    | Closed of Character

/// Whom the words press for what they hide, and whether that is closed for today. No question about the arc's people, nor
/// when a roll for an answer is there, unless it is against somebody whom the party lost such a roll to today. Closed only
/// when these words go for what they hide, and the lost line did too or pressed them about themself: another matter stays free.
let goesFor
    (odds:
        string
            -> string
            -> string
            -> string list
            -> CancellationToken
            -> System.Threading.Tasks.Task<Map<string, float> option * Llm.CallRecord>)
    (world: World)
    (pages: Page list)
    (answer: Asked.Answer option)
    (actions: PlannedAction list)
    (said: string)
    (ct: CancellationToken)
    =
    let lastActions = pages |> List.tryLast |> Option.map _.Actions |> Option.defaultValue []

    let narration (pages: Page list) = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

    let ask agent rule (question: string list -> string) =
        task {
            let! answers =
                QuestionPrompts.yesNoOrders
                |> untilShort Notebook.yes (fun order -> odds agent rule (question order) [ "YES"; "NO" ] ct)

            return answers |> List.map fst |> Notebook.yes, answers |> List.map snd
        }

    let isAbout (person: Character) (pages: Page list) (said: string) =
        ask
            "hidescheck"
            NotebookPrompts.goesForRule
            (NotebookPrompts.goesForQuestion person.Name person.Concept (narration pages) said)

    /// Did a line that lost its roll today go for it too, or press them about themself?
    let rec wasTried (person: Character) (lost: Page list) (calls: Llm.CallRecord list) =
        task {
            match lost with
            | [] -> return false, calls
            | page :: earlier ->
                let before = pages |> List.takeWhile (fun other -> other.Number < page.Number)
                let! went, asked = isAbout person before page.Input
                let calls = calls @ asked

                if went then
                    return true, calls
                else
                    let! pressed, asked =
                        ask
                            "openupcheck"
                            NotebookPrompts.openUpRule
                            (NotebookPrompts.openUpQuestion person.Name page.Input)

                    let calls = calls @ asked
                    if pressed then return true, calls else return! wasTried person earlier calls
        }

    let rec first (people: (Character * Page list * bool) list) (calls: Llm.CallRecord list) =
        task {
            match people with
            | [] -> return None, calls
            | (person, lost, isRolling) :: others ->
                let! goes, asked = isAbout person pages said
                let calls = calls @ asked

                if not goes then
                    return! first others calls
                else
                    let! closed, calls = wasTried person (List.truncate mostLost lost) calls

                    if closed then return Some(Closed person), calls
                    elif isRolling then return! first others calls
                    else return Some(Rolls person), calls
        }

    task {
        let players = PlayersView.world pages world
        let company = Asked.company players
        let rolling = Truths.pressed world company actions

        let people =
            (if rolling.IsEmpty then spokenTo world players company answer actions said else rolling)
            |> Truths.mayTell pages
            |> List.map (fun person -> person, Truths.lostToday world pages person, not rolling.IsEmpty)
            // Nobody is asked about who was won over on the page before.
            |> List.filter (fun (person, lost, isRolling) ->
                not lost.IsEmpty || (not isRolling && Truths.pressed world [ person ] lastActions |> List.isEmpty))
            |> List.truncate mostAsked

        if people.IsEmpty then
            return None, []
        else
            let! pressed, calls = first people []

            let counts =
                [ marker "hidesasked"
                  if people |> List.exists (fun (_, lost, _) -> not lost.IsEmpty) then
                      marker "sameasked"
                  match pressed with
                  | Some(Rolls _) -> marker "hidesrolled"
                  | Some(Closed _) -> marker "hidesclosed"
                  | None -> () ]

            return pressed, calls @ counts
    }

/// Sure enough that a question is a plain one, in every order.
let isPlain (threshold: float) (shares: Map<string, float> option list) =
    Odds.allAtLeast threshold NotebookPrompts.plainWords "OPEN" shares

let plainThreshold = 0.8

/// Whom the heroes only ask something that nothing keeps them from telling (docs/design/people-tell.md), of those whom a
/// roll is planned against; and the calls. Any doubt keeps the roll.
let plain
    (odds:
        string
            -> string
            -> string
            -> string list
            -> CancellationToken
            -> System.Threading.Tasks.Task<Map<string, float> option * Llm.CallRecord>)
    (world: World)
    (pages: Page list)
    (actions: PlannedAction list)
    (said: string)
    (ct: CancellationToken)
    =
    task {
        let company = Asked.company (PlayersView.world pages world)
        let page = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

        let! answers =
            actions
            |> List.choose (fun action ->
                Truths.mayBePlain world pages company action
                |> Option.map (fun person -> world.Characters[person.Id], action.Intent))
            |> inOrder (fun (person, intent) ->
                task {
                    let! answers =
                        NotebookPrompts.plainOrders
                        |> untilShort (isPlain plainThreshold) (fun order ->
                            odds
                                "plaincheck"
                                NotebookPrompts.plainRule
                                (NotebookPrompts.plainQuestion world person page intent said order)
                                NotebookPrompts.plainWords
                                ct)

                    return person, answers |> List.map fst |> isPlain plainThreshold, answers |> List.map snd
                })

        // Two heroes may ask the same person: one real reason to roll keeps both.
        let kept =
            answers
            |> List.filter (fun (_, isPlain, _) -> not isPlain)
            |> List.map (fun (person, _, _) -> person.Id)

        let plain =
            answers
            |> List.map (fun (person, _, _) -> person)
            |> List.distinctBy _.Id
            |> List.filter (fun person -> not (List.contains person.Id kept))

        return
            plain,
            (answers |> List.collect (fun (_, _, calls) -> calls))
            @ markers "plainasked" (if answers.IsEmpty then 0 else 1)
            @ markers "plainanswered" (if plain.IsEmpty then 0 else 1)
    }
