/// How often does a won roll meet somebody who stands in the way of a job's goal (docs/design/won-told-lost.md)? No model. It prints words of the
/// stories to the out file: keep that in .run/.
/// dotnet fsi spikes/won-told-lost/count.fsx <out file> <stories folder>...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1

let stories =
    args[1..]
    |> Array.collect (fun folder ->
        Directory.GetDirectories(Path.GetFullPath folder)
        |> Array.choose (fun story ->
            match Store.load (Store.StoriesRoot(Path.GetFullPath folder)) (Path.GetFileName story) with
            | Ok saved when saved.Pages.Length > 3 -> Some(Path.GetFileName(Path.GetDirectoryName folder) + "/" + Path.GetFileName story, saved.Pages)
            | _ -> None))

type Row = { Story: string; Page: Page; Kind: string; Won: string }

let isLook = function SkillCheck(Perception | Investigation) -> true | _ -> false

let rows =
    stories
    |> Array.toList
    |> List.collect (fun (story, pages) ->
        let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

        List.zip pages (List.truncate pages.Length worlds)
        |> List.indexed
        |> List.filter (fun (_, (page, world)) -> page.Number > 0 && page.Round.IsNone && world.Combat.IsNone)
        |> List.map (fun (index, (page, world)) ->
            let past = List.truncate index pages
            let speaker = JobVisit.speaker world past page.Rolls
            let front = JobVisit.held world past |> JobVisit.inFront world

            let wins =
                page.Rolls
                |> List.choose (function
                    | Checked(who, check, _, _, true) when List.contains who world.Party -> Some(isLook check)
                    | _ -> None)

            let isRefused =
                page.Rejected @ defaultArg page.FirstRejected []
                |> List.exists (_.Errors >> List.exists (fun error -> error.Contains "stands in the way: the goal"))

            { Story = story
              Page = page
              Kind =
                match speaker with
                | Some { IsLast = true } -> "last"
                | Some _ -> if isRefused then "first, op refused" else "first"
                | None when isRefused -> "op refused"
                | None when not front.IsEmpty -> "held, quiet"
                | None -> "none"
              Won = if List.contains false wins then "won" elif wins.IsEmpty then "no win" else "won look" }))

printfn "%d stories, %d pages outside fights" stories.Length rows.Length

for (kind, won), group in rows |> List.countBy (fun row -> row.Kind, row.Won) |> List.sort do
    printfn "%-20s %-9s %d" kind won group

let rollsOf (page: Page) =
    page.Actions
    |> List.choose (fun action ->
        match action.Kind with
        | Check(goal, check, _, _, _) ->
            page.Rolls
            |> List.tryPick (function
                | Checked(who, rolled, dc, dice, won) when who = action.Actor && rolled = check -> Some $"{goal}: {dice.Total} against {dc}, {won}"
                | _ -> None)
        | _ -> None)
    |> String.concat "; "

let out =
    rows
    |> List.filter (fun row -> row.Won <> "no win" && (row.Kind <> "none" || args[0].Contains "all"))
    |> List.map (fun row -> $"== {row.Story} p{row.Page.Number} [{row.Kind}; {row.Won}]\nIN {row.Page.Input}\nROLLS {rollsOf row.Page}\nBEAT {row.Page.Beat}\n")

File.WriteAllLines(args[0], out)
