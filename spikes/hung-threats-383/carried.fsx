// #383: for each page of the hung dangers (threads.tsv), what names the danger before the page is written: the player's
// line, the scene question, a clue or truth of the note, a complication, the state slice, the last three beats; and what
// the log holds. No model. Build first. dotnet fsi carried.fsx <out.tsv>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let runs = "I:/Repos/RPGGen/evals/runs"

let threads =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "threads.tsv"))
    |> Array.filter (fun line -> line <> "" && not (line.StartsWith "#"))
    |> Array.map (_.Split('\t'))

let yes found = if found then "x" else "."

let rows =
    [ for thread in threads do
          let run, scenario, seed, first, last, name, pattern =
              thread[1], thread[2], int thread[3], int thread[4], int thread[5], thread[6], thread[7]

          let names (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)

          let story =
              match RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, run)) with
              | Ok found -> found |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)
              | Error error -> failwith $"{error}"

          for turn in Saved.turns (run, story) do
              let page, before = turn.Page, turn.Before

              if page.Number >= first && page.Number <= last then
                  let note = (NotebookPrompts.notebookNote before turn.Earlier false false false).Split '\n'
                  let lines (starts: string list) = note |> Array.filter (fun line -> starts |> List.exists line.StartsWith) |> String.concat " "
                  let rest = note |> Array.filter (fun line -> line.StartsWith "- ") |> String.concat " "
                  let foes =
                      [ for one in before.Characters.Values do
                            if one.Attitude = Hostile && one.Life = Alive && one.Kind = NonPlayer then
                                let where =
                                    if one.Location = before.PartyLocation then "here"
                                    else World.placeName before one.Location
                                $"{one.Name}@{where}" ]
                  let events =
                      before.Arc
                      |> Option.map (fun arc ->
                          [ for beat in arc.Beats do
                                if beat.Reached.IsNone && beat.Lost.IsNone then
                                    match StoryArc.placeOf arc beat with
                                    | Some place -> $"""{(if names beat.What then "NAMES " else "")}{World.placeName before place}: {beat.What}"""
                                    | None -> () ])
                      |> Option.defaultValue []
                  let won = page.Rolls |> List.exists (function Checked(_, _, _, _, true) -> true | _ -> false)
                  name, page.Number, names page.Input, won, names (lines [ "SCENE QUESTION" ]), names rest,
                  names (lines [ "COMPLICATION"; "MEANWHILE"; "THE LAST SCENE"; "IF THE ACTION"; "THE STORY'S" ]),
                  names (Slice.resolversState true before turn.Earlier),
                  names page.Beat, names page.Narration, String.concat "; " foes, World.placeName before before.PartyLocation, events ]

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    "thread\tpage\tinput\twon\tscene\tnote\tother\tslice\tbeat\tpage\tfoes before\tplace\tevents"
    :: [ for name, number, input, won, scene, note, other, slice, beat, told, foes, place, events in rows ->
             let marks = [ input; won; scene; note; other; slice; beat; told ] |> List.map yes |> String.concat "\t"
             $"""{name}{'\t'}{number}{'\t'}{marks}{'\t'}{foes}{'\t'}{place}{'\t'}{String.concat " | " events}""" ])

for name, all in rows |> List.groupBy (fun (name, _, _, _, _, _, _, _, _, _, _, _, _) -> name) do
    let count test = all |> List.filter test |> List.length
    printfn "%-36s pages %2d | input %2d, of these won %2d | scene %2d note %2d other %2d slice %2d | no line of the note %2d | foe here %2d, elsewhere %2d"
        name all.Length
        (count (fun (_, _, input, _, _, _, _, _, _, _, _, _, _) -> input))
        (count (fun (_, _, input, won, _, _, _, _, _, _, _, _, _) -> input && won))
        (count (fun (_, _, _, _, scene, _, _, _, _, _, _, _, _) -> scene))
        (count (fun (_, _, _, _, _, note, _, _, _, _, _, _, _) -> note))
        (count (fun (_, _, _, _, _, _, other, _, _, _, _, _, _) -> other))
        (count (fun (_, _, _, _, _, _, _, slice, _, _, _, _, _) -> slice))
        (count (fun (_, _, _, _, scene, note, other, slice, _, _, _, _, _) -> not (scene || note || other || slice)))
        (count (fun (_, _, _, _, _, _, _, _, _, _, foes, _, _) -> foes.Contains "@here"))
        (count (fun (_, _, _, _, _, _, _, _, _, _, foes, _, _) -> foes <> "" && not (foes.Contains "@here")))
