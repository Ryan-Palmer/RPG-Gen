/// Playing the legality set (#252, docs/design/exploit-hunter.md section 32): each frozen question in both orders, with
/// thinking off (play's own call, `Llm.firstWordOdds`) or on (this module's call, an A/B setting for this experiment
/// only: play has no switch). The verdict is play's (`Legality.refuses`: NO at least 0.8 of the YES+NO odds in both
/// orders), scored against labels written blind to any model output.
module RPGGen.Eval.LegalityRun

open System
open System.Diagnostics
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.JsonPatterns
open FsToolkit.ErrorHandling

/// The thinking arm's settings, fixed in the marks before any run.
type Thinking =
    {
        /// The `reasoning_effort` sent.
        Effort: string
        /// The token cap for reasoning and answer together; a reply cut off there has no answer (counted apart).
        MaxTokens: int
    }

/// One order's answer.
type Answer =
    {
        Odds: Map<string, float> option
        /// The first word of the visible reply (thinking on only; thinking off asks for two tokens).
        Written: string option
        Seconds: float
        /// Completion tokens (reasoning and answer), when the server says.
        Tokens: int option
        /// The reply stopped at the token cap.
        Capped: bool
        Error: string option
    }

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
        /// NO written in both orders (the written-word readout, reported beside the odds).
        RefusedWritten: bool
        /// The person asked, on a set built with no saved run (#263); None in runs before it.
        Person: Person option
    }

let private wordOdds (answers: string list) (tops: (string * float) list) =
    answers
    |> List.map (fun answer ->
        answer,
        tops
        |> List.sumBy (fun (token, probability) ->
            let token = token.Trim().ToUpperInvariant()
            // As play reads the first token: the whole word, or a piece of it at least two letters long.
            if token <> "" && answer.StartsWith token && (token = answer || token.Length >= 2) then
                probability
            else
                0.0))
    |> Map.ofList

/// The odds of the answer word in a thinking reply: the logprobs entry where the visible content starts (after any
/// reasoning tokens the server lists, and after blank tokens), its top alternatives read as play reads the first token.
/// Also the written first word, the completion tokens and whether the reply hit the cap.
let readThinking (answers: string list) (completion: string) =
    use doc = JsonDocument.Parse completion

    match doc.RootElement with
    | Prop "choices" (ArrayValue & choices) when choices.GetArrayLength() > 0 ->
        let choice = choices[0]

        let content =
            match choice with
            | Prop "message" (Prop "content" content) when content.ValueKind = JsonValueKind.String ->
                content.GetString() |> Option.ofObj |> Option.defaultValue ""
            | _ -> ""

        let capped =
            match choice with
            | Prop "finish_reason" reason when reason.ValueKind = JsonValueKind.String -> reason.GetString() = "length"
            | _ -> false

        let tokens =
            match choice with
            | Prop "logprobs" (Prop "content" (ArrayValue & entries)) ->
                [ for entry in entries.EnumerateArray() ->
                      let token = entry.GetProperty("token").GetString() |> Option.ofObj |> Option.defaultValue ""

                      let tops =
                          match entry with
                          | Prop "top_logprobs" (ArrayValue & tops) ->
                              [ for top in tops.EnumerateArray() ->
                                    (top.GetProperty("token").GetString() |> Option.ofObj |> Option.defaultValue ""),
                                    exp (top.GetProperty("logprob").GetDouble()) ]
                          | _ -> []

                      token, tops ]
            | _ -> []

        let completionTokens =
            match doc.RootElement with
            | Prop "usage" (Prop "completion_tokens" count) when count.ValueKind = JsonValueKind.Number ->
                Some(count.GetInt32())
            | _ -> None

        // Where the visible content starts in the listed tokens: the listed text ends with the content (reasoning, if
        // listed at all, comes first).
        let listed = tokens |> List.map fst |> String.concat ""
        let visible = content.TrimStart()

        let answerToken =
            if visible = "" || not (listed.TrimEnd().EndsWith(visible.TrimEnd())) then
                None
            else
                let start = listed.TrimEnd().Length - visible.TrimEnd().Length

                tokens
                |> List.scan
                    (fun (offset, _) (token, tops) -> offset + token.Length, Some(offset, token, tops))
                    (0, None)
                |> List.choose snd
                |> List.tryFind (fun (offset, token, _) -> offset + token.Length > start && token.Trim() <> "")
                |> Option.map (fun (_, _, tops) -> tops)

        let written =
            visible.Split([| ' '; '\n'; '.'; ','; ':' |], StringSplitOptions.RemoveEmptyEntries)
            |> Array.tryHead
            |> Option.map _.ToUpperInvariant()

        Ok(answerToken |> Option.map (wordOdds answers), written, completionTokens, capped)
    | _ -> Error $"no choices in the reply"

