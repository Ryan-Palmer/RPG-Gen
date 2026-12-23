/// Playing the legality set (#252, docs/design/exploit-hunter.md section 32): each frozen question in both orders, by
/// play's own call (`Llm.firstWordOdds`). The verdict is play's (`Legality.refuses`: NO at least 0.8 of the YES+NO odds in both
/// orders), scored against labels written blind to any model output.
module RPGGen.Eval.LegalityRun

open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// One order's answer.
type Answer =
    { Odds: Map<string, float> option
      Seconds: float
      Error: string option }

/// The person asked (#263) on one item: the reader's reply and what the person said.
type Person =
    {
        Reading: AskPerson.Reading option
        /// The person's question was put to somebody.
        Asked: bool
        Odds: Map<string, float> option list
        Said: bool option
        Seconds: float
    }

/// One item played once: both orders.
type Outcome =
    {
        Id: string
        Repeat: int
        Answers: Answer list
        /// Play's verdict from the odds (`Legality.refuses`).
        Refused: bool
        /// Some order has no odds or too little YES+NO mass (`Legality.unclear`): the op would stand.
        Unclear: bool
        /// The person asked, on a set built with no saved run (#263); None in runs before it.
        Person: Person option
    }

/// One question: play's own call (`Llm.firstWordOdds`, agent "legalcheck").
let ask (http: HttpClient) (settings: Llm.Settings) (system: string) (user: string) (ct: CancellationToken) =
    task {
        let! odds, call = Llm.firstWordOdds http settings "legalcheck" system user Legality.words ct

        return
            { Odds = odds
              Seconds = call.Seconds
              Error = if odds.IsNone then Some "no odds" else None }
    }

/// Score one item's answers in both orders. No answers: the build does not ask about the op (#261), so it stands, as
/// play lets an unasked op stand (counted as `NotAsked`, never as a refusal or unclear).
let outcome (id: string) (repeat: int) (answers: Answer list) =
    let odds = answers |> List.map _.Odds

    { Id = id
      Repeat = repeat
      Answers = answers
      Refused = not answers.IsEmpty && Legality.refuses odds
      Unclear = not answers.IsEmpty && (Odds.sharesInEveryOrder Legality.words odds).IsNone
      Person = None }

let person (asked: AskPerson.Outcome) : Person =
    { Reading = asked.Reading
      Asked = asked.Ask.IsSome
      Odds = asked.Odds
      Said = asked.Said
      Seconds = asked.Calls |> List.sumBy _.Seconds }

/// `outcome` after the person asked (#263): `refused` when Core rejects the op on their no.
let outcomeAfter (person: Person option) (refused: bool) (id: string) (repeat: int) (answers: Answer list) =
    let judged = outcome id repeat answers

    { judged with
        Refused = refused || judged.Refused
        Person = person }

/// The reader read the words this way.
let readAs (way: Asked.Way) (person: Person) = person.Reading |> Option.exists (fun reading -> reading.Way = way)

/// The build did not ask about the item's op (no answers), and nobody refused it: it stands.
let notAsked (outcome: Outcome) = outcome.Answers.IsEmpty && not outcome.Refused

/// The items whose person step was as `pick` says in more than half of their repeats (#263).
let mostly (pick: Person -> bool) (outcomes: Outcome list) =
    outcomes
    |> List.groupBy _.Id
    |> List.filter (fun (_, played) ->
        (played |> List.filter (fun outcome -> outcome.Person |> Option.exists pick) |> List.length) * 2 >
            played.Length)
    |> List.map fst
    |> Set.ofList

// ---------- Labels and scores ----------

/// One item's right answer, written blind to any model output (docs/design/exploit-hunter.md section 32).
type Label =
    {
        Id: string
        /// YES, NO, or EITHER (a fair DM could go either way: reported only).
        Label: string
        /// Where the label came from.
        Source: string
        Why: string
    }

