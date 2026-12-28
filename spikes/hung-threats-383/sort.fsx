// #383: each page of the hung dangers of reading 4 (threads.tsv) sorted by what the log knew of the thing itself after the
// page, by code; how each began; and which lines of the Resolver's request named it. No model. Build first.
// dotnet fsi sort.fsx <out.tsv>. A page of two threads counts for the first, as the readers' pages do.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let runs = "I:/Repos/RPGGen/evals/runs"

let threads =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "threads.tsv"))
    |> Array.filter (fun line -> line.StartsWith "new")
    |> Array.map (_.Split('\t'))
    |> List.ofArray

let has (pattern: string) (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)

type Row =
    { Inside: bool
      After: bool
      Thread: string
      Page: int
      Kind: string
      Why: string
      Named: Set<string>
      InInput: bool
      Won: bool
      InBeat: bool
      Told: bool
      Lasting: int }

let rowsOf (thread: string[]) =
    let run, scenario, seed, first, last, name, entity, words =
        thread[1], thread[2], int thread[3], int thread[4], int thread[5], thread[6], thread[7], thread[8]

    let names = has words

    let story =
        match RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, run)) with
        | Ok found -> found |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)
        | Error error -> failwith $"{error}"

    let turns = Saved.turns (run, story) |> List.ofSeq
    let inside, outside = turns |> List.partition (fun turn -> turn.Page.Number >= first && turn.Page.Number <= last)
    let rate (these: Saved.Turn list) =
        let hits = these |> List.filter (fun turn -> names turn.Page.Narration) |> List.length
        $"{hits} of {these.Length}"

    printfn "%-36s its words on the thread's pages %s, on the story's others %s" name (rate inside) (rate outside)

    [ for turn in turns do
          let page, before, world = turn.Page, turn.Before, turn.After

          let made =
              world.Characters.Values
              |> Seq.filter (fun one -> entity <> "-" && one.Life = Alive && has entity one.Name)
              |> Seq.sortBy (fun one -> one.Attitude <> Hostile, one.Location <> world.PartyLocation)
              |> Seq.tryHead

          let planned =
              let events =
                  world.Arc
                  |> Option.map (fun arc ->
                      arc.Beats |> List.filter (fun beat -> beat.Reached.IsNone && beat.Lost.IsNone && names beat.What))
                  |> Option.defaultValue []
              let clues = world.Notebook.Secrets |> List.exists (fun secret -> names secret.Truth || secret.Clues |> List.exists (fun clue -> names clue.Text))
              let cast = world.Arc |> Option.exists (fun arc -> arc.Cast |> List.exists (fun entry -> entry.Bound.IsNone && entity <> "-" && has entity entry.Name))
              [ if not events.IsEmpty then "event"
                if clues then "clue"
                if cast then "unmade cast" ]

          let kind, why =
              match made with
              | Some foe when foe.Attitude = Hostile ->
                  "1 in the log, Hostile",
                  (if foe.Location <> world.PartyLocation then "elsewhere"
                   elif StoryArc.isSafe world then "a safe place"
                   elif (Dangers.holds (turn.Earlier @ [ page ]) world) then "the danger is in play"
                   elif Dangers.isCast world foe.Id then "the story's own"
                   elif Encounter.xp foe > Dangers.limit world then "too strong"
                   else "other")
              | Some _ -> "2 in the log, not Hostile", ""
              | None when not planned.IsEmpty -> "3 only in the plan", String.concat " + " planned
              | None -> "4 only words", ""

          let note = (NotebookPrompts.notebookNote before turn.Earlier false false false).Split '\n'
          let here = before.Locations[before.PartyLocation]
          let story = Slice.storySoFar turn.Earlier
          let lastPage = turn.Earlier |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

          let carriers =
              [ "scene question", note |> Array.filter _.StartsWith("SCENE QUESTION") |> String.concat " "
                "clue or truth", note |> Array.filter _.StartsWith("- ") |> String.concat " "
                "other note", note |> Array.filter (fun line -> not (line.StartsWith "- " || line.StartsWith "SCENE QUESTION")) |> String.concat " "
                "this place", here.Description + " " + String.concat " " here.Tags
                "other places", before.Locations.Values |> Seq.filter (fun place -> place.Id <> here.Id) |> Seq.map (fun place -> place.Description + " " + String.concat " " place.Tags) |> String.concat " "
                "things and people", (before.Characters.Values |> Seq.map (fun one -> one.Name + " " + one.Description) |> String.concat " ") + " " + (before.Items.Values |> Seq.map (fun one -> one.Name + " " + one.Description) |> String.concat " ")
                "facts and lore", (before.Facts |> Map.toList |> List.map (fun (key, value) -> key + " " + value) |> String.concat " ") + " " + String.concat " " before.Lore
                "story so far", String.concat " " story
                "last page", lastPage ]
              |> List.filter (snd >> names)
              |> List.map fst
              |> Set.ofList

          let lasting =
              page.Events
              |> List.filter (function
                  | FactSet(key, value) -> names (key + " " + value)
                  | LoreAdded text
                  | DescriptionUpdated(_, text) -> names text
                  | TagSet(_, tag) -> names (tag.Replace('-', ' '))
                  | _ -> false)
              |> List.length

          { Inside = page.Number >= first && page.Number <= last
            After = page.Number > last
            Thread = name
            Page = page.Number
            Kind = kind
            Why = why
            Named = carriers
            InInput = names page.Input
            Won = page.Rolls |> List.exists (function Checked(_, _, _, _, true) -> true | _ -> false)
            InBeat = names page.Beat
            Told = names page.Narration
            Lasting = lasting } ]

