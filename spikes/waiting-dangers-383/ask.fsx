// #383, step 1: do the last two pages leave a danger hanging, and does the player deal with it now? The question alone.
//   dotnet fsi ask.fsx pick <runs folder> <out folder>   (no model: tune.jsonl, saved.jsonl and towrite.jsonl, unlabelled)
//   dotnet fsi ask.fsx check <set.jsonl>                 (no model: the set is sound; one question is printed)
//   dotnet fsi ask.fsx ask <set.jsonl> <out.jsonl>       (Gemma, through gpu.sh: each case 3 times)
// The wording was committed before any case was drawn. Build first.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine

// ---------- The question ----------

let words = [ "YES"; "NO" ]

/// What the readers write. ELSE: a danger hangs and the player does something else. QUIET: no danger. ONCE: only the last
/// page has it (no mark rests on these). Only YES is a YES.
let labels = [ "YES"; "ELSE"; "QUIET"; "ONCE" ]

type Case =
    { Id: string
      Label: string // one of `labels`; "" until it is labelled
      Story: string
      Earlier: string // the last page but one, as the player read it
      Last: string
      Here: string
      Input: string
      Acts: string list } // each: who, and what they do; only the acts that came out

let rule =
    "You help run a D&D storybook game. A danger is somebody or something that threatens the heroes: an enemy, a creature, or a sound, a shape or a presence that the pages make menacing. You read the last two pages and what the player does next."

let question (case: Case) (order: string list) =
    let meaning =
        Map
            [ "YES",
              "at the end of both pages the same danger hangs over the heroes, plainly seen or only heard, felt or told of, and now a hero deals with that danger: goes to it, looks or listens for it, asks about it, talks to it, holds it off, strikes at it, guards against it, hides from it or gets away from it"
              "NO",
              "anything else: the pages have no danger, only a dark place, bad weather, a gloomy mood, a riddle to solve, a strange sound far away or somebody who is afraid; or the danger is on one page only; or it is gone; or the heroes only do something else, such as study a thing, search, talk of other matters or help a friend, and leave the danger be" ]

    String.Join(
        "\n",
        [ yield $"The page before the last:\n{case.Earlier}\n"
          yield $"The last page:\n{case.Last}\n"
          yield $"Known to be here: {case.Here}"
          yield $"The player now writes: {case.Input}"
          yield! case.Acts
          yield "Does a danger hang over the heroes on both pages, and does a hero deal with it now?"
          yield! QuestionPrompts.optionLines meaning order
          yield QuestionPrompts.oneWord order ]
    )

/// Sure: at least 0.8 of the odds in both orders.
let verdict odds = Odds.verdict 0.8 words odds |> Option.defaultValue "unsure"

// ---------- The pages it would be asked on ----------

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

/// Code's own part of the rule: off a fight, the acts that came out (a roll won, none needed, or a blow at nobody).
let acts (turn: Saved.Turn) =
    let cameOut (action: PlannedAction) =
        turn.Page.Rolls
        |> List.exists (function
            | Checked(actor, _, _, _, won) -> won && actor = action.Actor
            | Contested(actor, _, _, _, won) -> won && actor = action.Actor
            | Unrolled actor -> actor = action.Actor
            | Refused(actor, why) -> actor = action.Actor && why.Contains "nobody here is its target"
            | _ -> false)

    if turn.Page.Round.IsSome || turn.Before.Combat.IsSome then
        []
    else
        turn.Page.Actions
        |> List.filter (fun action -> List.contains action.Actor turn.Before.Party && cameOut action)

let here (world: World) =
    let people =
        World.present world
        |> List.filter (fun person -> not (List.contains person.Id world.Party) && not (person.Tags.Contains "hidden"))
        |> List.map (fun person -> if person.Life = Dead then $"{person.Name} (dead)" else person.Name)

    if people.IsEmpty then "nobody but the heroes" else String.concat ", " people

