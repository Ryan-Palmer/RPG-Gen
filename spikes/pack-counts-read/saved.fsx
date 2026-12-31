// The saved turns of our eval runs, each played once more with every pack in the first hero's hands: all full, then all empty (no
// model). Prints each distinct line that uses something up, is refused, or goes on without. Usage, after `dotnet build RPGGen.slnx`:
// dotnet fsi spikes/pack-counts-read/saved.fsx. Runs of a blind set or of the mechanics sheet are not opened.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let isOpen (run: string) =
    let name = (Path.GetFileName run).ToLowerInvariant()
    not (name.Contains "blind" || name.Contains "sheet" || name.Contains "mechanics")

let kinds = [ "Dungeoneer's Pack"; "Burglar's Pack"; "Scholar's Pack"; "Priest's Pack" ]
let idOf index = ItemId $"read-pack-{index}"

let given (world: World) =
    kinds
    |> List.mapi (fun index name ->
        ItemCreated
            { Id = idOf index; Name = name; Description = ""; Kind = Gear; Holder = HeldBy world.Party.Head; Quantity = 1; Tags = Set.empty })

let spent =
    [ for index, name in List.indexed kinds do
          for thing, count in Srd.packContents name do
              match count with
              | Some count -> PackUsed(idOf index, thing, count)
              | None -> () ]

let words = [ "torch"; "candle"; "oil"; "ration"; "caltrop"; "ball bearing"; "holy water"; "parchment"; "rope"; "crowbar"; "tinderbox"; "lantern"; "bell"; "book"; "blanket" ]

let look (pages: Page list) =
    [ for before, page in List.pairwise pages do
          let line = page.Input.ToLowerInvariant()

          if words |> List.exists line.Contains then
              let world = Evolve.ofPages (pages |> List.takeWhile (fun other -> other.Number <= before.Number))

              if not world.Party.IsEmpty then
                  let full = Evolve.fold world (given world)
                  // The last torch has burnt out.
                  let empty = { Evolve.fold full spent with Clock = GameTime(World.minutes world.Clock + 90) }

                  let used =
                      Packs.usedUp full page.Input page.Actions []
                      |> List.choose (function
                          | PackUsed(_, thing, count) -> Some $"{count} {thing}"
                          | PackTaken(_, thing, count) -> Some $"{count} {thing} taken out"
                          | _ -> None)
                      |> String.concat ", "

                  let refused =
                      page.Actions
                      |> List.filter (fun action -> world.Party |> List.contains action.Actor)
                      |> List.tryPick (fun action -> Packs.refusal empty empty.Characters[action.Actor] page.Input action)
                      |> Option.defaultValue ""

                  let without = Packs.lacking empty page.Input page.Actions |> String.concat ", "
                  "turn", (page.Input, used, refused, without) ]

let runs =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> isOpen run && File.Exists(Path.Combine(run, "pages.jsonl")))

let stories =
    runs
    |> Array.collect (fun run ->
        File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
        |> Array.Parallel.choose (fun line -> match Json.deserialize<Scorecard.SavedPage> line with Ok saved -> Some saved | _ -> None)
        |> Array.groupBy (fun saved -> saved.Scenario, saved.Seed)
        |> Array.map (fun (_, saved) -> saved |> Array.map _.Page |> Array.sortBy _.Number |> Array.toList))

let found = stories |> Array.Parallel.collect (look >> List.map snd >> List.toArray)
printfn "%d stories, %d turns, %d lines name such a thing" stories.Length (stories |> Array.sumBy (fun pages -> pages.Length - 1)) found.Length

for (line, used, refused, without), times in found |> Array.countBy id |> Array.sortBy (fun ((line, _, _, _), _) -> line) do
    printfn "%d | %s | used: %s | empty: %s%s" times (line.Replace('\n', ' ')) used refused (if without = "" then "" else $"goes on without {without}")
