// What becomes of a truth earned with nobody there (#507, second path): does the party look at anything in the next pages,
// does the look win, and is it still the same place? No model. Needs the build of `claude/truth-380-next` (a beat has a truth).
//   dotnet fsi spikes/earned-507/lone.fsx <first day> [how many truths to print]
#load "rows.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs

let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let name = Path.GetFileName folder
          let file = Path.Combine(folder, "pages.jsonl")

          if String.CompareOrdinal(name, args[1]) >= 0 && Char.IsDigit name[0] && File.Exists file then
              yield! Images.readSet file |> Result.defaultValue [] |> List.map (fun (_, _, pages) -> pages) ]

type Look =
    | Won
    | Failed
    | NoDice

let lookWords =
    Regex(@"\b(look|search|examin|inspect|stud(y|ies)|read|check|investigat|scan|survey|peer|open|sift|trace|follow)\w*", RegexOptions.IgnoreCase)

/// The best look of the party on a page.
let lookOn (world: World) (page: Page) =
    let rolled =
        page.Rolls
        |> List.choose (function
            | Checked(who, (SkillCheck Perception | SkillCheck Investigation), _, _, success) when List.contains who world.Party ->
                Some(if success then Won else Failed)
            | _ -> None)

    let free =
        page.Actions
        |> List.exists (fun action ->
            List.contains action.Actor world.Party
            && lookWords.IsMatch action.Intent
            && (match action.Kind with
                | NoRoll _ -> true
                | _ -> false))

    if List.contains Won rolled then Some Won
    elif List.contains Failed rolled then Some Failed
    elif free then Some NoDice
    else None

let horizon = 8

let rows =
    [ for pages in stories do
          match (try Some(Pacing.worldsOf pages) with _ -> None) with
          | None -> ()
          | Some worlds ->
              let final = List.last worlds
              // A lead only points somewhere; a cause (#380) counts like the plotter's own truths.
              let leads =
                  final.Arc
                  |> Option.map (_.Beats >> List.filter _.Truth.IsNone >> List.map _.Lead)
                  |> Option.defaultValue []

              for secret in final.Notebook.Secrets do
                  match secret.EarnedOn with
                  | Some earned when not (List.contains secret.Truth leads) && earned < pages.Length - 1 ->
                      let company page = Asked.company (PlayersView.world (List.truncate (page + 1) pages) worlds[page])

                      if (company earned).IsEmpty then
                          let next = [ earned + 1 .. min (earned + horizon) (pages.Length - 1) ]
                          let met = next |> List.tryFind (fun page -> not (company page).IsEmpty) |> Option.defaultValue Int32.MaxValue

                          let looks =
                              next
                              |> List.filter (fun page -> page < met && pages[page].Round.IsNone)
                              |> List.choose (fun page -> lookOn worlds[page - 1] pages[page] |> Option.map (fun look -> page, look))

                          let good = looks |> List.tryFind (fun (_, look) -> look <> Failed)

                          secret.Truth,
                          next.Length,
                          good
                          |> Option.map (fun (page, look) ->
                              page - earned, look, worlds[page - 1].PartyLocation = worlds[earned].PartyLocation),
                          met < Int32.MaxValue,
                          (looks |> List.isEmpty |> not)
                  | _ -> () ]
    |> List.distinctBy (fun (truth, _, _, _, _) -> truth)

printfn $"{rows.Length} truths earned with nobody there"

for within in [ 2; 4; 8 ] do
    let seen = rows |> List.filter (fun (_, left, _, _, _) -> left >= within)
    let good = seen |> List.choose (fun (_, _, good, _, _) -> good) |> List.filter (fun (after, _, _) -> after <= within)
    let same = good |> List.filter (fun (_, _, same) -> same) |> List.length
    let won = good |> List.filter (fun (_, look, _) -> look = Won) |> List.length
    printfn $"within {within} pages, of {seen.Length} with that many left: a look that no roll failed, with nobody met before it: {good.Length} ({won} won, {good.Length - won} without dice); still at the place of the earning {same}"

let long = rows |> List.filter (fun (_, left, _, _, _) -> left = horizon)
printfn $"of {long.Length} with {horizon} pages left: somebody met {long |> List.filter (fun (_, _, _, met, _) -> met) |> List.length}; no good look and nobody met {long |> List.filter (fun (_, _, good, met, _) -> good.IsNone && not met) |> List.length}"

if args.Length > 2 then
    let rng = Random 507

    for truth, _, _, _, _ in rows |> List.sortBy (fun _ -> rng.Next()) |> List.truncate (int args[2]) do
        printfn $"- {truth}"
