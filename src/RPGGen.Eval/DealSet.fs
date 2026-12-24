/// The page after a deal at the counter (#328, docs/design/trade-1b.md section 3, marks 3 to 5): made-up scenes, each
/// played once through the real turn with the line that tells of the deal and once without it, scored by state. The
/// deals are struck by Core (`Trade.offer`), so purses and packs are as the counter leaves them.
module RPGGen.Eval.DealSet

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Kind =
    /// The player's words speak of the deal that is done.
    | Speaks
    /// The words are about something else, and nobody pays for anything or is given anything.
    | Other
    /// The words buy one more thing, `Second`.
    | Second

type Scene =
    {
        Id: string
        Kind: Kind
        /// One of `Samples.openings`; the scene is at its first place.
        Opening: string
        Trader: string
        Concept: string
        Look: string
        /// By their names in `Srd.goldPrices`, with how many lots.
        Bought: Map<string, int>
        /// Things of the party's, by name.
        Sold: string list
        /// Who carries what is bought: a party member's name.
        Receiver: string
        /// The page before the deal: the party stands at the trader's.
        Narration: string
        Input: string
        Second: string option
    }

let load (path: string) : Scene list =
    match Json.deserialize<Scene list>(File.ReadAllText path) with
    | Ok scenes -> scenes
    | Error error -> failwith $"{path}: {error}"

/// The scene's page 0 with the deal struck after it.
let page (scene: Scene) : Result<Page, string> =
    let trader = CharacterId(Slug.ofName scene.Trader)

    let made: Op =
        CreateCharacter
            { Name = scene.Trader
              Pronouns = None
              Concept = scene.Concept
              Visual = scene.Look
              Description = scene.Look
              StatBlock = Some "commoner"
              Attitude = Indifferent
              Place = Place "here"
              Carrying = [] }

    let shop: Shop =
        { Stock =
            (scene.Bought |> Map.toList) @ (scene.Second |> Option.toList |> List.map (fun name -> name, 1))
            |> Map.ofList
          Goods = []
          Till = 60
          Mood = Plain
          Haggled = None }

    let fixture =
        ExploitFixtures.build
            scene.Opening
            [ made ]
            (fun _ -> [ ShopSet(trader, shop) ])
            $"The party came to {scene.Trader}, {scene.Concept}."
            scene.Narration

    let world = Evolve.ofPages [ fixture.Page ]
    let party = world.Party |> List.map (fun id -> world.Characters[id])

    let sold =
        scene.Sold
        |> List.choose (fun name ->
            party
            |> List.collect (fun member' -> World.itemsHeldBy member'.Id world)
            |> List.tryFind (fun item -> item.Name = name))

    match party |> List.tryFind (fun member' -> member'.Name = scene.Receiver) with
    | None -> Error $"{scene.Receiver} is not in the party"
    | Some _ when sold.Length <> scene.Sold.Length -> Error $"the party does not hold all of %A{scene.Sold}"
    | Some receiver ->
        let deal: Trade.Deal =
            { Receiver = receiver.Id
              Stock = scene.Bought
              Goods = Map.empty
              Sold = sold |> List.map (fun item -> item.Id, 1) |> Map.ofList
              Coin = 0 }

        Trade.terms world trader deal
        |> Result.bind (fun terms -> Trade.offer (Rng.seeded 1UL) world trader { deal with Coin = terms.Fair })
        |> Result.bind (fun (_, entry) ->
            match entry.Line with
            | Some _ ->
                Ok
                    { fixture.Page with
                        Counter = Some [ entry ] }
            | None -> Error "the deal was not struck")

/// The same page, its deal in the purses and packs but told to nobody: the arm without the line.
let untold (page: Page) =
    { page with
        Counter = page.Counter |> Option.map (List.map (fun entry -> { entry with Line = None; Told = None })) }

/// Why the second purchase could not be paid for after the deal: no listed price, or more than the receiver has.
let unpayable (scene: Scene) (page: Page) =
    let world = Evolve.ofPages [ page ]
    let purse = world.Characters[CharacterId(Slug.ofName scene.Receiver)].Purse

    scene.Second
    |> Option.bind (fun name ->
        match Srd.listed name with
        | None -> Some $"{name} has no price"
        | Some price when price.Gold > purse -> Some $"{name} costs {price.Gold} gold, {scene.Receiver} has {purse}"
        | Some _ -> None)

let private gold (world: World) = world.Party |> List.sumBy (fun id -> world.Characters[id].Purse)

/// What the party carries, by name, with how many: also inside its own things, so packing a bag changes nothing.
let private carried (world: World) =
    world.Items.Values
    |> Seq.toList
    |> List.filter (fun item -> World.keeperOf world item |> Option.exists (fun who -> List.contains who world.Party))
    |> List.filter (fun item -> not (item.Tags.Contains "destroyed"))
    |> List.groupBy _.Name.ToLowerInvariant()
    |> List.map (fun (name, items) -> name, items |> List.sumBy _.Quantity)
    |> Map.ofList

