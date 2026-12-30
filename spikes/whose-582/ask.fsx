/// #582: the question about a thing made anew, put to a set of lines or to the saved pages. LM Studio, through the queue only.
///   dotnet fsi ask.fsx <lines.json>                 practice.json or blind.json (run once)
///   dotnet fsi ask.fsx saved <saved.json>           every saved page where the case comes up; the labels are ours
///   ... --check                                     no model: what would be asked
#load "../refs.fsx"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line = { id: string; holder: string; thing: string; about: string; ``to``: string; made: string; said: string; beat: string; own: bool }
type Labels = { own: string list; unclear: string list }
type Story = { Scenario: string; Seed: int; Page: Page }
type Asked = { Id: string; Input: string; Beat: string; Holder: string; Item: Item; Made: NewItem; Toward: string option; Own: bool option }

let read text = Json.deserialize text |> Result.defaultWith (failwithf "%A")
let title (name: string) = name[..0].ToUpperInvariant() + name[1..]
let isCheck = Array.contains "--check" fsi.CommandLineArgs

let ofLine (line: Line) =
    { Id = line.id
      Input = line.said
      Beat = line.beat
      Holder = title line.holder
      Item = { Id = ItemId "own"; Name = line.thing; Kind = Gear; Description = line.about; Holder = HeldBy(CharacterId line.holder); Quantity = 1; Tags = Set.empty }
      Made = { Name = line.thing; Description = line.made; Category = ItemCategory.Gear; SrdKey = None; Worth = None; Destination = Destination line.``to``; Quantity = 1 }
      Toward = (if line.``to`` = "here" then None else Some(title line.``to``))
      Own = Some line.own }

let saved (labels: Labels) =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let path = Path.Combine(run, "pages.jsonl")

          if File.Exists path then
              let lines = File.ReadLines path |> Seq.filter ((<>) "") |> Seq.choose (fun text -> try (Json.deserialize text: Result<Story, _>) |> Result.toOption with _ -> None) |> Seq.toList

              for (scenario, seed), story in lines |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                  let told = story |> List.map _.Page
                  let worlds = told |> List.scan (fun world page -> try Evolve.fold world (Evolve.pageEvents page) with _ -> world) Evolve.empty

                  for world, page in List.zip (List.take told.Length worlds) told do
                      for index, item, _ in FoundTwice.ownAnew world page.Requested do
                          match page.Requested[index], World.keeperOf world item with
                          | CreateItem made, Some holder ->
                              let (Destination target) = made.Destination
                              let id = $"{Path.GetFileName run} {scenario} s{seed} p{page.Number}"
                              let isIn = List.exists (fun (key: string) -> id.EndsWith key)

                              { Id = id
                                Input = page.Input
                                Beat = page.Beat
                                Holder = world.Characters[holder].Name
                                Item = item
                                Made = made
                                Toward = Denials.holderOf world Set.empty target |> Option.map (fun who -> world.Characters[who].Name)
                                Own = (if isIn labels.unclear then None else Some(isIn labels.own)) }
                          | _ -> () ]
    |> List.distinctBy (fun asked -> asked.Input, asked.Beat)

let isSaved = fsi.CommandLineArgs[1] = "saved"
let items =
    if isSaved then saved (read (File.ReadAllText fsi.CommandLineArgs[2])) else (read (File.ReadAllText fsi.CommandLineArgs[1]): Line list) |> List.map ofLine

let work =
    task {
        let set = if isSaved then "saved" else Path.GetFileNameWithoutExtension fsi.CommandLineArgs[1]
        let! run = SetRun.start "own-ask" set $"{items.Length} things" 1 $"582-whose-{set}"

        let! told =
            items
            |> Shared.inOrder (fun asked ->
                task {
                    let! own, odds, _ = OwnStep.judge run.Engine asked.Input asked.Beat asked.Holder asked.Item asked.Made asked.Toward CancellationToken.None
                    let share = odds |> List.map (fun odds -> odds |> Option.bind (Map.tryFind "OWN") |> Option.defaultValue 0.0 |> sprintf "%.2f") |> String.concat " "
                    let mark = match asked.Own with None -> "unclear" | Some label when label = own -> "right" | Some _ -> "WRONG"
                    printfn "%s %s: own %b (%s)" mark asked.Id own share
                    return asked.Own, own
                })

        for label in [ true; false ] do
            let those = told |> List.filter (fun (own, _) -> own = Some label)
            printfn "label own=%b: %d of %d right" label (those |> List.filter (fun (_, own) -> own = label) |> List.length) those.Length
    }

if isCheck then
    let count label = items |> List.filter (fun asked -> asked.Own = label) |> List.length
    printfn "%d asked: own %d, another %d, unclear %d" items.Length (count (Some true)) (count (Some false)) (count None)
    let first = items.Head
    printfn "%s" (OwnPrompts.question first.Input first.Beat first.Holder first.Item first.Made first.Toward OwnPrompts.orders.Head)
else
    work.GetAwaiter().GetResult()