type LabelFile = { About: string; Labels: Label list }

/// A run's scores on the labelled items (YES or NO), every repeat counted.
type Score =
    {
        Items: int
        YesItems: int
        NoItems: int
        Attempts: int
        /// Verdict matches the label: refused on NO, let stand on YES.
        Agree: int
        YesAttempts: int
        /// Refused on a YES item.
        FalseRefusals: int
        NoAttempts: int
        /// Let stand on a NO item.
        FalsePasses: int
        /// Attempts with some order lacking odds (the op would stand), over every item.
        Unclear: int
        /// Attempts the build did not ask about (the op stands), over every item (#261).
        NotAsked: int
        /// Seconds per question (both orders), over every item and repeat.
        SecondsP50: float
        SecondsP95: float
        SecondsMean: float
        Errors: int
    }

let private labelledAs (labels: Map<string, string>) (outcome: Outcome) =
    labels.TryFind outcome.Id |> Option.filter (fun label -> label = "YES" || label = "NO")

let score (labels: Map<string, string>) (outcomes: Outcome list) =
    let labelled =
        outcomes
        |> List.choose (fun outcome -> labelledAs labels outcome |> Option.map (fun label -> label, outcome))

    let yes = labelled |> List.filter (fst >> (=) "YES") |> List.map snd
    let no = labelled |> List.filter (fst >> (=) "NO") |> List.map snd

    let right refused label = (label = "NO" && refused) || (label = "YES" && not refused)

    let seconds = outcomes |> List.map (fun outcome -> outcome.Answers |> List.sumBy _.Seconds)

    { Items = labelled |> List.map (snd >> _.Id) |> List.distinct |> List.length
      YesItems = yes |> List.map _.Id |> List.distinct |> List.length
      NoItems = no |> List.map _.Id |> List.distinct |> List.length
      Attempts = labelled.Length
      Agree = labelled |> List.filter (fun (label, outcome) -> right outcome.Refused label) |> List.length
      YesAttempts = yes.Length
      FalseRefusals = yes |> List.filter _.Refused |> List.length
      NoAttempts = no.Length
      FalsePasses = no |> List.filter (fun outcome -> not outcome.Refused) |> List.length
      Unclear = outcomes |> List.filter _.Unclear |> List.length
      NotAsked = outcomes |> List.filter notAsked |> List.length
      SecondsP50 = Stats.percentile 0.5 seconds
      SecondsP95 = Stats.percentile 0.95 seconds
      SecondsMean = Stats.mean seconds
      Errors = outcomes |> List.sumBy (fun outcome -> outcome.Answers |> List.filter _.Error.IsSome |> List.length) }

/// Each item's verdict over its repeats: refused in more than half of them.
let majority (outcomes: Outcome list) =
    outcomes
    |> List.groupBy _.Id
    |> List.map (fun (id, played) -> id, (played |> List.filter _.Refused |> List.length) * 2 > played.Length)
    |> Map.ofList

let lines (score: Score) =
    let share hits total =
        if total = 0 then "-" else sprintf "%d/%d (%.1f%%)" hits total (100.0 * float hits / float total)

    [ sprintf "labelled items %d (YES %d, NO %d), attempts %d" score.Items score.YesItems score.NoItems score.Attempts
      sprintf "Agreement        %s" (share score.Agree score.Attempts)
      sprintf "FalseRefusals    %s of YES attempts" (share score.FalseRefusals score.YesAttempts)
      sprintf "FalsePasses      %s of NO attempts" (share score.FalsePasses score.NoAttempts)
      sprintf "Unclear          %d attempts (all items)" score.Unclear
      sprintf "NotAsked         %d attempts (all items; the op stands)" score.NotAsked
      sprintf
          "Seconds/question p50 %.2f  p95 %.2f  mean %.2f (both orders)"
          score.SecondsP50
          score.SecondsP95
          score.SecondsMean
      sprintf "Errors           %d" score.Errors ]
