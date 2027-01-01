/// "Where are we?" after each page of the saved evenings, and whether the sentence that it gives sets the place (docs/design/already-there.md
/// section 8). No model.
///   dotnet fsi spikes/log-behind/where.fsx <evening folders root>      prints names of the player's stories: not for the repo
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

for evening in Directory.GetDirectories fsi.CommandLineArgs[1] do
    let root = Path.Combine(evening, "stories")

    for folder in (if Directory.Exists root then Directory.GetDirectories root else [||]) do
        match Store.load (Store.StoriesRoot root) (Path.GetFileName folder) with
        | Error error -> printfn "%s: %s" folder error
        | Ok story ->
            for number in 0 .. story.Pages.Length - 1 do
                let told = List.truncate (number + 1) story.Pages
                let world = Evolve.ofPages told
                let answer = AlreadyThere.whereText told world
                let sentence = Regex.Match(answer, "say \"(.*)\"").Groups[1].Value

                let set =
                    match AlreadyThere.read told world sentence with
                    | Some(AlreadyThere.At place) -> $"{(AlreadyThere.answer told world sentence place).Events}"
                    | Some(AlreadyThere.OneOf places) -> $"which of {places.Length}"
                    | None -> if sentence = "" then "" else "NOT READ"

                printfn "%s %d | %s | %s" (Path.GetFileName evening) number answer (set.Replace("\n", " "))
