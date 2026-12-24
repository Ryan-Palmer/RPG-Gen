/// Did they all go (#435, docs/design/on-the-way-cause.md)? The state moves the party on some pages where only one hero went, or
/// nobody did. An event that waits for the party at that place is told once, so before it is told a closed question on the
/// page's beat asks of each hero whether they are still at the old place. It changes no move: it only holds the event.
module RPGGen.Core.AllThere

let still = "HERE"
let gone = "GONE"
let answers = [ still; gone ]

/// The page that moved the party, as the question reads it.
type Question =
    {
        /// Where the party was as the page began.
        Here: Location
        /// Names of the place the page moved them to first, then of places it made without entering and of those next door.
        Others: string list
        /// The members who can walk. The fallen are carried.
        Walking: string list
        /// The summaries of the last pages before it, oldest first, at most three.
        Earlier: string list
        Input: string
        Beat: string
    }

/// At most this many places beside the one they went to.
let private mostOthers = 7

/// `beside`: the places made without entering, then those next door, by name.
let question (here: Location) (movedTo: string) (beside: string list) walking earlier input beat =
    { Here = here
      Others =
        movedTo :: (beside |> List.distinct |> List.filter ((<>) here.Name) |> List.truncate mostOthers)
        |> List.distinct
      Walking = walking
      Earlier = earlier
      Input = input
      Beat = beat }

/// The least mean share over the option orders that settles a hero.
let threshold = 0.7

/// Has this hero gone? None: no clear answer.
let private hasGone (odds: Map<string, float> option list) =
    Odds.sharesInEveryOrder answers odds
    |> Option.bind (fun orders ->
        let mean word = orders |> List.averageBy (fun order -> order word)

        if mean gone >= threshold then Some true
        elif mean still >= threshold then Some false
        else None)

/// Whether the event is held: every hero has a clear answer, and one of them at least is still there. `heroes`: the odds in
/// each order, for each hero asked about. In doubt the event is told.
let holds (heroes: Map<string, float> option list list) =
    let left = heroes |> List.map hasGone
    List.forall Option.isSome left && List.contains (Some false) left
