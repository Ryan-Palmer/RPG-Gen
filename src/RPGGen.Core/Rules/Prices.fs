/// Somebody names what the party would pay (#287, #490, docs/design/price-or-offer.md). It moves no coin and binds nobody: Core
/// keeps it as a fact, so later pages ask the same price.
module RPGGen.Core.Prices

open FsToolkit.ErrorHandling

/// `who`: None for a seller who is not in the state.
let decide (world: World) (who: CharacterId option, gold: int, forWhat: string) : Result<Event list, string list> =
    result {
        do!
            if gold > 0 && forWhat.Trim() <> "" then
                Ok()
            else
                Error [ "a price is a sum above 0 for something" ]

        let seller = who |> Option.bind world.Characters.TryFind |> Option.map _.Name
        let owner = who |> Option.map Id.character |> Option.defaultValue ""
        let key = Slug.ofName $"price {owner} {forWhat}" |> Slug.unique (fun _ -> false)
        let asks = seller |> Option.map (fun name -> $"{name} asks") |> Option.defaultValue "the price is"
        return [ FactSet(key, $"{asks} {gold} gold: {forWhat.Trim()}") ]
    }

/// Why a promise beside its price goes. It is no fault to repair: a second answer may charge the party instead.
let isPrice = "this is the price they ask, not a promise to pay the party"

/// The promises of an answer that are the very sum the same person asks of the party in it, by position. Another sum is
/// a job on offer beside the price. `accepted`: as `Promises.duplicates` takes them.
let promised (accepted: (int * Op * World) list) : (int * string) list =
    let asked =
        accepted
        |> List.choose (fun (_, op, _) ->
            match op with
            | NamePrice(Some who, gold, _) -> Some(who, gold)
            | _ -> None)

    accepted
    |> List.choose (fun (index, op, _) ->
        match op with
        | PromiseReward(who, gold, None, _) when List.contains (who, gold) asked -> Some(index, isPrice)
        | _ -> None)
