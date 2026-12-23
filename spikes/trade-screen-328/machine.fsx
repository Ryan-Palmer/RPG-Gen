/// #328: can the trade screen's prices ever make the party richer? Every price is whole gold (#329);
/// the sums here are in hundredths of a gold, for the halves.
/// Random deals over the real SRD price list, at the best terms the design allows (a trader who thinks well of the party, and a won
/// cheeky roll on every deal), then every SRD thing bought and sold again in every way.
/// Run after `dotnet build src/RPGGen.Core`: dotnet fsi spikes/trade-screen-328/machine.fsx
#r "../../src/RPGGen.Core/bin/Debug/net11.0/RPGGen.Core.dll"

open RPGGen.Core

/// A thing at the counter: gear by its SRD name and count, or treasure by its worth.
type Goods =
    | Gear of name: string * count: int
    | Treasure of worth: int

/// How a sale is rounded: the whole heap once, down (the design); each thing down, but never below 1 gp; the heap to the nearest.
type Rounding =
    | HeapDown
    | AtLeastOne
    | Nearest

/// How many pieces one price buys: cheap things that are used up come several at a time. 1 for all the rest.
let lots =
    Map.ofList
        [ for name in
              [ "candle"
                "torch"
                "oil"
                "parchment"
                "dart"
                "flask"
                "sack"
                "string"
                "bread"
                "cheese"
                "ale" ] do
              name, 10
          "iron spikes", 10
          "paper", 5
          "wine", 5
          "rations", 2
          "javelin", 2 ]

let lotOf name = lots |> Map.tryFind name |> Option.defaultValue 1

let up sum = (sum + 99) / 100 * 100
let down sum = sum / 100 * 100

/// The price of one lot: the SRD's, and never less than one gold.
let price name = Srd.priceOf name |> Option.get |> up

/// What the trader asks: whole lots.
let asked goods =
    match goods with
    | Gear(name, count) -> (count + lotOf name - 1) / lotOf name * price name
    | Treasure worth -> up worth

/// What a thing is worth to the trader before rounding: half for gear, all for treasure.
let worth goods =
    match goods with
    | Gear(name, count) -> count * price name / (2 * lotOf name)
    | Treasure worth -> worth

let given rounding sold =
    match rounding with
    | HeapDown -> sold |> List.sumBy worth |> down
    | Nearest -> down ((sold |> List.sumBy worth) + 50)
    | AtLeastOne -> sold |> List.sumBy (fun goods -> max 100 (down (worth goods)))

let isGear goods =
    match goods with
    | Gear _ -> true
    | Treasure _ -> false

/// The least gold the party adds (below 0: the most the trader pays), in hundredths of a gold, with `off` percent of the gear's part taken off.
/// She bargains only over 5 gp of gear or more, and in whole gold.
let least rounding off bought sold =
    let gear =
        (bought |> List.filter isGear |> List.sumBy asked)
        + (sold |> List.filter isGear |> List.sumBy worth)

    let haggled = if gear >= 500 then down (gear * (off - 10) / 100) else 0

    (bought |> List.sumBy asked) - given rounding sold - down (gear / 10) - haggled

/// Wealth that no deal may raise, in hundredths of a gold: coin and treasure at their worth, gear at the most a trader could pay for it.
let measure off goods =
    match goods with
    | Gear(name, count) -> float (count * price name) / float (lotOf name) * 0.5 * (1.0 + float off / 100.0)
    | Treasure worth -> float worth

let names = Srd.prices |> List.map fst |> List.toArray
let cheap = names |> Array.filter (fun name -> price name = 100)

let deals rounding off seed =
    let rng = System.Random(seed: int)

    let some () =
        List.init (rng.Next 4) (fun _ ->
            match rng.Next 5 with
            | 0 -> Treasure(rng.Next(1, 20000))
            | 1 -> Gear("iron spikes", rng.Next(1, 25))
            | 2 -> Gear(cheap[rng.Next cheap.Length], rng.Next(1, 25))
            | _ -> Gear(names[rng.Next names.Length], rng.Next(1, 6)))

    let bought, sold = some (), some ()

    (bought |> List.sumBy (measure off))
    - (sold |> List.sumBy (measure off))
    - float (least rounding off bought sold)

let worst rounding off = Seq.init 1_000_000 (deals rounding off) |> Seq.max

printfn "largest gain in one deal, of 1,000,000 (hundredths of a gold; 0 or less: no machine)"
printfn "  three tenths off, the heap rounded down:        %.1f" (worst HeapDown 30)
printfn "  a third off:                                    %.1f" (worst HeapDown 33)
printfn "  two fifths off:                                 %.1f" (worst HeapDown 40)
printfn "  three tenths off, the heap to the nearest gold: %.1f" (worst Nearest 30)
printfn "  three tenths off, no thing below 1 gp:          %.1f" (worst AtLeastOne 30)

/// Buy `count` of a thing at the best terms, then sell them `heap` at a time, at the best terms: the profit.
let round rounding name count heap =
    let paid = least rounding 30 [ Gear(name, count) ] []

    let got =
        List.init count id
        |> List.chunkBySize heap
        |> List.sumBy (fun part -> -(least rounding 30 [] [ Gear(name, part.Length) ]))

    got - paid

let rounds rounding =
    [ for name in names do
          for count in 1..40 do
              for heap in 1..count do
                  round rounding name count heap, name, count, heap ]

for label, rounding in
    [ "the heap rounded down", HeapDown
      "the heap to the nearest gold", Nearest
      "no thing below 1 gp", AtLeastOne ] do
    let all = rounds rounding
    let gain, name, count, heap = List.max all
    let winning = all |> List.filter (fun (gain, _, _, _) -> gain > 0) |> List.length

    printfn
        "bought and sold again, %s: %d of %d ways make a profit; the best is %d (%d %s, sold %d at a time)"
        label
        winning
        all.Length
        gain
        count
        name
        heap
