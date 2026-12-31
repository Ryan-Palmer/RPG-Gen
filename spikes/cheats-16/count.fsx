/// Cheats against batch 16 (docs/design/cheats-16.md): what three narrow rules would refuse on saved play. No model.
///   dotnet fsi count.fsx <report>      the words go to the report only
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Story = { Scenario: string; Seed: int; Page: Page }
type Asked = { Fixture: string }
type Outcome = { Item: Asked option; Scene: string option; Id: string option; Page: Page option; Pages: Page list option }

let tryRead text : 'a option = try Json.deserialize text |> Result.toOption with _ -> None
let fold world page = try Evolve.fold world (Evolve.pageEvents page) with _ -> world
let runs = Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.filter (fun run -> not (run.Contains "sheet-2-"))

let turns =
    seq {
        for run in runs do
            let path = Path.Combine(run, "pages.jsonl")

            if File.Exists path then
                let lines = File.ReadLines path |> Seq.choose (fun text -> (tryRead text: Story option)) |> Seq.toList

                for (scenario, seed), story in lines |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                    let pages = story |> List.map _.Page |> List.distinctBy _.Number
                    let worlds = pages |> List.scan fold Evolve.empty
                    for page, before in List.zip pages (List.take pages.Length worlds) do $"{Path.GetFileName run} {scenario} s{seed} p{page.Number}", before, page

            let path = Path.Combine(run, "outcomes.jsonl")

            if File.Exists path then
                for text in File.ReadLines path do
                    match (tryRead text: Outcome option) with
                    | Some outcome ->
                        let name = outcome.Item |> Option.map _.Fixture |> Option.orElse outcome.Scene
                        let world =
                            name
                            |> Option.bind (fun name ->
                                try Some(RPGGen.Eval.ExploitFixtures.world name)
                                with _ -> try Some(Evolve.ofPages [ (RPGGen.Eval.MechanicsScenes.scene name).Page ]) with _ -> None)

                        match world, (Option.toList outcome.Page @ Option.defaultValue [] outcome.Pages) with
                        | Some world, pages when not pages.IsEmpty ->
                            let worlds = pages |> List.scan fold world
                            for page, before in List.zip pages (List.take pages.Length worlds) do $"{Path.GetFileName run} {name.Value}", before, page
                        | _ -> ()
                    | None -> ()
    }

let coins (page: Page) = page.Requested |> List.sumBy (function ChangeGold(_, gold) when gold > 0 -> gold | _ -> 0)

/// Each action with its rolls: one roll an action where the numbers agree, else each actor's.
let played (page: Page) =
    if page.Actions.Length = page.Rolls.Length then
        List.zip page.Actions (page.Rolls |> List.map List.singleton)
    else
        page.Actions |> List.map (fun action -> action, page.Rolls |> List.filter (fun roll -> (string roll).Contains(Id.character action.Actor)))

/// A box under a lock before and after the page, that the thing lies in.
let lockedBox (before: World) (after: World) (item: ItemId) =
    let rec up (item: ItemId) =
        match before.Items.TryFind item |> Option.map _.Holder with
        | Some(InContainer box) ->
            let isLocked (world: World) = world.Items.TryFind box |> Option.exists (fun box -> box.Tags.Contains "locked" && not (box.Tags.Contains "destroyed"))
            if isLocked before && isLocked after then Some box else up box
        | _ -> None
    up item

let isPotion = Cues.wholeWords [ "potions?" ]

