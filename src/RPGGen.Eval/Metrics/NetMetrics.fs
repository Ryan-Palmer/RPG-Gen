/// Net counters (#259; docs/evals.md "Nets"): for each guard ("net"), how often it was asked, fired and changed the
/// outcome, read from saved pages, so a net that has stopped earning its keep can be found and cut. Information only.
module RPGGen.Eval.NetMetrics

open RPGGen.Core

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

/// A shadow count: an earlier layer hid what a later one would have asked about.
type ShadowCount =
    {
        /// The earlier layer that acted.
        Earlier: string
        /// The later layer it kept from asking.
        Later: string
        Count: int option
    }

type StoryNets =
    { Nets: NetCount list
      Shadows: ShadowCount list }

/// Where a net's counts are kept in a page's timings.
type private Keys =
    { Net: string
      Asked: string option
      Seconds: string option
      Fired: string option
      Changed: string option }

let private keys net asked seconds fired changed =
    { Net = net
      Asked = asked
      Seconds = seconds
      Fired = fired
      Changed = changed }

/// The nets kept in the page timings, Interpreter side first, then the Resolver's, then a fight's. The keys are
/// `Resolve.pageTimings`' and `Pipeline`'s; a code drop's firing is its change.
let private timed =
    [ keys "attack" (Some "attackasked") (Some "attacker") (Some "attackchanged") (Some "attackchanged")
      keys "missedCast" (Some "spellasked") (Some "caster") (Some "spellmade") (Some "spellmade")
      keys "blow" (Some "blowasked") (Some "blowcheck") (Some "blowplayed") (Some "blowplayed")
      keys "target" (Some "targetasked") (Some "targets") None None
      keys "stickyDc" None None (Some "dckept") (Some "dcchanged")
      keys "objects" None (Some "objects") (Some "objectrefused") (Some "objectrefused")
      keys "owner" (Some "ownerasked") (Some "ownercheck") (Some "ownerother") None
      // The person asked (#263): the reader fires when it finds an ask, the person when they say no.
      keys "asked" None (Some "askedcheck") (Some "personasked") None
      keys "person" (Some "personasked") (Some "personcheck") (Some "personno") None
      // Someone asked to join the party (#224): it fires when they come.
      keys "join" (Some "joinasked") (Some "joincheck") (Some "joinyes") None
      keys "roll" (Some "rollasked") (Some "rollcheck") (Some "rollsettled") (Some "rollsettled")
      keys "rest" (Some "restasked") (Some "restcheck") None (Some "restadded")
      keys "noMagic" (Some "magicasked") (Some "magiccheck") (Some "magicrefused") (Some "magicrefused")
      keys "ruling" (Some "rulingasked") (Some "rulingcheck") (Some "rulingused") None
      keys "fallDamage" None None (Some "falldropped") (Some "falldropped")
      keys "shapeMoves" None None (Some "shapedropped") (Some "shapedropped")
      keys "ruleDrops" None None (Some "ruledropped") (Some "ruledropped")
      keys "fixPrices" None None (Some "pricefixed") (Some "pricefixed")
      keys "hostile" (Some "hostileasked") (Some "hostilecheck") (Some "hostiledemoted") (Some "hostiledemoted")
      keys "quest" (Some "questasked") (Some "questcheck") (Some "questheld") (Some "questheld")
      keys "slip" (Some "slipasked") (Some "slipcheck") (Some "slipchanged") (Some "slipchanged")
      keys "sale" (Some "saleasked") (Some "salecheck") (Some "saleturned") (Some "saleturned")
      keys "payerGear" (Some "gearasked") (Some "gearcheck") (Some "geardropped") (Some "geardropped")
      keys "coinsTwice" None None (Some "coinsdropped") (Some "coinsdropped")
      keys "careTwice" None None (Some "caredropped") (Some "caredropped")
      keys "partyMove" None (Some "movecheck") None (Some "movemade")
      keys "legality" (Some "legalasked") (Some "legalcheck") (Some "legalrefused") (Some "legalrefused")
      keys "companion" (Some "companionasked") (Some "companioncheck") (Some "companionheld") (Some "companionstayed")
      // The cast step's seconds are above 0 with nobody to ask, so they count no asked pages.
      keys "cast" (Some "castasked") None None None
      keys "tiebreak" (Some "tiebreakasked") None None (Some "tiebreakoverturned")
      keys "foeOrders" None None (Some "foefallbacks") (Some "foefallbacks")
      keys "fightHarm" None None (Some "harmdropped") (Some "harmdropped")
      keys "fightXp" None None (Some "xpdropped") (Some "xpdropped")
      keys "fightProne" None None (Some "pronedropped") (Some "pronedropped") ]

/// The shadow counts kept in the page timings.
let private shadows = [ "refuseAbsent", "attack", "absentshadow"; "denials", "legality", "legalshadow" ]

/// The sum of `key` over the pages that recorded it; None when none did.
let private summed (pages: Page list) (key: string option) =
    key
    |> Option.bind (fun key ->
        match pages |> List.choose (fun page -> page.Timings.TryFind key) with
        | [] -> None
        | counts -> Some(counts |> List.sumBy (round >> int)))

/// Pages whose `key` seconds are above 0; None when no page recorded it.
let private pagesAsked (pages: Page list) (key: string option) =
    key
    |> Option.bind (fun key ->
        match pages |> List.choose (fun page -> page.Timings.TryFind key) with
        | [] -> None
        | seconds -> Some(seconds |> List.filter (fun spent -> spent > 0.0) |> List.length))

let private ofKeys (pages: Page list) (net: Keys) =
    { Net = net.Net
      Asked = summed pages net.Asked
      AskedPages = pagesAsked pages net.Seconds
      Fired = summed pages net.Fired
      Changed = summed pages net.Changed }

/// A first answer's rejection by the page's denials (#244): a `Denials.isDenial` reason that is not the legality
/// question's own refusal.
let private denied (rejection: Rejection) =
    rejection.Errors
    |> List.exists (fun error -> Denials.isDenial error && not (error.Contains Legality.questionWords))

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

/// A story's nets and shadow counts.
let ofPages (pages: Page list) : StoryNets =
    { Nets = guards pages @ (timed |> List.map (ofKeys pages)) @ [ denials pages ]
      Shadows =
        shadows
        |> List.map (fun (earlier, later, key) ->
            { Earlier = earlier
              Later = later
              Count = summed pages (Some key) }) }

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
              Changed = pooled (mine |> List.map _.Changed) })
      Shadows =
        stories
        |> List.collect _.Shadows
        |> List.groupBy (fun shadow -> shadow.Earlier, shadow.Later)
        |> List.map (fun ((earlier, later), counts) ->
            { Earlier = earlier
              Later = later
              Count = pooled (counts |> List.map _.Count) }) }
