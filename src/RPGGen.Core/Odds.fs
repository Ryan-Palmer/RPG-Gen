/// Reading a side question's odds (the probabilities of its answer words, one map per option order): the share of an
/// answer among the offered words, and the verdicts that need an answer in every order. One home for what each
/// question once wrote for itself.
module RPGGen.Core.Odds

open FsToolkit.ErrorHandling

/// The least mass the offered words must hold in an order for its odds to count.
let leastMass = 0.5

/// The share of each offered word in one order's odds (normalised over the offered words); None when they hold less
/// than `leastMass`.
let private share (words: string list) (found: Map<string, float>) =
    let get word = found.TryFind word |> Option.defaultValue 0.0
    let mass = words |> List.sumBy get
    if mass < leastMass then None else Some(fun word -> get word / mass)

/// Each order's shares; None when there are no orders or any order has no odds or too little mass.
let sharesInEveryOrder (words: string list) (odds: Map<string, float> option list) =
    odds
    |> List.map (Option.bind (share words))
    |> List.sequenceOptionM
    |> Option.filter (List.isEmpty >> not)

/// `answer` has at least `threshold` of the odds (normalised over `words`) in every order. False on any missing odds
/// or no orders.
let allAtLeast (threshold: float) (words: string list) (answer: string) (odds: Map<string, float> option list) =
    sharesInEveryOrder words odds
    |> Option.exists (List.forall (fun order -> order answer >= threshold))

/// The first of `words` that every order gives at least `threshold` of the odds, normalised over `words`. None on
/// any missing odds, no orders, or no word clear in all of them.
let verdict (threshold: float) (words: string list) (odds: Map<string, float> option list) =
    sharesInEveryOrder words odds
    |> Option.bind (fun orders ->
        words |> List.tryFind (fun word -> orders |> List.forall (fun order -> order word >= threshold)))