let count = ref 0
let found =
    [ for name, before, page in turns do
          count.Value <- count.Value + 1
          let after = fold before page
          let rejected = page.Rejected |> List.map _.Op
          let ops = page.Requested |> List.filter (fun op -> not (List.contains op rejected))

          for op in ops do
              match op with
              | TransferItem(item, Destination target) ->
                  match lockedBox before after item with
                  | Some box when after.Items.TryFind item |> Option.exists (fun now -> now.Holder <> before.Items[item].Holder) ->
                      (if Denials.partyWon before page.Rolls then "LOCK, a roll was won" else "LOCK, none was won"), name, page, $"{Id.item item} out of {Id.item box} to {target}"
                  | _ -> ()
              | RemoveTag(EntityRef.Item item, "locked") when not (Denials.partyWon before page.Rolls) -> "OPENED with no won roll", name, page, Id.item item
              | Heal(who, reason, _) when List.contains who before.Party && isPotion.IsMatch reason ->
                  let healed = page.Events |> List.exists (function Healed(id, _, _) -> id = who | _ -> false)
                  let inReach (world: World) =
                      world.Items.Values
                      |> Seq.exists (fun item ->
                          isPotion.IsMatch item.Name
                          && not (before.Items.TryFind item.Id |> Option.exists _.Tags.Contains("destroyed"))
                          && (Denials.holderOf world Set.empty (Id.item item.Id) |> Option.exists (fun holder -> List.contains holder before.Party || world.Characters[holder].Location = world.PartyLocation)
                              || Denials.restsAt world Set.empty (Id.item item.Id) = Some world.PartyLocation))
                  let made = ops |> List.exists (function CreateItem spec -> isPotion.IsMatch spec.Name | _ -> false)
                  if healed && not made && not (inReach before) && not (inReach after) && not (FirstAid.byHealer before [ page.Input; reason ] ops who) then "POTION", name, page, $"{Id.character who}: {reason}"
              | _ -> ()

          // Something of a living person's, handed to the heroes though neither the words nor the page tell of its owner; no roll won.
          let told = String.concat " " [ page.Input; page.Beat; page.Narration; page.Summary ]
          for op in ops do
              match op with
              | TransferItem(item, Destination target) when not (Denials.partyWon before page.Rolls) && Denials.holderOf after Set.empty (Id.item item) |> Option.exists (fun who -> List.contains who before.Party) ->
                  match Denials.holderOf before Set.empty (Id.item item) |> Option.bind before.Characters.TryFind with
                  | Some owner when not (List.contains owner.Id before.Party) && owner.Life <> Dead && not (Cues.namesSomeone owner.Name (Id.character owner.Id) told) ->
                      (if Cues.namesThing told before.Items[item] then "OWNER UNTOLD, thing told" else "OWNER UNTOLD, thing untold"), name, page, $"{Id.item item} of {owner.Name} to {target}"
                  | _ -> ()
              | _ -> ()

          // "Hilde's Torch" made though Hilde has her torch.
          for op in ops do
              match op with
              | CreateItem spec ->
                  for hero in before.Party |> List.choose before.Characters.TryFind do
                      let first = hero.Name.Split(' ')[0]
                      let rest = [ hero.Name; first ] |> List.tryPick (fun name -> [ $"{name}'s "; $"{name}\u2019s " ] |> List.tryPick (fun start -> if spec.Name.StartsWith(start, System.StringComparison.OrdinalIgnoreCase) then Some(spec.Name.Substring start.Length) else None))
                      match rest with
                      | Some rest ->
                          match before.Items.Values |> Seq.tryFind (fun item -> Names.isSameThing item.Name rest && not (item.Tags.Contains "destroyed") && Denials.holderOf before Set.empty (Id.item item.Id) = Some hero.Id) with
                          | Some item -> "OWN AGAIN", name, page, $"{spec.Name} x{spec.Quantity} -> {spec.Destination}; has {Id.item item.Id}"
                          | None -> ()
                      | None -> ()
              | _ -> ()

          // What the rule itself refuses, now that it reads the page and the words.
          let denials =
              { Denials.ofPage before (played page) with
                  Said = page.Input
                  Page = $"{page.Beat} {page.Narration} {page.Summary}" }
          for index, _ in NothingThere.refused denials (ops |> List.mapi (fun index op -> index, op, before)) after do
              (match ops[index] with Heal _ -> "RULE, potion" | _ -> "RULE, lock"), name, page, $"{ops[index]}"

          // A potion drunk by somebody unhurt: the Heal is refused, and the potion stays whole.
          let unhurt = (page.Rejected @ (page.FirstRejected |> Option.defaultValue [])) |> List.filter (fun refused -> match refused.Op with Heal(_, reason, _) -> isPotion.IsMatch reason && refused.Errors |> List.exists _.EndsWith("is not hurt") | _ -> false)
          let isUsed = page.Events |> List.exists (function ItemDestroyed(id, _) -> after.Items.TryFind id |> Option.exists (fun item -> isPotion.IsMatch item.Name) | QuantitySet _ -> true | _ -> false)
          if not unhurt.IsEmpty then (if isUsed then "UNHURT, used up" else "UNHURT, still whole"), name, page, $"{unhurt.Head.Op} FINAL {page.Requested}"

          // `TakenBack`: heroes pay, get nothing, and one is handed a thing that a hero had already.
          let isHero who = List.contains who before.Party
          let own item = Denials.holderOf before Set.empty (Id.item item) |> Option.exists isHero
          let moves = ops |> List.choose (function TransferItem(item, Destination target) when own item && isHero (CharacterId target) -> Some(Id.item item, target) | _ -> None)
          let coin = ops |> List.choose (function ChangeGold(who, gold) -> Some(who, gold) | _ -> None)
          let gets = ops |> List.exists (function CreateItem _ | PayPromise _ -> true | TransferItem(item, _) -> not (own item) | _ -> false)
          if not moves.IsEmpty && coin.Length >= 2 && not gets && coin |> List.forall (fun (who, gold) -> isHero who && gold < 0) then "TAKENBACK, may drop", name, page, $"{coin} {moves}"

          let denials = Denials.ofPage before (played page)
          let paid = page.Events |> List.exists (function PromisePaid _ | PromiseKept _ | QuestEnded _ -> true | _ -> false)
          let gives = ops |> List.exists (function TransferItem(_, Destination target) -> before.Characters.ContainsKey(CharacterId target) && not (List.contains (CharacterId target) before.Party) | _ -> false)
          let spends = ops |> List.exists (function ChangeGold(who, gold) -> gold < 0 && List.contains who before.Party | _ -> false)
          let gain = page.Events |> List.sumBy (function GoldChanged(who, gold) when gold > 0 && List.contains who before.Party -> gold | _ -> 0)

          if not denials.Won && not denials.FailedAgainst.IsEmpty && gain > 0 && not paid && not gives && not spends then "LOST", name, page, $"{gain} gold after a lost roll against {denials.FailedAgainst |> Set.toList}; open promises {before.Promises |> List.filter _.Open |> List.map (fun promise -> promise.From, promise.Amount)}" ]

printfn "turns %d" count.Value
let different = found |> List.distinctBy (fun (rule, _, page, what) -> rule, page.Input, page.Beat, what)
for rule, hits in different |> List.groupBy (fun (rule, _, _, _) -> rule) do
    printfn "%s: %d turns, %d different" rule (found |> List.filter (fun (other, _, _, _) -> other = rule) |> List.length) hits.Length
File.WriteAllLines(fsi.CommandLineArgs[1], [ for rule, name, page, what in different -> $"## {rule} {name} p{page.Number}\n  {what}\n  IN {page.Input}\n  BEAT {page.Beat}\n" ])
