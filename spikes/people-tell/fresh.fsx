// Fresh rows for the question before the dice, offline: saved pages that the 180 read ones do not hold.
//   dotnet fsi spikes/people-tell/fresh.fsx <runs folder> <rows.jsonl> <sample.json> <asked.jsonl> <holders.jsonl>
// asked: a player's own line, with a roll that code may take away. holders: people here with a truth about them that nobody
// has earned (a line to them is still to be written).
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Row = { Run: string; Story: string; Page: int; Before: string; Input: string }

let argument index = fsi.CommandLineArgs[index]

let sample = Json.deserialize<Row list> (File.ReadAllText(argument 3)) |> Result.defaultWith failwith
let seen = sample |> List.map (fun row -> row.Run, row.Story) |> Set.ofList
let rows = File.ReadLines(argument 2) |> Seq.choose (Json.deserialize<Row> >> Result.toOption) |> Seq.toList

let storyOf =
    let read run =
        File.ReadLines(Path.Combine(argument 1, run, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.groupBy (fun saved -> $"{saved.Scenario}-s{saved.Seed}")
        |> Seq.map (fun (story, pages) -> story, pages |> Seq.map _.Page |> Seq.sortBy _.Number |> Seq.toList)
        |> Map.ofSeq

    let cache = Collections.Generic.Dictionary<string, Map<string, Page list>>()

    fun run story ->
        if not (cache.ContainsKey run) then cache[run] <- read run
        cache[run][story]

type Fresh =
    { Run: string
      Story: string
      Page: int
      Person: string
      Name: string
      Concept: string
      Attitude: string
      Hidden: string list
      Wants: string list
      Before: string
      Input: string
      Intent: string }

let fresh = rows |> List.filter (fun row -> not (seen.Contains(row.Run, row.Story)))

let made =
    fresh
    |> List.collect (fun row ->
        let pages = storyOf row.Run row.Story
        let before = pages |> List.filter (fun page -> page.Number < row.Page)
        let page = pages |> List.find (fun page -> page.Number = row.Page)
        let world = Evolve.ofPages before
        let company = Asked.company (PlayersView.world before world)

        let of' (person: Character) intent =
            { Run = row.Run
              Story = row.Story
              Page = row.Page
              Person = Id.character person.Id
              Name = person.Name
              Concept = person.Concept
              Attitude = string person.Attitude
              Hidden = NotebookPrompts.hiddenOf world person
              Wants = NotebookPrompts.wantsOf world person
              Before = row.Before
              Input = row.Input
              Intent = intent }

        let asked =
            page.Actions
            |> List.choose (fun action ->
                Truths.mayBePlain world before company action |> Option.map (fun person -> true, of' person action.Intent))
            |> List.truncate 1

        let holders =
            company
            |> List.filter (fun person -> person.Attitude <> Hostile)
            |> List.map (fun person -> false, of' person "")
            |> List.filter (fun (_, made) -> not made.Hidden.IsEmpty)

        asked @ holders)

let write index kind =
    let chosen = made |> List.filter (fst >> (=) kind) |> List.map snd |> List.distinctBy (fun row -> row.Input, row.Before, row.Name)
    File.WriteAllLines(argument index, chosen |> List.map Json.serialize)
    let hidden = chosen |> List.filter (fun row -> not row.Hidden.IsEmpty)
    printfn $"{chosen.Length} rows of {(chosen |> List.distinctBy (fun row -> row.Run, row.Story)).Length} stories, {hidden.Length} with a hidden truth"

write 4 true
write 5 false
