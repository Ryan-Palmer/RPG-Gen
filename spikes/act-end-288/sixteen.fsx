/// #288: the pages the finished danger held that both readers called right to hold: what the state has where the party
/// is, and what each reader said. dotnet fsi spikes/act-end-288/sixteen.fsx <key.tsv> <reader 1> <reader 2>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private read (file: string) =
    File.ReadAllLines file
    |> Array.map (fun line -> line.Split '\t')
    |> Array.filter (fun cells -> fst (System.Int32.TryParse cells[0]))
    |> Array.map (fun cells -> int cells[0], cells)
    |> Map.ofArray

let private first = read fsi.CommandLineArgs[2]
let private second = read fsi.CommandLineArgs[3]

for line in File.ReadAllLines fsi.CommandLineArgs[1] do
    let cells = line.Split '\t'
    let item, held, stage = int cells[0], cells[3], cells[4]

    if
        held = "the notebook's danger"
        && stage.StartsWith "Over"
        && first[item].[1] = "R"
        && second[item].[1] = "R"
    then
        let parts = cells[1].Split '/'
        let number = int cells[2]
        let folder = Directory.GetDirectories(runs, "*-" + parts[0]) |> Array.sort |> Array.last

        let story =
            (StoryJudge.readStories folder |> Result.defaultValue [])
            |> List.find (fun story -> story.Scenario = parts[1])

        let world = Evolve.ofPages (Seq.truncate (number + 1) story.Pages |> List.ofSeq)

        let foes =
            world.Characters.Values
            |> Seq.filter (fun character ->
                character.Location = world.PartyLocation && character.Attitude = Hostile && character.Life = Alive)
            |> Seq.map _.Name
            |> String.concat ", "

        let reason (answers: Map<int, string array>) =
            let found = answers[item]

            if found.Length > 2 then found[2] else ""

        let note = if first[item].Length > 3 then first[item].[3] else ""
        let shown = if foes = "" then "none" else foes
        printfn $"{parts[1]} p{number}: {reason first}/{reason second} | hostile here: {shown} | {note}"
