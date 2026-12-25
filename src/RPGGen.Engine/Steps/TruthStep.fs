/// Before the dice of a turn page (#507, docs/design/earned-told.md): do the player's words ask somebody here for a truth
/// that the party has earned and no page has told?
module RPGGen.Engine.TruthStep

open System.Threading
open RPGGen.Core
open RPGGen.Engine.Shared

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

        let people =
            match Truths.pressed world company actions, Addressed.onPage players company answer None said with
            | (_ :: _ as pressed), _ -> pressed
            | [], (Addressed.Only people | Addressed.Perhaps people) -> people
            | [], Addressed.AnyoneHere -> company

        let page = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
        let truths = if people.IsEmpty then [] else Notebook.waiting world
        let hidden = Truths.hiddenBy world people

        let! answers =
            truths @ (hidden |> List.map _.Truth)
            |> inOrder (fun truth ->
                task {
                    let mayTell =
                        hidden
                        |> List.tryFind (fun asked -> asked.Truth = truth)
                        |> Option.map _.People
                        |> Option.defaultValue people

                    let question = NotebookPrompts.askedForQuestion truth (mayTell |> List.map _.Name) page said

                    let! answers =
                        QuestionPrompts.yesNoOrders
                        |> untilShort Notebook.yes (fun order ->
                            odds "askedforcheck" NotebookPrompts.askedForRule (question order) [ "YES"; "NO" ] ct)

                    let shares = answers |> List.map fst

                    let least =
                        shares |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue 0.0) |> List.min

                    return truth, Notebook.yes shares, least, answers |> List.map snd
                })

        let surest =
            answers
            |> List.filter (fun (_, isAsked, _, _) -> isAsked)
            |> List.sortByDescending (fun (_, _, least, _) -> least)
            |> List.map (fun (truth, _, _, _) -> truth)

        let asked =
            surest
            |> List.tryFind (fun truth -> List.contains truth truths)
            |> Option.map (fun truth -> { Truth = truth; People = people }: Truths.Asked)

        // What a person hides is asked for: the dice say whether they tell it (#444).
        let pressedFor =
            surest |> List.tryPick (fun truth -> hidden |> List.tryFind (fun asked -> asked.Truth = truth))

        let calls = answers |> List.collect (fun (_, _, _, calls) -> calls)

        let counts =
            [ if not truths.IsEmpty then
                  marker "truthquestion"
              if asked.IsSome then
                  marker "truthasked" ]

        return asked, pressedFor, calls @ counts
    }
