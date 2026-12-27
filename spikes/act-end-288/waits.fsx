// #288: #560's waits (spikes/inner-place-560/control.fsx) on which no event came: what held each page. No model: the
// world from the saved pages, the closed questions' odds from calls.jsonl where the run kept it.
//   dotnet fsi spikes/act-end-288/waits.fsx
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core

let private runs = "I:/Repos/RPGGen/evals/runs"

let private given =
    Directory.GetDirectories runs
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261225" && not (folder.Contains "again-"))
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> folder, story)
        | Error _ -> [])
    |> Seq.map (fun (folder, story) ->
        let turns = Saved.turns (Path.GetFileName folder, story)
        folder, $"{story.Scenario}-s{story.Seed}", turns)
    |> Seq.filter (fun (_, _, turns) ->
        turns |> List.exists (fun turn -> Evolve.pageEvents turn.Page |> List.exists _.IsBeatGiven))
    |> List.ofSeq

type private Asked =
    { Stage: string
      No: float
      Yes: float
      Question: string }

/// The closed questions of each page that the run itself played (a page copied from another story has no
/// `interpret` call here), by what was typed and told: so a copied page is read from the run that played it.
let private played =
    given
    |> List.collect (fun (folder, story, turns) ->
        let file = Path.Combine(folder, "stories", story, "calls.jsonl")

        let rows =
            if not (File.Exists file) then
                [||]
            else
                File.ReadAllLines file
                |> Array.map (fun line ->
                    let call = JsonDocument.Parse(line).RootElement

                    let text (name: string) =
                        match call.TryGetProperty name with
                        | true, value -> value.ToString()
                        | _ -> ""

                    let odds = Regex.Match(text "Odds", @"NO ([0-9.]+), YES ([0-9.]+)")

                    int (text "Number"),
                    text "Stage",
                    if odds.Success then
                        Some
                            { Stage = text "Stage"
                              No = float odds.Groups[1].Value
                              Yes = float odds.Groups[2].Value
                              Question = text "Question" }
                    else
                        None)

        let byPage = rows |> Array.groupBy (fun (number, _, _) -> number) |> Map.ofArray

        turns
        |> List.choose (fun (turn: Saved.Turn) ->
            byPage.TryFind turn.Page.Number
            |> Option.filter (Array.exists (fun (_, stage, _) -> stage = "interpret"))
            |> Option.map (fun found ->
                (turn.Page.Input, turn.Page.Narration),
                found |> Array.choose (fun (_, _, row) -> row) |> List.ofArray)))
    |> Map.ofList

let private asked (turn: Saved.Turn) = played.TryFind((turn.Page.Input, turn.Page.Narration))

let private keys (world: World) = StoryArc.atParty world |> List.map _.Key

let private has (pick: Event -> bool) (turn: Saved.Turn) = Evolve.pageEvents turn.Page |> List.exists pick

let private dueHere (key: BeatKey) (turn: Saved.Turn) =
    turn
    |> has (function
        | BeatDue(found, _) -> found = key
        | _ -> false)

/// Why a due event was not told on `turn`, the page after it was found due: given and not told; else the rules of
/// `Arrival.waits` (rebuilt from the saved page and its marks), then the going-away question (0.8).
let private held (key: BeatKey) (turn: Saved.Turn) =
    let number = turn.Page.Number
    let before, after = turn.Before, turn.After

    let count (name: string) = turn.Page.Timings.TryFind name |> Option.defaultValue 0.0

    let away =
        asked turn
        |> Option.map (List.filter (fun row -> row.Stage = "awaycheck"))
        |> Option.filter (List.isEmpty >> not)
        |> Option.map (List.map _.No >> List.min)

    let gave =
        turn
        |> has (function
            | BeatGiven(found, _) -> found = key
            | _ -> false)

    if gave then
        "due: the page was given it and did not tell it"
    elif turn |> has _.IsPartyMoved then
        "due: the party left with the next page"
    elif after.Combat.IsSome then
        "due: a fight"
    elif after.Notebook.Danger.IsSome then
        "due: a danger stood"
    elif before.Notebook.Pending |> List.exists _.IsComplication then
        "due: a complication was due"
    elif before.Notebook.Secrets |> List.exists (fun secret -> secret.EarnedOn = Some(number - 1)) then
        "due: a truth just earned goes first"
    elif
        turn.Page.Actions
        |> List.exists (fun action ->
            match action.Kind with
            | TakeRest _
            | Attack _
            | Flee _ -> true
            | _ -> false)
    then
        "due: rest, attack or flight"
    elif away |> Option.exists (fun no -> no < 0.8) then
        // Each held line once, with what the Resolver's answer did to the party's place (held, so no move).
        eprintfn "HELD %.2f :: %s" away.Value turn.Page.Input
        "due: the going-away question (not sure that they stay)"
    elif away.IsSome then
        "due: asked, they stay, and the page had another event or none"
    elif
        count "personasked" > 0.0
        || count "truthasked" > 0.0
        || count "sameasked" > 0.0
        || count "hidesasked" > 0.0
    then
        "due: somebody was asked for a favour or a truth"
    elif count "joinasked" > 0.0 then
        "due: somebody was asked to join"
    elif count "worktold" > 0.0 || count "jobtold" > 0.0 then
        "due: a job was told"
    elif not (SideQuests.offered before number).IsEmpty then
        "due: a job was in the page's note"
    elif (asked turn).IsNone then
        "due: a copied page, its calls in no run"
    else
        "due: not recorded"

