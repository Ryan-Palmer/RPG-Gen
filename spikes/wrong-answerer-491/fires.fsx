// #491, no model: what code reads in the player's words (`Addressed.answerers`) on every saved page where somebody could
// answer, once for each line with the same people here; and, where the page has a reply, who gave it.
//   dotnet fsi spikes/wrong-answerer-491/fires.fsx <runs folder> <first run name>
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let runs, first = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let reply = Regex(@"([^.!?”]{2,40}) says: “[^”]+”\W*$")

let names (people: Character list) = people |> List.map _.Name |> String.concat ", "

let withPronouns (person: Character) =
    $"{person.Name} ({person.Pronouns |> Option.map string |> Option.defaultValue System.String.Empty})"

let readPage folder scenario (pages: Page list) (index, page: Page) =
    let before = List.truncate index pages

    if page.Number = 0 || page.Round.IsSome then
        None
    else
        let world = PlayersView.world before (Evolve.ofPages before)
        let company = if world.Combat.IsSome then [] else Asked.company world

        if company.IsEmpty then
            None
        else
            let found = reply.Match page.Beat

            Some
                {| Run = Path.GetFileName(folder: string)
                   Page = $"{scenario} p{page.Number}"
                   Input = page.Input
                   Here = company |> List.map withPronouns |> String.concat ", "
                   Choice =
                    match Addressed.answerers world company page.Input with
                    | Addressed.Only [] -> "nobody"
                    | Addressed.Only people -> "only " + names people
                    | Addressed.PerhapsNobody -> "hero"
                    | Addressed.AnyoneHere -> "anyone"
                   Answers = if found.Success then found.Groups[1].Value.Trim(' ', '\'') else "" |}

let stories =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let file = Path.Combine(folder, "pages.jsonl")

          if Path.GetFileName folder >= first && File.Exists file then
              match (try Images.readSet file with error -> Error error.Message) with
              | Error _ -> ()
              | Ok stories -> for scenario, _, pages in stories -> folder, scenario, pages ]

let read =
    stories
    |> List.toArray
    |> Array.Parallel.collect (fun (folder, scenario, pages) ->
        pages |> List.indexed |> List.choose (readPage folder scenario pages) |> List.toArray)
    |> Array.toList

printfn "%d pages" read.Length

for choice, pages in read |> List.countBy (fun page -> page.Choice.Split(' ')[0]) do
    printfn "%s %d" choice pages

for page in read |> List.distinctBy (fun page -> page.Input, page.Here, page.Answers) do
    printfn "%s\t%s\t%s\t%s\tHERE %s\t%s\t%s" (page.Choice.Split(' ')[0]) page.Choice page.Answers page.Input page.Here page.Page page.Run
