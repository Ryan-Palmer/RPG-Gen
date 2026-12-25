// #435: what the Resolver wrote when one hero goes, before code turned a hero's own MoveCharacter into the party's MoveParty (#131,
// 10 December) and since. The log keeps the answer only after that change, so the older runs alone show it. No model.
//   dotnet fsi spikes/one-goes-435/before-131.fsx <folder>   with a labelled lines.txt (id TAB line), a.txt, b.txt
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let folder = fsi.CommandLineArgs[1]

let read (name: string) (separator: char) =
    File.ReadAllLines $"{folder}/{name}"
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.map (fun line -> let at = line.IndexOf separator in line.Substring(0, at), line.Substring(at + 1).Trim())
    |> Map.ofArray

let lines, a, b = read "lines.txt" '\t', read "a.txt" ' ', read "b.txt" ' '
let ones = lines |> Map.toList |> List.filter (fun (id, _) -> a.TryFind id = Some "one" && b.TryFind id = Some "one") |> List.map snd |> Set.ofList

type Seen = { Line: string; Run: string; Own: bool; Party: bool; Moved: bool }

let seen =
    [ for dir in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let run = Path.GetFileName dir

          if File.Exists $"{dir}/pages.jsonl" then
              for story in StoryJudge.readStories dir |> Result.defaultValue [] do
                  let worlds = story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for index, page in List.indexed story.Pages do
                      if ones.Contains page.Input && page.Round.IsNone then
                          let world = worlds[index]
                          let ops = page.FirstOps |> Option.defaultValue page.Requested
                          let first = ops @ (page.FirstRejected |> Option.defaultValue page.Rejected |> List.map _.Op)

                          { Line = page.Input
                            Run = run
                            Own = first |> List.exists (function MoveCharacter(who, _) -> List.contains who world.Party | _ -> false)
                            Party = first |> List.exists (function MoveParty _ -> true | CreateLocation place -> place.PartyEntersNow | _ -> false)
                            Moved = page.Events |> List.exists _.IsPartyMoved } ]

let table name pages =
    let count test = pages |> List.filter test |> List.length
    printfn "%s: %d pages; a hero's own move written on %d, a party move on %d (both %d); the party moved on %d" name pages.Length (count _.Own) (count _.Party) (count (fun page -> page.Own && page.Party)) (count _.Moved)

let isOld (page: Seen) = page.Run < fsi.CommandLineArgs[2]
let old, since = seen |> List.partition isOld
let shared = Set.intersect (old |> List.map _.Line |> Set.ofList) (since |> List.map _.Line |> Set.ofList)
table "before" old
table "since" since
printfn "\nThe %d lines played on both sides:" shared.Count
table "before" (old |> List.filter (_.Line >> shared.Contains))
table "since" (since |> List.filter (_.Line >> shared.Contains))

for line in shared do
    printfn "\n%s" line
    table "  before" (old |> List.filter (fun page -> page.Line = line))
    table "  since" (since |> List.filter (fun page -> page.Line = line))
