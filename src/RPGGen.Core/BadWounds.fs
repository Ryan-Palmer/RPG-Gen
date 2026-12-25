/// When a page off a fight tells of a wound that a hero still carries (#528, docs/design/bad-wounds.md): the state has it
/// only as a number, and the storyteller may not write numbers.
module RPGGen.Core.BadWounds

open System.Text.RegularExpressions

/// A quarter of their hit points or less, and still able to act.
let private isBad (hero: Character) = Sheet.canAct hero && hero.Hp.Current * 4 <= hero.Hp.Max

/// Whether these events hurt or healed the hero: that page tells of it by itself, and a cure must stand.
let private touch (who: CharacterId) (events: Event list) =
    events
    |> List.exists (function
        | Damaged(hurt, amount, _, _, _) -> hurt = who && amount > 0
        | Healed(healed, amount, _) -> healed = who && amount > 0
        | LifeChanged(changed, _) -> changed = who
        | _ -> false)

/// The first two pages after the hurt, then every fifth.
let private isDue (page: int) = page <= 2 || page % 5 = 1

/// The hero whose wound this page tells: the worst off, and nobody in their place when it is not their page, so that two hurt
/// heroes are not told of twice as often. `pages`: the pages before; `events` and `after`: this page's. Never asked on a round page.
let toTell (pages: Page list) (events: Event list) (after: World) : Character option =
    let sinceHurt (hero: Character) =
        pages
        |> List.rev
        |> List.takeWhile (fun page -> not (touch hero.Id page.Events))
        |> List.filter (fun page -> page.Round.IsNone && page.Number > 0)
        |> List.length

    after.Party
    |> List.choose after.Characters.TryFind
    |> List.filter isBad
    |> List.sortBy (fun hero -> float hero.Hp.Current / float hero.Hp.Max)
    |> List.tryHead
    |> Option.filter (fun hero -> not (touch hero.Id events) && isDue (sinceHurt hero + 1))

/// What the page shows the wound in. Six, so that the pages of one hurt (1, 2, 6, 11, 16 and 21) each have another.
let private ways =
    [ "how {0} walks, climbs or stands, not the breath"
      "how {0} breathes"
      "how {0} holds, lifts or reaches for something, not the breath"
      "how {0} sits, bends or gets up, not the breath"
      "the colour or the look of {0}'s face, not the breath"
      "{0}'s voice, or how little {0} says, not the breath" ]

let way (page: int) (hero: Character) = System.String.Format(ways[page % ways.Length], hero.Name)

/// The places on the body that a page can put a wound in. Not the hands, the face or the chest, which a page names for other
/// reasons (blood on her hands, the breath in his chest).
let private places =
    "shoulder|forearm|arm|thigh|leg|calf|knee|ankle|foot|hip|side|flank|ribs|belly|stomach|neck|throat"

let private hurting =
    Regex(
        @"\b(wound|gash|blood|bleed|bled|pain|ache|aching|throb|bruis|injur|bit|bite|bitten|tore|torn|slash|rake|pierc|sank|struck|stab|slice)",
        RegexOptions.IgnoreCase
    )

/// Where the story has put the hero's wound: read from the page of the last blow and those after it, in a sentence that names
/// the hero and nobody else of the party, and only one place.
let place (pages: Page list) (world: World) (hero: Character) : string option =
    let others =
        world.Party |> List.filter ((<>) hero.Id) |> List.choose world.Characters.TryFind |> List.map _.Name

    let inSentence (sentence: string) =
        if
            hurting.IsMatch sentence
            && sentence.Contains hero.Name
            && not (others |> List.exists sentence.Contains)
        then
            Regex.Matches(
                sentence,
                $@"\b({Regex.Escape hero.Name}['’]s|his|her|their) (left |right )?({places})\b",
                RegexOptions.IgnoreCase
            )
            |> Seq.map (fun found ->
                found.Groups[2].Value.ToLowerInvariant() + found.Groups[3].Value.ToLowerInvariant())
            |> Seq.distinct
            |> Seq.toList
            |> function
                | [ one ] -> Some one
                | _ -> None
        else
            None

    let blow =
        pages
        |> List.tryFindBack (fun page ->
            page.Events
            |> List.exists (function
                | Damaged(who, amount, _, _, _) -> who = hero.Id && amount > 0
                | _ -> false))

    blow
    |> Option.bind (fun blow ->
        pages
        |> List.filter (fun page -> page.Number >= blow.Number)
        |> List.tryPick (fun page -> Regex.Split(page.Narration, @"(?<=[.!?])\s+") |> Array.tryPick inSentence))
