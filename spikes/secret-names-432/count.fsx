/// #432, no model: who and what the arc made, and the first words on a page that named each one to the players (PlayersView.named).
///   dotnet fsi spikes/secret-names-432/count.fsx <out.jsonl>     (after dotnet build RPGGen.slnx)
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = @"I:\Repos\RPGGen\evals\runs"

type Row =
    { Run: string; Story: string; Kind: string; Name: string; Page: int; Whole: bool; Words: string list; Text: string; Told: string list }

let nameOf (event: Event) =
    match event with
    | CharacterCreated character -> Some(EntityRef.Character character.Id, "person", character.Name)
    | LocationCreated location -> Some(EntityRef.Location location.Id, "place", location.Name)
    | ItemCreated item -> Some(EntityRef.Item item.Id, "thing", item.Name)
    | _ -> None

let shown (page: Page) =
    page.Narration :: page.Summary :: (page.Shot |> Option.map _.Shot |> Option.toList) @ (page.Asides |> Option.defaultValue [] |> List.map _.Answer)

let mute (page: Page) = { page with Narration = ""; Summary = ""; Shot = None; Asides = None }

let near (word: string) (text: string) =
    let found = Regex.Match(text, Cues.boundedPattern "A-Za-z0-9" word)
    let start = max 0 (found.Index - 70)
    text.Substring(start, min 150 (text.Length - start)).Replace("\n", " ")

let rows run (scenario, seed, pages: Page list) =
    let everything = pages |> List.collect (fun page -> page.Events @ (page.Arced |> Option.defaultValue [])) |> List.choose nameOf |> List.distinct
    // What the arc made and no page before `page` had named: the rule's own answer, page by page.
    let hiddenAt count = let before = pages |> List.truncate count in PlayersView.unrevealed before "" (Evolve.ofPages before)
    [ for (earlier, later) in pages |> List.indexed |> List.map (fst >> fun index -> index, index + 1) do
          let page = pages[earlier]
          let gone = hiddenAt later
          // Every arc-made one the party has not reached or taken, with no page telling anything; less those named before.
          let made = pages |> List.truncate later |> List.map mute |> fun quiet -> PlayersView.unrevealed quiet "" (Evolve.ofPages quiet)
          let namedBefore = Set.difference (pages |> List.truncate earlier |> List.map mute |> fun quiet -> PlayersView.unrevealed quiet "" (Evolve.ofPages quiet)) (hiddenAt earlier)
          let before = Set.difference made namedBefore
          for entity, kind, name in everything do
              if before.Contains entity && not (gone.Contains entity) then
                  for text in shown page |> List.tryFind (PlayersView.named name) |> Option.toList do
                      let words = Cues.namingWords name |> List.filter (fun word -> PlayersView.named word text)
                      yield
                          { Run = run; Story = $"{scenario}-s{seed}"; Kind = kind; Name = name; Page = page.Number
                            Whole = text.Contains(name, System.StringComparison.OrdinalIgnoreCase); Words = words
                            Text = near words.Head text; Told = shown page } ]

let all =
    Directory.GetFiles(root, "pages.jsonl", EnumerationOptions(RecurseSubdirectories = true, MaxRecursionDepth = 1))
    |> List.ofArray
    |> List.collect (fun path ->
        match Images.readSet path with
        | Error _ -> []
        | Ok stories -> stories |> List.collect (fun story -> try rows (Path.GetFileName(Path.GetDirectoryName path)) story with error -> eprintfn "%s %s" path error.Message; []))

File.WriteAllLines(fsi.CommandLineArgs[1], all |> List.map Json.serialize)
printfn "%d named; whole name %d" all.Length (all |> List.filter _.Whole |> List.length)
for kind, some in all |> List.groupBy _.Kind do printfn "%s: %d, by part of the name %d" kind some.Length (some |> List.filter (fun row -> not row.Whole) |> List.length)
