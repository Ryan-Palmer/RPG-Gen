/// What people have told the party that may be about a place it now comes to (#498, docs/design/told-places.md section 6).
/// Nothing is stored: the pages hold it. Which of it is about the place, one closed question says.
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

/// What is said on a page: the words in its beat that a hero does not say, and what it adds to the lore and the facts.
let private onPage (party: Set<string>) (page: Page) : Telling list =
    let named =
        says.Matches page.Beat
        |> Seq.map (fun found -> found.Groups[2].Value.Trim(), found.Groups[1].Value.Trim())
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

    let away =
        List.zip pages (Pacing.worldsOf pages)
        |> List.rev
        |> List.takeWhile (fun (_, after) -> after.PartyLocation <> place)
        |> List.rev
        |> List.map fst

    let tellings =
        away
        |> List.collect (onPage party)
        |> List.filter (fun telling -> telling.Says.Contains ' ' && not (PlayersView.namesHidden seen telling.Says))
        |> List.distinctBy _.Says

    List.skip (max 0 (tellings.Length - most)) tellings
