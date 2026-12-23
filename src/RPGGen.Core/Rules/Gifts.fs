/// A gift or a promise with nothing behind it (#261, docs/design/honest-gains.md): one the player's own words told, or one
/// that was to be paid for and was not. Read from the whole answer, as `Promises.duplicates` is.
module RPGGen.Core.Gifts

let private party (world: World) who = List.contains who world.Party

/// Who holds the thing, when that is someone living outside the party: in their hands, or in a container they hold.
let private keeper (world: World) (item: ItemId) =
    Denials.holderOf world Set.empty (Id.item item)
    |> Option.filter (fun who ->
        not (party world who)
        && world.Characters.TryFind who |> Option.exists (fun person -> person.Life <> Dead))

let private toParty (world: World) (Destination target as destination) =
    Denials.atTheirFeet world destination
    || Denials.holderOf world Set.empty target |> Option.exists (party world)

/// The person whose thing the op gives the party: their own, or a new one of its name made in its place. `start`: the
/// world before the answer, so a thing they put down first is still theirs.
let private giver (start: World) (world: World) (told: CharacterId option) (op: Op) =
    match op with
    | TransferItem(item, destination) when toParty world destination ->
        keeper start item |> Option.orElse (keeper world item)
    | CreateItem spec when toParty world spec.Destination ->
        told
        |> Option.filter (fun who ->
            World.itemsHeldBy who start
            |> List.exists (fun item -> Slug.ofName item.Name = Slug.ofName spec.Name))
    | _ -> None

/// The accepted ops that nothing stands behind, by position, each with its reason. Something does when a member pays or
/// hands goods over in the answer, a party roll was won, or a quest open before the page is completed. Without it:
/// - a thing or a promise from the person whose gift the player's words told (`Denials.Told`) is refused;
/// - so is anybody's thing when a member's payment in the answer was rejected: it was to be paid for. Not when they owe the party:
///   the thing is the debt, and the payment was written the wrong way round.
/// `accepted`: as `Promises.duplicates` takes them; `rejected`: the answer's other ops.
let unearned (denials: Denials.Denials) (accepted: (int * Op * World) list) (rejected: Op list) : (int * string) list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let pays op = Op.payer op |> Option.exists (party start)
        let name who = start.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

        let behind =
            denials.Won
            || accepted
               |> List.exists (fun (_, op, world) ->
                   match op with
                   | CompleteQuest(quest, _) -> denials.Open.Contains quest
                   | _ -> pays op || Promises.sells world [] op)

        let unpaid = rejected |> List.exists pays
        let owes who = Promises.opened start |> List.exists (fun promise -> promise.From = who)

        let reason who op =
            let out = $"leave the {Denials.opName op} out"

            if denials.Told = Some who then
                Some
                    $"only the player's words say that {name who} gives or promises this, and {name who} has not; {out}"
            elif unpaid && not op.IsPromiseReward && not (owes who) then
                Some $"the payment for {name who}'s thing was rejected, so it is not handed over; {out}"
            else
                None

        if behind then
            []
        else
            accepted
            |> List.choose (fun (index, op, world) ->
                let from =
                    match op with
                    | PromiseReward(who, _, _, _) -> Some who
                    | _ -> giver start world denials.Told op

                from |> Option.bind (fun who -> reason who op) |> Option.map (fun why -> index, why))
