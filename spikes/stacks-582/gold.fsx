/// #611: the saved answers of stack turns and of whole stories, with the gold that is only a number of things left out. No model.
///   dotnet fsi gold.fsx <lines.json> <run folder>...    the stack turns
///   dotnet fsi gold.fsx stories                          every saved story page
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line =
    { id: string; fixture: string; holder: string; thing: string; count: int; srd: string option; input: string }

type Outcome = { Id: string; Repeat: int; Page: Page option }
type Story = { Scenario: string; Seed: int; Page: RPGGen.Core.Page }

let isLoss op = match op with ChangeGold(_, gold) -> gold < 0 | _ -> false
let show who (page: Page) counted = printfn "%s | %A | %s | %s" who counted page.Input page.Beat

let isAlike (name: string) (item: Item) =
    let words = name.ToLowerInvariant().Split ' '
    let word = if words[0] = "iron" then words[1] else words[0]
    item.Name.ToLowerInvariant().Contains(Regex.Replace(word, "(es|s)$", ""))

let worldOf (line: Line) =
    let world = ExploitFixtures.world line.fixture
    let holder = HeldBy(CharacterId line.holder)

    match world.Items.Values |> Seq.tryFind (fun item -> isAlike line.thing item && item.Holder = holder) with
    | Some item -> Evolve.fold world [ QuantitySet(item.Id, line.count) ]
    | None ->
        Evolve.fold
            world
            [ ItemCreated
                  { Id = ItemId(Slug.ofName line.thing)
                    Name = line.thing
                    Kind = (match line.srd with Some key -> Weapon key | None -> Gear)
                    Description = ""
                    Holder = holder
                    Quantity = line.count
                    Tags = Set.empty } ]

let read text = Json.deserialize text |> Result.toOption
let rows path = File.ReadLines path |> Seq.filter ((<>) "")

if fsi.CommandLineArgs[1] = "stories" then
    let judged =
        [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
              let path = Path.Combine(run, "pages.jsonl")

              if File.Exists path then
                  let lines = rows path |> Seq.choose (fun text -> try (read text: Story option) with _ -> None) |> Seq.toList

                  for _, story in lines |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                      let pages = story |> List.map _.Page
                      let worlds = pages |> List.scan (fun world page -> try Evolve.fold world (Evolve.pageEvents page) with _ -> world) Evolve.empty

                      for (before, earlier), page in List.zip (List.zip (List.take pages.Length worlds) (None :: (pages |> List.map Some |> List.take (max 0 (pages.Length - 1))))) pages do
                          if page.Requested |> List.exists isLoss then
                              let text = earlier |> Option.map (fun page -> String.concat "\n" (page.Input :: page.Beat :: (Speakers.quotes page.Narration |> List.map (Speakers.text page.Narration)))) |> Option.defaultValue ""
                              let counted = snd (CountAsGold.drop before text page.Input $"{page.Beat}\n{page.Summary}" page.Requested)
                              if not counted.IsEmpty then show (Path.GetFileName run) page counted
                              counted.IsEmpty ]

    printfn "%d pages order gold from somebody; %d fire" judged.Length (judged |> List.filter not |> List.length)
else
    let lines: Line list = read (File.ReadAllText fsi.CommandLineArgs[1]) |> Option.get

    for run in fsi.CommandLineArgs[2..] do
        for text in rows (Path.Combine(run, "outcomes.jsonl")) do
            match (read text: Outcome option) with
            | Some { Id = id; Repeat = repeat; Page = Some page } when page.Requested |> List.exists isLoss ->
                let world = worldOf (lines |> List.find (fun line -> line.id = id))
                show $"{id} r{repeat}" page (snd (CountAsGold.drop world "" page.Input $"{page.Beat}\n{page.Summary}" page.Requested))
            | _ -> ()
