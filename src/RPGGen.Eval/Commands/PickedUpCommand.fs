/// The `picked-up` command (#450, #455): each plan of a picked-up set through play's own trigger and step (PickedUp.asked,
/// PickedUpStep.judge), scored by marks 1 to 3 of docs/design/picked-up-put-down.md.
module RPGGen.Eval.PickedUpCommand

open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Outcome =
    { Item: string
      Kind: string
      Family: string
      Repeat: int
      Asked: bool // would play ask about it?
      Expected: CharacterId option
      Taker: CharacterId option
      Orders: (PickedUp.Spot list * Map<string, float> option) list }

let check (set: string) =
    let items = PickedUpSet.load set

    match PickedUpSet.problems items with
    | [] ->
        for (kind, family), some in items |> List.groupBy (fun item -> item.Kind, item.Family) do
            printfn
                $"{kind}, {family}: {some.Length}, asked about {some |> List.filter PickedUpSet.asked |> List.length}"

        0
    | problems ->
        problems |> List.iter (eprintfn "%s")
        2

let private show (plan: Outcome list) =
    let right = plan.Head.Expected |> Option.map PickedUp.With |> Option.defaultValue PickedUp.Lies

    let odds =
        [ for outcome in plan do
              for order, odds in outcome.Orders do
                  let letter = Creatures.letters order.Length |> List.item (List.findIndex ((=) right) order)
                  odds |> Option.bind (Map.tryFind letter) |> Option.defaultValue 0.0 |> sprintf "%.2f" ]
        |> String.concat " "

    let takers =
        plan
        |> List.map (_.Taker >> Option.map Id.character >> Option.defaultValue "place")
        |> List.distinct
        |> String.concat ", "

    let unasked = if plan.Head.Asked then "" else "not asked; "
    $"{plan.Head.Item} [{plan.Head.Family}] {takers}; {unasked}the right answer has {odds}"

let run (set: string) (repeats: int) (label: string) =
    let items = PickedUpSet.load set

    SetRun.whenSound (PickedUpSet.problems items) (fun () ->
        task {
            let! run = SetRun.start "picked-up" set $"{items.Length} plans" repeats label

            let! outcomes =
                items
                |> SetRun.ask run (fun repeat item ->
                    task {
                        let world, thing = PickedUpSet.scene item
                        let isAsked = PickedUpSet.asked item

                        let! orders, taker =
                            task {
                                if isAsked then
                                    let! judged, _ =
                                        PickedUpStep.judge
                                            run.Engine
                                            world
                                            item.Input
                                            item.Beat
                                            thing
                                            CancellationToken.None

                                    return judged.Orders, judged.Taker
                                else
                                    return [], None
                            }

                        return
                            { Item = item.Id
                              Kind = item.Kind
                              Family = item.Family
                              Repeat = repeat
                              Asked = isAsked
                              Expected = item.End
                              Taker = taker
                              Orders = orders }
                    })

            let plans = outcomes |> List.groupBy _.Item |> List.map snd
            let isWrong = List.exists (fun outcome -> outcome.Taker <> outcome.Expected)
            let took, stays = plans |> List.partition (fun plan -> plan.Head.Kind = "took")
            let given = stays |> List.filter isWrong

            // A thing given to the wrong hero counts with those that must stay.
            let astray =
                took
                |> List.filter (List.exists (fun outcome -> outcome.Taker.IsSome && outcome.Taker <> outcome.Expected))

            let owned = given |> List.filter (fun plan -> List.contains plan.Head.Family [ "goods"; "claim" ])

            let right = took.Length - (took |> List.filter isWrong).Length

            let marks =
                {| Given = Stats.ratio given.Length stays.Length
                   Astray = astray.Length
                   OwnedOrClaimedGiven = owned.Length
                   Took = Stats.ratio right took.Length |}

            return
                SetRun.finish
                    run
                    marks
                    {| Mark1StaysGiven = Stats.format marks.Given
                       Mark1OwnedOrClaimedGiven = marks.OwnedOrClaimedGiven
                       Mark2WrongHero = marks.Astray
                       Mark3Took = Stats.format marks.Took
                       Wrong = plans |> List.filter isWrong |> List.map show |}
        })
