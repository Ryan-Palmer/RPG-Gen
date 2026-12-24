// #383, step 1: does this hero go to something that the story let them hear and never showed? The question alone.
//   dotnet fsi spikes/heard-threats-383/go.fsx pick <runs folder> <out folder>    (no model: unlabelled acts, tune.jsonl and pool.jsonl)
//   dotnet fsi spikes/heard-threats-383/go.fsx check <set.jsonl>                  (no model: the set is sound, one question is printed)
//   dotnet fsi spikes/heard-threats-383/go.fsx ask <set.jsonl> <out.jsonl>        (Gemma, through gpu.sh: each case 3 times)
// The wording was committed before any act of either set was drawn.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

// ---------- The question ----------

let words = [ "GO"; "OTHER" ]

/// What the readers wrote; READY is an OTHER for the question.
let labels = [ "GO"; "READY"; "OTHER" ]

let rule =
    "You help run a D&D storybook game. A page sometimes lets the heroes hear, feel or glimpse somebody or something without showing what it is. You read what one hero does next and say whether that hero goes to find out what it is."

type Case =
    { Id: string
      Label: string // GO, READY or OTHER; "" until it is labelled
      Story: string
      Pages: string // the last two pages, as the player read them
      Here: string // who and what the world holds here
      Input: string
      Actor: string
      Act: string }

let question (case: Case) (order: string list) =
    let meaning =
        Map
            [ "GO",
              $"these pages let the heroes hear, feel or glimpse somebody or something and have not yet shown or explained it, and {case.Actor} goes after it: moves towards it, looks or peers for it, lights up the dark to see it, listens for it, calls to it or strikes at it"
              "OTHER",
              $"anything else: nothing here is still unknown, or {case.Actor} only guards, hides, waits or gets a weapon ready, or acts on somebody or something the pages plainly show or that is listed here, or goes for something that only the player speaks of" ]

    String.Join(
        "\n",
        [ yield $"The last pages:\n{case.Pages}\n"
          yield $"Known to be here: {case.Here}"
          yield $"The player now writes: {case.Input}"
          yield $"{case.Actor}'s part: {case.Act}"
          yield $"What does {case.Actor} do?"
          yield! QuestionPrompts.optionLines meaning order
          yield QuestionPrompts.oneWord order ]
    )

/// Sure: at least 0.8 of the odds in both orders.
let verdict odds = Odds.verdict 0.8 words odds |> Option.defaultValue "unsure"

// ---------- The acts it would be asked about ----------

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

/// The acts of a page that came out: a roll won, none needed, or a blow at nobody.
let acts (turn: Saved.Turn) =
    let cameOut (action: PlannedAction) =
        turn.Page.Rolls
        |> List.exists (function
            | Checked(actor, _, _, _, won) -> won && actor = action.Actor
            | Contested(actor, _, _, _, won) -> won && actor = action.Actor
            | Unrolled actor -> actor = action.Actor
            | Refused(actor, why) -> actor = action.Actor && why.Contains "nobody here is its target"
            | _ -> false)

    if turn.Page.Round.IsSome || turn.Before.Combat.IsSome then [] else turn.Page.Actions |> List.filter cameOut

let here (world: World) =
    let people =
        World.present world
        |> List.filter (fun person -> not (List.contains person.Id world.Party) && not (person.Tags.Contains "hidden"))
        |> List.map (fun person -> if person.Life = Dead then $"{person.Name} (dead)" else person.Name)

    if people.IsEmpty then "nobody but the heroes" else String.concat ", " people

let caseOf (turn: Saved.Turn) (action: PlannedAction) =
    { Id = ""
      Label = ""
      Story = $"{turn.Run}/{turn.Story}/{turn.Page.Number}"
      Pages = turn.Earlier |> List.rev |> List.truncate 2 |> List.rev |> List.map (_.Narration >> clean) |> String.concat "\n"
      Here = here turn.Before
      Input = clean turn.Page.Input
      Actor = turn.Before.Characters[action.Actor].Name
      Act = clean action.Intent }

/// Rough words for an unseen thing on the last two pages. Only to draw enough of both kinds; the act itself is never searched.
let felt =
    Regex(
        @"\b(footsteps?|footfalls?|thud\w*|thump\w*|scrap(e|es|ing)|growl\w*|breathing|clink\w*|clank\w*|skitter\w*|shape|shadows?|silhouette|something|someone|figure|voices?|eyes|drag(s|ging|ged)|splash\w*)\b",
        RegexOptions.IgnoreCase
    )

