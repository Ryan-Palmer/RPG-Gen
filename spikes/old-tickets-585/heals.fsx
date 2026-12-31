/// #530: heals of a hero that nothing in the log explains (`FirstAid.asked`), on the saved pages. No model. It prints story text: send the output to .run.
/// dotnet fsi spikes/old-tickets-585/heals.fsx > .run/heals.txt
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let sq (s: string) = System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ")
let cut n (s: string) = s.Substring(0, min n s.Length)

type Case =
    { From: string
      Page: Page
      Before: World }

let sheet =
    [ for folder in Directory.GetDirectories(runs, "202612*") |> Array.sort do
          let path = Path.Combine(folder, "outcomes.jsonl")

          if File.Exists path then
              match
                  (try
                      Jsonl.read<MechanicsSheet.Outcome> path
                   with e ->
                       Error e.Message)
              with
              | Ok found ->
                  for outcome in found do
                      match
                          (try
                              Some (MechanicsScenes.scene outcome.Scene).Page
                           with _ ->
                               None)
                      with
                      | None -> ()
                      | Some start ->
                          let played = outcome.Pages |> List.filter (fun page -> page.Number > 0)

                          for i, page in List.indexed played do
                              yield
                                  { From = sprintf "SHEET %s %s r%d" (Path.GetFileName folder) outcome.Id outcome.Repeat
                                    Page = page
                                    Before = Evolve.ofPages (start :: List.take i played) }
              | Error _ -> () ]

let stories =
    Saved.stories runs
    |> Seq.collect Saved.turns
    |> Seq.map (fun turn ->
        { From = sprintf "%s %s p%d" turn.Run turn.Story turn.Page.Number
          Page = turn.Page
          Before = turn.Before })
    |> Seq.toList

let stood (p: Page) =
    let r = p.Rejected |> List.map _.Op in p.Requested |> List.filter (fun op -> not (List.contains op r))

let loose case =
    try
        stood case.Page |> List.choose (FirstAid.asked case.Before case.Page.Input (stood case.Page))
    with _ ->
        []

let all =
    sheet @ stories |> List.distinctBy (fun case -> case.Page.Input, case.Page.Beat, case.Page.Number)

let medicine case =
    case.Page.Rolls
    |> List.exists (function
        | Checked(_, SkillCheck Medicine, _, _, true) -> true
        | _ -> false)

let recent = stories |> List.filter (fun case -> String.CompareOrdinal(case.From, "20261220") >= 0)
let standing = recent |> List.filter (loose >> List.isEmpty >> not)
let unexplained = standing |> List.filter (medicine >> not)

let show name (cases: Case list) =
    let lines = cases |> List.distinctBy _.Page.Input |> List.length
    let fights = cases |> List.filter _.Before.Combat.IsSome |> List.length
    printfn "%s: %d pages, %d lines, %d in a fight" name cases.Length lines fights

printfn "story pages since 20 Dec: %d" recent.Length
show "heals with nothing behind them" standing
show "of these with no won Medicine check" unexplained

for case in unexplained do
    printfn "## %s\n   > %s" case.From (cut 200 (sq case.Page.Input))
