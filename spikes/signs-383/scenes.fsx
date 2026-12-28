// The scenario files of the run (#383), from saved pages. No model.
//   first page:   dotnet fsi spikes/signs-383/scenes.fsx first <runs folder> <unseen.tsv> <scenario folder>
//   three more:   dotnet fsi spikes/signs-383/scenes.fsx more <runs folder> <first run> <scenario folder> <ids file>
// `more` plays on from the first page that this arm's own first run wrote, with the bot that follows the story.
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.Json

let args = fsi.CommandLineArgs
Directory.CreateDirectory args[4] |> ignore

let write (name: string) (scene: obj) =
    File.WriteAllText(Path.Combine(args[4], $"{name}.json"), JsonSerializer.Serialize(scene, JsonSerializerOptions(WriteIndented = true)))

match args[1] with
| "first" ->
    for index, line in File.ReadAllLines args[3] |> Array.indexed do
        let row = line.Split '\t'
        let story = RPGGen.Eval.StoryJudge.readStories (Path.Combine(args[2], row[0])) |> Result.defaultWith failwith |> List.find (fun story -> story.Scenario = row[1] && story.Seed = int row[2])
        let page = story.Pages |> List.find (fun page -> page.Number = int row[3])
        write
            $"sign-{index + 1:D2}"
            {| opening = "compass"
               from = {| Run = row[0]; Scenario = row[1]; Seed = int row[2]; Page = page.Number - 1 |}
               script = [ page.Input ] |}
| _ ->
    let stories = RPGGen.Eval.StoryJudge.readStories (Path.Combine(args[2], args[3])) |> Result.defaultWith failwith
    let ids = File.ReadAllLines args[5] |> Set.ofArray
    for story in stories |> List.filter (fun story -> ids.Contains story.Scenario) do
        write
            story.Scenario
            {| opening = "compass"
               from = {| Run = args[3]; Scenario = story.Scenario; Seed = 1; Page = (List.last story.Pages).Number |}
               persona = "follower"
               turns = 3 |}
