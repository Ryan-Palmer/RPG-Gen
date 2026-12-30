// Fault 10 and 22: pages that hand a quest's own thing to its giver, or pay their promise whole, and what became of the quest. No model.
#load "count.fsx"
open RPGGen.Core
open Count

let goalNames (quest: Quest) (who: Character) = Cues.namesSomeone who.Name (Id.character who.Id) quest.Goal
let rows =
    [ for run, key, world, (page: Page), _ in turns do
          let after = Evolve.fold world (Evolve.pageEvents page)
          for quest in world.Quests.Values do
              if quest.Status = Active && not (World.isJob world quest.Id) then
                  let goods =
                      page.Events |> List.tryPick (function
                          | ItemTransferred(item, HeldBy taker) when not (List.contains taker world.Party) ->
                              match world.Items.TryFind item, world.Characters.TryFind taker, Denials.holderOf world Set.empty (Id.item item) with
                              | Some thing, Some person, Some giver when List.contains giver world.Party && Cues.namesThing quest.Goal thing && goalNames quest person -> Some(thing.Name, person.Name)
                              | _ -> None
                          | _ -> None)
                  let paid =
                      page.Events |> List.tryPick (function
                          | PromiseKept id ->
                              world.Promises |> List.tryFind (fun promise -> promise.Id = id && promise.Open)
                              |> Option.bind (fun promise -> world.Characters.TryFind promise.From |> Option.filter (goalNames quest) |> Option.map (fun who -> who.Name, promise.For))
                          | _ -> None)
                  if goods.IsSome || paid.IsSome then
                      let ended = (match after.Quests.TryFind quest.Id with Some quest -> not quest.Status.IsActive | None -> false)
                      let coin = page.Events |> List.sumBy (function GoldChanged(who, gold) when List.contains who world.Party -> gold | _ -> 0)
                      (goods.IsSome, paid.IsSome, ended), $"{run} {key} p{page.Number} | goal: {quest.Goal} | goods {goods} | paid {paid} | coin {coin} | {page.Input} || {page.Beat}" ]
printfn "\nREWARDS %A" (rows |> List.countBy fst)
for kind, line in rows |> List.sort do printfn "%A | %s" kind line
