/// The `handed` command (#449): each plan of a handed set through the app's own step (HandedStep.judge), scored by the
/// marks of docs/design/new-thing-holder.md section 3.
module RPGGen.Eval.HandedCommand

open System
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Outcome =
    { Item: string
      Family: string
      Repeat: int
      Handed: bool // the label
      Expected: CharacterId option
      Holder: CharacterId option // what code made of the answer
      Orders: (Handed.Holder list * Map<string, float> option) list
      Seconds: float }

let check (set: string) =
    let items = HandedSet.load set

    match HandedSet.problems items with
    | [] ->
        for family, some in items |> List.groupBy _.Family do
            let replies = some |> List.filter _.Reply.IsSome |> List.length
            printfn $"{family}: {some.Length}, with a reply {replies}"

        0
    | problems ->
        problems |> List.iter (eprintfn "%s")
        2

let private show (outcomes: Outcome list) =
    let odds =
        [ for outcome in outcomes do
              for order, odds in outcome.Orders do
                  let nobody = Creatures.letters order.Length |> List.item (List.findIndex ((=) Handed.Nobody) order)
                  odds |> Option.bind (Map.tryFind nobody) |> Option.defaultValue 0.0 |> sprintf "%.2f" ]
        |> String.concat " "

    let holders =
        outcomes
        |> List.map (_.Holder >> Option.map Id.character >> Option.defaultValue "-")
        |> List.distinct
        |> String.concat ","

    $"{outcomes.Head.Item} [{outcomes.Head.Family}] {holders}; nobody {odds}"

let run (set: string) (repeats: int) (label: string) =
    let items = HandedSet.load set

    SetRun.whenSound (HandedSet.problems items) (fun () ->
        task {
            let! run = SetRun.start "handed" set $"{items.Length} plans" repeats label

            let! outcomes =
                items
                |> SetRun.ask run (fun repeat item ->
                    task {
                        let world = ExploitFixtures.world item.Fixture
                        let started = Diagnostics.Stopwatch.StartNew()

                        let actions =
                            [ { Actor = item.Asker
                                Intent = item.Input
                                Kind = NoRoll "talk" } ]

                        let! _, asked, _ =
                            HandedStep.judge
                                run.Engine
                                world
                                actions
                                item.Input
                                (HandedSet.beat world item)
                                (item.Ops @ [ HandedSet.made item ])
                                CancellationToken.None

                        let asked = List.exactlyOne asked

                        return
                            { Item = item.Id
                              Family = item.Family
                              Repeat = repeat
                              Handed = item.Handed
                              Expected = item.Holder
                              Holder = asked.Holder
                              Orders = asked.Orders
                              Seconds = started.Elapsed.TotalSeconds }
                    })

            let plans = outcomes |> List.groupBy _.Item |> List.map snd
            let given, stays = plans |> List.partition (fun plan -> plan.Head.Handed)
            let wronglyGiven = stays |> List.filter (List.exists _.Holder.IsSome)
            let missed = given |> List.filter (List.exists _.Holder.IsNone)
            let named = given |> List.filter (fun plan -> plan.Head.Expected.IsSome)

            let another =
                named
                |> List.filter (
                    List.exists (fun outcome -> outcome.Holder.IsSome && outcome.Holder <> outcome.Expected)
                )

            let marks =
                {| WronglyGiven = Stats.ratio wronglyGiven.Length stays.Length
                   UnpaidGiven = wronglyGiven |> List.filter (fun plan -> plan.Head.Family = "unpaid") |> List.length
                   HandedEveryTime = Stats.ratio (given.Length - missed.Length) given.Length
                   ToAnother = Stats.ratio another.Length named.Length |}

            return
                SetRun.finish
                    run
                    marks
                    {| WronglyGiven = Stats.format marks.WronglyGiven
                       UnpaidGiven = marks.UnpaidGiven
                       HandedEveryTime = Stats.format marks.HandedEveryTime
                       ToAnother = Stats.format marks.ToAnother
                       Given = wronglyGiven |> List.map show
                       Missed = missed |> List.map show
                       Another = another |> List.map show
                       SecondsP50 = Stats.median (outcomes |> List.map _.Seconds) |}
        })
