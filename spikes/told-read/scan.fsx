/// How often saved stories have what the read of the DM's answers looks for. No model; prints counts, never a page's words.
/// dotnet fsi spikes/told-read/scan.fsx <folder with runs>
#I "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0"
#r "FSharp.SystemTextJson.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Server.dll"
open System
open System.IO
open System.Diagnostics
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let roots = fsi.CommandLineArgs |> Array.skip 1

let stories =
    roots
    |> Seq.collect (fun root -> Directory.EnumerateFiles(root, "pages.jsonl", SearchOption.AllDirectories))
    |> Seq.choose (fun file ->
        let folder = Path.GetDirectoryName file |> Option.ofObj |> Option.get
        let root = Path.GetDirectoryName folder |> Option.ofObj |> Option.get
        try
            match Store.load (Store.StoriesRoot root) (Path.GetFileName folder |> Option.ofObj |> Option.get) with
            | Ok story when not story.Pages.IsEmpty -> Some story
            | _ -> None
        with _ -> None)

let table = Regex(@"\b(?:narrator|storyteller|(?:dungeon|game) ?master)\b", RegexOptions.IgnoreCase)

let results =
    [ for story in stories do
          try
              let heard = JobOffer.heard story.Pages
              let known = (if heard.IsEmpty then [] else (StoryView.ofStory story).People |> List.map _.Name)
              let unnamed = heard |> List.filter (fun job -> not (List.contains job.Asker known))
              let spoken = story.Pages |> List.filter (fun page -> table.IsMatch page.Input)
              let teller = story.World.Characters.Values |> Seq.exists (fun person -> table.IsMatch person.Name)
              let inLook = story.World.Characters.Values |> Seq.exists (fun person -> table.IsMatch $"{person.Concept} {person.Description} {person.Visual}")
              let described =
                  story.Pages |> List.collect (fun page -> page.Asides |> Option.defaultValue [])
                  |> List.sumBy (fun aside -> aside.Events |> List.filter (function DescriptionUpdated(EntityRef.Character _, _) -> true | _ -> false) |> List.length)
              let asides = story.Pages |> List.sumBy (fun page -> page.Asides |> Option.defaultValue [] |> List.length)
              let clock = Stopwatch.StartNew()
              let prompt = if story.Pages.Length >= 40 then (Questions.prompt story "how far is it?").Length else 0
              {| Pages = story.Pages.Length; Heard = heard.Length; Unnamed = unnamed.Length; Spoken = spoken.Length; Teller = teller; InLook = inLook
                 Described = described; Asides = asides; Prompt = prompt; Ms = (if prompt > 0 then clock.ElapsedMilliseconds else 0L) |}
          with error -> eprintfn "%s" error.Message ]

printfn "stories %d, pages %d" results.Length (results |> List.sumBy _.Pages)
printfn "jobs heard and not taken %d, asker not known to the players %d" (results |> List.sumBy _.Heard) (results |> List.sumBy _.Unnamed)
printfn "typed lines with a narrator, storyteller, game or dungeon master %d" (results |> List.sumBy _.Spoken)
printfn "stories with somebody of that name %d, or so described %d" (results |> List.filter _.Teller |> List.length) (results |> List.filter _.InLook |> List.length)
printfn "answers at the table %d, descriptions of a person in them %d" (results |> List.sumBy _.Asides) (results |> List.sumBy _.Described)
let long = results |> List.filter (fun story -> story.Prompt > 0)
if not long.IsEmpty then
    for story in long |> List.sortByDescending _.Prompt |> List.truncate 5 do
        printfn "long: %d pages, prompt %d characters, %d ms" story.Pages story.Prompt story.Ms