let special = [ "foe-"; "fight-"; "hunt-"; "exploit"; "soak32" ]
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
    let random = Random 3830

    // The 36 stories that were read: for tuning. Their scenarios may come again, their pages may not.
    let known =
        File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "key.tsv"))
        |> Array.map (fun line -> line.Split '\t')
        |> Array.filter (fun parts -> parts.Length = 4)
        |> Array.map (fun parts -> parts[1], parts[2])
        |> Set.ofArray

    let spent = File.ReadAllText ".run/near-cases.tsv"
    let isSpent (turn: Saved.Turn) = turn.Page.Beat.Length >= 60 && spent.Contains(clean(turn.Page.Beat).Substring(0, 50))

    let stories =
        Saved.stories fsi.CommandLineArgs[2]
        |> Seq.filter (fun (run, _) -> run >= "20261220" && not (run.Contains "smoke"))
        |> Seq.map (fun (run, story) -> Saved.turns (run, story))
        |> Seq.filter (List.isEmpty >> not)
        |> Seq.toList

    let isKnown (turns: Saved.Turn list) = known.Contains(turns.Head.Run, turns.Head.Story)
    let readPages = stories |> List.filter isKnown |> List.collect (List.map _.Page.Narration) |> set

    let ofStories (chosen: Saved.Turn list list) =
        chosen
        |> List.collect (List.collect (fun turn -> acts turn |> List.map (caseOf turn)))
        |> List.distinctBy (fun case -> case.Pages, case.Act)

    // Pages of the short scripts come from the same few lines: a line (the player's words) is used once.
    let draw count (cases: Case list) =
        let loud, quiet = cases |> List.randomShuffleWith random |> List.distinctBy _.Input |> List.partition (fun case -> felt.IsMatch case.Pages)
        printfn $"  {cases.Length} acts; different lines with a sign before them {loud.Length}, without {quiet.Length}"
        (List.truncate (count * 4 / 5) loud @ List.truncate (count / 5) quiet) |> List.randomShuffleWith random

    printfn "tuning, from the stories that were read:"
    stories |> List.filter isKnown |> ofStories |> draw 80 |> number "t" |> write (Path.Combine(out, "tune.jsonl"))

    printfn "blind, from the others:"
    stories
    |> List.filter (fun turns ->
        let scenario = turns.Head.Story

        not (isKnown turns)
        && not (List.exists isSpent turns)
        && not (special |> List.exists (fun (prefix: string) -> scenario.StartsWith prefix))
        && not (turns |> List.exists (fun turn -> readPages.Contains turn.Page.Narration)))
    |> ofStories
    |> draw 200
    |> number "b"
    |> write (Path.Combine(out, "pool.jsonl"))
| "check" ->
    let cases = read fsi.CommandLineArgs[2]
    let wrong = cases |> List.filter (fun case -> not (List.contains case.Label labels) || case.Act = "" || case.Pages = "")
    printfn "%s; unsound: %s" (cases |> List.countBy _.Label |> List.map (fun (label, count) -> $"{label} {count}") |> String.concat ", ") (wrong |> List.map _.Id |> String.concat " ")
    printfn $"ids once each: {(cases |> List.distinctBy _.Id).Length = cases.Length}; answer words: %A{AnswerWords.problems words}"
    printfn "%s\n\n%s" rule (question cases.Head words)
| _ ->
    let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let engine = Shared.create http Llm.defaults
    let cases = read fsi.CommandLineArgs[2]

    let clock = Diagnostics.Stopwatch.StartNew()

    let answers =
        [ for repeat in 1..3 do
              for index, case in List.indexed cases do
                  if repeat = 1 && index = 10 then
                      printfn $"20 calls took {clock.Elapsed.TotalSeconds:F1} s"

                  let odds =
                      [ for order in [ words; List.rev words ] do
                            fst (Shared.askOdds engine "gocheck" rule (question case order) words CancellationToken.None).Result ]

                  let said = verdict odds
                  File.AppendAllText(fsi.CommandLineArgs[3], Json.serialize {| Id = case.Id; Label = case.Label; Said = said; Odds = odds |} + "\n")
                  case, said ]

    printfn $"{answers.Length * 2} calls took {clock.Elapsed.TotalSeconds:F0} s"

    // The majority of the three; "GO" only counts when sure.
    let settled =
        answers
        |> List.groupBy fst
        |> List.map (fun (case, group) -> case, 2 * (group |> List.filter (fun (_, said) -> said = "GO") |> List.length) > group.Length)

    for (kind, label), group in settled |> List.groupBy (fun (case, _) -> case.Id.Substring(0, 1), case.Label) |> List.sortBy fst do
        let yes, no = group |> List.partition snd
        let ids = List.map (fun (case: Case, _) -> case.Id) >> String.concat " "
        printfn $"{kind} {label}: a sure GO on {yes.Length} of {group.Length} (GO: {ids yes}; not: {ids no})"
