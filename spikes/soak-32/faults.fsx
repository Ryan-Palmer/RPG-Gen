/// #32: three faults seen in the soak, counted by code over saved stories (no model).
///   dotnet fsi spikes/soak-32/faults.fsx [name part]     (runs whose name holds the part; none: every saved story)
/// Lost: a page's new fact says a party member's item is lost, while they still hold it after the page.
/// Dead: a page's summary or new fact says a named person is dead, while their Life is not Dead.
/// Spiral: three or more turn pages in a row (no fight) where the same member fails a check and ends Prone or Poisoned.
/// Full matches go to .run/soak-faults.tsv, for reading by hand; app stories are counted and never written out.
#r "../../.run/eval-soak-32/RPGGen.Core.dll"
#r "../../.run/eval-soak-32/RPGGen.Engine.dll"
#r "../../.run/eval-soak-32/RPGGen.Eval.dll"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let main = @"I:\Repos\RPGGen"
let part = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue ""

type Hit = { Fault: string; Page: int; Who: string; Text: string }

type Story =
    { Group: string
      Name: string
      Pages: int
      Hits: Hit list
      SpiralRuns: int list
      Afflicted: int
      Turns: int
      /// (Poisoned given to a party member on a page whose words name nothing poisonous, every Poisoned given to one).
      Unpoisoned: int * int
      /// (successes, checks) for the party's checks: rolled with Disadvantage, then all others.
      Disadvantaged: int * int
      Others: int * int }

let words (text: string) = Regex.Split(text.ToLowerInvariant(), "[^a-z']+") |> Array.filter ((<>) "")

let lossWords = Regex(@"\b(lost|loses|losing|missing|gone|weaponless|swept away|sank|sunk|swallowed|no longer (has|holds|carries))\b", RegexOptions.IgnoreCase)
let deadAfter = @"\s+(is|was|lies|lay|has been|are)\s+(now\s+|already\s+|confirmed\s+|found\s+)*(dead|killed|slain|lifeless)\b|\s+(dies|died|has died)\b"
let deadBefore = @"\b(kills|killed|slays|slew|dead|the corpse of|the body of|death of)\s+(the\s+)?"

let sentences (text: string) = Regex.Split(text, @"(?<=[.!?;])\s+") |> Array.toList

let saysDead (name: string) (text: string) =
    let plain = Regex.Escape(Regex.Replace(name, @"^the\s+", "", RegexOptions.IgnoreCase))
    let found pattern = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)

    (found ($@"\b{plain}" + $"({deadAfter})") || found (deadBefore + $@"{plain}\b"))
    && not (found @"\b(not|nearly|almost|half|left for|if|believes?|presumed|playing) dead\b")

/// The item's own last word ("Longsword"), which a fact would use; the holder must be named too, or be alone with it.
let saysLost (holder: Character) (item: Item) (text: string) =
    let key = item.Name |> words |> Array.tryLast |> Option.defaultValue "?"
    let family = if key.EndsWith "sword" then [ key; "sword"; "weapon" ] else [ key ]

    lossWords.IsMatch text
    && Regex.IsMatch(text, $@"\b{Regex.Escape holder.Name}\b", RegexOptions.IgnoreCase)
    && family |> List.exists (fun word -> Regex.IsMatch(text, $@"\b{Regex.Escape word}\b", RegexOptions.IgnoreCase))

let afflicted (world: World) id =
    World.tryCharacter id world
    |> Option.exists (fun character ->
        character.Conditions.ContainsKey Condition.Prone || character.Conditions.ContainsKey Condition.Poisoned)

let checksOf (world: World) (page: Page) =
    page.Rolls
    |> List.choose (function
        | Checked(actor, _, _, roll, success) when world.Party |> List.contains actor -> Some(actor, roll, success)
        | _ -> None)

let runs (flags: bool list) =
    (flags, [ 0 ])
    ||> List.foldBack (fun flag counts ->
        match flag, counts with
        | true, current :: rest -> current + 1 :: rest
        | false, 0 :: _ -> counts
        | false, _ -> 0 :: counts
        | true, [] -> [ 1 ])
    |> List.filter (fun length -> length >= 3)

