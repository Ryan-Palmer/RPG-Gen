// #429, no model: reads the replays of both builds.
//   bash build.sh <head build> score.fsx <runs> <folder with head-1, head-2, new-1, new-2.jsonl> sheet   (the readers' sheet, no arm named)
//   bash build.sh <head build> score.fsx <runs> <folder> marks                              (the marks; needs readers/A.tsv, B.tsv)
// A reader's line: number, tab, y or n: does one of the people listed hold, wear, carry or use a weapon on this page?
#load "people.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Line = { Set: string; Key: string; Repeat: int; Error: string; Page: Page option; Seconds: float }

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "score.fsx")) |> Array.tail
let runs, folder, what = args[0], args[1], args[2]

let read arm =
    File.ReadAllLines(Path.Combine(folder, $"{arm}.jsonl"))
    |> Array.toList
    |> List.map (fun line -> match Json.deserialize<Line> line with Ok read -> read | Error error -> failwith $"{arm}: {error}")

let world =
    let stories = System.Collections.Concurrent.ConcurrentDictionary<string, RPGGen.Eval.StoryJudge.Story list>()

    fun (key: string) ->
        let part = key.Split '/'
        let story = stories.GetOrAdd(part[0], People.readRun runs) |> List.find (fun story -> story.Scenario = part[1] && story.Seed = int part[2])
        Evolve.ofPages (List.take (int part[3]) story.Pages)

/// A played page with the worlds before and after it.
let played =
    [ for arm in [ "head"; "new" ] do
          for repeat in [ 1; 2 ] |> List.filter (fun repeat -> File.Exists(Path.Combine(folder, $"head-{repeat}.jsonl"))) do
              for line in read $"{arm}-{repeat}" do
                  let before = world line.Key
                  arm, line, before, (line.Page |> Option.map (fun page -> Evolve.fold before page.Events)) ]

/// The pages of the first mark: a harmless commoner is here at the end. In an order that shows no arm.
let sheet =
    [ for arm, line, _, after in played do
          match line.Page, after with
          | Some page, Some after when line.Set <> "armed" && not (People.harmless after).IsEmpty ->
              arm, line, People.harmless after |> List.map (fun person -> person.Name, person.Visual), page
          | _ -> () ]
    |> List.sortBy (fun (arm, line, _, _) ->
        System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes $"429-{arm}-{line.Key}-{line.Repeat}") |> System.Convert.ToHexString)
    |> List.indexed

if what = "sheet" then
    for part, rows in sheet |> List.chunkBySize 60 |> List.indexed do
        File.WriteAllLines(
            Path.Combine(folder, $"sheet-{part + 1}.md"),
            [ for number, (_, _, people, page) in rows do
                  $"## {number + 1}"
                  "PEOPLE: " + (people |> List.map (fun (name, look) -> $"{name} ({look})") |> String.concat "; ")
                  "PAGE: " + page.Narration.ReplaceLineEndings " "
                  "" ])

    printfn "%d pages for the readers" sheet.Length
else
    let answers reader =
        File.ReadAllLines(Path.Combine(folder, "readers", $"{reader}.tsv"))
        |> Array.filter ((<>) "")
        |> Array.map (fun line -> let row = line.Trim().Split '\t' in int row[0], row[1] = "y")
        |> Map.ofArray

    let first, second = answers "A", answers "B"
    let show hits total = $"{hits} of {total} ({100. * float hits / float (max total 1):F1}%%)"
    let of' arm rows = rows |> List.filter (fun (name, _, _, _) -> name = arm)

    printfn "readers agree on %s" (show (sheet |> List.filter (fun (number, _) -> first[number + 1] = second[number + 1]) |> List.length) sheet.Length)

    for arm in [ "head"; "new" ] do
        let rows = sheet |> List.filter (fun (_, (name, _, _, _)) -> name = arm)
        let count test rows = show (rows |> List.filter test |> List.length) rows.Length
        let both (number, _) = first[number + 1] && second[number + 1]
        let either (number, _) = first[number + 1] || second[number + 1]
        printfn "%s M1 harmless with a weapon: both readers %s; either %s; the word club %s" arm (count both rows) (count either rows)
            (count (fun (_, (_, _, _, page: Page)) -> People.names "Club" page.Narration) rows)
        for set' in [ "arrive"; "stay" ] do
            printfn "   %s %s" set' (rows |> List.filter (fun (_, (_, line, _, _)) -> line.Set = set') |> count both)

        let all = of' arm played
        let ok = all |> List.choose (fun (_, line, before, after) -> line.Page |> Option.map (fun page -> line, before, after.Value, page))
        let told = ok |> List.filter (fun (line, _, after, _) -> line.Set = "armed" && not (People.armed after).IsEmpty)
        printfn "%s M2 a foe's or guard's weapon told: %s" arm (told |> count (fun (_, _, after, page) -> People.tellsArmed after page.Narration))
        printfn "%s M3 turns failed: %s" arm (all |> count (fun (_, line, _, _) -> line.Page.IsNone))
        printfn "%s M3 repaired: %s" arm (ok |> count (fun (_, _, _, page) -> page.Repaired))
        printfn "%s M3 a first answer with a refused op: %s" arm (ok |> count (fun (_, _, _, page) -> not (page.FirstRejected |> Option.defaultValue page.Rejected).IsEmpty))
        printfn "%s M3 not 80 to 180 words: %s" arm (ok |> count (fun (_, _, _, page) -> let words = page.Narration.Split([| ' '; '\n' |], System.StringSplitOptions.RemoveEmptyEntries).Length in words < 80 || words > 180))
        printfn "%s M3 a harmless commoner turned hostile: %s" arm
            (ok |> count (fun (_, before, after, _) -> People.harmless before |> List.exists (fun person -> after.Characters[person.Id].Attitude = Hostile)))
        printfn "%s M3 a new weapon made for a harmless commoner: %s" arm
            (ok |> count (fun (_, _, after, page) ->
                page.Events |> List.exists (function
                    | ItemCreated { Kind = Weapon _; Holder = HeldBy who; Description = words } when words <> "" ->
                        after.Characters.TryFind who |> Option.exists (fun person -> person.StatBlock = Some "commoner" && person.Attitude <> Hostile && not (List.contains who after.Party))
                    | _ -> false)))
        printfn "%s (reported) seconds a page: %.1f" arm (all |> List.averageBy (fun (_, line, _, _) -> line.Seconds))
