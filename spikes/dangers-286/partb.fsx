// #286 part B: what happened to the danger in each played-on case of a run, the marks code can count, and (with an out
// folder) the pages for a fresh reader, with no hint of which arm they are or what code decided.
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
        | DangerStage.Coming(_, tries, _) -> $"coming{tries}"
        | DangerStage.Warned on -> $"warned{on}"
        | DangerStage.Striking(_, waits) -> $"striking{waits}"
        | DangerStage.Over _ -> "over"

let begins (page: Page) = page.Events |> List.exists _.IsFightBegan

type Case =
    { Name: string
      Shown: bool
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

          let shown =
              later
              |> List.truncate 2
              |> List.exists (fun page -> match stage page |> Option.map _.Stage with Some(DangerStage.Warned _) -> true | _ -> false)

          let line = pages |> List.filter (fun page -> page.Number >= start) |> List.map (fun page -> $"""{page.Number}{(if page.Round.IsSome then "R" else "")}{(if begins page then "!" else "")}:{words (stage page)}""") |> String.concat " "
          printfn "%-9s %s" name line

          let deaths = later |> List.collect _.Events |> List.filter (function LifeChanged(who, Dead) -> List.contains who world.Party | _ -> false) |> List.length
          let foes = Encounter.foesAt world world.PartyLocation

          { Name = name
            Shown = shown
            Strikes = strikes
            OtherFights = fights |> List.except strikes
            Unwarned = unwarned
            Ended = not fights.IsEmpty || foes.IsEmpty
            PartyFell = world.Party |> List.forall (fun id -> world.Characters[id].Life <> Alive)
            Deaths = deaths } ]

let count test = cases |> List.filter test |> List.length
let clocks = cases |> List.filter (fun case -> case.Name.StartsWith "clock")
let fought = cases |> List.filter (fun case -> not (case.Strikes.IsEmpty && case.OtherFights.IsEmpty))
printfn "cases %d; clock warnings within two tries %d of %d; strikes %d (unwarned %d); other fights %d" cases.Length (clocks |> List.filter _.Shown |> List.length) clocks.Length (cases |> List.sumBy _.Strikes.Length) (cases |> List.sumBy _.Unwarned.Length) (cases |> List.sumBy _.OtherFights.Length)
printfn "a fight, or no Hostile foe left there: %d of %d; stories with a fight %d, party fell in %d; deaths %d" (count _.Ended) cases.Length fought.Length (fought |> List.filter _.PartyFell |> List.length) (cases |> List.sumBy _.Deaths)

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
                  if fight.IsSome then "[a fight begins at the end of this page]" ]
    )
