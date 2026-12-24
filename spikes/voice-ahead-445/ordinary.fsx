// Ordinary play with #379's replies: each spoken line, and who could have said it (with the page they were first here on), for a reader to name the speaker (#445).
// No model. Build first.
//   dotnet fsi ordinary.fsx <run folder>...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for run in fsi.CommandLineArgs |> Array.tail do
    for scenario, seed, pages in Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.defaultWith failwith do
        printfn "STORY %s %d (%d pages)" scenario seed pages.Length

        /// The people outside the party after each page, by the voice they would have.
        let here =
            [ for count in 1 .. pages.Length ->
                  let soFar = List.truncate count pages
                  let party = (Evolve.ofPages soFar).Party
                  Speakers.people soFar |> List.filter (fun person -> not (List.contains person.Id party)) ]

        let since person = here |> List.findIndex (List.exists (fun other -> Clips.path other = Clips.path person))
        printfn "  people who could have a voice: %d" (here |> List.concat |> List.filter (Clips.description None >> Option.isSome) |> List.distinctBy Clips.path |> List.length)

        for index, page in List.indexed pages do
            for quote in Speakers.quotes page.Narration do
                let from = max 0 (quote.Start - 130)
                let until = min page.Narration.Length (quote.Start + quote.Length + 110)
                let around = page.Narration.Substring(from, until - from).Replace("\n", " ")
                printfn "  p%d here: %s | %s" page.Number (here[index] |> List.map (fun person -> sprintf "%s from p%d%s" person.Name (since person) (if (Clips.description None person).IsSome then "" else " (no look)")) |> String.concat ", ") around
