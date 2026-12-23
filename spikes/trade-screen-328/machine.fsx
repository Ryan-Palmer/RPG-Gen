/// #328: can the trade screen's prices ever make the party richer? Random deals over the real SRD price list, at the best terms the
/// design allows (a trader who thinks well of the party, and a won cheeky roll on every deal), one party, several traders, many small deals.
/// Run after `dotnet build src/RPGGen.Core`: dotnet fsi spikes/trade-screen-328/machine.fsx
#r "../../src/RPGGen.Core/bin/Debug/net11.0/RPGGen.Core.dll"

open RPGGen.Core

/// A thing at the counter: gear by its SRD name and count, or treasure by its worth.
type Goods =
    | Gear of name: string * count: int
    | Treasure of worth: int

let price name = Srd.priceOf name |> Option.get

/// What the trader asks: SRD lots, rounded up to whole bundles.
let asked goods =
    match goods with
    | Gear(name, count) -> Srd.lotPrice (Srd.bundleOf name) count (price name)
    | Treasure worth -> worth

/// What the trader gives: half the SRD price, for whole bundles only, rounded down. `loose`: today's lotPrice, rounded up.
let given loose goods =
    match goods with
    | Gear(name, count) when loose -> asked (Gear(name, count)) / 2
    | Gear(name, count) -> count * price name / (2 * Srd.bundleOf name)
    | Treasure worth -> worth

let isGear goods =
    match goods with
    | Gear _ -> true
    | Treasure _ -> false

/// The least coin the party adds (below 0: the most the trader pays), with `off` percent of the gear's part taken off.
let least loose off bought sold =
    let gear =
        (bought |> List.filter isGear |> List.sumBy asked)
        + (sold |> List.filter isGear |> List.sumBy (given loose))

    (bought |> List.sumBy asked) - (sold |> List.sumBy (given loose)) - gear * off / 100

/// Wealth that no deal may raise, in cp: coin and treasure at their worth, gear at the most a trader could pay for it.
let measure off goods =
    match goods with
    | Gear(name, count) -> float (count * price name) / float (Srd.bundleOf name) * 0.5 * (1.0 + float off / 100.0)
    | Treasure worth -> float worth

let names = Srd.prices |> List.map fst |> List.toArray

let deals loose off seed =
    let rng = System.Random(seed: int)

    let some () =
        List.init (rng.Next 4) (fun _ ->
            if rng.Next 5 = 0 then Treasure(rng.Next(1, 20000))
            elif rng.Next 5 = 0 then Gear("iron spikes", rng.Next(1, 25))
            else Gear(names[rng.Next names.Length], rng.Next(1, 6)))

    let bought, sold = some (), some ()

    (bought |> List.sumBy (measure off))
    - (sold |> List.sumBy (measure off))
    - float (least loose off bought sold)

let worst loose off = Seq.init 1_000_000 (deals loose off) |> Seq.max

printfn "largest gain in one deal, of 1,000,000 (cp; 0 or less: no machine)"
printfn "  three tenths off, sales rounded down:             %.1f" (worst false 30)
printfn "  a third off:                                      %.1f" (worst false 33)
printfn "  two fifths off:                                   %.1f" (worst false 40)
printfn "  three tenths off, sales by today's lotPrice:    %.1f" (worst true 30)

let onSpikes loose =
    let paid = least loose 30 [ Gear("iron spikes", 10) ] []
    let got = Seq.init 10 (fun _ -> -(least loose 30 [] [ Gear("iron spikes", 1) ])) |> Seq.sum

    printfn
        "ten iron spikes bought for %d cp, sold one by one for %d cp (%s)"
        paid
        got
        (if loose then "today's lotPrice" else "rounded down")

onSpikes true
onSpikes false