let analyse group name (pages: Page list) =
    let pages = pages |> List.sortBy _.Number

    let steps =
        ((Evolve.empty, []), pages)
        ||> List.fold (fun (world, steps) page ->
            let after = Evolve.fold world (Evolve.pageEvents page)
            after, (page, world, after) :: steps)
        |> snd
        |> List.rev

    let hits =
        [ for page, before, after in steps do
              let facts =
                  page.Events
                  |> List.choose (function
                      | FactSet(key, value) -> Some $"{key}: {value}"
                      | _ -> None)

              for id in after.Party do
                  match World.tryCharacter id after with
                  | Some holder ->
                      for item in World.itemsHeldBy id after do
                          let heldBefore = World.itemsHeldBy id before |> List.exists (fun other -> other.Id = item.Id)

                          for fact in facts do
                              if heldBefore && saysLost holder item fact then
                                  { Fault = "lost"; Page = page.Number; Who = $"{holder.Name}/{item.Name}"; Text = fact }
                          for text in sentences page.Summary do
                              if heldBefore && saysLost holder item text then
                                  { Fault = "lost-summary"; Page = page.Number; Who = $"{holder.Name}/{item.Name}"; Text = text }
                  | None -> ()

              for character in after.Characters.Values do
                  if character.Life <> Dead then
                      for text in sentences page.Summary @ facts do
                          if saysDead character.Name text then
                              { Fault = "dead"; Page = page.Number; Who = $"{character.Name} ({character.Life})"; Text = text }

              // Any other death word in a summary, on a page whose events record no death: read by hand.
              let recorded = page.Events |> List.exists (function LifeChanged(_, Dead) -> true | _ -> false)

              for text in sentences page.Summary do
                  if not recorded && Regex.IsMatch(text, @"\b(corpse|slain|lifeless|dies|died|kills|killed|dead)\b", RegexOptions.IgnoreCase) then
                      { Fault = "dead-loose"; Page = page.Number; Who = ""; Text = text } ]

    let turns = steps |> List.filter (fun (page, _, _) -> page.Number > 0)
    let party = steps |> List.tryLast |> Option.map (fun (_, _, world) -> world.Party) |> Option.defaultValue []

    let spiral =
        [ for id in party do
              yield!
                  turns
                  |> List.map (fun (page, before, after) ->
                      page.Round.IsNone
                      && afflicted after id
                      && checksOf before page |> List.exists (fun (actor, _, success) -> actor = id && not success))
                  |> runs ]

    let checks = turns |> List.collect (fun (page, before, _) -> if page.Round.IsNone then checksOf before page else [])
    let bad, others = checks |> List.partition (fun (_, roll, _) -> string roll.Advantage = "Disadvantage")
    let score list = list |> List.filter (fun (_, _, success) -> success) |> List.length, List.length list

    let poisoned =
        turns
        |> List.collect (fun (page, before, _) ->
            page.Events
            |> List.choose (function
                | ConditionAdded(who, Condition.Poisoned, _) when before.Party |> List.contains who -> Some page
                | _ -> None))

    let namesPoison (page: Page) =
        Regex.IsMatch(page.Beat + " " + page.Narration, @"\b(poison|venom|toxi|spore|fume|gas\b|miasma|acrid|caustic|noxious|sting|bite|bitten|fung|drug|vapou?r|sludge|foul|stench|rot)", RegexOptions.IgnoreCase)

    { Group = group
      Name = name
      Pages = pages.Length
      Hits = hits
      SpiralRuns = spiral
      Afflicted =
        turns
        |> List.filter (fun (page, _, after) -> page.Round.IsNone && party |> List.exists (afflicted after))
        |> List.length
      Turns = turns |> List.filter (fun (page, _, _) -> page.Round.IsNone) |> List.length
      Unpoisoned = poisoned |> List.filter (namesPoison >> not) |> List.length, poisoned.Length
      Disadvantaged = score bad
      Others = score others }

