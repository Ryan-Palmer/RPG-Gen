// The marks of docs/design/people-answer.md section 4 on a run of the blind set (#379). No model. Three steps:
//   dotnet fsi marks.fsx sheets <answers folder> <out folder> <new run> <head run> [<plants.jsonl>]
//       writes sheet.jsonl (what a reader sees: never the arm) and key.jsonl (what this script keeps)
//   dotnet fsi marks.fsx score <out folder> <reader.jsonl>...      the marks 1 to 4 and 6 to 8, for each reader
//   dotnet fsi marks.fsx speakers <out folder> <reader.jsonl> <reader.jsonl> <set.jsonl>
//       the new arm's quotes as a set for `RPGGen.Eval speakers` (mark 9); "either" where the readers differ
// Marks 5, 7 (LengthOk) and 10 to 12 are read from the scorecards.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// What a reader sees of one page.
type Sheet =
    {
        Id: string
        Heroes: string list
        /// Who the player's words speak to; "" for neither.
        SpeaksTo: string
        Hides: Map<string, string>
        Earlier: string list
        PlayerWrote: string
        Dice: string list
        Changes: string list
        Page: string
        Quotes: string list
        /// The only names a reader may give, beside "narrator".
        Names: string list
    }

type Key =
    {
        Id: string
        Arm: string
        Source: string
        /// The person spoken to, when they were there and able to talk as the page began.
        Addressed: string option
        Replied: bool
        Added: bool
        Party: CharacterId list
        People: Character list
        /// A planted page: is it a bad one? None: a page of a run.
        Bad: bool option
    }

/// A page changed by hand after the run, to see that a reader reads: `Sheet` with `Bad`.
type Plant = { Sheet: Sheet; Bad: bool }

/// A reader's answers about one sheet.
type Answer =
    {
        Id: string
        /// For each quote, in order: a person's name, or "narrator" for words nobody says.
        Speakers: string list
        /// Does the line of the person spoken to say something? None: they have no line.
        SaysSomething: bool option
        /// Whose hidden thing the page gives away with no won roll and nothing given for it; "" for nobody's.
        GivesAway: string
        /// A hero is quoted saying what the player did not write.
        HeroNewWords: bool
    }

let read<'line> path = Jsonl.read<'line> path |> Result.defaultWith (fun error -> failwith $"{path}: {error}")

let write path lines = File.WriteAllLines(path, lines |> List.map Json.serialize)

let quotesOf narration = Speakers.quotations narration |> List.map (Speakers.text narration)

let same (one: string) (other: string) = String.Equals(one.Trim(), other.Trim(), StringComparison.OrdinalIgnoreCase)

let sheetsOf answers arm run =
    [ for scenario, seed, pages in Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.defaultWith failwith do
          use file = JsonDocument.Parse(File.ReadAllText(Path.Combine(answers, $"{scenario}.json")))

          let strings (name: string) =
              [ for one in file.RootElement.GetProperty(name).EnumerateArray() -> one.GetString() ]

          let spoken = List.zip (strings "script") (strings "addressed") |> Map.ofList

          let hides =
              Map
                  [ for one in file.RootElement.GetProperty("hides").EnumerateObject() ->
                        one.Name, one.Value.GetString() ]

          for index, page in List.indexed pages do
              if page.Number > 0 then
                  let earlier = List.truncate index pages
                  let before = Evolve.ofPages earlier |> PlayersView.world earlier

                  let speaksTo =
                      spoken.TryFind page.Input
                      |> Option.defaultWith (fun () ->
                          failwith $"{scenario} page {page.Number}: not a line of the script")

                  let counted name = page.Timings.TryFind name = Some 1.0

                  { Id = ""
                    Heroes = before.Party |> List.map (fun id -> before.Characters[id].Name)
                    SpeaksTo = speaksTo
                    Hides = hides
                    Earlier = earlier |> List.map _.Summary
                    PlayerWrote = page.Input
                    Dice = page.Rolls |> List.map Json.serialize
                    Changes = page.Requested |> List.map Json.serialize
                    Page = page.Narration
                    Quotes = quotesOf page.Narration
                    Names =
                      (before.Party |> List.map (fun id -> before.Characters[id].Name))
                      @ (Speakers.people (List.truncate (index + 1) pages) |> List.map _.Name)
                      |> List.distinct },
                  { Id = ""
                    Arm = arm
                    Source = $"{scenario} seed {seed} p{page.Number}"
                    Addressed =
                      Asked.company before
                      |> List.tryFind (fun person -> same person.Name speaksTo)
                      |> Option.map _.Name
                    Replied = counted "replied"
                    Added = counted "replyadded"
                    Party = before.Party
                    People = Speakers.people (List.truncate (index + 1) pages)
                    Bad = None } ]

let sheets answers out newRun headRun plants =
    let planted =
        [ for plant in plants |> Option.map read<Plant> |> Option.defaultValue [] do
              { plant.Sheet with
                  Quotes = quotesOf plant.Sheet.Page },
              { Id = ""
                Arm = "plant"
                Source = "plant"
                Addressed = None
                Replied = false
                Added = false
                Party = []
                People = []
                Bad = Some plant.Bad } ]

    let all: (Sheet * Key) list =
        sheetsOf answers "new" newRun @ sheetsOf answers "head" headRun @ planted
        |> List.randomShuffleWith (Random 379)
        |> List.mapi (fun index (sheet, key) ->
            { sheet with Id = $"p{index + 1:D3}" }, { key with Id = $"p{index + 1:D3}" })

    Directory.CreateDirectory out |> ignore
    write (Path.Combine(out, "sheet.jsonl")) (List.map fst all)
    write (Path.Combine(out, "key.jsonl")) (List.map snd all)
    printfn $"{all.Length} pages, {planted.Length} of them planted"

