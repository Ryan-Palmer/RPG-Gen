/// The moves of an answer, as `JobCoin` judges them (#334, docs/design/jobs-in-play.md section 4u).
module RPGGen.Core.JobAnswer

/// Somebody who is not on the page, and to whom the answer takes nobody, pays nothing on it.
let private isAway (people: Character list) (accepted: (int * Op * World) list) who =
    not (people |> List.exists (fun person -> person.Id = who))
    && not (accepted |> List.exists (fun (_, op, _) -> op.IsMoveParty || op.IsMoveCharacter))

/// `isOwn`: the promise is this job's pay; `quests`, `askers`: the jobs in question and who asked for them; `people`: who is on the page; `accepted`: as
/// `Promises.duplicates` takes them.
let moves
    (isOwn: PromiseId -> bool)
    (quests: QuestId list)
    (askers: CharacterId list)
    (people: Character list)
    (said: string)
    (byHand: bool)
    (accepted: (int * Op * World) list)
    (after: World)
    : JobCoin.Moves =
    let holder (world: World) target = Denials.holderOf world Set.empty target
    let ofJobs = JobCoin.ofJobs after

    /// A purse that somebody else holds out is theirs, and a treasure made where the party searched is found.
    let isOthers world op =
        match op with
        | TransferItem(item, _) ->
            holder world (Id.item item) |> Option.forall (fun who -> not (List.contains who askers))
        | CreateItem _ -> byHand
        | _ -> false

    { Gains = accepted |> List.filter (fun (_, op, world) -> not (isOthers world op)) |> Rewards.gains
      Sources =
        [ yield!
              accepted
              |> List.collect (fun (_, op, world) ->
                  match op with
                  | CompleteQuest(quest, _) when not (List.contains quest quests) -> [ JobCoin.Quest ]
                  | KeepPromise(id, _, _) when not (isOwn id) ->
                      world.Promises
                      |> List.filter (fun promise -> promise.Id = id)
                      |> List.map (fun promise -> JobCoin.Purse(int64 promise.Amount))
                  | ChangeGold(who, gold) when gold < 0 && List.contains who world.Party ->
                      [ JobCoin.Spent -(int64 gold) ]
                  | ChangeGold(who, gold) when
                      gold < 0 && not (List.contains who askers) && not (isAway people accepted who)
                      ->
                      [ JobCoin.Purse -(int64 gold) ]
                  | _ ->
                      match Rewards.handedIn world op with
                      | Some(item, _) when not (List.contains item ofJobs) ->
                          [ JobCoin.Sold(world.Items.TryFind item |> Option.bind JobCoin.price) ]
                      | _ -> [])
          // The treasure they found is out of the gains already.
          if byHand && not (accepted |> List.exists (fun (_, op, _) -> op.IsCreateItem)) then
              JobCoin.Found
          if JobCoin.isWithOther after people askers said then
              JobCoin.Named ]
      Party = after.Party |> List.except askers |> List.length
      Takers = JobCoin.takers after askers }
