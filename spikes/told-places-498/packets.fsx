#load "load.fsx"
open System.IO
open RPGGen.Core
open Load
let out = ".run/told498/read"
Directory.CreateDirectory out |> ignore
let batches = 5
for batch in 0 .. batches - 1 do
    let text =
        stories
        |> List.indexed
        |> List.filter (fun (index, _) -> index % batches = batch)
        |> List.map (fun (_, story) ->
            let world = worldAfter story 0
            let heroes = world.Party |> List.map (fun id -> world.Characters[id].Name) |> String.concat ", "
            let pages =
                story.Pages
                |> List.map (fun page -> (if page.Input = "" then $"[p{page.Number}]\n" else $"[p{page.Number}] The player writes: {page.Input}\n") + page.Narration)
                |> String.concat "\n\n"
            $"# {story.Key}\nHeroes: {heroes}\nThey begin at: {world.Locations[world.PartyLocation].Name}\n\n{pages}\n")
        |> String.concat "\n\n"
    File.WriteAllText($"{out}/batch-{batch + 1}.md", text)
printfn "%d stories, %d pages; ticket's story is %s" stories.Length (stories |> List.sumBy _.Pages.Length) (stories |> List.find (fun s -> s.Scenario = "greyhollow-sutler")).Key
for story in stories do printfn "%s %s %s %d" story.Key story.Run story.Scenario story.Pages.Length
