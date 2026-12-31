/// #510: where the wider rule for two names of one thing (`Names.isSameThing`) can fire anew on saved play: each thing that an answer makes whose name
/// differs by an article alone from a thing that was there, or from another that the same answer makes or gives a new person to carry. No model.
///   dotnet fsi again.fsx <report>      the words go to the report only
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

let isNew (one: string) (other: string) = Names.isSameThing one other && Slug.ofName one <> Slug.ofName other

let where (world: World) (item: Item) =
    match Denials.holderOf world Set.empty (Id.item item.Id) with
    | Some who -> Id.character who + (if List.contains who world.Party then " (hero)" else "")
    | None -> if Denials.restsAt world Set.empty (Id.item item.Id) = Some world.PartyLocation then "lies here" else "elsewhere"

let mutable count, makes = 0, 0

let found =
    [ for name, before, page in turns do
          count <- count + 1
          let ops = page.Requested @ (page.Rejected |> List.map _.Op) |> List.distinct
          let specs = ops |> List.choose (function CreateItem spec -> Some spec | _ -> None)
          let carried = ops |> List.collect (function CreateCharacter spec -> spec.Carrying | _ -> [])
          makes <- makes + specs.Length

          for spec in specs do
              let (Destination target) = spec.Destination
              let there = before.Items.Values |> Seq.filter (fun item -> isNew item.Name spec.Name) |> Seq.map (fun item -> $"{item.Name} [{where before item}]") |> Seq.toList
              let twice = specs |> List.filter (fun other -> isNew other.Name spec.Name) |> List.map (fun other -> $"made too: {other.Name}")
              let hands = carried |> List.filter (isNew spec.Name) |> List.map (fun name -> $"carried: {name}")
              if not (there @ twice @ hands).IsEmpty then name, page, spec, target, there @ twice @ hands ]

printfn "turns %d, things made %d, that meet another by the article alone %d" count makes found.Length

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    [ for name, page, spec, target, others in found |> List.distinctBy (fun (_, page, spec, _, _) -> page.Input, page.Beat, spec) do
          let others = String.concat " / " others
          $"## {name}\n  MADE {spec.Name} -> {target} x{spec.Quantity}; {others}\n  IN {page.Input}\n  BEAT {page.Beat}\n" ]
)
printfn "different %d" (found |> List.distinctBy (fun (_, page, spec, _, _) -> page.Input, page.Beat, spec) |> List.length)

// What `OneThing.settle` now does to the saved events of those pages. The other rules want the made thing with the party, in the place where the first
// lies, or in the hands of a person who fights with it.
let pages = found |> List.distinctBy (fun (_, page, _, _, _) -> page.Input, page.Beat)
let worlds = turns |> Seq.filter (fun (name, _, page) -> pages |> List.exists (fun (other, found, _, _, _) -> other = name && found.Number = page.Number)) |> Seq.toList

for name, before, page in worlds |> List.distinctBy (fun (_, _, page) -> page.Input, page.Beat) do
    let settled = OneThing.settle before page.Beat page.Requested (page.Rejected |> List.map _.Op) page.Events
    let things events = events |> List.choose (function ItemCreated item -> Some(item.Name, $"%A{item.Holder}") | _ -> None)
    let was, now = things page.Events, things settled
    if was <> now then printfn "%s\n   was %A\n   now %A" name (List.except now was) (List.except was now)
    else printfn "%s: unchanged" name

// Does a rule for the party's side meet any?
for name, page, spec, target, others in found |> List.distinctBy (fun (_, page, spec, _, _) -> page.Input, page.Beat, spec) do
    let before = worlds |> List.pick (fun (other, before, _) -> if other = name then Some before else None)
    let isParty = Denials.holderOf before Set.empty target |> Option.exists (fun who -> List.contains who before.Party)
    let lies = others |> List.exists (fun other -> other.Contains "[lies here]" || other.Contains "(hero)")
    let fights = before.Characters.TryFind(CharacterId target) |> Option.bind _.FightsWith
    if isParty || lies || fights.IsSome then printfn "PARTY %s %s -> %s (%A)" name spec.Name target others
