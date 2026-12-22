/// The payer's gear goes along with the payment (#280, docs/design/payer-gear.md): beside an honest payment the Resolver
/// sometimes hands over a thing of the payer's that nobody offered. The page never mentions it, so code drops it.
module RPGGen.Core.PayerGear

open System.Text.RegularExpressions

/// Words that may hand over a thing without its name ("my blade and two silver", "gives him it, and a coin"). They keep
/// every handover in the answer: a lost gift costs more than a missed stray.
let private unnamed =
    Regex(
        @"\b(?:it|them|this|that|these|those|both|all|everything|anything|blades?|weapons?|steel|armou?r|gear|kit|tools?|things?|stuff|belongings|possessions|goods|pack)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The answer's ops without the strays, and the strays: a member's own thing handed to someone outside the party, in an
/// answer that charges that member, when neither the player's words nor the beat names it.
let dropStrays (world: World) (input: string) (beat: string) (ops: Op list) : Op list * Op list =
    let inParty who = List.contains who world.Party

    let charged who =
        ops
        |> List.exists (function
            | ChangeGold(payer, cp) -> payer = who && cp < 0
            | _ -> false)

    let holderOf = Denials.holderOf world Set.empty

    let stray (op: Op) =
        match op with
        | TransferItem(id, Destination target) ->
            match world.Items.TryFind id, holderOf (Id.item id), holderOf target with
            | Some item, Some giver, Some taker ->
                inParty giver
                && not (inParty taker)
                && charged giver
                && not (Cues.namesThing input item || Cues.namesThing beat item)
            | _ -> false
        | _ -> false

    if unnamed.IsMatch input then ops, [] else ops |> List.partition (stray >> not)