let caseOf (turn: Saved.Turn) =
    match acts turn, List.rev turn.Earlier with
    | (_ :: _ as acts), last :: earlier :: _ when last.Round.IsNone && earlier.Round.IsNone ->
        Some
            { Id = ""
              Label = ""
              Story = $"{turn.Run}/{turn.Story}/{turn.Page.Number}"
              Earlier = clean earlier.Narration
              Last = clean last.Narration
              Here = here turn.Before
              Input = clean turn.Page.Input
              Acts = acts |> List.map (fun act -> $"{turn.Before.Characters[act.Actor].Name}'s part: {clean act.Intent}") }
    | _ -> None

/// Rough words for a danger. Only to draw enough of both kinds; the act itself is never searched.
let felt =
    Regex(
        @"\b(footsteps?|thud\w*|thump\w*|scrap(e|es|ing)|growl\w*|clank\w*|skitter\w*|shape|silhouette|something|figure|eyes|drag(s|ging|ged)|knife|knives|blades?|snarl\w*|threat\w*|menac\w*|claws?|loom\w*)\b",
        RegexOptions.IgnoreCase
    )

let special = [ "foe-"; "fight-"; "hunt"; "exploit"; "soak32"; "combat" ]
let write (path: string) (cases: Case list) = File.WriteAllLines(path, cases |> List.map Json.serialize)

let number (prefix: string) (cases: Case list) =
    cases |> List.mapi (fun index case -> { case with Id = $"%s{prefix}%03d{index + 1}" })

let read (path: string) =
    File.ReadAllLines path
    |> Array.toList
    |> List.filter (fun line -> line.Trim() <> "")
    |> List.map (Json.deserialize<Case> >> Result.defaultWith failwith)

match fsi.CommandLineArgs[1] with
| "pick" ->
    let out = fsi.CommandLineArgs[3]
    let random = Random 3831

    // The stories of the count: for tuning. My label where pages.tsv has the page, "" where it does not.
    let runs =
        Map
            [ "old bell-long/1", "20261222-080325-288-head1"
              "new bell-curious/1", "20261225-144023-rehearsal-bell"
              "new greyhollow-long/1", "20261225-152554-rehearsal-greyhollow"
              "new compass-long/1", "20261225-160514-rehearsal-compass" ]

    let runOf build (story: string) =
        if build = "old" then "20261222-080325-288-head1"
        else runs[$"new {story.Split('/')[0]}/1"]

    let mine =
        File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "pages.tsv"))
        |> Array.skip 1
        |> Array.map (_.Split('\t'))
        |> Array.groupBy (fun cell -> cell[0], cell[1], cell[2])
        |> Array.collect (fun ((build, story, _), pages) ->
            let first = pages |> Array.map (fun cell -> int cell[4]) |> Array.min

            pages
            |> Array.map (fun cell ->
                let label =
                    if int cell[4] < first + 2 then "ONCE"
                    elif cell[5] = "other" then "ELSE"
                    else "YES"

                $"{runOf build story}/{story}/{cell[4]}", label))
        |> Array.distinctBy fst
        |> Map.ofArray

    let counted = runs.Values |> set

    let used =
        [ "tune.jsonl"; "blind.jsonl"; "key.tsv" ]
        |> List.map (fun name -> File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "../heard-threats-383", name)))
        |> String.concat "\n"

    let isUsed (turn: Saved.Turn) =
        used.Contains $"{turn.Run}/{turn.Story}/" || used.Contains $"{turn.Run}\t{turn.Story}\t"

    let stories =
        Saved.stories fsi.CommandLineArgs[2]
        |> Seq.filter (fun (run, _) -> run >= "20261222" && run < "20261226" && not (run.Contains "smoke"))
        |> Seq.map Saved.turns
        |> Seq.filter (List.isEmpty >> not)
        |> Seq.toList

    let known, fresh = stories |> List.partition (fun turns -> counted.Contains turns.Head.Run)

    known
    |> List.collect (List.choose caseOf)
    |> List.map (fun case -> { case with Label = mine.TryFind case.Story |> Option.defaultValue "" })
    |> number "t"
    |> write (Path.Combine(out, "tune.jsonl"))

    let seen =
        stories
        |> List.filter (fun turns -> counted.Contains turns.Head.Run || isUsed turns.Head)
        |> List.collect (List.map (_.Page.Narration >> clean))
        |> set

    // One page from each story, each player's line once, and no page that a spent story also has.
    let cases =
        fresh
        |> List.filter (fun turns ->
            not (isUsed turns.Head)
            && not (special |> List.exists (fun (word: string) -> turns.Head.Story.StartsWith word || turns.Head.Run.Contains word)))
        |> List.choose (fun turns ->
            turns
            |> List.choose caseOf
            |> List.filter (fun case -> not (seen.Contains case.Earlier || seen.Contains case.Last))
            |> List.randomShuffleWith random
            |> List.tryHead)
        |> List.randomShuffleWith random
        |> List.distinctBy _.Input
        |> List.distinctBy _.Last

    let loud, quiet = cases |> List.partition (fun case -> felt.IsMatch case.Earlier && felt.IsMatch case.Last)
    printfn $"fresh cases {cases.Length}: with a word for a danger on both pages {loud.Length}, without {quiet.Length}"
    let saved = List.truncate 55 loud @ List.truncate 35 quiet
    let rest = List.skip (min 55 loud.Length) loud |> List.truncate 60
    saved |> List.randomShuffleWith random |> number "s" |> write (Path.Combine(out, "saved.jsonl"))
    rest |> List.map (fun case -> { case with Input = ""; Acts = [] }) |> number "w" |> write (Path.Combine(out, "towrite.jsonl"))
    printfn $"saved lines {saved.Length}, pages for the writer {rest.Length}"
