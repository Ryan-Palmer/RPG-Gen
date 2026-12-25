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
                    let question = NotebookPrompts.askedForQuestion truth (people |> List.map _.Name) page said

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

/// Somebody here whose hidden thing the words go for, though nobody rolls to get an answer out of them (#444,
/// docs/design/hides.md): then the dice decide. No question when such a roll is there. Nor about a person who was rolled
/// against on the page before: the same matter is not opened by a roll of code's a page.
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
    let page = pages |> List.tryLast
    let narration = page |> Option.map _.Narration |> Option.defaultValue ""
    let lastActions = page |> Option.map _.Actions |> Option.defaultValue []

    let rec first (people: Character list) (calls: Llm.CallRecord list) =
        task {
            match people with
            | [] -> return None, calls
            | person :: others ->
                let! answers =
                    QuestionPrompts.yesNoOrders
                    |> untilShort Notebook.yes (fun order ->
                        odds
                            "hidescheck"
                            NotebookPrompts.goesForRule
                            (NotebookPrompts.goesForQuestion person.Name person.Concept narration said order)
                            [ "YES"; "NO" ]
                            ct)

                let calls = calls @ List.map snd answers

                if answers |> List.map fst |> Notebook.yes then
                    return Some person, calls @ [ marker "hidesrolled" ]
                else
                    return! first others calls
        }

    task {
        let players = PlayersView.world pages world
        let company = Asked.company players

        if not (Truths.pressed world company actions).IsEmpty then
            return None, []
        else
            let people =
                spokenTo world players company answer actions said
                |> List.filter (fun person -> Truths.pressed world [ person ] lastActions |> List.isEmpty)
                |> List.truncate mostAsked
                // The players' view of them has no secret role.
                |> List.choose (fun person -> world.Characters.TryFind person.Id)

            if people.IsEmpty then
                return None, []
            else
                let! person, calls = first people []
                return person, calls @ [ marker "hidesasked" ]
    }
