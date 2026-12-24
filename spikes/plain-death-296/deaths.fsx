/// #296, no model: every page saved since 20 December on which a party member dies, for blind readers.
///   dotnet fsi spikes/plain-death-296/deaths.fsx <runs folder> [<stories folder>] --out <folder>
/// Reads every *.jsonl, not only pages.jsonl, and says how many rows with a death it could not place in a story.
/// Writes <out>/pages.tsv (the key) and <out>/told-<n>.txt (the readers' files). Texts stay out of the repo.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail
let out = arguments[List.findIndex ((=) "--out") arguments + 1]
let folders = arguments |> List.takeWhile ((<>) "--out")
let life (world: World) id = World.tryCharacter id world |> Option.map _.Life
let diesOn (page: Page) = page.Events |> List.exists (function LifeChanged(_, Dead) -> true | _ -> false)

/// A saved row's story and page: an eval's row, or a plain page of a played story.
let read (line: string) =
    match Json.deserialize<Scorecard.SavedPage> line with
    | Ok saved -> Some($"{saved.Scenario}-s{saved.Seed}", saved.Page)
    | Error _ ->
        match Json.deserialize<Page> line with
        | Ok page when page.Narration <> "" -> Some("", page)
        | _ -> None

type Death = { File: string; Story: string; Page: Page; Who: Character; Whole: bool; IsNew: bool }

let files =
    [ for index, folder in List.indexed folders do
          for file in Directory.GetFiles(folder, "*.jsonl", SearchOption.AllDirectories) do
              let top = Path.GetRelativePath(folder, file).Split(Path.DirectorySeparatorChar)[0]
              let isRecent =
                  if index = 0 && top.Length > 8 && top[..7] |> Seq.forall Char.IsDigit then String.CompareOrdinal(top, "20261220") >= 0
                  else File.GetLastWriteTime file >= DateTime(2026, 12, 20)
              if isRecent then index = 0, Path.GetRelativePath(folder, file).Replace('\\', '/'), file ]

let results =
    files
    |> List.toArray
    |> Array.Parallel.map (fun (isRun, name, file) ->
        let suspect =
            File.ReadAllLines file |> Array.filter (fun line -> line.Contains "\"LifeChanged\"" && line.Contains "\"Dead\"")
        if suspect.Length = 0 then isRun, 0, [], [] else
        let rows = File.ReadAllLines file |> Array.choose read |> Array.toList
        let stories = rows |> List.groupBy fst |> List.map (fun (story, pages) -> story, pages |> List.map snd |> List.sortBy _.Number)
        let whole, parts = stories |> List.partition (fun (_, pages) -> pages.Head.Number = 0 && pages |> List.map _.Number |> List.distinct |> List.length = pages.Length)
        let deaths =
            [ for story, pages in whole do
                  yield!
                      ((Evolve.empty, []), pages)
                      ||> List.fold (fun (world, found) page ->
                          let after = Evolve.fold world (Evolve.pageEvents page)
                          let died = Deaths.between world after
                          let isWhole = after.Party |> List.forall (fun id -> life after id = Some Dead)
                          after,
                          found @ [ for who in died -> { File = name; Story = story; Page = page; Who = who; Whole = isWhole; IsNew = page.Beat.Contains $"{who.Name} is dead." } ])
                      |> snd ]
        let unplaced = [ for story, pages in parts do for page in pages do if diesOn page then $"{name} {story} p{page.Number}" ]
        isRun, suspect.Length, deaths, unplaced)
    |> Array.toList

for isRun, label in [ true, "eval runs"; false, "own stories" ] do
    let own = results |> List.filter (fun (run, _, _, _) -> run = isRun)
    let deaths = own |> List.collect (fun (_, _, deaths, _) -> deaths)
    let unplaced = own |> List.collect (fun (_, _, _, unplaced) -> unplaced)
    let distinct = deaths |> List.distinctBy (fun death -> death.Page.Narration, death.Who.Id)
    printfn $"{label}: files {own.Length}, rows with a death {own |> List.sumBy (fun (_, rows, _, _) -> rows)}; party deaths {deaths.Length}, distinct {distinct.Length}; rows with a death in no whole story {unplaced.Length}"
    for (isNew, round), group in distinct |> List.groupBy (fun death -> death.IsNew, death.Page.Round.IsSome) |> List.sort do
        printfn $"""   {if isNew then "after #290" else "before #290"}, {if round then "in a fight" else "outside"}: {group.Length}"""
    unplaced |> List.countBy (fun text -> text.Split('/')[0]) |> List.truncate 12 |> List.iter (fun (run, count) -> printfn $"   not placed: {count} {run}")

let entries =
    results
    |> List.collect (fun (_, _, deaths, _) -> deaths)
    |> List.distinctBy (fun death -> death.Page.Narration, death.Who.Id)
    |> List.toArray
    |> fun all -> Random(296).Shuffle all; all
    |> Array.toList
    |> List.mapi (fun index death -> $"D%03d{index + 1}", death)

Directory.CreateDirectory out |> ignore
File.WriteAllLines(Path.Combine(out, "pages.tsv"), [ for id, death in entries -> $"{id}\t{death.IsNew}\t{death.Page.Round.IsSome}\t{death.Whole}\t{death.File}\t{death.Story}\t{death.Page.Number}\t{death.Who.Name}" ])

for part, chunk in entries |> List.splitInto (max 1 (entries.Length / 45)) |> List.indexed do
    File.WriteAllLines(Path.Combine(out, $"told-{part + 1}.txt"), [ for id, death in chunk do $"===== {id} | {death.Who.Name}"; death.Page.Narration; "" ])

/// Self-check: rows that hold a death and were read as no page at all, by file name.
[ for _, _, file in files do
      for line in File.ReadLines file do
          if line.Contains "\"LifeChanged\"" && line.Contains "\"Dead\"" && (read line).IsNone then Path.GetFileName file, line.Length, line[..160] ]
|> List.groupBy (fun (name, _, _) -> name)
|> List.iter (fun (name, group) -> printfn $"not read: {group.Length} {name}, such as {group.Head}")