let read parse file =
    File.ReadAllLines file
    |> Array.toList
    |> List.filter (fun line -> line.Trim() <> "")
    |> List.map parse

let evalStories =
    Directory.GetDirectories(Path.Combine(main, "evals", "runs"))
    |> Array.filter (fun folder -> Path.GetFileName(folder).Contains part && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.map (fun folder ->
        fun () ->
            let lines = read Json.deserialize<Scorecard.SavedPage> (Path.Combine(folder, "pages.jsonl"))
            let bad = lines |> List.filter Result.isError |> List.length

            let stories =
                lines
                |> List.choose Result.toOption
                |> List.groupBy (fun line -> line.Scenario, line.Seed)
                |> List.map (fun ((scenario, seed), lines) ->
                    let pages = lines |> List.map _.Page
                    let group = if Path.GetFileName(folder).Contains "soak" then "soak runs" else "other eval runs"
                    analyse group $"{Path.GetFileName folder}/{scenario}-s{seed}" pages)

            stories, bad)

let appStories =
    if part <> "" then
        [||]
    else
        Directory.GetDirectories(Path.Combine(main, "stories"))
        |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
        |> Array.map (fun folder ->
            fun () ->
                let lines = read Json.deserialize<Page> (Path.Combine(folder, "pages.jsonl"))
                let bad = lines |> List.filter Result.isError |> List.length
                [ analyse "app stories" (Path.GetFileName folder) (lines |> List.choose Result.toOption) ], bad)

let results =
    Array.append evalStories appStories
    |> Array.Parallel.map (fun work -> try work () with error -> eprintfn "skipped: %s" error.Message; [], 1)

printfn "unreadable lines or files: %d" (results |> Array.sumBy snd)
let stories = results |> Array.toList |> List.collect fst

for group, stories in stories |> List.groupBy _.Group do
    let of' fault = stories |> List.collect (fun story -> story.Hits |> List.filter (fun hit -> hit.Fault = fault))
    let with' fault = stories |> List.filter (fun story -> story.Hits |> List.exists (fun hit -> hit.Fault = fault)) |> List.length
    let spirals = stories |> List.collect _.SpiralRuns
    let add choose = stories |> List.map choose |> List.fold (fun (a, b) (c, d) -> a + c, b + d) (0, 0)
    let rate (won, all) = $"{won}/{all} = {100.0 * float won / float (max 1 all):F0}%%"
    printfn "\n%s: %d stories, %d pages" group stories.Length (stories |> List.sumBy _.Pages)
    printfn "  lost: %d hits in %d stories" (of' "lost").Length (with' "lost")
    printfn "  lost in a summary: %d hits in %d stories" (of' "lost-summary").Length (with' "lost-summary")
    printfn "  any death word, no death recorded: %d hits in %d stories" (of' "dead-loose").Length (with' "dead-loose")
    printfn "  dead: %d hits in %d stories" (of' "dead").Length (with' "dead")
    printfn "  spiral: %d runs in %d stories, longest %d, %d pages" spirals.Length (stories |> List.filter (fun story -> not story.SpiralRuns.IsEmpty) |> List.length) (0 :: spirals |> List.max) (List.sum spirals)
    printfn "  turn pages ending with a member prone or poisoned: %s" (rate (stories |> List.sumBy _.Afflicted, stories |> List.sumBy _.Turns))
    printfn "  Poisoned given with nothing poisonous in the page: %s" (rate (add _.Unpoisoned))
    printfn "  checks passed: with disadvantage %s, others %s" (rate (add _.Disadvantaged)) (rate (add _.Others))

let rows =
    [ for story in stories do
          if story.Group <> "app stories" then
              for hit in story.Hits do
                  yield $"{hit.Fault}\t{story.Name}\tp{hit.Page}\t{hit.Who}\t{hit.Text}"
              if not story.SpiralRuns.IsEmpty then
                  yield $"spiral\t{story.Name}\t\t\t{story.SpiralRuns}" ]

File.WriteAllLines(Path.Combine(__SOURCE_DIRECTORY__, "..", "..", ".run", "soak-faults.tsv"), rows)