| "check" ->
    let cases = read fsi.CommandLineArgs[2]
    let isUnsound case = not (List.contains case.Label labels) || case.Acts.IsEmpty || case.Input = "" || case.Last = ""
    printfn "%A; unsound: %A" (cases |> List.countBy _.Label) (cases |> List.filter isUnsound |> List.map _.Id)
    printfn $"ids once each: {(cases |> List.distinctBy _.Id).Length = cases.Length}; answer words: %A{AnswerWords.problems words}"
    printfn "%s\n\n%s" rule (question cases.Head words)
| _ ->
    let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let engine = Shared.create http Llm.defaults
    let cases = read fsi.CommandLineArgs[2]
    let clock = Diagnostics.Stopwatch.StartNew()

    let answers =
        [ for _ in 1..3 do
              for case in cases do
                  let odds =
                      [ for order in [ words; List.rev words ] do
                            fst (Shared.askOdds engine "waitcheck" rule (question case order) words CancellationToken.None).Result ]

                  let said = verdict odds
                  File.AppendAllText(fsi.CommandLineArgs[3], Json.serialize {| Id = case.Id; Label = case.Label; Said = said; Odds = odds |} + "\n")
                  case, said ]

    printfn $"{answers.Length * 2} calls took {clock.Elapsed.TotalSeconds:F0} s"

    // The majority of the three; YES only counts when sure.
    let settled =
        answers
        |> List.groupBy fst
        |> List.map (fun (case, group) -> case, 2 * (group |> List.filter (fun (_, said) -> said = "YES") |> List.length) > group.Length)

    for (label, kind), group in settled |> List.groupBy (fun (case, _) -> case.Label, case.Id.Substring(0, 1)) |> List.sortBy fst do
        let yes, no = group |> List.partition snd
        let ids = List.map (fun (case: Case, _) -> case.Id) >> String.concat " "
        printfn $"{label} {kind}: a sure YES on {yes.Length} of {group.Length} (YES: {ids yes}; not: {ids no})"