/// Why the event `key` was not found due after `turn`, at the party's place.
let private notFound (key: BeatKey) (turn: Saved.Turn) =
    let after = turn.After
    let pages = turn.Earlier @ [ turn.Page ]
    let beat = (StoryArc.tryBeat key after.Arc.Value).Value

    // The one event of this place that the arrival step asks about after a page (ArcStep.arrival).
    let beats = StoryArc.atParty after

    let asksOf =
        beats
        |> List.tryFind (StoryArc.awaited after pages >> List.isEmpty)
        |> Option.orElse (List.tryHead beats)
        |> Option.map _.Key

    let there =
        asked turn
        |> Option.map (List.filter (fun row -> row.Stage = "eventcheck" && row.Question.Contains "are the heroes at"))

    if turn.Page.Number = 0 then
        "not asked: the opening is not judged"
    elif turn |> has _.IsBeatGiven then
        "not asked: the page was given another event"
    elif after.Combat.IsSome then
        "not asked: a fight"
    elif after.Notebook.Danger.IsSome then
        "not asked: a danger stood"
    elif asksOf <> Some key then
        if (StoryArc.awaited after pages beat).IsEmpty then
            "not asked: another event of the place goes first (one a page)"
        else
            "it awaits a person who is elsewhere"
    else
        match there with
        | None -> "a copied page, its calls in no run"
        | Some [] -> "not asked, no recorded reason"
        | Some rows when rows |> List.exists (fun row -> row.Yes < 0.9) ->
            "asked: the page does not have the heroes there (0.9 in both orders)"
        | Some _ when not (StoryArc.awaited after pages beat).IsEmpty -> "it awaits a person who is elsewhere"
        | Some _ -> "asked and there, and not found due"

/// Each wait with no event, once each however many runs share its pages: its pages' causes in order.
let private lost =
    [ for folder, story, turns in given do
          for index, turn in List.indexed turns do
              let before = if index = 0 then [] else keys turns[index - 1].After
              let rest = turns |> List.skip (index + 1)

              for key in keys turn.After do
                  if not (List.contains key before) then
                      let had = rest |> List.takeWhile (fun later -> List.contains key (keys later.Before))

                      let came =
                          had
                          |> List.exists (
                              has (function
                                  | BeatReached(found, _) -> found = key
                                  | _ -> false)
                          )

                      if not had.IsEmpty && not came then
                          let causes =
                              (turn :: had)
                              |> List.pairwise
                              |> List.map (fun (previous, page) ->
                                  if dueHere key previous then held key page else notFound key previous)

                          let same = key, (turn :: had) |> List.map (fun t -> t.Page.Input, t.Page.Narration)

                          yield
                              same,
                              $"{(Path.GetFileName folder).Substring 16}/{story}",
                              StoryArc.beatKey key,
                              turn.Page.Number,
                              causes ]

let private waits = lost |> List.distinctBy (fun (same, _, _, _, _) -> same)

let private pagesOf = waits |> List.collect (fun (_, _, _, _, causes) -> causes)

printfn
    $"{given.Length} stories; {lost.Length} waits with a page or more and no event, {waits.Length} of them different ones; {pagesOf.Length} pages in those"

let private table (title: string) (causes: string list) =
    printfn $"\n{title}:"

    for cause, found in causes |> List.countBy id |> List.sortByDescending snd do
        printfn $"  {found, 3}  {cause}"

table "Every page of the different waits" pagesOf
table "Each wait's first lost chance" [ for _, _, _, _, causes in waits -> List.head causes ]

table
    "The first page after the event was first found due"
    [ for _, _, _, _, causes in waits ->
          causes
          |> List.tryFind (fun cause -> cause.StartsWith "due:")
          |> Option.defaultValue "never found due" ]

printfn "\nEach wait:"

for _, story, key, page, causes in waits do
    let told = String.concat " / " causes
    printfn $"  {story} {key} from page {page}: {told}"
