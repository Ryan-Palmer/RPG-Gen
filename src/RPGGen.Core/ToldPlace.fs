/// What people have told the party that may be about a place it now comes to (#498, docs/design/told-places.md section 6).
/// Nothing is stored: the pages hold it. Whether one of them is about the place, a closed question about each says.
module RPGGen.Core.ToldPlace

open System.Text.RegularExpressions

type Telling =
    {
        /// Who said it; None when the page has it from nobody by name.
        By: string option
        Says: string
    }

/// No more than these are asked about, the newest.
let private most = 12

let private says = Regex(@"([^.!?“”""]+) says: “([^”]+)”")

/// Who speaks: a fight's lines end without a full stop, so what stands before "says" may hold more than the name.
let private speaker (names: string list) (before: string) =
    names
    |> List.filter before.EndsWith
    |> List.sortByDescending _.Length
    |> List.tryHead
    |> Option.defaultValue before

/// What is said on a page: the words in its beat that a hero does not say, and what it adds to the lore and the facts.
let private onPage (names: string list) (party: Set<string>) (page: Page) : Telling list =
    let named =
        says.Matches page.Beat
        |> Seq.map (fun found -> found.Groups[2].Value.Trim(), speaker names (found.Groups[1].Value.Trim()))
        |> Map.ofSeq

    let spoken =
        Speakers.quotations page.Beat
        |> List.map (Speakers.text page.Beat)
        |> List.map _.Trim('“', '”', '"', ' ')
        |> List.map (fun words ->
            { By = named.TryFind words
              Says = words })
        |> List.filter (fun telling -> telling.By |> Option.forall (party.Contains >> not))

    let kept =
        page.Events
        |> List.choose (function
            | LoreAdded text -> Some { By = None; Says = text }
            | FactSet(key, value) ->
                Some
                    { By = None
                      Says = $"""{key.Replace("-", " ")}: {value}""" }
            | _ -> None)

    spoken @ kept

/// What the party has been told since it last stood at `place`, oldest first, without what names anything hidden.
let since (pages: Page list) (world: World) (place: LocationId) : Telling list =
    let seen = PlayersView.seen pages "" world

    let party = world.Party |> List.choose world.Characters.TryFind |> List.map _.Name |> Set.ofList

    let names = world.Characters.Values |> Seq.map _.Name |> List.ofSeq

    let away =
        List.zip pages (Pacing.worldsOf pages)
        |> List.rev
        |> List.takeWhile (fun (_, after) -> after.PartyLocation <> place)
        |> List.rev
        |> List.map fst

    let tellings =
        away
        |> List.collect (onPage names party)
        |> List.filter (fun telling -> telling.Says.Contains ' ' && not (PlayersView.namesHidden seen telling.Says))
        |> List.distinctBy _.Says

    List.skip (max 0 (tellings.Length - most)) tellings

/// Where a telling's words put what they tell of.
type Where =
    | Here
    | Elsewhere
    | NotSaid

/// The options of the question about one telling, in its two orders.
let orders = [ [ Here; Elsewhere; NotSaid ]; [ NotSaid; Elsewhere; Here ] ]

/// The least share of "here" in either order (section 6 of the design page: set on the tuning set).
let private leastHere = 0.8

/// The share of "here" in one order; 0 when it has no odds.
let hereIn (order: Where list, odds: Map<string, float> option) =
    let letters = Creatures.letters order.Length

    Odds.sharesInEveryOrder letters [ odds ]
    |> Option.bind List.tryHead
    |> Option.map (fun share -> share letters[List.findIndex ((=) Here) order])
    |> Option.defaultValue 0.0

let isHere answer = hereIn answer >= leastHere

/// The telling that is surest about the place, by its answers; None when none is sure in both orders.
let chosen (asked: (Telling * (Where list * Map<string, float> option) list) list) : Telling option =
    asked
    |> List.filter (fun (_, answers) -> answers.Length = orders.Length && List.forall isHere answers)
    |> List.sortByDescending (snd >> List.map hereIn >> List.min)
    |> List.tryHead
    |> Option.map fst
