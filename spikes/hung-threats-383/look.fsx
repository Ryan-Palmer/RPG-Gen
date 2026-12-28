// #383: a paper replay of "a won look brings the event that waits here", no model: pages outside fights on which an event
// of the plan may come where the party stands (StoryArc.atParty), a look is won, and no event is told. What became of that
// event? And on which page of each hung thread it would first have come. Build first.
// dotnet fsi look.fsx <first run stamp> <least pages>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let first, least = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2]
/// Only events whose own sign was found.
let isNarrow = fsi.CommandLineArgs |> Array.contains "--sign"
let looks = set [ Perception; Investigation; Survival; Nature; Arcana ]

let isWonLook roll =
    match roll with
    | Checked(_, SkillCheck skill, _, _, true) -> looks.Contains skill
    | _ -> false

let threads =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "threads.tsv"))
    |> Array.filter _.StartsWith("new")
    |> Array.map _.Split('\t')
    |> List.ofArray

let stories =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          if String.CompareOrdinal(Path.GetFileName run, first) >= 0 then
              match (try RPGGen.Eval.StoryJudge.readStories run with _ -> Error "unreadable") with
              | Error _ -> ()
              | Ok found ->
                  for story in found |> List.filter (fun story -> story.Pages.Length >= least) do
                      Path.GetFileName run, story, Saved.turns (Path.GetFileName run, story) |> List.ofSeq ]

let quiet: Arrival.Moment =
    { Answered = false
      Joining = false
      InTheWay = false
      SpokenTo = []
      Offered = []
      Asked = false }

/// The event's own sign has been found: a clue of the secret that leads to it, or that secret earned.
let hasSign (world: World) (beat: Beat) =
    world.Notebook.Secrets
    |> List.exists (fun secret ->
        secret.Truth = beat.Lead && (secret.EarnedOn.IsSome || secret.Clues |> List.exists _.FoundOn.IsSome))

/// The pages of a story on which the rule would act, with the event it would bring.
let fires (turns: Saved.Turn list) =
    turns
    |> List.choose (fun turn ->
        let page = turn.Page
        let free =
            StoryArc.atParty turn.Before
            |> List.filter (fun beat -> (StoryArc.awaited turn.Before turn.Earlier beat).IsEmpty)
            |> List.filter (fun beat -> not isNarrow || hasSign turn.Before beat)
            |> List.sortBy _.Turn

        match free with
        | beat :: _ when
            turn.Before.Combat.IsNone
            && page.Round.IsNone
            && page.Rolls |> List.exists isWonLook
            && not (page.Events |> List.exists (fun event -> event.IsBeatGiven || event.IsPartyMoved))
            // What else makes an event wait in play, as far as a saved page tells it (who was asked or spoken to is not here).
            && not (Arrival.waits turn.Earlier turn.Before page.Events page.Actions page.Number quiet) ->
            Some(page.Number, beat)
        | _ -> None)

let outcomes =
    [ for run, story, turns in stories do
          for key, these in fires turns |> List.groupBy (fun (_, beat) -> beat.Key) do
              let page, beat = these.Head
              let cameOn =
                  turns
                  |> List.tryPick (fun turn ->
                      if turn.Page.Events |> List.exists (function BeatGiven(given, _) | BeatReached(given, _) -> given = key | _ -> false) then Some turn.Page.Number else None)
              run, story.Scenario, story.Seed, page, cameOn, beat ]

printfn "stories %d, turn pages %d | pages the rule acts on %d | its events %d in %d stories" stories.Length (stories |> List.sumBy (fun (_, _, turns) -> turns.Length)) (stories |> List.sumBy (fun (_, _, turns) -> (fires turns).Length)) outcomes.Length (outcomes |> List.map (fun (run, scenario, seed, _, _, _) -> run, scenario, seed) |> List.distinct |> List.length)
let delays = outcomes |> List.map (fun (_, _, _, page, came, _) -> came |> Option.map (fun came -> came - page))
printfn "in play that event: came on the next page %d, 2 to 4 pages later %d, 5 or more %d, never %d" (delays |> List.filter (function Some late -> late <= 1 | None -> false) |> List.length) (delays |> List.filter (function Some late -> late >= 2 && late <= 4 | None -> false) |> List.length) (delays |> List.filter (function Some late -> late >= 5 | None -> false) |> List.length) (delays |> List.filter _.IsNone |> List.length)

printfn "\nTHE HUNG THREADS"
for thread in threads do
    let run, scenario, seed, from, last, name = thread[1], thread[2], int thread[3], int thread[4], int thread[5], thread[6]
    match stories |> List.tryFind (fun (one, story, _) -> one = run && story.Scenario = scenario && story.Seed = seed) with
    | None -> printfn "%s: story not found" name
    | Some(_, _, turns) ->
        let acts = fires turns
        printfn "%s p%d-%d" name from last
        for key, these in acts |> List.filter (fun (page, _) -> page >= from - 3 && page <= last) |> List.groupBy (fun (_, beat) -> beat.Key) do
            printfn "   pages %s: %s" (these |> List.map (fst >> string) |> String.concat " ") (snd these.Head).What
