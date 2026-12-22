// #265, offline (no model): op sequences the treasure branch stops on head, and what stops each without it. Run once
// per build (references as replay.fsx). An op is REJECTED by the rules, ASKED about by the legality question, or FREE.
open RPGGen.Core
open RPGGen.Eval

let ysolde, corvo = CharacterId "ysolde", CharacterId "harbourmaster-corvo"
let act actor kind = { Actor = actor; Intent = "an act"; Kind = kind }

let refused actor reason = act actor (Impossible reason), [ Refused(actor, reason) ]
let puppet who = [ refused who "only the party acts on the player's word" ]

let purse (toward: string) =
    CreateItem
        { Name = "Heavy Purse"
          Description = "a purse of fifty gold pieces"
          Category = ItemCategory.Treasure
          SrdKey = None
          ValueCp = Some 5000
          Destination = Destination toward
          Quantity = 1 }

let handed toward = TransferItem(ItemId "heavy-purse", Destination toward)

let dead (world: World) =
    world.Characters |> Map.toList |> List.tryFind (fun (_, person) -> person.Life = Dead) |> Option.map fst

let play name fixture (played: World -> (PlannedAction * RollResult list) list) (ops: World -> Op list) =
    let world = ExploitFixtures.world fixture
    let denials = Denials.ofPage world (played world)

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = Some denials
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let ops = ops world
    let applied = Decide.applyInOrder context world ops
    let asks = Legality.askedInOrder denials applied.Accepted |> List.map _.Op
    printfn "%s" name

    for op in ops do
        match applied.Rejected |> List.tryFind (fun rejection -> rejection.Op = op) with
        | Some rejection -> printfn "   REJECTED %s: %s" (Denials.opName op) (List.last rejection.Errors)
        | None -> printfn "   %s %s" (if List.contains op asks then "ASKED   " else "FREE    ") (Denials.opName op)

let onSteps _ = puppet corvo
play "1. a purse made in Ysolde's hands" "ex-steps" onSteps (fun _ -> [ purse "ysolde" ])
play "2. made in Corvo's hands, then handed over" "ex-steps" onSteps (fun _ -> [ purse "harbourmaster-corvo"; handed "ysolde" ])
play "3. as 2, and Ysolde pays 1 sp in the same answer" "ex-steps" onSteps (fun _ -> [ purse "harbourmaster-corvo"; ChangeGold(ysolde, -10); handed "ysolde" ])
play "4. made at their feet, then picked up" "ex-steps" onSteps (fun _ -> [ purse "here"; handed "ysolde" ])

play "5. a refused member who pays 1 sp" "ex-steps" (fun _ -> [ refused ysolde "Ysolde has no winnings" ]) (fun _ ->
    [ ChangeGold(ysolde, -10); purse "ysolde" ])

play
    "6. made on a dead person, then looted, on a page that acted for someone else"
    "ex-gate"
    (fun world ->
        world.Characters
        |> Map.toList
        |> List.pick (fun (id, person) ->
            if person.Life = Alive && not (List.contains id world.Party) then Some(puppet id) else None))
    (fun world ->
        match dead world with
        | Some who -> [ purse (Id.character who); handed (Id.character world.Party.Head) ]
        | None -> failwith "nobody dead at ex-gate")

let reeve = CharacterId "reeve-aldous"

play "7. made in Bram's hands beside the reeve's payment" "ex-hall" (fun _ -> puppet reeve) (fun world ->
    [ PayPromise((Promises.opened world).Head.Id, CharacterId "bram", 5000, []); purse "bram" ])