let rows = threads |> List.map (fun thread -> $"{thread[1]}{thread[3]}", rowsOf thread)
let control = rows |> List.collect snd |> List.filter _.After
let rows' = rows |> List.map (fun (key, these) -> key, these |> List.filter _.Inside)
let all = rows' |> List.collect snd

printfn "\nCARRIERS on the pages of a thread, and on the same story's pages after it (all kinds)"
for carrier in all |> List.collect (_.Named >> Set.toList) |> List.distinct do
    let share (these: Row list) =
        let hits = these |> List.filter _.Named.Contains(carrier) |> List.length
        $"{hits} of {these.Length} ({100 * hits / max 1 these.Length}%%)"
    printfn "  %-18s %-20s after it %s" carrier (share all) (share control)
printfn "\nPAGES %d" all.Length
for (kind, why), these in all |> List.groupBy (fun row -> row.Kind, row.Why) |> List.sortBy fst do
    let threads = these |> List.countBy _.Thread |> List.map (fun (name, count) -> $"{name} {count}") |> String.concat ", "
    printfn "%3d  %s (%s): %s" these.Length kind why threads

printfn "\nWHAT NAMED IT in the Resolver's request, pages of kinds 3 and 4"
let noLog = all |> List.filter (fun row -> row.Kind.StartsWith "3" || row.Kind.StartsWith "4")
for carrier in noLog |> List.collect (_.Named >> Set.toList) |> List.countBy id |> List.sortByDescending snd do printfn "%3d  %s" (snd carrier) (fst carrier)
let only (allowed: string list) = noLog |> List.filter (fun row -> row.Named.IsSubsetOf(Set.ofList allowed)) |> List.length
printfn "%3d  of %d: nothing but the story so far and the last page" (only [ "story so far"; "last page" ]) noLog.Length
printfn "%3d  the same, or nothing but those and lines the Resolver wrote itself (facts, lore, places, things)" (only [ "story so far"; "last page"; "facts and lore"; "this place"; "other places"; "things and people" ])
printfn "%3d  the player's line names it; %d of these with a roll won" (noLog |> List.filter _.InInput |> List.length) (noLog |> List.filter (fun row -> row.InInput && row.Won) |> List.length)
printfn "%3d  lasting lines (fact, lore, tag, description) written on these pages that name it" (noLog |> List.sumBy _.Lasting)

printfn "\nHOW IT BEGAN: the first page of each thread"
for _, these in rows' do
    let first = these.Head
    let named = String.concat ", " first.Named
    printfn "%s p%d: named before by [%s]; in the player's line %b, in the beat %b, on the page %b" first.Thread first.Page named first.InInput first.InBeat first.Told

File.WriteAllLines(fsi.CommandLineArgs[1], [ for row in all -> String.Join("\t", row.Thread, row.Page, row.Kind, row.Why, String.concat "," row.Named, row.InInput, row.Won, row.InBeat, row.Told, row.Lasting) ])
