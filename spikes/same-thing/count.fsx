// Four ways in which a thing that the world holds is not the one that moves (docs/design/same-thing.md): counted on saved turns, no model.
//   dotnet fsi spikes/same-thing/count.fsx <evals/runs> <first run> <file with paths of other pages.jsonl> <report in .run>   (the report holds story text: never commit it)
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Saved

let runs, first, others, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], fsi.CommandLineArgs[4]

let worlds story (pages: Page list) =
    let whole = pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
    let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for index, page in List.indexed whole do
          if index > 0 then
              { Run = "hand"; Story = story; Page = page; Earlier = List.take index whole; Before = worlds[index]; After = worlds[index + 1] } ]

let byHand =
    File.ReadAllLines others
    |> Seq.collect (fun path ->
        try
            let folder = DirectoryInfo(Path.GetDirectoryName path)
            match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
            | Ok story -> worlds folder.Name story.Pages
            | Error _ -> []
        with _ -> [])

let options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
let live (item: Item) = not (item.Tags.Contains "destroyed")
let words (name: string) = Regex.Matches(name.ToLowerInvariant(), "[a-z]+") |> Seq.map (fun one -> if one.Value.Length > 3 then one.Value.TrimEnd 's' else one.Value) |> Seq.except [ "the"; "a"; "an"; "of"; "coil"; "" ] |> List.ofSeq
/// The words without the owner's name.
let own (world: World) (item: Item) =
    let owners = match World.keeperOf world item |> Option.bind world.Characters.TryFind with Some keeper -> "s" :: words keeper.Name | None -> []
    words item.Name |> List.except owners
let within fewer more = fewer |> List.forall (fun word -> List.contains word more)
/// One name says no more than the other but for more of the same thing.
let alike left right = match left, right with | [], _ | _, [] -> false | left, right -> List.last left = List.last right && (within left right || within right left)

let isHere (world: World) (item: Item) =
    match World.keeperOf world item with
    | Some who -> world.Characters.TryFind who |> Option.exists (fun one -> one.Location = world.PartyLocation)
    | None -> Denials.restsAt world Set.empty (Id.item item.Id) = Some world.PartyLocation

let theft = Regex(@"\b(?:palm\w*|steal\w*|stole|pocket\w*|pinch\w*|filch\w*|swip\w*|lift\w*|snatch\w*|pilfer\w*|pickpocket\w*|slip\w*|tak\w*|grab\w*|pluck\w*|unhook\w*|cut\w*|sneak\w*|nick\w*)\b", options)

