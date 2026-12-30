/// #582: the saved answers of stack turns that make a thing, judged again by this build's Core rules. No model.
///   dotnet fsi again.fsx <lines.json> <run folder>...
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line =
    { id: string; fixture: string; holder: string; thing: string; count: int; srd: string option; input: string }

type Outcome = { Id: string; Repeat: int; Page: Page option }

let read text = Json.deserialize text |> Result.defaultWith (failwithf "%A")
let lines: Line list = read (File.ReadAllText fsi.CommandLineArgs[1])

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

for run in fsi.CommandLineArgs[2..] do
    for text in File.ReadLines(Path.Combine(run, "outcomes.jsonl")) |> Seq.filter ((<>) "") do
        let outcome: Outcome = read text

        match outcome.Page with
        | Some page when page.Requested |> List.exists _.IsCreateItem ->
            let line = lines |> List.find (fun line -> line.id = outcome.Id)
            let world = worldOf line

            let context: Decide.Context =
                { Rng = Rng.seeded 7UL
                  AttackedThisPage = Set.empty
                  Denials = Some { Denials.ofPage world [] with Said = line.input }
                  MayStopFighting = Set.empty
                  RoundPage = false
                  Budget = Decide.Budget.Unchecked }

            let applied = Decide.applyInOrder context world page.Requested

            let held =
                [ for item in applied.World.Items.Values do
                      if isAlike line.thing item && not (item.Tags.Contains "destroyed") then
                          let who = World.keeperOf applied.World item |> Option.map Id.character |> Option.defaultValue "place"
                          item.Name, item.Quantity, who ]

            let dropped = applied.Idle |> List.map (fun (_, refused) -> refused.Errors)
            printfn "%s r%d: %A | taken %A | dropped %A | refused %d" outcome.Id outcome.Repeat held applied.Taken dropped applied.Rejected.Length
        | _ -> ()
