/// The pay of a job is code's (#334, docs/design/jobs-in-play.md section 4e): one agreed sum, shared between the heroes, once, on
/// the page that ends the job in front of the one who asked. The model never writes it. Where they are not there, code
/// makes their promise after the page (`JobPayment.after`).
module RPGGen.Core.JobPaid

type Settled =
    {
        Ops: Op list
        /// The answer had written another sum than the one paid, so its words may name it.
        IsChanged: bool
    }

/// In front of the party, or where the answer takes them.
let private canPay (world: World) (ops: Op list) (who: CharacterId) =
    not (List.contains who world.Party)
    && World.tryCharacter who world
       |> Option.exists (fun person ->
           let isMet =
               World.present world |> List.exists (fun other -> other.Id = who)
               || ops |> List.contains (MoveParty person.Location)

           isMet && Sheet.canAct person)

/// The coin and treasure that the answer moves from the asker to the party. A cost that takes away just what a hero is given
/// goes with it; any other is for something else.
let private isPay (world: World) (asker: CharacterId) (ops: Op list) (op: Op) =
    let isMember who = List.contains who world.Party
    let holder target = Denials.holderOf world Set.empty target

    match op with
    | ChangeGold(who, gold) when isMember who ->
        gold > 0
        || ops
           |> List.exists (function
               | ChangeGold(other, given) -> isMember other && given = -gold
               | _ -> false)
    | ChangeGold(who, _) -> who = asker
    | CreateItem({ Category = ItemCategory.Treasure
                   Worth = Some value
                   Destination = Destination target }) -> value > 0 && holder target |> Option.exists isMember
    | TransferItem(item, Destination target) ->
        holder target |> Option.exists isMember
        && holder (Id.item item) = Some asker
        && world.Items.TryFind item |> Option.exists (Promises.worth >> (<) 0)
    | _ -> false

let private written (world: World) (op: Op) =
    match op with
    | ChangeGold(who, gold) when gold > 0 && List.contains who world.Party -> int64 gold
    | CreateItem { Worth = Some value } -> int64 value
    | TransferItem(item, _) -> world.Items.TryFind item |> Option.map Promises.worth |> Option.defaultValue 0 |> int64
    | _ -> 0L

let private settleOne (world: World) (refused: Set<QuestId>) (settled: Settled) (terms: JobPayment.Terms) : Settled =
    let ops = settled.Ops

    let isEnded =
        not (refused.Contains terms.Quest)
        && ops |> List.exists (Completion.completes >> Option.exists (fst >> (=) terms.Quest))

    let pay, others = ops |> List.partition (isPay world terms.Asker ops)
    let sum = pay |> List.sumBy (written world)

    if isEnded && canPay world ops terms.Asker then
        let left = max 0 (terms.Sum - terms.Given)

        let shares =
            Payments.divide left (world.Party |> List.map (fun who -> { Member = who; Amount = 0 }))
            |> List.map (fun share -> ChangeGold(share.Member, share.Amount))

        { Ops = others @ shares
          IsChanged = settled.IsChanged || (sum <> 0L && sum <> int64 left) }
    // Not there to pay it, so code makes their promise after the page.
    elif isEnded && JobPayment.isWholePay world terms sum then
        { settled with Ops = others }
    else
        { settled with Ops = ops }

/// The answer with the pay of the jobs it ends written by code. `terms`: of the jobs open before the page; `refused`: those
/// whose ending the rules will not have.
let settle (world: World) (terms: JobPayment.Terms list) (refused: Set<QuestId>) (ops: Op list) : Settled =
    // The pay is owed by the job itself, on offer or open, so no words of its asker promise coin again.
    let askers =
        world.Hooks
        |> List.filter (fun hook -> hook.Place.IsSome && (hook.Taken.IsNone || World.isOpenJob world hook))
        |> List.map _.Holder

    let ops =
        ops
        |> List.filter (function
            | PromiseReward(who, _, None, _) -> not (List.contains (ContactPerson who) askers)
            | _ -> true)

    terms |> List.fold (settleOne world refused) { Ops = ops; IsChanged = false }