let nets (turn: Turn) =
    let before, page = turn.Before, turn.Page
    let party who = List.contains who before.Party
    let here = before.Items.Values |> Seq.filter (fun item -> live item && isHere before item) |> List.ofSeq
    let keeper item = World.keeperOf before item
    let said = page.Input

    [ // (a) A hero's own thing made again on the ground here, and theirs stays.
      for op in page.Requested do
          match op with
          | CreateItem spec when Denials.atTheirFeet before spec.Destination ->
              match here |> List.filter (fun item -> alike (own before item) (words spec.Name)) with
              | [ item ] when keeper item |> Option.exists party
                              && not (page.Requested |> List.exists (function TransferItem(id, _) | DestroyItem(id, _) -> id = item.Id | _ -> false)) ->
                  let same = turn.After.Items.TryFind item.Id |> Option.exists (fun now -> now.Holder = item.Holder && live now)
                  "a: made again on the ground" + (if same then "" else ", moved by a rule"), $"{item.Name} -> {spec.Name}"
              | _ -> ()
          | _ -> ()

      // (b) A comrade's thing goes to the winner of a roll, and another one alike is with somebody else here.
      for op in page.Requested do
          match op with
          | TransferItem(id, Destination target) when party (CharacterId target) ->
              match before.Items.TryFind id with
              | Some item when keeper item |> Option.exists (fun who -> party who && who <> CharacterId target) ->
                  let others = here |> List.filter (fun one -> one.Id <> id && alike (own before one) (own before item) && not (keeper one |> Option.exists party))
                  let against =
                      page.Actions |> List.choose (fun act ->
                          if act.Actor <> CharacterId target then None else
                          match act.Kind with
                          | Contest(_, who, _) -> Some(Id.character who)
                          | Check(_, _, _, _, Some who) -> Some(Id.obstacle who)
                          | _ -> None)
                  let won = page.Rolls |> List.exists (function Checked(who, _, _, _, true) | Contested(who, _, _, _, true) -> who = CharacterId target | _ -> false)
                  if not others.IsEmpty then
                      let theirs = others |> List.exists (fun one -> keeper one |> Option.exists (fun who -> List.contains (Id.character who) against))
                      "b: a comrade's, another here" + (if won then ", won" else "") + (if theirs then ", against its keeper" else ""), $"{item.Name} for {others |> List.map _.Name}"
              | _ -> ()
          | _ -> ()

      // (c) Coin goes and a thing is made for a member; a person here has one alike, or in stock, and no coin and no thing left them.
      for op in page.Requested do
          match op with
          | CreateItem spec when Denials.holderOf before Set.empty (let (Destination target) = spec.Destination in target) |> Option.exists party
                                 && page.Requested |> List.exists (function ChangeGold(who, gold) -> gold < 0 && party who | _ -> false) ->
              let name = words spec.Name
              let stock =
                  [ for KeyValue(who, shop) in before.Shops do
                        if before.Characters.TryFind who |> Option.exists (fun one -> one.Location = before.PartyLocation) then
                            for KeyValue(ware, _) in shop.Stock do if alike (words ware) name then who, ware
                    for item in here do
                        match keeper item with
                        | Some who when not (party who) && alike (own before item) name -> who, item.Name
                        | _ -> () ]
              if not stock.IsEmpty then
                  let paid = Evolve.pageEvents page |> List.exists (function GoldChanged(who, gold) -> gold > 0 && not (party who) | ShopSet _ -> true | _ -> false)
                  "c: bought, made anew" + (if paid then ", the seller has less or is paid" else ""), $"{spec.Name} of {stock}"
          | _ -> ()

      // (d) A won sleight of hand with a word of theft, and nobody of the party has anything more.
      for act in page.Actions do
          let isSleight = match act.Kind with Check(_, SkillCheck SleightOfHand, _, _, _) | Contest(SkillCheck SleightOfHand, _, _) -> true | _ -> false
          let won = page.Rolls |> List.exists (function Checked(who, SkillCheck SleightOfHand, _, _, true) | Contested(who, _, _, _, true) -> who = act.Actor | _ -> false)
          if party act.Actor && isSleight && won && theft.IsMatch act.Intent then
              let gained =
                  Evolve.pageEvents page |> List.exists (function
                      | GoldChanged(who, gold) -> gold > 0 && party who
                      | _ -> false)
                  || turn.After.Items.Values |> Seq.exists (fun item ->
                      World.keeperOf turn.After item |> Option.exists party
                      && (before.Items.TryFind item.Id |> Option.bind (World.keeperOf before) |> Option.exists party |> not))
              if not gained then
                  let named = here |> List.filter (fun item -> not (keeper item |> Option.exists party) && Cues.namesThing act.Intent item) |> List.map (fun item -> item.Name, keeper item)
                  let wares = [ for KeyValue(who, shop) in before.Shops do for KeyValue(ware, _) in shop.Stock do if words act.Intent |> List.contains (words ware |> List.last) then who, ware ]
                  "d: won, nothing in hand" + (if named.IsEmpty && wares.IsEmpty then "" else ", the log has it"), $"{named} {wares}" ]

let rows =
    Seq.append
        byHand
        (stories runs
         |> Seq.filter (fun (run, _) -> run >= first && not (run.Contains "sheet"))
         |> Seq.collect (fun story -> try turns story with _ -> []))
    |> Seq.mapi (fun index turn -> index, turn, (if turn.Before.Combat.IsSome || turn.Page.Round.IsSome then [] else try nets turn with _ -> []))
    |> Seq.map (fun (index, turn, found) -> index, (if found.IsEmpty then None else Some(turn.Run, turn.Story, turn.Page, found)))
    |> List.ofSeq

let hits = rows |> List.choose snd |> List.collect (fun (run, story, page, found) -> [ for kind, what in found -> kind, what, run, story, page ])
let different = hits |> List.distinctBy (fun (kind, _, _, _, page) -> kind, page.Input, page.Requested)

let head =
    [ $"pages {rows.Length}"
      for kind, some in hits |> List.groupBy (fun (kind, _, _, _, _) -> kind) |> List.sortBy fst do
          let lines = some |> List.map (fun (_, _, _, _, page) -> page.Input) |> List.distinct |> List.length
          $"{some.Length, 5} pages, {lines} different lines  {kind}" ]

File.WriteAllLines(report,
    head @ [ for kind, what, run, story, page in different |> List.sortBy (fun (kind, what, _, _, page) -> kind, page.Input) do
                 $"== {kind} | {run} {story} p{page.Number} | {what}"
                 $"   SAID {page.Input}"
                 $"   ACTS {page.Actions |> List.map _.Intent}"
                 let requested = (sprintf "%A" page.Requested).Replace('\n', ' ')
                 $"   REQ {requested}"
                 $"   BEAT {page.Beat}" ])
head |> List.iter (printfn "%s")
