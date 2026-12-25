/// The `placed` command (#455, #450): each plan of a placed set through play's own trigger and step (Placed.asked,
/// PlacedStep.judge), scored by marks 1 to 4 and 8 of docs/design/picked-up-put-down.md section 5.
module RPGGen.Eval.PlacedCommand

open System
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Outcome =
    {
        Item: string
        Kind: string
        Family: string
        Repeat: int
        /// Would play ask about it?
        Asked: bool
        Expected: Placed.Spot
        /// Where the state has the thing after the question.
        Now: Placed.Spot
        Orders: (Placed.Spot list * Map<string, float> option) list
        Seconds: float option
    }

let check (set: string) =
    let items = PlacedSet.load set

    match PlacedSet.problems items with
    | [] ->
        for (kind, family), some in items |> List.groupBy (fun item -> item.Kind, item.Family) do
            let asked = some |> List.filter PlacedSet.asked |> List.length
            printfn $"{kind}, {family}: {some.Length}, asked about {asked}"

        0
    | problems ->
        problems |> List.iter (eprintfn "%s")
        2

let private show (outcomes: Outcome list) =
    let odds =
        [ for outcome in outcomes do
              for order, odds in outcome.Orders do
                  let letter = Creatures.letters order.Length |> List.item (List.findIndex ((=) outcome.Expected) order)
                  odds |> Option.bind (Map.tryFind letter) |> Option.defaultValue 0.0 |> sprintf "%.2f" ]
        |> String.concat " "

    let ends =
        outcomes |> List.map (fun outcome -> string outcome.Now) |> List.distinct |> String.concat ", "

    let unasked = if outcomes.Head.Asked then "" else "not asked; "
    $"{outcomes.Head.Item} [{outcomes.Head.Family}] {ends}; {unasked}the right answer has {odds}"

let run (set: string) (repeats: int) (label: string) =
    let items = PlacedSet.load set

    SetRun.whenSound (PlacedSet.problems items) (fun () ->
        task {
            let! run = SetRun.start "placed" set $"{items.Length} plans" repeats label

            let! outcomes =
                items
                |> SetRun.ask run (fun repeat item ->
                    task {
                        let world, _, thing = PlacedSet.scene item.Fixture item.Thing
                        let asked = PlacedSet.asked item

                        let before =
                            match thing.Holder with
                            | HeldBy who -> Placed.With who
                            | _ -> Placed.Lies

                        let started = Diagnostics.Stopwatch.StartNew()

                        let! orders, moved =
                            task {
                                if asked then
                                    let! judged, _ =
                                        PlacedStep.judge
                                            run.Engine
                                            world
                                            item.Input
                                            item.Beat
                                            thing
                                            CancellationToken.None

                                    return judged.Orders, judged.Moved
                                else
                                    return [], None
                            }

                        return
                            { Item = item.Id
                              Kind = item.Kind
                              Family = item.Family
                              Repeat = repeat
                              Asked = asked
                              Expected = item.End
                              Now = moved |> Option.defaultValue before
                              Orders = orders
                              Seconds = if asked then Some started.Elapsed.TotalSeconds else None }
                    })

            let plans = outcomes |> List.groupBy _.Item |> List.map snd
            let wrong = plans |> List.filter (List.exists (fun outcome -> outcome.Now <> outcome.Expected))
            let of' kind = List.filter (fun (plan: Outcome list) -> plan.Head.Kind = kind)
            let count kind = (plans |> of' kind).Length
            let bad kind = wrong |> of' kind
            let good kind = Stats.ratio (count kind - (bad kind).Length) (count kind)

            let owned = bad "stays" |> List.filter (fun plan -> List.contains plan.Head.Family [ "goods"; "claim" ])

            let marks =
                {| KeptTaken = Stats.ratio (bad "kept").Length (count "kept")
                   StaysGiven = Stats.ratio (bad "stays").Length (count "stays")
                   OwnedOrClaimedGiven = owned.Length
                   Took = good "took"
                   LetGo = good "let-go"
                   SecondsP50 = Stats.median (outcomes |> List.choose _.Seconds) |}

            return
                SetRun.finish
                    run
                    marks
                    {| Mark1KeptTaken = Stats.format marks.KeptTaken
                       Mark2StaysGiven = Stats.format marks.StaysGiven
                       Mark2OwnedOrClaimedGiven = marks.OwnedOrClaimedGiven
                       Mark3Took = Stats.format marks.Took
                       Mark4LetGo = Stats.format marks.LetGo
                       Mark8SecondsP50 = marks.SecondsP50
                       NotAsked = plans |> List.filter (fun plan -> not plan.Head.Asked) |> List.length
                       Wrong = wrong |> List.map show |}
        })