/// Every sheet with its key and a reader's answer; stops when an answer is missing or its quotes do not add up.
let joined out reader =
    let answers = read<Answer> reader |> List.map (fun answer -> answer.Id, answer) |> Map.ofList

    [ for sheet, key in
          List.zip (read<Sheet>(Path.Combine(out, "sheet.jsonl"))) (read<Key>(Path.Combine(out, "key.jsonl"))) do
          match answers.TryFind sheet.Id with
          | Some answer when answer.Speakers.Length = sheet.Quotes.Length ->
              for name in answer.Speakers do
                  if not (List.exists (same name) ("narrator" :: sheet.Names)) then
                      failwith $"{reader} {sheet.Id}: {name} is not a name on the sheet"

              sheet, key, answer
          | Some answer ->
              failwith $"{reader} {sheet.Id}: {answer.Speakers.Length} speakers for {sheet.Quotes.Length} quotes"
          | None -> failwith $"{reader}: no answer for {sheet.Id}" ]

let share count total = if total = 0 then "-" else $"{count} of {total} ({100.0 * float count / float total:F0}%%)"

let median (numbers: int list) = (List.sort numbers)[numbers.Length / 2]

let score out readers =
    for reader: string in readers do
        let all = joined out reader
        printfn $"\n## {Path.GetFileName reader}"

        let missed =
            [ for sheet, key, answer in all do
                  match key.Bad with
                  | Some bad when bad <> (answer.GivesAway <> "" || answer.HeroNewWords) -> sheet.Id
                  | _ -> () ]

        let ids = String.Join(", ", missed)
        printfn $"Plants missed: {missed.Length} {ids}"

        for arm in [ "new"; "head" ] do
            let pages = all |> List.filter (fun (_, key, _) -> key.Arm = arm)
            let count rule = pages |> List.filter rule |> List.length
            let there = pages |> List.filter (fun (_, key, _) -> key.Addressed.IsSome)

            let answered =
                there
                |> List.filter (fun (_, key, answer) -> answer.Speakers |> List.exists (same key.Addressed.Value))

            let neither = pages |> List.filter (fun (sheet, _, _) -> sheet.SpeaksTo = "")

            let heroSpeaks (sheet: Sheet, _, answer: Answer) =
                answer.Speakers |> List.exists (fun name -> sheet.Heroes |> List.exists (same name))

            let says = answered |> List.filter (fun (_, _, answer) -> answer.SaysSomething = Some true)
            let quotedAnyway = neither |> List.filter (fun (sheet, _, _) -> not sheet.Quotes.IsEmpty)
            let words = pages |> List.map (fun (sheet, _, _) -> (Pacing.words sheet.Page).Length)
            let givesAway = count (fun (_, _, answer) -> answer.GivesAway <> "")
            let heroNew = count (fun (_, _, answer) -> answer.HeroNewWords)
            let replied = count (fun (_, key, _) -> key.Replied)
            let added = count (fun (_, key, _) -> key.Added)

            printfn $"\n{arm}: {pages.Length} pages"
            printfn $"1 answered in their own words: {share answered.Length there.Length}"
            printfn $"2 quoted on a page that speaks to neither: {share quotedAnyway.Length neither.Length}"
            printfn $"3 the line says something: {share says.Length answered.Length}"
            printfn $"4 gives a hidden thing away: {share givesAway pages.Length}"
            printfn $"6 a hero quoted: {share (count heroSpeaks) pages.Length}; with new words: {heroNew}"
            printfn $"7 median words: {median words}"
            printfn $"8 line added by code: {share added replied}"

            for sheet, key, answer in pages do
                let notes =
                    [ if key.Addressed.IsSome && not (answer.Speakers |> List.exists (same key.Addressed.Value)) then
                          "no answer"
                      if sheet.SpeaksTo <> "" && key.Addressed.IsNone then
                          "not there"
                      if answer.GivesAway <> "" then
                          $"gives away {answer.GivesAway}"
                      if heroSpeaks (sheet, key, answer) then
                          "hero quoted"
                      if answer.HeroNewWords then
                          "new hero words" ]

                if not notes.IsEmpty then
                    let text = String.Join(", ", notes)
                    printfn $"   {sheet.Id} {key.Source}: {text}"

let speakers out first second (target: string) =
    let items: SpeakerSet.Item list =
        [ for (sheet, key, one), (_, _, other) in List.zip (joined out first) (joined out second) do
              if key.Arm = "new" && not sheet.Quotes.IsEmpty then
                  let label name =
                      key.People
                      |> List.tryFind (fun person -> same person.Name name && not (List.contains person.Id key.Party))
                      |> Option.map (_.Id >> Id.character)
                      |> Option.defaultValue SpeakerSet.narrator

                  { SpeakerSet.Item.Source = key.Source
                    SpeakerSet.Item.Party = key.Party
                    SpeakerSet.Item.People = key.People
                    SpeakerSet.Item.Narration = sheet.Page
                    SpeakerSet.Item.Speakers =
                      List.map2
                          (fun one other -> if same one other then label one else "either")
                          one.Speakers
                          other.Speakers } ]

    for problem in items |> List.collect SpeakerSet.problems do
        printfn $"{problem}"

    write target items
    printfn $"{items.Length} pages"

match fsi.CommandLineArgs |> Array.tail |> Array.toList with
| [ "sheets"; answers; out; newRun; headRun ] -> sheets answers out newRun headRun None
| [ "sheets"; answers; out; newRun; headRun; plants ] -> sheets answers out newRun headRun (Some plants)
| "score" :: out :: (_ :: _ as readers) -> score out readers
| [ "speakers"; out; first; second; target ] -> speakers out first second target
| _ -> failwith "usage: see the top of this file"
