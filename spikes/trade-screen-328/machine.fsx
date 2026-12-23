/// #328: can the trade screen's prices ever make the party richer? The price table and the sale rule are shared with #329: whole gold,
/// and 1 is the smallest. Random deals over the SRD's things, at the best terms the design allows (a trader who thinks well of the
/// party, and a won cheeky roll on every deal), then everything bought and sold again in every way.
/// Run after `dotnet build src/RPGGen.Core`: dotnet fsi spikes/trade-screen-328/machine.fsx
#r "../../src/RPGGen.Core/bin/Debug/net11.0/RPGGen.Core.dll"

open RPGGen.Core

/// A thing at the counter: gear by its SRD name and count, or a whole stack of treasure by its worth in gold.
type Goods =
    | Gear of name: string * count: int
    | Treasure of worth: int

/// What bargaining may touch: only gear that costs more than 1 gold (the design), or all gear.
type Bargain =
    | DearOnly
    | AllGear

/// How many pieces one gold buys, of cheap things that are used up. 1 for all the rest.
let lots =
    Map.ofList
        [ for name in
              [ "candle"
                "torch"
                "sack"
                "flask"
                "bread"
                "ale"
                "dart"
                "parchment"
                "oil"
                "string"
                "cheese"
                "iron spikes" ] do
              name, 10
          "paper", 5
          "wine", 5
          "rations", 2
          "javelin", 2 ]

let lotOf name = lots |> Map.tryFind name |> Option.defaultValue 1

/// The price of one lot in gold: the SRD's, and never less than one.
let price name = max 1 (Srd.priceOf name |> Option.get |> fun copper -> copper / 100)

/// What the trader asks: whole lots, rounded up.
let asked goods =
    match goods with
    | Gear(name, count) -> (count + lotOf name - 1) / lotOf name * price name
    | Treasure worth -> worth

/// What the trader gives: whole lots, rounded down, at half the price, and at least 1 gold for a lot.
let given goods =
    match goods with
    | Gear(name, count) -> count / lotOf name * max 1 (price name / 2)
    | Treasure worth -> worth

let bargained bargain goods =
    match goods, bargain with
    | Treasure _, _ -> false
    | Gear _, AllGear -> true
    | Gear(name, _), DearOnly -> price name > 1

/// The least gold the party adds (below 0: the most the trader pays): a tenth off for a friend, and the rest of `off` percent by a won
/// roll, which she allows only over 5 gold of gear or more. Each is rounded down.
let least bargain off bought sold =
    let gear =
        (bought |> List.filter (bargained bargain) |> List.sumBy asked)
        + (sold |> List.filter (bargained bargain) |> List.sumBy given)

    let won = if gear >= 5 then gear * (off - 10) / 100 else 0

    (bought |> List.sumBy asked) - (sold |> List.sumBy given) - gear / 10 - won

/// Wealth that no deal may raise, in gold: coin and treasure at their worth, gear at the most a trader could pay for it.
let measure off goods =
    match goods with
    | Gear(name, count) when price name = 1 -> float count / float (lotOf name)
    | Gear(name, count) -> float (count * max 1 (price name / 2)) * (1.0 + float off / 100.0)
    | Treasure worth -> float worth

let names = Srd.prices |> List.map fst |> List.toArray
let cheap = names |> Array.filter (fun name -> price name <= 3)

let deals bargain off seed =
    let rng = System.Random(seed: int)

    let some () =
        List.init (rng.Next 5) (fun _ ->
            match rng.Next 5 with
            | 0 -> Treasure(rng.Next(1, 200))
            | 1
            | 2 -> Gear(cheap[rng.Next cheap.Length], rng.Next(1, 41))
            | _ -> Gear(names[rng.Next names.Length], rng.Next(1, 6)))

    let bought, sold = some (), some ()

    (bought |> List.sumBy (measure off))
    - (sold |> List.sumBy (measure off))
    - float (least bargain off bought sold)

let worst bargain off = Seq.init 1_000_000 (deals bargain off) |> Seq.max

printfn "largest gain in one deal, of 1,000,000 (gold; 0 or less: no machine)"

for label, bargain, off in
    [ "three tenths off, 1-gold things left alone", DearOnly, 30
      "a third off, 1-gold things left alone", DearOnly, 33
      "two fifths off, 1-gold things left alone", DearOnly, 40
      "three tenths off all gear", AllGear, 30 ] do
    printfn "  %-44s %.2f" label (worst bargain off)

/// Buy `count` of a thing at the best terms, then sell them `heap` at a time, at the best terms: the profit.
let round bargain name count heap =
    let paid = least bargain 30 [ Gear(name, count) ] []

    let got =
        List.init count id
        |> List.chunkBySize heap
        |> List.sumBy (fun part -> -(least bargain 30 [] [ Gear(name, part.Length) ]))

    got - paid

for label, bargain in [ "1-gold things left alone", DearOnly; "all gear", AllGear ] do
    let all =
        [ for name in names do
              for count in 1..40 do
                  for heap in 1..count do
                      round bargain name count heap, name, count, heap ]

    let gain, name, count, heap = List.max all
    let winning = all |> List.filter (fun (gain, _, _, _) -> gain > 0) |> List.length

    printfn
        "bought and sold again, bargaining over %s: %d of %d ways make a profit; the best is %d gold (%d %s, sold %d at a time)"
        label
        winning
        all.Length
        gain
        count
        name
        heap
