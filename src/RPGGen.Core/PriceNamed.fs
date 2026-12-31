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

/// The sums are no price of theirs: what they owe the party, or what a job told of on this page pays.
let private isReward (world: World) (page: Page) (person: Character) (sums: Set<int>) =
    page.Events
    |> List.exists (fun event -> event.IsPromiseMade || event.IsQuestStarted || event.IsJobTold)
    || Promises.opened world
       |> List.exists (fun promise -> promise.From = person.Id && sums.Contains promise.Amount)

/// The offer that stands: on the last page, no round of a fight, somebody who is still here, can deal and is no enemy named a sum, and no hero's
/// coin moved yet. `world`: the players' view.
let standing (world: World) (pages: Page list) : Offer option =
    let isDealt (page: Page) =
        page.Events
        |> List.exists (function
            | GoldChanged(who, _) -> List.contains who world.Party
            | _ -> false)

    pages
    |> List.tryLast
    |> Option.filter (fun page ->
        page.Round.IsNone && world.Combat.IsNone && not (isDealt page) && (Dangers.live pages world).IsNone)
    |> Option.bind (fun page ->
        Asked.company world
        |> List.filter (fun person -> person.Attitude <> Hostile)
        |> List.tryPick (fun person ->
            lastSaid page.Beat person
            |> Option.filter (fun says ->
                let sums = Text.sums says
                not sums.IsEmpty && not (isReward world page person sums))
            |> Option.map (fun says -> { By = person; Says = says })))

/// Read as a yes only when nearly all the odds say so in both orders: coin that nobody meant to pay is worse than a yes said twice.
let isYes (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES" odds

/// Who makes the deal: the one hero whom the words name (not one it is for), else the hero who spoke to them of it on the page before, else the
/// first who acted there, else the first who can act.
let dealer (world: World) (pages: Page list) (offer: Offer) (input: string) : CharacterId option =
    let able = World.heroes world |> List.filter Sheet.canAct

    let named =
        match
            able
            |> List.filter (fun hero ->
                Cues.namesSomeone hero.Name (Id.character hero.Id) input
                && not (TypedDeal.isReceiver world hero.Id input))
        with
        | [ one ] -> Some one.Id
        | _ -> None

    let acts =
        pages
        |> List.tryLast
        |> Option.map _.Actions
        |> Option.defaultValue []
        |> List.filter (fun action -> able |> List.exists (fun hero -> hero.Id = action.Actor))

    let withThem =
        acts |> List.tryFind (_.Intent >> Cues.namesSomeone offer.By.Name (Id.character offer.By.Id))

    named
    |> Option.orElse (withThem |> Option.orElse (List.tryHead acts) |> Option.map _.Actor)
    |> Option.orElse (able |> List.tryHead |> Option.map _.Id)

/// The act that the yes is. The Resolver reads the page before, which says what the price is for.
let act (world: World) (offer: Offer) (dealer: CharacterId) : PlannedAction =
    { Actor = dealer
      Intent =
        $"{World.characterName world dealer} says yes to {offer.By.Name}'s price, and the deal is done now, at that price: “{offer.Says}”"
      Kind = NoRoll "a price that was named is agreed to" }
