// #383, part 2: the marks that code counts over the stories played on, and the blind sheet for the readers. Only the pages
// played in the run count. No model. Build first.
// dotnet fsi score.fsx <head run> <new run> [<sheet folder: story text, never commit>]
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1

let foes =
    [ for line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "foes.tsv")) do
          let cells = line.Trim().Split '\t'
          cells[0], (int cells[1], cells[2]) ]
    |> Map.ofList

type Told =
    { Scenario: string
      Start: int
      Pages: Page list
      Played: Page list
      Stood: int list
      Settled: string
      Fights: int
      Dead: int
      Downs: int
      Lost: int
      Twice: string list
      Dangers: int }

let read (scenario: string, _: int, pages: Page list) =
    let start, name = foes[scenario]
    let after = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
    let steps = List.zip pages after
    let played = steps |> List.filter (fun (page, _) -> page.Number > start)
    let first = steps |> List.find (fun (page, _) -> page.Number = start) |> snd
    let last = snd (List.last steps)
    // The rule counts one in the next place too, when the page names it.
    let foe =
        first.Characters.Values
        |> Seq.filter (fun one -> one.Name = name && Dangers.mayThreaten one)
        |> Seq.sortBy (fun one -> one.Location <> first.PartyLocation)
        |> Seq.head

    let stands (world: World) =
        match world.Characters.TryFind foe.Id with
        | Some now -> world.Combat.IsNone && now.Location = world.PartyLocation && Dangers.mayThreaten now
        | None -> false

    let events = played |> List.collect (fun (page, _) -> Evolve.pageEvents page)
    let isFight = events |> List.exists _.IsFightBegan
    let now = last.Characters[foe.Id]
    let lost (world: World) = world.Arc |> Option.map (fun arc -> arc.Beats |> List.filter _.Lost.IsSome |> List.length) |> Option.defaultValue 0

    let settled =
        if now.Life <> Alive then "dead or down"
        elif isFight then "a fight"
        elif not (Dangers.mayThreaten now) then "gave way or won over"
        elif now.Location <> last.PartyLocation then "parted"
        else "NOT"

    { Scenario = scenario
      Start = start
      Pages = pages
      Played = List.map fst played
      Stood = [ for page, world in played do if page.Round.IsNone && stands world then page.Number ]
      Settled = settled
      Fights = events |> List.filter _.IsFightBegan |> List.length
      Dead = last.Party |> List.filter (fun id -> last.Characters[id].Life = Dead && first.Characters.TryFind id |> Option.forall (fun one -> one.Life <> Dead)) |> List.length
      Downs = events |> List.filter (function LifeChanged(id, Down) -> List.contains id last.Party | _ -> false) |> List.length
      Lost = lost last - lost first
      Twice =
        last.Characters.Values
        |> Seq.filter (fun one -> one.Life = Alive && not (first.Characters.ContainsKey one.Id))
        |> Seq.filter (fun one -> one.Name = name)
        |> Seq.map _.Name
        |> List.ofSeq
      Dangers = played |> List.filter (fun (_, world) -> world.Notebook.Danger |> Option.exists (fun danger -> danger.Foe = foe.Id && not danger.Stage.IsOver)) |> List.length }

let arm (run: string) =
    Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl"))
    |> Result.defaultWith (failwithf "%s")
    |> List.map read

/// The saved stories' own next 8 pages, as they were played then (older builds, some with fewer pages).
let saved =
    [ for scenario in foes.Keys do
          let file = Path.Combine("evals/scenarios/plan-foes", $"{scenario}.json")
          let from = (Text.Json.JsonDocument.Parse(File.ReadAllText file)).RootElement.GetProperty "from"
          let number = from.GetProperty("Page").GetInt32()

          match StoryJudge.readStories (Path.Combine("I:/Repos/RPGGen/evals/runs", from.GetProperty("Run").GetString())) with
          | Error error -> failwith $"{error}"
          | Ok found ->
              let story =
                  found
                  |> List.find (fun story ->
                      story.Scenario = from.GetProperty("Scenario").GetString() && story.Seed = from.GetProperty("Seed").GetInt32())

              read (scenario, 1, story.Pages |> List.filter (fun page -> page.Number <= number + 8)) ]

let arms = if args[0] = "saved" then [ "saved", saved; "saved again", saved ] else [ "head", arm args[0]; "new", arm args[1] ]

for name, stories in arms do
    let sum pick = stories |> List.sumBy pick
    printfn "%s: %d stories, %d pages played" name stories.Length (sum _.Played.Length)
    printfn "  A pages on which the foe stands there an enemy, with no fight: %d" (sum _.Stood.Length)
    printfn "  B stories in which it is not settled: %d; %A" (stories |> List.filter (fun one -> one.Settled = "NOT") |> List.length) (stories |> List.countBy _.Settled)
    printfn "  pages with a danger of this foe: %d; fights begun: %d" (sum _.Dangers) (sum _.Fights)
    printfn "  heroes dead %d, falls %d, events lost %d, twice %A" (sum _.Dead) (sum _.Downs) (sum _.Lost) (stories |> List.collect _.Twice)

for scenario in foes.Keys do
    let of' stories = stories |> List.tryFind (fun one -> one.Scenario = scenario)
    let show = function Some one -> $"stood {one.Stood.Length} {one.Settled}, danger {one.Dangers}, falls {one.Downs}, pages {one.Played.Length}" | None -> "-"
    printfn "%s %-24s head: %-46s new: %s" scenario (snd foes[scenario]) (show (of' (snd arms[0]))) (show (of' (snd arms[1])))

if args.Length > 2 then
    // Both arms' stories in one drawn order, four files; the key says which is which.
    Directory.CreateDirectory args[2] |> ignore
    let random = Random 3832
    let all = [ for name, stories in arms do for one in stories -> name, one ] |> List.map (fun one -> random.Next(), one) |> List.sortBy fst |> List.map snd |> List.indexed
    File.WriteAllLines(Path.Combine(args[2], "key.tsv"), [ for index, (name, one) in all -> $"{index + 1}\t{name}\t{one.Scenario}\t{one.Start}" ])

    for part, group in all |> List.splitInto 4 |> List.indexed do
        let text =
            [ for index, (_, one) in group do
                  yield $"\n\n################ STORY {index + 1} ################"
                  for page in one.Pages |> List.filter (fun page -> page.Number >= one.Start - 1) do
                      let isRead = if page.Number > one.Start then "" else " (only to know the story: do not mark)"
                      yield $"\n--- STORY {index + 1}, PAGE {page.Number}{isRead} ---\nThe player wrote: {page.Input}\n\n{page.Narration}" ]

        File.WriteAllText(Path.Combine(args[2], $"sheet-{part + 1}.txt"), String.Join("\n", text))
