/// Net counters (#259; docs/evals.md "Nets"): for each guard ("net"), how often it was asked, fired and changed the
/// outcome, read from saved pages, so a net that has stopped earning its keep can be found and cut. Information only.
module RPGGen.Eval.NetMetrics

open RPGGen.Core
open RPGGen.Engine

/// One net's counts. A count no page recorded (a run saved before its key) is None, never 0.
type NetCount =
    {
        Net: string
        /// Questions asked, or for a code check the actions it looked at.
        Asked: int option
        /// Pages on which the net's side question took time (its seconds key above 0): the one asked count that runs
        /// saved before #259 hold.
        AskedPages: int option
        /// Times the net's verdict was the one that intervened (a refusal, a drop, an answer used).
        Fired: int option
        /// Times the page came out otherwise because of it.
        Changed: int option
    }

type StoryNets = { Nets: NetCount list }

/// The sum of `key` over the pages that recorded it; None when none did.
let private summed (pages: Page list) (key: Nets.Key option) =
    key
    |> Option.bind (fun key ->
        match pages |> List.choose (fun page -> page.Timings.TryFind key.Name) with
        | [] -> None
        | counts -> Some(counts |> List.sumBy (round >> int)))

/// Pages whose `key` seconds are above 0; None when no page recorded it.
let private pagesAsked (pages: Page list) (key: Nets.Key option) =
    key
    |> Option.bind (fun key ->
        match pages |> List.choose (fun page -> page.Timings.TryFind key.Name) with
        | [] -> None
        | seconds -> Some(seconds |> List.filter (fun spent -> spent > 0.0) |> List.length))

let private ofKeys (pages: Page list) (net: Nets.Net) =
    { Net = net.Name
      Asked = summed pages net.Asked
      AskedPages = pagesAsked pages net.Seconds
      Fired = summed pages net.Fired
      Changed = summed pages net.Changed }

/// How the refusals of the legality question (#245) began: it is gone (#261), and saved runs still hold them.
let legalityWords = "the story so far has not given"

/// A first answer's rejection by the page's denials (#244): a `Denials.isDenial` reason that is not the legality
/// question's own refusal.
let private denied (rejection: Rejection) =
    rejection.Errors
    |> List.exists (fun error -> Denials.isDenial error && not (error.Contains legalityWords))

/// The denials' firings on each page's first answer (`FirstRejected` when a repair ran, else `Rejected`), read from
/// the stored reasons, so every saved run fills it. The repair is left out: a kept first answer would count twice.
let private denials (pages: Page list) =
    let count =
        pages
        |> List.sumBy (fun page ->
            page.FirstRejected |> Option.defaultValue page.Rejected |> List.filter denied |> List.length)

    { Net = "denials"
      Asked = None
      AskedPages = None
      Fired = Some count
      Changed = Some count }

/// The Interpreter's code checks, from the pages' traces (#259) in the order they ran; none in a run saved before.
let private guards (pages: Page list) =
    let verdicts =
        pages
        |> List.collect (fun page -> page.Interpreted |> Option.map _.Guards |> Option.defaultValue [])

    verdicts
    |> List.map _.Guard
    |> List.distinct
    |> List.map (fun guard ->
        let mine = verdicts |> List.filter (fun verdict -> verdict.Guard = guard)
        let fired = mine |> List.sumBy _.Fired

        { Net = guard
          Asked = Some(mine |> List.sumBy _.Asked)
          AskedPages = None
          Fired = Some fired
          Changed = Some fired })

/// A story's nets: the Interpreter's checks, the page timings' (`Nets.all`), then the denials.
let ofPages (pages: Page list) : StoryNets =
    { Nets = guards pages @ (Nets.all |> List.map (ofKeys pages)) @ [ denials pages ] }

/// The sum of a count over stories; None when no story recorded it.
let private pooled (counts: int option list) =
    match List.choose id counts with
    | [] -> None
    | recorded -> Some(List.sum recorded)

/// Totals over stories: each net in the order it first appears, each count None when no story recorded it.
let overall (stories: StoryNets list) : StoryNets =
    let nets = stories |> List.collect _.Nets

    { Nets =
        nets
        |> List.map _.Net
        |> List.distinct
        |> List.map (fun net ->
            let mine = nets |> List.filter (fun count -> count.Net = net)

            { Net = net
              Asked = pooled (mine |> List.map _.Asked)
              AskedPages = pooled (mine |> List.map _.AskedPages)
              Fired = pooled (mine |> List.map _.Fired)
              Changed = pooled (mine |> List.map _.Changed) }) }
