// #286 part B: what happened to the danger in each played-on case of a run, the marks code can count, and (with an out
// folder) the pages for a fresh reader, with no hint of which arm they are or what code decided.
// Mark 5, fixed before the run: a case has ended if a fight began after the saved page, or at the last page its foe (the
// one the first plot step asks about) no longer stands Hostile with the party; and if neither, if a blind reader says the
// party dealt with the foe on some page. The first two are counted here, the same way for both arms.
// Usage: dotnet fsi spikes/dangers-286/partb.fsx <run folder> [<out.txt>]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runFolder = fsi.CommandLineArgs[1]
let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")

let starts =
    Runner.loadScenarios (Path.Combine(root, "evals", "scenarios", "dangers"))
    |> List.choose (fun scenario -> scenario.From |> Option.map (fun from -> scenario.Name, from.Page))
    |> Map.ofList

let stories =
    match Images.readSet (Path.Combine(runFolder, "pages.jsonl")) with
    | Ok set -> [ for name, _, pages in set -> name, starts[name], pages ]
    | Error error -> failwith error

let stage (page: Page) = page.Plotted |> Option.bind _.Danger

let words (danger: Danger option) =
    match danger with
    | None -> "-"
    | Some danger ->
        match danger.Stage with
        | DangerStage.Warned on -> $"warned{on}"
        | DangerStage.Striking(_, waits) -> $"striking{waits}"
        | DangerStage.Over _ -> "over"

let begins (page: Page) = page.Events |> List.exists _.IsFightBegan

/// The foe of the case: whom the first plot step asks about.
let foeOf (start: int) (pages: Page list) =
    let pages = pages |> List.filter (fun page -> page.Number <= start)
    let ending plotted = List.truncate (pages.Length - 1) pages @ [ { List.last pages with Plotted = plotted; Arced = None } ]

    match Dangers.question (ending (Some(Notebook.advance (ending None) Notebook.noAnswers))) with
    | Some(Dangers.Threatens foe)
    | Some(Dangers.Answered foe) -> foe
    | None -> failwith "no foe in this case"

type Case =
    { Name: string
      Warnings: int
      Strikes: int list
      OtherFights: int list
      Unwarned: int list
      Ended: bool
      PartyFell: bool
      Deaths: int }

let cases =
    [ for name, start, pages in stories do
          let later = pages |> List.filter (fun page -> page.Number > start)
          let world = Evolve.ofPages pages
          let pairs = List.pairwise pages |> List.filter (fun (_, page) -> page.Number > start)

          // A strike: the page began a fight while the danger before it was striking.
          let striking (page: Page) =
              match stage page |> Option.map _.Stage with
              | Some(DangerStage.Striking _) -> true
              | _ -> false

          let strikes = pairs |> List.filter (fun (before, page) -> begins page && page.Round.IsNone && striking before) |> List.map (fun (_, page) -> page.Number)
          let fights = later |> List.filter begins |> List.map _.Number

          let unwarned =
              strikes
              |> List.filter (fun number ->
                  not (pages |> List.exists (fun page -> page.Number < number && page.Number >= start && (match stage page |> Option.map _.Stage with Some(DangerStage.Warned _) -> true | _ -> false))))

          let isWarning (page: Page) =
              match stage page |> Option.map _.Stage with
              | Some(DangerStage.Warned on) -> on = page.Number
              | _ -> false

          let warnings = pages |> List.filter (fun page -> page.Number >= start && isWarning page) |> List.length
          let foe = foeOf start pages

          let gone =
              world.Characters.TryFind foe.Id
              |> Option.forall (fun now -> now.Life <> Alive || now.Attitude <> Hostile || now.Location <> world.PartyLocation)

          let line = pages |> List.filter (fun page -> page.Number >= start) |> List.map (fun page -> $"""{page.Number}{(if page.Round.IsSome then "R" else "")}{(if begins page then "!" else "")}:{words (stage page)}""") |> String.concat " "
          printfn "%-7s %-24s %s%s" name foe.Name line (if gone then "  foe gone" else "")

          let deaths = later |> List.collect _.Events |> List.filter (function LifeChanged(who, Dead) -> List.contains who world.Party | _ -> false) |> List.length

          { Name = name
            Warnings = warnings
            Strikes = strikes
            OtherFights = fights |> List.except strikes
            Unwarned = unwarned
            Ended = not fights.IsEmpty || gone
            PartyFell = world.Party |> List.forall (fun id -> world.Characters[id].Life <> Alive)
            Deaths = deaths } ]

let count test = cases |> List.filter test |> List.length
let fought = cases |> List.filter (fun case -> not (case.Strikes.IsEmpty && case.OtherFights.IsEmpty))
printfn "cases %d; warnings %d in %d cases; strikes %d (unwarned %d); other fights %d" cases.Length (cases |> List.sumBy _.Warnings) (count (fun case -> case.Warnings > 0)) (cases |> List.sumBy _.Strikes.Length) (cases |> List.sumBy _.Unwarned.Length) (cases |> List.sumBy _.OtherFights.Length)
printfn "a fight, or the foe gone: %d of %d; stories with a fight %d, party fell in %d; deaths %d" (count _.Ended) cases.Length fought.Length (fought |> List.filter _.PartyFell |> List.length) (cases |> List.sumBy _.Deaths)

if fsi.CommandLineArgs.Length > 2 then
    File.WriteAllLines(
        fsi.CommandLineArgs[2],
        [ for name, start, pages in stories do
              $"=== {name}"

              for page in pages |> List.filter (fun page -> page.Number >= start - 1) do
                  $"--- page {page.Number}"
                  if page.Input <> "" then $"PLAYER: {page.Input}"
                  $"PAGE: {page.Narration}"
                  let fight = page.Events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None)
                  if fight.IsSome then
                      if page.Round.IsSome then "[the party attacks: the fight is played from this page on]"
                      else "[a fight begins at the end of this page]" ]
    )

// Marks 6, on the pages this run wrote only (the scorecard also counts the pages it started from).
let echoes =
    [ for name, start, pages in stories do
          for number in (PlotMetrics.notebookMarks pages).NoteEchoes do
              if number > start then $"{name} p{number}" ]

let missing =
    [ for name, start, pages in stories do
          for page in pages do
              if page.Number >= start && page.Number > 0 && page.Round.IsNone && page.Plotted.IsNone then $"{name} p{page.Number}" ]

printfn "note echoes on new pages: %d %A" echoes.Length echoes
printfn "turn pages with no plot step: %d %A" missing.Length missing

// Is the danger's own note (never in NoteEchoes) copied onto a page? Same test as NoteEchoes: a run of words in both.
let dangerEchoes =
    [ for name, start, pages in stories do
          for page in pages do
              if page.Number > start && page.Round.IsNone then
                  let before = pages |> List.filter (fun earlier -> earlier.Number < page.Number)
                  let world = Evolve.ofPages before

                  let lines =
                      [ false; true ]
                      |> List.collect (fun strikes -> (NotebookPrompts.notebookNote world before strikes).Split '\n' |> List.ofArray)
                      |> List.filter _.StartsWith("DANGER:")

                  if not lines.IsEmpty then
                      name, page.Number, lines |> List.exists (fun line -> PlotMetrics.leaks line page.Narration) ]

printfn "pages written with a danger note: %d, copying it: %A" dangerEchoes.Length (dangerEchoes |> List.filter (fun (_, _, copied) -> copied))