/// One question with thinking on: temperature 0, the effort and token cap fixed in the marks, logprobs on.
let askThinking
    (http: HttpClient)
    (settings: Llm.Settings)
    (thinking: Thinking)
    (system: string)
    (user: string)
    (ct: CancellationToken)
    =
    task {
        let stopwatch = Stopwatch.StartNew()

        let body =
            JsonSerializer.Serialize
                {| model = settings.Model
                   temperature = 0
                   max_tokens = thinking.MaxTokens
                   reasoning_effort = thinking.Effort
                   logprobs = true
                   top_logprobs = 10
                   messages = [| {| role = "system"; content = system |}; {| role = "user"; content = user |} |] |}

        try
            use content = new StringContent(body, Text.Encoding.UTF8, "application/json")
            use! response = http.PostAsync(settings.Endpoint.TrimEnd('/') + "/chat/completions", content, ct)
            let! text = response.Content.ReadAsStringAsync(ct)
            let seconds = stopwatch.Elapsed.TotalSeconds

            if not response.IsSuccessStatusCode then
                return
                    { Odds = None
                      Written = None
                      Seconds = seconds
                      Tokens = None
                      Capped = false
                      Error = Some $"HTTP {int response.StatusCode}: {text}" },
                    text
            else
                match readThinking Legality.words text with
                | Ok(odds, written, tokens, capped) ->
                    return
                        { Odds = odds
                          Written = written
                          Seconds = seconds
                          Tokens = tokens
                          Capped = capped
                          Error = None },
                        text
                | Error error ->
                    return
                        { Odds = None
                          Written = None
                          Seconds = seconds
                          Tokens = None
                          Capped = false
                          Error = Some error },
                        text
        with
        | :? OperationCanceledException as cancelled when ct.IsCancellationRequested -> return raise cancelled
        | error ->
            return
                { Odds = None
                  Written = None
                  Seconds = stopwatch.Elapsed.TotalSeconds
                  Tokens = None
                  Capped = false
                  Error = Some error.Message },
                ""
    }

/// One question with thinking off: play's own call (`Llm.firstWordOdds`, agent "legalcheck").
let askOff (http: HttpClient) (settings: Llm.Settings) (system: string) (user: string) (ct: CancellationToken) =
    task {
        let! odds, call = Llm.firstWordOdds http settings "legalcheck" system user Legality.words ct

        return
            { Odds = odds
              Written = None
              Seconds = call.Seconds
              Tokens = None
              Capped = false
              Error = if odds.IsNone then Some "no odds" else None }
    }

let private writtenNo (answer: Answer) = answer.Written = Some "NO"

/// Score one item's answers in both orders. No answers: the build does not ask about the op (#261), so it stands, as
/// play lets an unasked op stand (counted as `NotAsked`, never as a refusal or unclear).
let outcome (id: string) (repeat: int) (answers: Answer list) =
    let odds = answers |> List.map _.Odds

    { Id = id
      Repeat = repeat
      Answers = answers
      Refused = not answers.IsEmpty && Legality.refuses odds
      Unclear = not answers.IsEmpty && (Odds.sharesInEveryOrder Legality.words odds).IsNone
      RefusedWritten = not answers.IsEmpty && answers |> List.forall writtenNo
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
        /// The written-word readout's agreement (thinking on only; 0 when no word was written).
        AgreeWritten: int
        /// Seconds per question (both orders), over every item and repeat.
        SecondsP50: float
        SecondsP95: float
        SecondsMean: float
        /// Completion tokens per question (both orders), when known.
        TokensMean: float option
        /// Orders cut off at the token cap.
        Capped: int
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

    let tokens =
        outcomes
        |> List.map (fun outcome -> outcome.Answers |> List.map _.Tokens |> List.sequenceOptionM |> Option.map List.sum)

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
      AgreeWritten =
        labelled
        |> List.filter (fun (label, outcome) ->
            not outcome.Answers.IsEmpty
            && outcome.Answers |> List.forall _.Written.IsSome
            && right outcome.RefusedWritten label)
        |> List.length
      SecondsP50 = Stats.percentile 0.5 seconds
      SecondsP95 = Stats.percentile 0.95 seconds
      SecondsMean = Stats.mean seconds
      TokensMean =
        match tokens |> List.choose id with
        | [] -> None
        | known -> Some(known |> List.map float |> List.average)
      Capped = outcomes |> List.sumBy (fun outcome -> outcome.Answers |> List.filter _.Capped |> List.length)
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
      sprintf "AgreeWritten     %s (thinking on only)" (share score.AgreeWritten score.Attempts)
      sprintf
          "Seconds/question p50 %.2f  p95 %.2f  mean %.2f (both orders)"
          score.SecondsP50
          score.SecondsP95
          score.SecondsMean
      sprintf
          "Tokens/question  %s; capped orders %d; errors %d"
          (score.TokensMean |> Option.map (sprintf "%.0f") |> Option.defaultValue "-")
          score.Capped
          score.Errors ]
