/// A yes to a price (#621, docs/design/yes-to-a-price.md). Whoever reads the player's words does not see the page before, so "Yes, do that,
/// please" was read as anything at all. The page keeps who named a price and in what words (`Replies.toldAfter`): when the words
/// only say yes to it, code writes the act.
module RPGGen.Core.PriceNamed

/// The price that somebody here named on the page just read, in their own words.
type Offer = { By: Character; Says: string }

/// The beat's last words of this person, when the beat ends with them as code writes it.
let private lastSaid (beat: string) (person: Character) =
    let opening = $"{person.Name} says: “"

    match beat.LastIndexOf opening with
    | -1 -> None
    | start ->
        let said = beat.Substring(start + opening.Length)

        match said.IndexOf '”' with
        | -1 -> None
        | finish -> Some(said.Substring(0, finish))

/// The offer that stands: on the last page, no round of a fight, somebody who is still here and can deal named a sum. `world`: the players' view.
let standing (world: World) (pages: Page list) : Offer option =
    pages
    |> List.tryLast
    |> Option.filter (fun page -> page.Round.IsNone && world.Combat.IsNone)
    |> Option.bind (fun page ->
        Asked.company world
        |> List.tryPick (fun person ->
            lastSaid page.Beat person
            |> Option.filter (fun says -> not (Text.sums says).IsEmpty)
            |> Option.map (fun says -> { By = person; Says = says })))

/// Read as a yes only when nearly all the odds say so in both orders: coin that nobody meant to pay is worse than a yes said twice.
let isYes (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES" odds

/// Who makes the deal: the one hero whom the words name, else the hero who asked on the page before, else the first who can act.
let dealer (world: World) (pages: Page list) (input: string) : CharacterId option =
    let able = World.heroes world |> List.filter Sheet.canAct

    let named =
        match able |> List.filter (fun hero -> Cues.namesSomeone hero.Name (Id.character hero.Id) input) with
        | [ one ] -> Some one.Id
        | _ -> None

    let asker =
        pages
        |> List.tryLast
        |> Option.map _.Actions
        |> Option.defaultValue []
        |> List.map _.Actor
        |> List.tryFind (fun actor -> able |> List.exists (fun hero -> hero.Id = actor))

    named |> Option.orElse asker |> Option.orElse (able |> List.tryHead |> Option.map _.Id)

/// The act that the yes is. The Resolver reads the page before, which says what the price is for.
let act (offer: Offer) (dealer: CharacterId) : PlannedAction =
    { Actor = dealer
      Intent = $"says yes to {offer.By.Name}'s price, and the deal is done now, at that price: “{offer.Says}”"
      Kind = NoRoll "a price that was named is agreed to" }
