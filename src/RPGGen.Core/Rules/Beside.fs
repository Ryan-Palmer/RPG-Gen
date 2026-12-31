/// People whom a page has with the heroes while the log has them elsewhere (#573, docs/design/log-behind.md): mostly
/// somebody left behind when the party moved, and simply there on the next page. One question about each, after the page
/// (Engine BesideStep); a sure answer puts them there in the log, so that an event waits no longer for somebody who is there.
module RPGGen.Core.Beside

open System
open System.Text.RegularExpressions

/// Where the page leaves the person.
[<RequireQualifiedAccess>]
type Where =
    | With
    | Apart
    /// Only spoken or thought of.
    | Told

let letters = [ "A"; "B"; "C" ]

/// The answers as each order lists them.
let orders =
    let listed = [ Where.With; Where.Apart; Where.Told ]
    [ listed; List.rev listed ]

/// The least share that a sure answer has in every order.
let private sure = 0.95

/// Is the person with the heroes? `answers`: each order asked, with the odds of its letters.
let isWith (answers: (Where list * Map<string, float> option) list) =
    not answers.IsEmpty
    && answers
       |> List.forall (fun (order, odds) ->
           let letter = letters[List.findIndex ((=) Where.With) order]
           Odds.allAtLeast sure letters letter [ odds ])

/// The most people asked about after one page.
let private mostAsked = 3

/// The people to ask about after the last of `pages`. The log has them elsewhere, and outside speech the page names them,
/// whole or by the part that means them alone ("Silas" for Silas the Sullen, #493). Whom only the plan names is not asked
/// about: the page may keep them unknown ("a hooded man"), and the move would tell the players who he is.
/// Not in a fight; not the dead or the held; not a foe, who comes only through the fight's budget; not somebody whom this
/// page itself moved or made; and nobody whose name another living person has too, or has in theirs ("Silt-Eye" and
/// "Silt-Eye's Creditor"): code cannot tell whom the page means, and would set a second Kaelen beside the first.
let asked (pages: Page list) : Character list =
    match List.rev pages with
    | last :: earlier when last.Number > 0 && last.Round.IsNone ->
        let before = Evolve.ofPages (List.rev earlier)
        let after = Evolve.fold before (Evolve.pageEvents last)

        if before.Combat.IsSome || after.Combat.IsSome then
            []
        else
            let told = Cues.outsideQuotes last.Narration

            let isInAnother (person: Character) =
                after.Characters.Values
                |> Seq.exists (fun other ->
                    other.Id <> person.Id
                    && other.Life <> Dead
                    && other.Name.Contains(person.Name, StringComparison.OrdinalIgnoreCase))

            // By a part of the name only when nobody else, dead or alive, has that word at all: with a Captain Silas beside them,
            // "Silas" is not Silas the Sullen far away.
            let isNamed (person: Character) =
                let others = after.Characters.Values |> Seq.filter (fun other -> other.Id <> person.Id) |> Seq.toList
                let own = PlayersView.ownNames person.Name
                let title = person.Name.Split(' ') |> Array.last

                // Somebody known by a title alone ("The Iron Warden") is not Warden Brannoch: the title before a name is his.
                let theirs, text =
                    if own.IsEmpty then
                        Set.singleton (title.ToLowerInvariant()),
                        Regex.Replace(told, $@"\b(?i:{Regex.Escape title})\s+(?=\p{{Lu}})", "")
                    else
                        own, told

                let names =
                    (others |> List.map (fun other -> EntityRef.Character other.Id, other.Name))
                    @ [ for place in after.Locations.Values -> EntityRef.Location place.Id, place.Name ]

                let isTheirsAlone =
                    others |> List.forall (fun other -> (Set.intersect theirs (Cues.words other.Name)).IsEmpty)

                // "The Captain" is all there is of that name, and may be the Captain Hale beside them.
                let isOnlyATitle = own.IsEmpty && person.Name.Equals($"The {title}", StringComparison.OrdinalIgnoreCase)

                ((isTheirsAlone || not isOnlyATitle)
                 && text.Contains(person.Name, StringComparison.OrdinalIgnoreCase))
                || (isTheirsAlone && PlayersView.opens names (EntityRef.Character person.Id, person.Name) text)

            after.Characters.Values
            |> Seq.filter (fun person ->
                person.Kind = NonPlayer
                && not (World.isAway after person)
                && person.Life <> Dead
                && person.Attitude <> Hostile
                && not (Sheet.held person)
                && person.Location <> after.PartyLocation
                && (before.Characters.TryFind person.Id |> Option.map _.Location) = Some person.Location
                && not (isInAnother person)
                && isNamed person)
            |> Seq.truncate mostAsked
            |> Seq.toList
    | _ -> []
