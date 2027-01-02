/// The trade screen's requests (#328, docs/design/trade-screen.md): what is on both sides of a trader's counter, what
/// the trader makes of the goods laid on it, an offer, and the last deal taken back. Core decides all of it
/// (Core's Trade); what comes of an offer is stored beside the page log (Store.appendCounter). No model call.
module RPGGen.Server.Counter

open System
open FsToolkit.ErrorHandling
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

/// Something on a shelf or in a pack.
type GoodView =
    {
        /// What the deal calls it: its name in the stock, or its item id.
        Key: string
        Name: string
        /// weapon | armor | shield | gear | treasure
        Category: string
        Description: string
        /// Its picture under /items (#649).
        Picture: string option
        /// "1d6 slashing", "Armour Class 16"
        Does: string option
        /// worn | in hand
        Worn: string option
        Lot: int
        Lots: int
        /// In all: a stack need not come out in whole lots.
        Quantity: int
        /// Whole gold for a lot: what the trader asks, or gives.
        Price: int
        /// Why it cannot be laid on the counter.
        Barred: string option
    }

type PackView =
    {
        Id: string
        Name: string
        /// Whole gold.
        Purse: int
        /// Not a dead member, whose pack is still there to sell from.
        MayCarry: bool
        Goods: GoodView list
    }

/// Both sides of the counter.
type CounterView =
    {
        /// The latest page, and how many offers were made on it before this view: an offer made on an older view is
        /// refused.
        Page: int
        Seen: int
        Trader: string
        Name: string
        /// warm | plain | cool
        Mood: string
        Till: int
        /// Plain goods, by their name in the stock, then the trader's own things.
        Stock: GoodView list
        Goods: GoodView list
        Packs: PackView list
        /// The last deal can be taken back.
        MayUndo: bool
    }

/// The offers from `From` gold up to the next one's.
type OfferView =
    {
        From: int
        /// fair | generous | hopeful | cheeky
        Offer: string
        /// What the die must show, or more.
        Roll: int option
        /// How the talker rolls it, when not one plain die: "with the lower of two dice".
        Dice: string option
    }

/// What the trader makes of the goods on the counter (Trade.Terms). Below the first of `Offers` is an insult, or, when
/// they are `Firm`, no offer at all.
type TermsView =
    { Gets: int
      Gives: int
      Kindness: int
      Price: int
      Fair: int
      Till: int
      Purse: int
      Firm: string option
      Offers: OfferView list }

/// What the browser sends: the trader; for terms and offers the goods and the gold; and the view its
/// tab shows.
type Request =
    { Trader: CharacterId
      Deal: Trade.Deal option
      Page: int option
      Seen: int option }

/// What an offer brought: the trader's answer and the roll, if there was one, and the counter as it is now.
type Reply =
    { Answer: string option
      Dice: StoryView.RollView option
      Counter: CounterView }

let private does (item: Item) =
    match item with
    | Sheet.ShieldItem shield -> Some $"+{shield.BaseAc} Armour Class"
    | Sheet.BodyArmorItem armor -> Some $"Armour Class {armor.BaseAc}"
    | _ ->
        match item.Kind with
        | Weapon key ->
            Srd.tryWeapon key
            |> Option.map (fun weapon -> $"{Dice.format weapon.Damage} {(string weapon.DamageType).ToLowerInvariant()}")
        | _ ->
            Potions.healing item
            |> Option.bind Srd.healDice
            |> Option.map (fun dice -> $"heals {Dice.format dice}")

let private goodView key worn price (good: Trade.Good) =
    { Key = key
      Name = good.Item.Name
      Category = StoryView.category good.Item
      Description = good.Item.Description
      Picture = ItemPicture.file good.Item
      Does = does good.Item
      Worn = worn
      Lot = good.Lot
      Lots = good.Lots
      Quantity = good.Item.Quantity
      Price = price good
      Barred = good.Barred }

let private entries (story: Store.Story) =
    story.Pages |> List.tryLast |> Option.bind _.Counter |> Option.defaultValue []

