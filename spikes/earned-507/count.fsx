// Which earned secrets reach the reader (#507). No model.
//   dotnet fsi spikes/earned-507/count.fsx <first day, e.g. 20261223> <out.jsonl>
// One row for each secret that a page earned, with the pages from the arrival of its first clue to the story's end.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type PageRow =
    { Number: int
      Input: string
      Rolls: string list
      Kinds: string list
      /// Shown as earned in the Resolver's notes on this page.
      Shown: bool
      Round: bool
      Shared: string list
      /// The build asks for a spoken answer (#379), and one was given.
      Answers: bool
      Replied: bool
      /// Lore, facts and other texts of ops that share two or more words with the truth.
      Kept: string list
      Summary: string
      Beat: string
      Page: string }

type Row =
    { Run: string
      Story: string
      Truth: string
      /// The truth is an arc beat's lead (code's own copy, #380), not the plotter's.
      Lead: bool
      Clues: string list
      Earned: int
      Last: int
      Pages: PageRow list }

let stems (text: string) =
    Pacing.words (text.Replace("-", " "))
    |> Array.filter (fun word -> word.Length > 2 && not (Pacing.stopWords.Contains word))
    |> Array.map (fun word -> word.Substring(0, min 5 word.Length))
    |> Set.ofArray

let textOf event =
    match event with
    | FactSet(key, value) -> Some $"fact {key}: {value}"
    | LoreAdded text -> Some $"lore: {text}"
    | QuestNoted(_, note) -> Some $"quest note: {note}"
    | DescriptionUpdated(_, text) -> Some $"description: {text}"
    | _ -> None

let rowsOf (folder: string) =
    match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
    | Error problem ->
        eprintfn $"unread {Path.GetFileName folder}: {(string problem).Split('\n')[0]}"
        []
    | Ok stories ->
        [ for scenario, seed, pages in stories do
              let final =
                  try
                      Some(Evolve.ofPages pages)
                  with problem ->
                      eprintfn $"unfolded {Path.GetFileName folder} {scenario}: {problem.Message}"
                      None

              match final with
              | None -> ()
              | Some final ->
                  let worlds = Pacing.worldsOf pages
                  let arc = Json.serialize final.Arc

                  for secret in final.Notebook.Secrets do
                      match secret.EarnedOn with
                      | None -> ()
                      | Some earned ->
                          let own = stems secret.Truth
                          let first = secret.Clues |> List.choose _.FoundOn |> List.min

                          { Run = Path.GetFileName folder
                            Story = $"{scenario} s{seed}"
                            Truth = secret.Truth
                            Lead = arc.Contains(Json.serialize secret.Truth)
                            Clues = secret.Clues |> List.map (fun clue -> $"{clue.Text} (found: {clue.FoundOn})")
                            Earned = earned
                            Last = (List.last pages).Number
                            Pages =
                              [ for index, page in List.indexed pages do
                                    if page.Number >= first then
                                        { Number = page.Number
                                          Input = page.Input
                                          Rolls = page.Rolls |> List.map Json.serialize
                                          Kinds = page.Actions |> List.map Json.serialize
                                          Shown =
                                            index > 0
                                            && Notebook.recentlyEarned worlds[index - 1] (List.truncate index pages)
                                               |> List.contains secret.Truth
                                          Round = page.Round.IsSome
                                          Answers = page.Timings.ContainsKey "replied"
                                          Replied = page.Timings.TryFind "replied" |> Option.exists (fun count -> count > 0.0)
                                          Shared = Set.intersect own (stems page.Narration) |> Set.toList
                                          Kept =
                                            page.Events
                                            |> List.choose textOf
                                            |> List.filter (fun text -> (Set.intersect own (stems text)).Count >= 2)
                                          Summary = string page.Summary
                                          Beat = string page.Beat
                                          Page = page.Narration } ] } ]

match fsi.CommandLineArgs |> Array.toList with
| [ _; from; out ] ->
    let runs = "I:/Repos/RPGGen/evals/runs"

    let rows =
        Directory.GetDirectories runs
        |> Array.filter (fun folder ->
            let name = Path.GetFileName folder
            name.Length > 8 && Char.IsDigit name[0] && String.CompareOrdinal(name.Substring(0, from.Length), from) >= 0 && File.Exists(Path.Combine(folder, "pages.jsonl")))
        |> Array.sort
        |> Array.toList
        |> List.collect rowsOf
        // A set of saved stories played on, or judged again, holds copies of the same pages.
        |> List.distinctBy (fun row -> row.Truth, row.Earned, (row.Pages |> List.find (fun page -> page.Number = row.Earned)).Page)

    File.WriteAllLines(out, rows |> List.map Json.serialize)
    printfn $"{rows.Length} earned secrets in {rows |> List.distinctBy (fun row -> row.Run, row.Story) |> List.length} stories; {rows |> List.filter _.Lead |> List.length} are an arc beat's lead"
| _ -> failwith "usage: see the top of this file"
