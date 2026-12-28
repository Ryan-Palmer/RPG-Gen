// Every being that a page (or the plan) made in the stories since 27 December, beside every one the story had already: no filter by name or
// look, so a double under another name is in it too (#288's dying man). No model. The cases hold story text and go to an ignored file.
//   dotnet fsi spikes/second-self/made.fsx <cases.json> [<first run stamp>]
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let since = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261227"

type One = { Id: string; Name: string; Pronouns: string; Concept: string; Look: string; Block: string; Attitude: string; Place: string; Life: string; Page: int; Plans: string }
type Told = { Number: int; Input: string; Narration: string }

type Case =
    { Run: string
      Story: string
      Page: int
      Pages: int
      Here: string
      Round: bool
      /// Did the answer of the page make them, or code (the plan's person brought in)?
      ByPage: bool
      Made: One
      Known: One list
      PlanWaits: string list
      Beat: string
      Before: Told list
      Now: Told
      After: Told list }

let casts (world: World) =
    (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)

let one (world: World) (born: Map<CharacterId, int>) (person: Character) =
    { Id = Id.character person.Id
      Name = person.Name
      Pronouns = person.Pronouns |> Option.map string |> Option.defaultValue "-"
      Concept = person.Concept
      Look = person.Description
      Block = person.StatBlock |> Option.defaultValue "-"
      Attitude = string person.Attitude
      Place = World.placeName world person.Location
      Life = string person.Life
      Page = born.TryFind person.Id |> Option.defaultValue 0
      Plans =
        casts world
        |> List.tryFind (fun entry -> StoryArc.entityOf entry = Some(EntityRef.Character person.Id))
        |> Option.map (fun entry -> $"{entry.Name}: {entry.Role}")
        |> Option.defaultValue "" }

let told (page: Page) = { Number = page.Number; Input = page.Input; Narration = page.Narration }

let folders = Directory.GetDirectories runs |> Array.map (fun folder -> string (Path.GetFileName folder), folder) |> Array.sort

let read (folder: string) =
    match (try StoryJudge.readStories folder with _ -> Error "") with
    | Ok found -> Some found
    | Error _ -> None

let older =
    folders
    |> Array.filter (fun (run, folder) -> run < since && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun (_, folder) ->
        [| for line in File.ReadLines(Path.Combine(folder, "pages.jsonl")) do
               for found in System.Text.RegularExpressions.Regex.Matches(line, "\"Narration\":\"((?:[^\"\\\\]|\\\\.)*)\"") do
                   try yield System.Text.Json.JsonSerializer.Deserialize<string>("\"" + found.Groups[1].Value + "\"") with _ -> () |])
    |> Set.ofArray

let news = folders |> Array.filter (fun (run, folder) -> run >= since && File.Exists(Path.Combine(folder, "pages.jsonl")))
let readable = news |> Array.choose (fun (run, folder) -> read folder |> Option.map (fun found -> run, found))
for run, _ in news do if not (readable |> Array.exists (fst >> (=) run)) then printfn $"not readable: {run}"

let pagesOf (story: StoryJudge.Story) = story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd

let casesOf (run: string) (story: StoryJudge.Story) =
    let pages = pagesOf story
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    let born =
        [ for page in pages do
              for event in Evolve.pageEvents page do
                  match event with
                  | CharacterCreated person -> person.Id, page.Number
                  | _ -> () ]
        |> List.rev |> Map.ofList

    [ for index, page in List.indexed pages do
          let before, after = worlds[index], worlds[index + 1]
          if page.Number > 0 && not (older.Contains page.Narration) then
              for event in Evolve.pageEvents page do
                  match event with
                  | CharacterCreated made when made.Kind = NonPlayer ->
                      let known = after.Characters.Values |> Seq.filter (fun other -> other.Kind = NonPlayer && other.Id <> made.Id) |> Seq.map (one after born) |> List.ofSeq
                      { Run = run
                        Story = $"{story.Scenario}/{story.Seed}"
                        Page = page.Number
                        Pages = pages.Length - 1
                        Here = World.placeName after after.PartyLocation
                        Round = page.Round.IsSome
                        ByPage = page.Requested |> List.exists (function CreateCharacter spec -> spec.Name = made.Name | _ -> false)
                        Made = one after born made
                        Known = known
                        PlanWaits = casts before |> List.filter (fun entry -> entry.Bound.IsNone && (entry.Kind = CastPerson || entry.Kind = CastCreature)) |> List.map (fun entry -> $"{entry.Name}: {entry.Role}")
                        Beat = page.Beat
                        Before = pages |> List.filter (fun other -> other.Number < page.Number && other.Number >= page.Number - 2) |> List.map told
                        Now = told page
                        After = pages |> List.filter (fun other -> other.Number > page.Number && other.Number <= page.Number + 2) |> List.map told }
                  | _ -> () ]

let fresh =
    [ for run, found in readable do
          for story in found do
              for page in pagesOf story do
                  if page.Number > 0 && not (older.Contains page.Narration) then run, $"{story.Scenario}/{story.Seed}", page ]
    |> List.distinctBy (fun (_, _, page) -> page.Input, page.Narration)

let cases =
    [ for run, found in readable do for story in found do yield! casesOf run story ]
    |> List.distinctBy (fun case -> case.Now.Narration, case.Made.Name)

File.WriteAllText(fsi.CommandLineArgs[1], Json.serialize cases)
let stories = fresh |> List.distinctBy (fun (run, story, _) -> run, story)
printfn $"runs {news.Length}, readable {readable.Length}; stories with a new page {stories.Length}; new turn pages {fresh.Length}"
printfn $"beings made {cases.Length}, with somebody known {cases |> List.filter (fun case -> not case.Known.IsEmpty) |> List.length}; by the page {cases |> List.filter _.ByPage |> List.length}; on {cases |> List.distinctBy (fun case -> case.Run, case.Story, case.Page) |> List.length} pages"
printfn "stories by length: %A" (stories |> List.map (fun (run, story, _) -> fresh |> List.filter (fun (r, s, _) -> r = run && s = story) |> List.length) |> List.countBy (fun n -> if n = 1 then "1" elif n < 10 then "2-9" elif n < 30 then "10-29" else "30+"))