let private view (story: Store.Story) (trader: CharacterId) =
    result {
        let world = story.World
        let! person, shop = Trade.shopOf world trader
        let called = Strangers.ofPages story.Pages

        let pack (member': Character) =
            let worn (item: Item) =
                if not (member'.Equipped.Contains item.Id) then None
                elif item.Kind.IsArmor then Some "worn"
                else Some "in hand"

            { Id = Id.character member'.Id
              Name = member'.Name
              Purse = member'.Purse
              MayCarry = Trade.mayCarry member'
              Goods =
                Trade.pack world member'
                |> List.sortBy (fun good -> not (member'.Equipped.Contains good.Item.Id), good.Item.Name)
                |> List.map (fun good -> goodView (Id.item good.Item.Id) (worn good.Item) _.Given good) }

        return
            { Page = (List.last story.Pages).Number
              Seen = (entries story).Length
              Trader = Id.character trader
              Name = called.Called.TryFind trader |> Option.defaultValue person.Name |> Strangers.heading
              Mood =
                match Trade.mood world shop with
                | Warm -> "warm"
                | Plain -> "plain"
                | Cool _ -> "cool"
              Till = shop.Till
              Stock = Trade.stock shop |> List.map (fun (name, good) -> goodView name None _.Asked good)
              Goods =
                Trade.shelf world trader shop
                |> List.map (fun good -> goodView (Id.item good.Item.Id) None _.Asked good)
              Packs = Trade.party world |> List.map pack
              MayUndo = story.Pages |> List.tryLast |> Option.bind (Trade.lastDeal trader) |> Option.isSome }
    }

let private termsView (world: World) (terms: Trade.Terms) =
    let persuasion = SkillCheck Persuasion
    let talker = Trade.talker world

    let bonus =
        talker
        |> Option.map (fun member' -> snd (Checks.rolledWith world member' persuasion Normal))
        |> Option.defaultValue 0

    let dice = talker |> Option.bind (fun member' -> Checks.diceWords world member' persuasion)

    let offer (from, offer) =
        let name, roll =
            match offer with
            | Trade.Fair -> "fair", None
            | Trade.Generous -> "generous", None
            | Trade.Hopeful dc -> "hopeful", Some(max 1 (dc - bonus))
            | Trade.Cheeky dc -> "cheeky", Some(max 1 (dc - bonus))
            | Trade.Insult -> "insult", None

        { From = from
          Offer = name
          Roll = roll
          Dice = roll |> Option.bind (fun _ -> dice) }

    { Gets = terms.Gets
      Gives = terms.Gives
      Kindness = terms.Kindness
      Price = terms.Price
      Fair = terms.Fair
      Till = terms.Till
      Purse = terms.Purse
      Firm = terms.Firm
      Offers = terms.Offers |> List.map offer }

/// Answers with what `reply` makes of the request and the story; what it refuses is a 409 with the reason.
let private answering (stories: Store.StoriesRoot) reply (id: string) : HttpHandler =
    fun next ctx ->
        task {
            match! bodyOf<Request> ctx with
            | None -> return! problem 400 "say whose counter it is" next ctx
            | Some request ->
                match opened stories id with
                | Error error -> return! problem 404 error next ctx
                | Ok story ->
                    match reply story request with
                    | Ok answer -> return! json answer next ctx
                    | Error reason ->
                        return! problem 409 (Strangers.rename (Strangers.ofPages story.Pages) reason) next ctx
        }

let private dealOf request = request.Deal |> Result.requireSome "Nothing is on the counter."

/// POST /api/stories/{id}/counter: both sides of the counter. Never takes the pen, so a reader can look round while
/// the picture is drawn.
let look stories = answering stories (fun story request -> view story request.Trader)

/// POST .../counter/terms: what the trader makes of the goods.
let terms stories =
    answering stories (fun story request ->
        dealOf request
        |> Result.bind (Trade.terms story.World request.Trader)
        |> Result.map (termsView story.World))

/// POST .../counter/portrait: the trader is painted if no portrait of them is there (`Pictures.paintPortrait`), and the answer says
/// whether one is there now. It comes when that is over; a reader who leaves before it began calls it off.
let portrait (pictures: Pictures.Engraver) (stories: Store.StoriesRoot) (id: string) : HttpHandler =
    fun next ctx ->
        task {
            match! bodyOf<Request> ctx with
            | None -> return! problem 400 "say whose counter it is" next ctx
            | Some request ->
                // A portrait holds no pen, and is written into the story's folder.
                use held = Holds.hold id |> Option.toObj

                let load () =
                    opened stories id
                    |> Result.bind (fun story -> view story request.Trader |> Result.map (fun _ -> story))

                match load () with
                | Ok _ when isNull held -> return! problem 409 "there is nobody to paint here" next ctx
                | Error _ -> return! problem 409 "there is nobody to paint here" next ctx
                | Ok _ ->
                    try
                        let isWriting () = Scribe.isWriting (Scribe.forStory id)

                        let! isThere =
                            Pictures.paintPortrait pictures stories load isWriting request.Trader ctx.RequestAborted

                        return! json {| Drawn = isThere |} next ctx
                    with :? OperationCanceledException when ctx.RequestAborted.IsCancellationRequested ->
                        return Some ctx
        }

/// Why an offer is refused while a new page is being written.
let private tellWriting = "A new page is being written. Try again when it is done."

/// Why an offer from a tab that shows an older counter is refused.
let private tellChanged = "The counter has changed since. This is how it is now."

/// Records what `make` says came of the request on the latest page, with the pen held, and answers with the counter as
/// it is then. The page's last steps (its plot step runs on after its picture is shown) are waited for, as a turn waits;
/// a reader who leaves meanwhile has offered nothing.
let private recording (pictures: Pictures.Engraver) (stories: Store.StoriesRoot) make (id: string) : HttpHandler =
    fun next ctx ->
        task {
            if not (Store.exists stories id) then
                return! problem 404 $"no story '{id}'" next ctx
            else
                try
                    do! (Pictures.pageSettled pictures).WaitAsync ctx.RequestAborted
                    let scribe = Scribe.forStory id

                    match! Scribe.claim scribe with
                    | Error Scribe.Busy -> return! problem 409 tellWriting next ctx
                    | Error refusal -> return! refused refusal next ctx
                    | Ok claim ->
                        try
                            ctx.RequestAborted.ThrowIfCancellationRequested()

                            let settle (story: Store.Story) (request: Request) =
                                result {
                                    let page = List.last story.Pages

                                    do!
                                        (request.Page = Some page.Number && request.Seen = Some (entries story).Length)
                                        |> Result.requireTrue tellChanged

                                    do! StoryArc.closed story.World |> Result.requireFalse tellClosed
                                    let! answer, entry = make story request
                                    do! Store.appendCounter stories id page.Number entry
                                    let! after = opened stories id
                                    let! counter = view after request.Trader

                                    return
                                        { Answer = answer
                                          Dice =
                                            entry.Roll
                                            |> Option.toList
                                            |> StoryView.rollViews after.World
                                            |> List.tryHead
                                          Counter = counter }
                                }

                            return! answering stories settle id next ctx
                        finally
                            Scribe.release scribe claim
                with :? OperationCanceledException when ctx.RequestAborted.IsCancellationRequested ->
                    return Some ctx
        }

/// POST .../counter/offer: the offer, decided by Core. The dice are the page's own, a stream for each offer on it, so
/// an offer asked for again in a reloaded story falls the same way.
let offer pictures stories =
    recording pictures stories (fun story request ->
        result {
            let! deal = dealOf request
            let page = List.last story.Pages
            let rng = Rng.forKey story.Header.Seed page.Number $"counter-{(entries story).Length}"
            let! answer, entry = Trade.offer rng story.World request.Trader deal
            return Some((string answer).ToLowerInvariant()), entry
        })

/// POST .../counter/undo: the page's last deal taken back.
let undo pictures stories =
    recording pictures stories (fun story request ->
        result {
            let page = List.last story.Pages
            let! last = Trade.lastDeal request.Trader page |> Result.requireSome "There is no deal to take back."

            let before =
                List.take (story.Pages.Length - 1) story.Pages @ [ { page with Counter = Some last.Before } ]
                |> Evolve.ofPages

            return None, Trade.takeBack before last
        })
