// The stories that DROPPED their opening's event (#386), with what each writer was told of it. No model.
//   dotnet fsi spikes/story-bugs/dropped.fsx <runs folder> <key.tsv> <reader-a.tsv> <new|head>
// The requests are rebuilt from the saved pages by this build; only #386's line is cut out of head's.
#load "saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
let rows (path: string) = File.ReadAllLines path |> Array.toList |> List.map (fun line -> line.Split '\t')
let answers = rows args[3] |> List.tail |> List.map (fun row -> row[0], (row[1], row[2])) |> Map.ofList

for row in rows args[2] do
    if row[1] = args[4] && answers[row[0]] = ("yes", "no") then
        let story =
            match StoryJudge.readStories (Path.Combine(args[1], row[2])) with
            | Ok found -> found |> List.find (fun story -> story.Scenario = row[3] && string story.Seed = row[4])
            | Error problem -> failwith problem

        let first = List.head story.Pages
        let opened = Evolve.ofPages [ first ]
        let arc = opened.Arc.Value
        printfn $"\n######## {row[0]} {row[3]}/{row[4]}\nEVENT: {arc.Opening.Situation}"
        let outside = World.present opened |> List.filter (fun one -> not (List.contains one.Id opened.Party))
        let people = outside |> List.map (fun one -> $"{one.Name} ({one.Description}) %A{Set.toList one.Tags}")
        let things = opened.Items.Values |> Seq.filter (fun item -> item.Holder = InLocation opened.PartyLocation) |> Seq.map _.Name |> List.ofSeq
        printfn $"IN THE STATE HERE: people %A{people}; things %A{things}"
        printfn $"CAST: %A{arc.Cast |> List.map _.Name}"

        for page in List.truncate 3 story.Pages do
            if page.Number > 0 then
                let earlier = List.take page.Number story.Pages
                let world = Evolve.ofPages earlier
                let place = world.Locations[world.PartyLocation].Name
                let resolver = Slice.resolversState world earlier
                let narrator = Slice.narratorsState (PlayersView.seen earlier "" world) earlier
                let holds (text: string) (part: string) = text.Contains part
                let start = first.Narration.Trim()
                let start = start.Substring(0, min 60 start.Length)
                printfn $"--- PAGE {page.Number} at {place}; Resolver: event line {holds resolver arc.Opening.Situation}, page 0's words {holds resolver start}; Narrator: event line {holds narrator arc.Opening.Situation}, page 0's words {holds narrator start}"
                printfn $"PLAYER: {page.Input}\nBEAT: {page.Beat}"
            printfn $"PAGE {page.Number}: {page.Narration}"
