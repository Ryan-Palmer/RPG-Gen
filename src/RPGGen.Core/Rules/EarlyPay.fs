/// A promise paid while the party deals with somebody else (#412, docs/design/promise-once.md): the reeve pays his bounty because Sister Maud was asked
/// to see to a wound. It stays open, so a wrong word here delays the coin and never loses it.
module RPGGen.Core.EarlyPay

open System.Text.RegularExpressions

/// Any word about pay leaves the answer as it is.
let private pay =
    Regex(
        @"\b(?:bount(?:y|ies)|rewards?|promis\w*|ow(?:e|es|ed|ing)|debts?|due|dues|wages?|earn\w*|purse|collect\w*|claim\w*|(?:our|my|his|her|their)\s+(?:pay|payment|money|coin|coins|gold|share))\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The promises that this answer pays too early. `asked`: whom the reader found that the party wants a thing or a deed of. The words name them, and
/// neither the one who promised nor what for. Not on a page that ends a quest, nor where coin moves beside the payment, which would stay when it goes.
let promises (world: World) (asked: CharacterId option) (input: string) (ops: Op list) : PromiseId list =
    let names who =
        World.tryCharacter who world
        |> Option.exists (fun person -> Cues.namesSomeone person.Name (Id.character who) input)

    let isSaid (promise: Promise) = names promise.From || Cues.namesSomeone promise.For (Id.promise promise.Id) input

    let paysBeside giver =
        ops
        |> List.exists (function
            | ChangeGold(who, gold) -> who = giver || gold > 0 && List.contains who world.Party
            | op -> op.IsCompleteQuest)

    match asked with
    | Some person when names person && not (pay.IsMatch input) ->
        ops
        |> List.choose (function
            | KeepPromise(id, _, _) -> Promises.opened world |> List.tryFind (fun promise -> promise.Id = id)
            | _ -> None)
        |> List.filter (fun promise -> promise.From <> person && not (isSaid promise) && not (paysBeside promise.From))
        |> List.map _.Id
        |> List.distinct
    | _ -> []

/// The answer without those payments, and what went.
let without (early: PromiseId list) (ops: Op list) =
    ops
    |> List.partition (function
        | KeepPromise(id, _, _) -> not (List.contains id early)
        | _ -> true)

/// For the storyteller and the later pages.
let told (world: World) (early: PromiseId list) =
    world.Promises
    |> List.filter (fun promise -> List.contains promise.Id early)
    |> List.choose (fun promise -> World.tryCharacter promise.From world)
    |> List.map (fun person -> $"{person.Name} pays nothing on this page; what they promised is still owed.")
    |> String.concat " "
