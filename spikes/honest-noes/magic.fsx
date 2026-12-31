// Of the saved refusals "only magic could do that": does this build still ask the question (`Mundane.asked`)? No model.
//   dotnet fsi spikes/honest-noes/magic.fsx <rows of replay.fsx>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let rows =
    [ for line in File.ReadAllLines fsi.CommandLineArgs[1] -> JsonDocument.Parse(line).RootElement ]
    |> List.filter (fun row ->
        row.GetProperty("Now").EnumerateArray()
        |> Seq.exists (fun no -> no[2].GetString().StartsWith "only magic"))

for row in rows do
    let folder = row.GetProperty("Folder").GetString()
    let number = row.GetProperty("Page").GetInt32()

    match Store.load (Store.StoriesRoot(Path.GetDirectoryName folder)) (Path.GetFileName folder) with
    | Error error -> printfn "%A" error
    | Ok story ->
        let index = story.Pages |> List.findIndex (fun page -> page.Number = number)
        let page = story.Pages[index]
        let world = Evolve.ofPages (List.take index story.Pages)
        let heard = page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions

        for no in row.GetProperty("Now").EnumerateArray() do
            if no[2].GetString().StartsWith "only magic" then
                let who = no[1].GetString().Replace("CharacterId ", "").Trim('"')

                for action in heard do
                    if Id.character action.Actor = who then
                        let asked =
                            match action.Kind with
                            | Impossible _ -> "no raw answer"
                            | _ -> string (Mundane.asked world page.Input action)

                        printfn "asked=%s acts=%d | %s" asked heard.Length action.Intent
                        printfn "    IN %s" (page.Input.Replace("\n", " "))
