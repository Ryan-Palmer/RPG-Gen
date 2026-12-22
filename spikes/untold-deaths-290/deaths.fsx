/// #290, no model: every party death in the saved eval stories, by the path that caused it, whether the page or the next
/// three tell it (the ticket's own word rule), and what the page's own text could have known.
///   dotnet fsi spikes/untold-deaths-290/deaths.fsx
/// Writes .run/deaths-290/deaths.tsv and .run/deaths-290/pages.txt (each death's page and the next three, to read).
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let deathWord =
    Regex(@"\b(dead|dies|died|dying breath|death|killed?|kills|slain|corpse|lifeless|last breath|final breath|breath(es|ed)? (his|her|their) last|no pulse|stopped breathing|life (left|leaves|fades|faded|drained))\b", RegexOptions.IgnoreCase)

let life (world: World) id = World.tryCharacter id world |> Option.map _.Life
let says (text: string) = deathWord.IsMatch text

/// How the death came: the page's rolls and events say.
let path (page: Page) (before: World) id =
    let saved =
        page.Rolls
        |> List.exists (function
            | DeathSave(who, _, tally) -> who = id && DeathSaves.isDead tally
            | _ -> false)

    let harmed =
        page.Events
        |> List.pairwise
        |> List.exists (function
            | Damaged(who, _, _, _, _), LifeChanged(other, Dead) -> who = id && other = id
            | _ -> false)

    match page.Round, saved, harmed with
    | Some _, true, _ -> "round: death save"
    | Some _, _, true -> "round: damage"
    | None, true, _ -> "page: death save"
    | None, _, true -> "page: damage"
    | _ -> "other"

type Death =
    { Run: string
      Story: string
      Page: Page
      Next: Page list
      Who: Character
      Path: string
      WasDown: bool }

let deaths =
    Directory.GetDirectories @"I:\Repos\RPGGen\evals\runs"
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.groupBy (fun line -> line.Scenario, line.Seed)
        |> Array.collect (fun ((scenario, seed), lines) ->
            let pages = lines |> Array.map _.Page |> Array.sortBy _.Number |> Array.toList

            ((Evolve.empty, []), pages)
            ||> List.fold (fun (world, found) page ->
                let after = Evolve.fold world (Evolve.pageEvents page)

                let here =
                    after.Party
                    |> List.filter (fun id -> life after id = Some Dead && life world id <> Some Dead)
                    |> List.map (fun id ->
                        { Run = Path.GetFileName folder
                          Story = $"{scenario}-s{seed}"
                          Page = page
                          Next = pages |> List.filter (fun next -> next.Number > page.Number && next.Number <= page.Number + 3)
                          Who = after.Characters[id]
                          Path = path page world id
                          WasDown = life world id = Some Down })

                after, found @ here)
            |> snd
            |> List.toArray))
    |> Array.toList
    |> List.sortBy (fun death -> death.Path, death.Run, death.Story)

let toldNow death = says $"{death.Page.Summary} {death.Page.Narration}"
let told death = toldNow death || death.Next |> List.exists (fun page -> says $"{page.Summary} {page.Narration}")

printfn $"{deaths.Length} party deaths, {deaths |> List.filter (told >> not) |> List.length} untold"

for path, group in deaths |> List.groupBy _.Path do
    let count test = group |> List.filter test |> List.length
    printfn $"  {path}: {group.Length}; untold in four pages {count (told >> not)}; death word in this page's beat {count (fun death -> says death.Page.Beat)}, summary {count (fun death -> says death.Page.Summary)}, narration {count (fun death -> says death.Page.Narration)}"

File.WriteAllLines(
    ".run/deaths-290/deaths.tsv",
    deaths |> List.map (fun death -> $"{death.Path}\t{told death}\t{toldNow death}\t{death.Run}\t{death.Story}\t{death.Page.Number}\t{Id.character death.Who.Id}")
)

File.WriteAllLines(
    ".run/deaths-290/pages.txt",
    [ for death in deaths do
          $"### {death.Path} | told {told death} | {death.Run}/{death.Story} p{death.Page.Number} {death.Who.Name} | was down {death.WasDown}"
          for page in death.Page :: death.Next do
              $"[p{page.Number}] INPUT {page.Input}"
              $"  BEAT {page.Beat}"
              $"  SUMMARY {page.Summary}"
              $"  NARR {page.Narration}"
              if page.Number = death.Page.Number then
                  $"  EVENTS %A{page.Events |> List.filter (function Damaged _ | LifeChanged _ | DeathSaveRolled _ | ConditionRemoved _ | DescriptionUpdated _ -> true | _ -> false)}" ]
)
