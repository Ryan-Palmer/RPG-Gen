// #383: the stories to be read, drawn by code before anyone reads a page. No model.
// Usage (from the repo root, after `dotnet build src/RPGGen.Eval`): dotnet fsi spikes/heard-threats-383/pick.fsx <runs folder> [<out folder>]
// Prints the draw (key.tsv). With an out folder it writes each story twice: S01.md (what the player read) and S01-log.md (what each step
// wrote and what the world held).
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = fsi.CommandLineArgs[1]

type Story = { Run: string; Name: string; Turns: Saved.Turn list; Opening: Page }

/// Beats of #383's first try, whose set is spent. They are on another branch:
/// git show claude/peaceful-lederberg-02f43b:spikes/story-bugs/near-cases.tsv > .run/near-cases.tsv
let spent = File.ReadAllText ".run/near-cases.tsv"

let isSpent (page: Page) = page.Beat.Length >= 60 && spent.Contains(page.Beat.Replace("\n", " ").Substring(0, 60))

/// Fights and cheating bots are their own kind of story; a page there is mostly a round.
let special = [ "foe-"; "fight-"; "hunt-"; "exploit" ]

/// Every narration of an earlier run. A run that only told or summed up saved stories again (#395, #400, #286) repeats them.
let saved = Saved.stories runs |> Seq.toList

/// Whole stories first played from 20 December on, ended where the server would end them (#279).
let stories =
    ((Set.empty, []), saved |> List.groupBy fst)
    ||> List.fold (fun (known, kept) (run, inRun) ->
        let found =
            [ for _, story in inRun do
                  let old = story.Pages |> List.exists (fun page -> page.Number > 0 && Set.contains page.Narration known)
                  let kind = special |> List.exists (fun (prefix: string) -> story.Scenario.StartsWith prefix)

                  if run >= "20261220" && not (run.Contains "smoke") && not old && not kind && not (List.exists isSpent story.Pages) then
                      let turns = Saved.turns (run, story)

                      let turns =
                          match Metrics.endOf story.Pages with
                          | Some ending -> turns |> List.filter (fun turn -> turn.Page.Number <= ending.Page)
                          | None -> turns

                      if turns.Length >= 10 then
                          { Run = run; Name = $"{story.Scenario}/{story.Seed}"; Turns = turns; Opening = story.Pages.Head } ]

        let narrations = inRun |> List.collect (fun (_, story) -> story.Pages |> List.map _.Narration)
        Set.union known (set narrations), kept @ found)
    |> snd

let long, short = stories |> List.partition (fun story -> story.Turns.Length >= 20)
let older, newer = short |> List.partition (fun story -> story.Run < "20261223")

/// `count` at random, at most two of one scenario, so that no one opening fills the draw.
let draw seed count (from: Story list) =
    ((Map.empty, []), from |> List.randomShuffleWith (Random seed))
    ||> List.fold (fun (used, kept) story ->
        let scenario = story.Name.Split('/')[0]
        let times = used |> Map.tryFind scenario |> Option.defaultValue 0

        if List.length kept < count && times < 2 then Map.add scenario (times + 1) used, story :: kept else used, kept)
    |> snd
    |> List.rev

let drawn = draw 383 12 older @ draw 384 12 newer @ draw 385 12 long

printfn $"# {stories.Length} stories: {older.Length} short to 22 Dec, {newer.Length} short from 23 Dec, {long.Length} long"

drawn
|> List.iteri (fun index story -> printfn "S%02d\t%s\t%s\t%d" (index + 1) story.Run story.Name story.Turns.Length)

let flat (text: string) = text.Replace("\n", " ")

let people (world: World) =
    world.Characters.Values
    |> Seq.filter (fun person -> not (List.contains person.Id world.Party))
    |> Seq.map (fun person ->
        let where = if person.Location = world.PartyLocation then "HERE" else $"at {Id.location person.Location}"
        $"{person.Name} ({person.Attitude}, {person.Life}, {where})")
    |> String.concat "; "

let log (turn: Saved.Turn) =
    let before = Dangers.strikes turn.Earlier turn.Before []
    [ $"## Page {turn.Page.Number}"
      $"PLAYER: {turn.Page.Input}"
      $"PEOPLE IN THE WORLD BEFORE: {people turn.Before}"
      "THE PLAN'S NOTE TO THE RESOLVER:" + NotebookPrompts.notebookNote turn.Before turn.Earlier before
      "ACTS AND DICE: " + String.Join("; ", turn.Page.Actions |> List.map (fun act -> flat $"%A{act.Kind}")) + " | " + flat (Slice.rolls turn.After turn.Page.Rolls)
      $"BEAT: {turn.Page.Beat}"
      "OPS: " + (turn.Page.Requested |> List.map Json.serialize |> String.concat " ")
      $"PAGE: {turn.Page.Narration}" ]
    |> String.concat "\n"

if fsi.CommandLineArgs.Length > 2 then
    let out = fsi.CommandLineArgs[2]
    Directory.CreateDirectory out |> ignore

    drawn
    |> List.iteri (fun index story ->
        let name = $"S{index + 1:D2}"
        let told (page: Page) = $"## Page {page.Number}\nPLAYER: {page.Input}\n{page.Narration}"

        File.WriteAllText(
            Path.Combine(out, $"{name}.md"),
            $"# {name}\n\n" + (story.Opening :: (story.Turns |> List.map _.Page) |> List.map told |> String.concat "\n\n")
        )

        File.WriteAllText(Path.Combine(out, $"{name}-log.md"), $"# {name}\n\n" + (story.Turns |> List.map log |> String.concat "\n\n")))
