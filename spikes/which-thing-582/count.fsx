/// Which of two like things an answer means, and wares made under a longer name (docs/design/which-thing.md), on saved play. No model.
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


let words (name: string) = (Slug.ofName name).Split '-' |> Array.filter (fun word -> not (List.contains word [ "the"; "a"; "of"; "" ])) |> Array.toList
let alike left right =
    match words left, words right with
    | [], _ | _, [] -> false
    | left, right -> List.last left = List.last right && (Set.isSubset (set left) (set right) || Set.isSubset (set right) (set left))
let live (item: Item) = not (item.Tags.Contains "destroyed")
let pays (before: World) ops = ops |> List.exists (function ChangeGold(who, gold) -> gold < 0 && List.contains who before.Party | _ -> false)
let count = ref 0
let found =
    [ for name, before, page in turns do
          count.Value <- count.Value + 1
          let after = fold before page
          let rejected = page.Rejected |> List.map _.Op
          let ops = page.Requested |> List.filter (fun op -> not (List.contains op rejected))
          let isHero who = List.contains who before.Party
          let holder (item: ItemId) = Denials.holderOf before Set.empty (Id.item item)
          let here (item: Item) =
              match holder item.Id with
              | Some who -> before.Characters.TryFind who |> Option.exists (fun person -> person.Location = before.PartyLocation)
              | None -> Denials.restsAt before Set.empty (Id.item item.Id) = Some before.PartyLocation
          let touched = ops |> List.choose (function TransferItem(id, _) | DestroyItem(id, _) -> Some id | _ -> None)
          for op in ops do
              match op with
              | TransferItem(id, Destination target) when before.Items.ContainsKey id && holder id |> Option.exists isHero && Denials.holderOf before Set.empty target <> holder id ->
                  let own = before.Items[id]
                  let others = before.Items.Values |> Seq.filter (fun item -> item.Id <> id && live item && here item && not (holder item.Id |> Option.exists isHero) && alike item.Name own.Name) |> Seq.toList
                  for other in others do
                      let toHero = Denials.holderOf before Set.empty target |> Option.exists isHero
                      let kind = if List.contains other.Id touched then "BOTH moved" elif toHero then "OWN to another hero, like one stays" else "OWN to outside, like one stays"
                      kind, name, page, $"{Id.item id} of {holder id} to {target}; other {Id.item other.Id} held by {other.Holder}"
              | _ -> ()

          // What the rules themselves change now.
          let meant = WhichThing.settle before page.Input ops
          if meant.Ops <> ops then (if meant.Told = "" then "RULE, instead" else "RULE, stays"), name, page, $"{List.except meant.Ops ops} -> {List.except ops meant.Ops} {meant.Told}"
          let isUnlisted = function CreateItem spec -> (Srd.listed spec.Name).IsNone | _ -> false
          if ops |> List.exists isUnlisted && pays before ops then
              match TypedDeal.settle before [] false None page.Input ops with
              | Some deal when not deal.Left.IsEmpty && ops |> List.exists (fun op -> isUnlisted op && not (List.contains op deal.Ops)) -> "RULE, ware", name, page, $"{ops |> List.filter isUnlisted} -> {deal.Ops}; {deal.Left}; {deal.Told}"
              | _ -> ()

          // A ware made under a longer name, here where somebody keeps a shop and the heroes pay.
          let pays = ops |> List.exists (function ChangeGold(who, gold) -> gold < 0 && isHero who | _ -> false)
          let shops = before.Shops |> Map.toList |> List.filter (fun (who, _) -> before.Characters.TryFind who |> Option.exists (fun person -> person.Location = before.PartyLocation))
          if pays then
              for op in ops do
                  match op with
                  | CreateItem spec when Denials.holderOf before Set.empty (let (Destination target) = spec.Destination in target) |> Option.exists isHero ->
                      for who, shop in shops do
                          let wares = (Trade.shelf before who shop |> List.map _.Item.Name) @ (Trade.stock shop |> List.map fst) |> List.distinct
                          let made = TypedDeal.words before spec.Name
                          let ends (ware: string) =
                              let ware, name = words ware, words spec.Name
                              ware.Length < name.Length && List.skip (name.Length - ware.Length) name = ware
                          let exact = wares |> List.exists (fun ware -> TypedDeal.words before ware = made)
                          match wares |> List.filter ends with
                          | [] when not exact -> "WARE, none", name, page, $"{spec.Name} [{spec.SrdKey}] of {Id.character who}"
                          | [] -> ()
                          | fits when not exact -> (if fits.Length = 1 then "WARE, one by its last words" else "WARE, more"), name, page, $"{spec.Name} x{spec.Quantity} [{spec.SrdKey}] worth {spec.Worth}: {fits}; listed {(Srd.listed spec.Name).IsSome}; shelf {wares}; coin {ops |> List.filter _.IsChangeGold}"
                          | _ -> ()
                  | _ -> () ]

printfn "turns %d" count.Value
let different = found |> List.distinctBy (fun (rule, _, page, what) -> rule, page.Input, page.Beat, what)
for rule, hits in different |> List.groupBy (fun (rule, _, _, _) -> rule) do
    printfn "%s: %d turns, %d different" rule (found |> List.filter (fun (other, _, _, _) -> other = rule) |> List.length) hits.Length
File.WriteAllLines(fsi.CommandLineArgs[1], [ for rule, name, page, what in different -> $"## {rule} {name} p{page.Number}\n  {what}\n  IN {page.Input}\n  BEAT {page.Beat}\n" ])