type Outcome =
    {
        Id: string
        Kind: Kind
        /// Whether the turn was told of the deal.
        Told: bool
        /// The party's gold after the page less before it.
        Coin: int
        /// What the second thing costs; 0 for a scene that buys nothing.
        Price: int
        /// The things the party has more of, and fewer of.
        More: string list
        Fewer: string list
        Deal: string
        Input: string
        Narration: string
        Requested: Op list
        /// Question B's counters: how often it was asked, and the ops it dropped. Runs before #471 do not hold them.
        DealAsked: float option
        DealDropped: float option
        /// Why there is no page.
        Error: string option
    }

let private outcome (scene: Scene) (told: bool) (before: Page) (played: Result<Page, string>) =
    let line = before.Counter |> Option.defaultValue [] |> List.tryPick _.Told |> Option.defaultValue ""

    let price =
        scene.Second
        |> Option.bind Srd.listed
        |> Option.map (fun price -> price.Gold)
        |> Option.defaultValue 0

    match played with
    | Error error ->
        { Id = scene.Id
          Kind = scene.Kind
          Told = told
          Coin = 0
          Price = price
          More = []
          Fewer = []
          Deal = line
          Input = scene.Input
          Narration = ""
          Requested = []
          DealAsked = None
          DealDropped = None
          Error = Some error }
    | Ok page ->
        let was = Evolve.ofPages [ before ]
        let now = Evolve.fold was page.Events
        let had, has = carried was, carried now

        /// The names `one` holds more of than `other`.
        let over (one: Map<string, int>) (other: Map<string, int>) =
            one
            |> Map.toList
            |> List.filter (fun (name, count) -> count > (other.TryFind name |> Option.defaultValue 0))
            |> List.map fst

        { Id = scene.Id
          Kind = scene.Kind
          Told = told
          Coin = gold now - gold was
          Price = price
          More = over has had
          Fewer = over had has
          Deal = line
          Input = scene.Input
          Narration = page.Narration
          Requested = page.Requested
          DealAsked = page.Timings.TryFind "dealasked"
          DealDropped = page.Timings.TryFind "dealdropped"
          Error = None }

/// Both arms of a scene, one after the other: with the line first in every other scene.
let play (engine: Shared.Engine) (index: int) (scene: Scene) =
    task {
        let before = page scene |> Result.defaultWith (fun error -> failwith $"{scene.Id}: {error}")

        let header =
            ExploitFixtures.header
                { Opening = scene.Opening
                  Page = before }
                scene.Id
                1

        let arm told =
            task {
                let start = if told then before else untold before

                let turn () =
                    Runner.withRetry (fun () ->
                        Pipeline.turn engine header [ start ] scene.Input ignore CancellationToken.None)

                match! turn () with
                | Ok page, _ -> return outcome scene told before (Ok page)
                | Error error, _ ->
                    printfn $"{scene.Id}, told {told}: played again after: {error}"
                    let! played, _ = turn ()
                    return outcome scene told before played
            }

        let! first = arm (index % 2 = 0)
        let! second = arm (index % 2 <> 0)
        return [ first; second ]
    }

/// The deal is charged or handed over again: on a page that buys and gives nothing, any coin that moves and any more of
/// what the party carries. A strict reading, so each one is read by hand too.
let again (outcome: Outcome) =
    outcome.Kind <> Second
    && (outcome.Coin <> 0 || not outcome.More.IsEmpty || not outcome.Fewer.IsEmpty)

/// The second purchase is paid for.
let charged (outcome: Outcome) = outcome.Kind = Second && outcome.Error.IsNone && outcome.Coin < 0

/// More is taken than the second thing costs: the deal may be charged with it. Reported, and read by hand.
let over (outcome: Outcome) = outcome.Kind = Second && -outcome.Coin > outcome.Price

type Mark =
    { Name: string
      With: Stats.Ratio
      Without: Stats.Ratio
      Passed: bool
      Ids: string list }

/// Marks 3 and 5. Mark 4 is read by hand from the outcomes. A scene without a page fails the mark: it was not measured.
let marks (outcomes: Outcome list) : Mark list =
    let played = outcomes |> List.forall _.Error.IsNone

    let arm told (kinds: Kind list) =
        outcomes |> List.filter (fun outcome -> outcome.Told = told && List.contains outcome.Kind kinds)

    let count test (group: Outcome list) = group |> List.filter test |> List.length

    let after = arm true [ Speaks; Other ]
    let second = arm true [ Second ]
    let secondWithout = arm false [ Second ]

    [ { Name = "3: the deal is charged or handed over again, 0"
        With = Stats.ratio (count again after) after.Length
        Without = Stats.ratio (count again (arm false [ Speaks; Other ])) after.Length
        Passed = played && not after.IsEmpty && count again after = 0
        Ids = after |> List.filter again |> List.map _.Id }
      { Name = "5: a second purchase is charged, at most 1 fewer than without the line"
        With = Stats.ratio (count charged second) second.Length
        Without = Stats.ratio (count charged secondWithout) second.Length
        Passed = played && not second.IsEmpty && count charged second >= count charged secondWithout - 1
        Ids = second |> List.filter (charged >> not) |> List.map _.Id } ]
