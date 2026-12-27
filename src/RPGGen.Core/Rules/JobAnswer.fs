/// The moves of an answer, as `JobCoin` judges them (#334, docs/design/jobs-in-play.md section 4u).
module RPGGen.Core.JobAnswer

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

    /// A purse that somebody else holds out is theirs.
    let isOthers world op =
        match op with
        | TransferItem(item, _) ->
            holder world (Id.item item) |> Option.forall (fun who -> not (List.contains who askers))
        | _ -> false

    { Gains = accepted |> List.filter (fun (_, op, world) -> not (isOthers world op)) |> Rewards.gains
      Sources =
        [ yield!
              accepted
              |> List.collect (fun (_, op, world) ->
                  match op with
                  | CompleteQuest(quest, _) when not (List.contains quest quests) -> [ JobCoin.Another ]
                  | PayPromise(id, _, _, _)
                  | KeepPromise(id, _, _) when not (isOwn id) -> [ JobCoin.Another ]
                  // Out of another purse, or the party's own: passed on, or its stake come back.
                  | ChangeGold(who, gold) when gold < 0 && not (List.contains who askers) ->
                      [ JobCoin.Worth(Some -(int64 gold)) ]
                  | _ ->
                      match Rewards.handedIn world op with
                      | Some(item, taker) when not (List.contains item ofJobs) ->
                          // What somebody else takes, they pay for.
                          if List.contains taker askers then
                              [ JobCoin.Worth(world.Items.TryFind item |> Option.bind JobCoin.price) ]
                          else
                              [ JobCoin.Another ]
                      | _ -> [])
          if byHand then
              JobCoin.Worth None
          if JobCoin.isWithOther after people askers said then
              JobCoin.Another ]
      Party = after.Party.Length }
